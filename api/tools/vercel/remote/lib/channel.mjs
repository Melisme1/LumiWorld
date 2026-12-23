import {createCipheriv,createDecipheriv,hkdfSync,randomBytes} from "node:crypto";

export const web="https://lumiworld.id.vn", admin="https://lumiworld-admin-tanh.vercel.app";
// Exact website origins the admin page may return to; web (the official domain) is the default.
// The Vercel link stays accepted for players still using it.
export const webs=Object.freeze([web,"https://lumiworld-tanh.vercel.app"]);
export function requireValid(ok){if(!ok)throw Error("Unavailable")}
export function checkProfile(c,now=Date.now()){
  requireValid(c && /^[a-f0-9]{32}$/.test(c.id)&&/^[a-f0-9]{64}$/.test(c.key)&&
    Number.isSafeInteger(c.until)&&c.until>now&&c.until-now<=86400000);
}
const guid="[a-fA-F0-9]{8}-[a-fA-F0-9]{4}-[a-fA-F0-9]{4}-[a-fA-F0-9]{4}-[a-fA-F0-9]{12}";
const paths={
  GET:new RegExp("^(?:entry|me|stats/daily|dashboard/(?:accounts|payments|orders|queue|history|ads)|players/?|players/cases|players/"+guid+"/sessions|leaderboards/(?:harmony|achievements)|commerce/(?:orders|wallets|market|trades)(?:/"+guid+")?|config(?:/history)?|releases/status|notices)$"),
  POST:new RegExp("^(?:exchange|verify|logout|config/restore|players/"+guid+"/(?:role|suspend|unsuspend|leaderboard|sessions/revoke|cases(?:/"+guid+")?))$"),
  PUT:/^(?:config|notices)$/
};
export function allowed(method,path){
  if(!Object.hasOwn(paths,method)||typeof path!=="string"||path.length>3072||
    !path.startsWith("/api/v1/admin/")||/[#\\\x00-\x20]/.test(path))return false;
  const [p,query]=path.slice(14).split("?");
  return paths[method].test(p) && (!query||method==="GET");
}
function key(c,direction){
  return hkdfSync("sha256",Buffer.from(c.key,"hex"),Buffer.from(c.id,"hex"),"lumiworld-admin-v1/"+direction,32);
}
// Authenticated data binds each reply to one request; method, path and payload are sealed together.
export function seal(c,direction,value,parent=""){
  checkProfile(c);
  const iv=randomBytes(12),nonce=iv.toString("hex"),time=Date.now();
  const cipher=createCipheriv("aes-256-gcm",key(c,direction),iv);
  cipher.setAAD(Buffer.from([c.id,direction,time,parent].join("|")));
  const data=Buffer.concat([cipher.update(JSON.stringify(value),"utf8"),cipher.final(),cipher.getAuthTag()]);
  return {time,nonce,data:data.toString("base64")};
}
export function open(c,direction,msg,parent=""){
  checkProfile(c);
  const {time,nonce,data}=msg;
  requireValid(Number.isSafeInteger(time)&&Math.abs(Date.now()-time)<30000&&/^[0-9a-f]{24}$/.test(nonce)&&
    typeof data==="string"&&data.length<3200000);
  const raw=Buffer.from(data,"base64");
  requireValid(raw.length>16);
  const cipher=createDecipheriv("aes-256-gcm",key(c,direction),Buffer.from(nonce,"hex"));
  cipher.setAAD(Buffer.from([c.id,direction,time,parent].join("|")));
  cipher.setAuthTag(raw.subarray(-16));
  return JSON.parse(Buffer.concat([cipher.update(raw.subarray(0,-16)),cipher.final()]).toString("utf8"));
}
export async function read(stream,limit){
  const chunks=[];let size=0;
  for await(const part of stream){size+=part.length;requireValid(size<=limit);chunks.push(Buffer.from(part))}
  return JSON.parse(Buffer.concat(chunks).toString("utf8"));
}
export async function send(c,value,qa=false){
  checkProfile(c);
  requireValid(/^https:\/\/[a-z0-9-]+\.trycloudflare\.com$/.test(c.target)||(qa&&c.target==="http://127.0.0.1:18133"));
  const packet=seal(c,"request",value);
  const r=await fetch(c.target+"/relay",{method:"POST",redirect:"error",signal:AbortSignal.timeout(13500),
    headers:{"content-type":"application/json","cache-control":"no-store"},body:JSON.stringify(packet)});
  requireValid(r.status===200);
  return open(c,"reply",await read(r.body,3200000),packet.nonce);
}
export async function exchange(c,input,qa=false){
  const challenge=randomBytes(24).toString("hex");
  const proof=await send(c,{challenge},qa);
  requireValid(proof.challenge===challenge && proof.id===c.id);
  return send(c,input,qa);
}
