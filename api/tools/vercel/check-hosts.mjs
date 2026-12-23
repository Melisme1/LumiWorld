import assert from "node:assert/strict";
// --site=https://lumiworld.id.vn checks the domain; only the exact public website hosts are accepted.
const webs=["https://lumiworld-tanh.vercel.app","https://lumiworld.id.vn"];
const site=process.argv.find(a=>a.startsWith("--site="))?.slice(7)??webs[0];
assert.ok(webs.includes(site),"Unexpected --site");
const url={web:site,api:"https://lumiworld-api-tanh.vercel.app",admin:"https://lumiworld-admin-tanh.vercel.app"};
const off=process.argv.includes("--off");
const local=off?null:await fetch("http://127.0.0.1:18080/health").then(r=>r.json());
if(!off)assert.equal(local.status,"ok");
const log=[];
async function check(host,path,code,method="GET",body=null){
  const r=await fetch(url[host]+path,{method,body,headers:body?{"Content-Type":"application/json"}:{},redirect:"manual",signal:AbortSignal.timeout(15000)});
  let ok=code.includes(r.status);
  if(host==="admin")ok&&=/^https:\/\/vercel\.com\/(?:sso|login)/.test(r.headers.get("location"));
  else if(path==="/health"&&!off){
    ok&&=(await r.json()).instance===local.instance&&/no-store/i.test(r.headers.get("cache-control"));
  }else if(path==="/api/v1/site/info"&&method==="GET"&&!off)ok&&=typeof (await r.json()).available==="boolean";
  else if(path==="/tai-game/"&&host==="web")ok&&=(await r.text()).includes("LumiWorldSetup.exe");
  else if(r.body)await r.body.cancel();
  log.push([ok,host,method,path,r.status]);
}
for(const h of ["api","web"]){
  const status=off?[503]:[200];
  for(const p of ["/health","/api/v1/site/info","/api/v1/config"])await check(h,p,status);
  for(const p of ["/admin","/admin/","/api/v1/admin","/api/v1/admin/me","/swagger","/swagger/index.html"])await check(h,p,[404]);
  if(!off){
    await check(h,"/api/v1/auth/me",[401]);
    await check(h,"/api/v1/auth/game/login",[400,401],"POST","{}");
    await check(h,"/api/v1/auth/launcher/ticket",[401],"POST","{}");
    await check(h,"/api/v1/auth/launcher/exchange",[400,401],"POST","{}");
    await check(h,"/api/v1/site/info",[405,404],"POST","{}");
  }
}
for(const path of ["/","/tai-game/","/dang-nhap/","/topup/","/channels/launcher.json"])await check("web",path,[200]);
for(const path of ["/","/tai-game/","/assets/js/api.js","/payments/vnpay/return","/topup/pay","/api/v1/unknown","/api/v1/auth/authorize"])await check("api",path,[404]);
for(const path of ["/","/admin/","/api/v1/admin/me"])await check("admin",path,[302,401]);
for(const [ok,...x] of log)console.log(ok?"PASS":"FAIL",...x);
if(log.some(x=>!x[0]))process.exitCode=1;
