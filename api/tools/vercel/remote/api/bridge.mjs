import {admin,allowed,exchange,read} from "../lib/channel.mjs";
function fail(res,status){
  res.statusCode=status;
  res.end(JSON.stringify({code:status===503?"ADMIN_UNAVAILABLE":"ADMIN_CONTEXT"}));
}
export async function handle(req,res,profile,qa=false){
  res.setHeader("Cache-Control","private, no-store");
  res.setHeader("Content-Type","application/json; charset=utf-8");
  const h=req.headers;
  const origin=qa?"http://127.0.0.1:18131":admin;
  if(req.method!=="POST"||h.host!==new URL(origin).host||h.origin!==origin||
    h["sec-fetch-site"]!=="same-origin"||h["x-lumi-web"]!=="1"||
    h["content-type"]?.split(";")[0]!=="application/json"||h.authorization)return fail(res,403);
  try{
    if(Number(h["content-length"])>65536)return fail(res,413);
    const input=req.body===undefined?await read(req,65536):typeof req.body==="string"?JSON.parse(req.body):req.body;
    if(Buffer.byteLength(JSON.stringify(input))>65536)return fail(res,413);
    const {method,path,body}=input;
    if(!allowed(method,path))return fail(res,404);
    const headers={};
    const tab=h["x-lumi-tab"];
    if(tab){
      if(!/^[a-f0-9]{32}$/.test(tab))return fail(res,403);
      const pair=(h.cookie||"").split(";").map(x=>x.trim()).find(x=>x.startsWith("__Host-Lumi-"+tab+"="));
      if(pair&&pair.length<=4096)headers.cookie=pair;
      for(const name of ["x-lumi-tab","x-lumi-session","x-lumi-player","x-lumi-csrf"])
        if(h[name]&&/^[a-zA-Z0-9_-]{1,80}$/.test(h[name]))headers[name]=h[name];
    }
    const result=await exchange(profile,{method,path,body,headers},qa);
    if(!Number.isInteger(result.status)||result.status<200||result.status>=500||
       result.status>=300&&result.status<400)return fail(res,503);
    if(result.cookie&&/^__Host-Lumi-[a-f0-9]{32}=/.test(result.cookie)&&!/(?:^|;)\s*domain=/i.test(result.cookie)&&
       /;\s*secure/i.test(result.cookie)&&/;\s*httponly/i.test(result.cookie))res.setHeader("Set-Cookie",result.cookie);
    res.statusCode=result.status;
    res.end(result.status===204?"":JSON.stringify(result.data));
  }catch{return fail(res,503)}
}
export default async function gateway(req,res){
  if(process.env.VERCEL_ENV!=="production"||!process.env.LUMI_ADMIN_LINK)return fail(res,503);
  try{return await handle(req,res,JSON.parse(process.env.LUMI_ADMIN_LINK))}
  catch{return fail(res,503)}
}
