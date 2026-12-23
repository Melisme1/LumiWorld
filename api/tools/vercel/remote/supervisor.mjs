import {execFile,spawn} from "node:child_process";
import {randomBytes} from "node:crypto";
import {readFileSync,appendFileSync,existsSync,writeFileSync,openSync,closeSync,readdirSync,lstatSync} from "node:fs";
import {join} from "node:path";
import {setTimeout as wait} from "node:timers/promises";
import {admin,web,webs,exchange,requireValid} from "./lib/channel.mjs";
const root="D:/LumiDeploy",dir=root+"/AdminRemote",cwd=dir+"/portal",api=dir+"/api";
const instance=process.argv[2],appPassword=process.env.LUMI_ADMIN_DB;
delete process.env.LUMI_ADMIN_DB;
const team="team_QuJ6plOY7uC4BIHRG9FlfJaE",project="prj_Qadz2Yac8fUv8bCTQuLaK327aBZf";
const cli=join(process.env.APPDATA,"npm/node_modules/vercel/dist/vc.js");
const children=new Set();
const log=msg=>{
 const line=new Date().toISOString()+" "+msg+"\n";
 try{appendFileSync(dir+"/status.log",line)}
 catch{process.stderr.write(line)}
};
const status=state=>writeFileSync(dir+"/state.json",JSON.stringify({state,instance,at:Date.now(),pid:process.pid}));
const key=()=>randomBytes(32).toString("base64");
const active=()=>!existsSync(root+"/stop.request")&&!existsSync(dir+"/disabled")&&JSON.parse(readFileSync(root+"/player-session.json")).instance===instance;
function close(){for(const p of children)if(p.exitCode===null&&!p.killed)p.kill()}
function shutdown(){
 close();
 try{status("OFFLINE");log("OFFLINE")}finally{process.exit(0)}
}
process.once("exit",close);
process.once("SIGTERM",shutdown);
process.once("SIGINT",shutdown);
function start(file,args,env={},folder=dir,output=""){
 const fd=output?openSync(dir+"/"+output,"a"):null;
 try{
   const child=spawn(file,args,{cwd:folder,windowsHide:true,env:{...process.env,...env},stdio:fd?["ignore",fd,fd]:file.endsWith("cloudflared.exe")?["ignore","ignore","pipe"]:"ignore"});
   children.add(child);
   child.on("error",()=>children.delete(child));
   child.on("exit",()=>children.delete(child));
   return child;
 }finally{if(fd!==null)closeSync(fd)}
}
function call(args,payload,timeout=30000){
 return new Promise((resolve,reject)=>{
   const cp=execFile(process.execPath,[cli,...args,"--scope",team,"--non-interactive"],{cwd,timeout,windowsHide:true},(err,out)=>{
     if(!err)try{return resolve(JSON.parse(out))}catch{}
     reject(Error("Vercel operation failed"));
   });
   cp.stdin.on("error",()=>{});
   cp.stdin.end(payload?JSON.stringify(payload):undefined);
 });
}
async function guard(){
 const meta=JSON.parse(readFileSync(cwd+"/.vercel/project.json"));
 requireValid(meta.orgId===team&&meta.projectId===project&&meta.projectName==="lumiworld-admin-tanh");
 const info=await call(["api","/v9/projects/"+project+"?teamId="+team]);
 requireValid(info.id===project&&info.ssoProtection?.deploymentType==="all"&&info.targets.production.alias.includes(new URL(admin).host));
 const r=await fetch(admin+"/admin/",{redirect:"manual",signal:AbortSignal.timeout(8000)});
 requireValid(r.status===302&&/^https:\/\/vercel\.com\/(sso|login)/.test(r.headers.get("location")));
 return info.targets.production.id;
}
function files(){
 for(const path of readdirSync(cwd,{recursive:true})){
   const p=path.replaceAll("\\","/");
   const stat=lstatSync(join(cwd,p));
   requireValid(!stat.isSymbolicLink());
   if(stat.isDirectory()||p.startsWith(".vercel/"))continue;
   requireValid(/^(?:\.vercelignore|vercel\.json|verify\.mjs|api\/bridge\.mjs|lib\/(?:channel|check)\.mjs|public\/(?:admin\/[\w-]+\.(?:html|js|css)|assets\/(?:js\/api\.js|img\/favicon\.svg|fonts\/[\w.-]+\.(?:woff2|txt))))$/.test(p));
 }
}
async function check(c){
 const r=await exchange(c,{method:"GET",path:"/api/v1/admin/entry"});
 requireValid(r.status===200&&r.data.web===web&&JSON.stringify(r.data.webs)===JSON.stringify(webs)&&
   r.data.callback===admin+"/admin/"&&r.data.passwordCheck===true);
}
let stage="init",missed=0;
async function lifecycle(){
 stage="guard";status("STARTING");files();await guard();
 requireValid(active());
 stage="local";
 const bridge=key(),c={key:randomBytes(32).toString("hex"),id:randomBytes(16).toString("hex"),until:Date.now()+86400000};
 const service=start("dotnet",["Lumi.Api.dll","--urls","http://127.0.0.1:18081"],{
  ConnectionStrings__Lumi:appPassword,Jwt__Key:key(),Sessions__Enabled:"true",Swagger__Enabled:"false",
  DOTNET_ENVIRONMENT:"Production",ASPNETCORE_ENVIRONMENT:"Production",Demo__Instance:"",
  AdminPortal__Mode:"Admin",AdminPortal__Enabled:"true",AdminPortal__Web:web,AdminPortal__WebAliases:webs.slice(1).join(","),AdminPortal__Origin:admin,
  AdminPortal__Key:key(),AdminPortal__Bridge:bridge,AdminReleases__Profile:root+"/portal/distribution.json",
  AdminReleases__Local:join(process.env.LOCALAPPDATA,"LumiWorldPublisher")
 },api,"service.log");
 const relay=start(process.execPath,[dir+"/relay.mjs"],{LUMI_LOCAL_BRIDGE:bridge,LUMI_ADMIN_LINK:JSON.stringify(c)});
 await wait(2200);requireValid(children.has(service)&&children.has(relay));
 stage="tunnel";
 const tunnel=start("D:/LumiDB/tools/cloudflared.exe",["tunnel","--url","http://127.0.0.1:18082","--no-autoupdate"]);
 let buffer="";
 // Collect only the public endpoint, never the diagnostic log or credentials.
 tunnel.stderr?.on("data",chunk=>{buffer=(buffer+chunk.toString()).slice(-10000);c.target??=buffer.match(/https:\/\/[a-z0-9-]+\.trycloudflare\.com/)?.[0]});
 for(let n=0;n<55&&!c.target&&children.has(tunnel);n++)await wait(1000);
 requireValid(c.target);
 stage="handshake";
 let ok=false;
 // Quick Tunnel DNS can take longer than the first few encrypted handshakes.
 const handshakeDeadline=Date.now()+150000;
 while(Date.now()<handshakeDeadline&&children.size===3&&active()){
  try{await check(c);ok=true;break}catch{await wait(2200)}
 }
 requireValid(ok&&active());
 log("Encrypted PC entry OK");
 stage="production profile";
 const result=await call(["api","/v10/projects/"+project+"/env?upsert=true&teamId="+team,"-X","POST","--input","-"],
   {key:"LUMI_ADMIN_LINK",value:JSON.stringify(c),target:["production"],type:"sensitive"});
 const created=Array.isArray(result.created)?result.created[0]:result.created;
 requireValid(created?.key==="LUMI_ADMIN_LINK"&&created.type==="sensitive"&&created.target?.join()==="production");
 stage="deploy";log("Deploying protected admin");status("DEPLOYING");
 const release=(await call(["deploy","--prod","--yes","--force"],null,160000)).deployment;
 requireValid(release.readyState==="READY"&&release.target==="production");
 stage="protection";
 requireValid(await guard()===release.id);
 await check(c);
 log("READY "+release.id);
 let fail=0,nextCheck=Date.now()+300000;
 while(Date.now()<c.until-120000){
  status("READY");
  await wait(25000);
  requireValid(children.size===3);
  if(Date.now()>nextCheck){
   requireValid(await guard()===release.id);nextCheck=Date.now()+300000;
  }
  stage="heartbeat";
  try{await check(c);fail=0}catch{status("DEGRADED");if(++fail>=3)throw Error("Interrupted");await wait(5000)}
 }
 log("Rotating admin credentials");
}
async function monitor(){
 try{if(!active())shutdown();
 const r=await fetch("http://127.0.0.1:18080/health",{signal:AbortSignal.timeout(2000)});
 if((await r.json()).instance!==instance)shutdown();
 missed=0;
 }catch{if(++missed>=3)shutdown()}
}
requireValid(/^[a-f0-9]{32}$/.test(instance)&&!!appPassword&&active());
setInterval(monitor,2500);
let errors=0;
while(active()){
 try{await lifecycle();errors=0}
 catch{log("ERROR "+stage);status("ERROR");errors++}
 finally{close()}
 await wait(errors===0?3000:Math.min(900000,30000*2**Math.min(5,errors-1)));
}
shutdown();
