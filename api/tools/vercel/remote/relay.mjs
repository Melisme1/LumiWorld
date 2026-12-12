import http from "node:http";
import {open,seal,read,allowed,checkProfile,requireValid,admin} from "./lib/channel.mjs";
const qa=process.argv.includes("--qa");
const c=JSON.parse(process.env.LUMI_ADMIN_LINK);
const bridge=process.env.LUMI_LOCAL_BRIDGE;
delete process.env.LUMI_LOCAL_BRIDGE;delete process.env.LUMI_ADMIN_LINK;
checkProfile(c);requireValid(bridge?.length===44);
const seen=new Map();
const host=qa?"http://127.0.0.1:18132":"http://127.0.0.1:18081";
const origin=qa?"http://127.0.0.1:18131":admin;
async function handle(value){
  if(typeof value.challenge==="string"&&/^[a-f0-9]{48}$/.test(value.challenge))return {challenge:value.challenge,id:c.id};
  const {method,path,body}=value;
  requireValid(allowed(method,path));
  const headers={"X-Lumi-Bridge":bridge,"X-Lumi-Web":"1",Origin:origin,"Sec-Fetch-Site":"same-origin","Content-Type":"application/json"};
  for(const name of ["cookie","x-lumi-tab","x-lumi-player","x-lumi-session","x-lumi-csrf"])
    if(value.headers?.[name])headers[name]=value.headers[name];
  const r=await fetch(host+path,{method,headers,redirect:"error",signal:AbortSignal.timeout(11000),
    body:method==="GET"?undefined:JSON.stringify(body??{})});
  requireValid(r.status<500);
  const data=r.status===204?null:r.headers.get("content-type")?.includes("json")?await read(r.body,1800000):{code:"ADMIN_CONTEXT"};
  return {status:r.status,cookie:r.headers.get("set-cookie"),data};
}
const server=http.createServer({requestTimeout:15000,headersTimeout:10000,maxHeaderSize:16384},async(req,res)=>{
  res.setHeader("Cache-Control","no-store");
  try{
    requireValid(req.method==="POST"&&req.url==="/relay"&&Number(req.headers["content-length"])<=110000);
    const msg=await read(req,110000);
    const value=open(c,"request",msg);
    const now=Date.now();
    for(const [nonce,t] of seen)if(t<=now)seen.delete(nonce);
    requireValid(!seen.has(msg.nonce)&&seen.size<4000);
    seen.set(msg.nonce,msg.time+31000);
    const result=await handle(value);
    const data=seal(c,"reply",result,msg.nonce);
    res.setHeader("Content-Type","application/json");res.end(JSON.stringify(data));
  }catch{res.statusCode=404;res.end()}
});
server.maxConnections=100;
server.listen(qa?18133:18082,"127.0.0.1");
setTimeout(()=>server.close(),Math.max(1,c.until-Date.now())).unref();
