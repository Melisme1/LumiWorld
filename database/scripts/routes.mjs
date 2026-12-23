import {execFileSync} from "node:child_process";
import {readFileSync} from "node:fs";
import {join} from "node:path";
import {fileURLToPath} from "node:url";
const cli=join(process.env.APPDATA,"npm/node_modules/vercel/dist/vc.js");
const team="team_QuJ6plOY7uC4BIHRG9FlfJaE";
const methods=JSON.parse(readFileSync(new URL("./player-methods.json",import.meta.url)));
const playerPattern="^/(health|api/v1/(?:"+methods.slice(1).map(x=>x[1]).join("|").replaceAll(":id","[a-fA-F0-9-]{36}")+")/?)$";
export const sites={
  api:{folder:"player-api",name:"lumiworld-api-tanh",project:"prj_SrtVbTJS0NiPdoOUZaMLqTtu1Q1v",
    rule:"LumiPlayer",id:"ee27792e-120b-4142-a462-a3da762fe316",block:"fb7b0eae-3753-4e85-8229-ee77dcac46cd",pattern:playerPattern},
  web:{folder:"portal",name:"lumiworld-tanh",project:"prj_5yQ4N6m5vzkjRVtgDQvs5VEda4oI",
    rule:"LumiOrigin",id:"f31777d4-cd15-4bff-91cc-42d5ef0462a3",block:"e1f97737-bdc2-49c7-8245-2634711dd961",
    pattern:"^/(health|api/v1/(?:ads|auth|config|gems|inbox|leaderboards?|market|payments|rivers|saves|settlements|site|trades|worlds)(?:/.*)?|payments/vnpay/return|payments/vnpay/ipn|topup/pay)$"}
};
function guard(ok,code){if(!ok)throw Error(code)}
// Quick Tunnel names, or exactly the named tunnel host. Never any other host on the domain.
export const tunnelOrigin=/^https:\/\/(?:[a-z0-9-]+\.trycloudflare\.com|origin\.lumiworld\.id\.vn)$/;
const tunnelTarget=dest=>typeof dest==="string"&&dest.endsWith("/$1")&&tunnelOrigin.test(dest.slice(0,-3));
function command(s,...args){
  const cwd=join("D:/LumiDeploy",s.folder);
  const meta=JSON.parse(readFileSync(join(cwd,".vercel/project.json")));
  guard(meta.orgId===team&&meta.projectId===s.project&&meta.projectName===s.name,"WRONG_PROJECT");
  const input=args.at(-1)?.body?JSON.stringify(args.pop().body):undefined;
  try{
    return JSON.parse(execFileSync(process.execPath,[cli,...args,"--scope",team,"--non-interactive"],
      {cwd,timeout:22000,windowsHide:true,encoding:"utf8",input,stdio:["pipe","pipe","pipe"]}));
  }catch{throw Error("CLI_FAILED")}
}
const privatePattern="^/(admin|api/v1/admin|swagger)(/.*)?$";
export function validate(s,state,diff=false){
  const [b,r]=state.routes;
  guard(state.routes.length===2&&b?.name==="LumiPrivate"&&b.id===s.block&&b.enabled&&!b.action&&
    b.srcSyntax==="regex"&&b.route.src===privatePattern&&b.route.status===404&&Object.keys(b.route).length===2,"PRIVATE_CHANGED");
  guard(r.name===s.rule&&r.enabled&&r.id===s.id&&r.srcSyntax==="regex"&&r.route.src===s.pattern&&
    r.route.headers?.["Cache-Control"]==="private, no-store"&&Object.keys(r.route.headers).length===1&&
    Object.keys(r.route).every(k=>["src","headers","status","dest"].includes(k)),"RULE_CHANGED");
  guard(diff?r.action==="~"&&!b.action:state.routes.every(x=>!x.staged&&!x.action),"STAGED_CHANGES");
  guard((r.route.status===503&&!r.route.dest)||(!r.route.status&&tunnelTarget(r.route.dest)),"BAD_TARGET");
  return r.route;
}
async function request(url,path,code){
  const r=await fetch(url+path,{redirect:"manual",signal:AbortSignal.timeout(6000),headers:{"Cache-Control":"no-cache"}});
  guard(r.status===code,"UNEXPECTED_STATUS");
  if(code!==200){await r.body?.cancel();return}
  guard(/no-store/i.test(r.headers.get("cache-control")),"CACHE_POLICY");
  return r.json();
}
async function health(url,run){
  const h=await request(url,"/health?check="+Date.now(),200);
  guard(h.status==="ok"&&run&&h.instance===run,"INSTANCE_MISMATCH");
}
async function verify(origin,run){
  guard(typeof origin==="string"&&tunnelOrigin.test(origin)&&/^[0-9a-f]{32}$/.test(run),"INVALID_TUNNEL");
  await Promise.all([health("http://127.0.0.1:18080",run),health(origin,run)]);
}
export async function switchSite(s,origin,run,vc=command,probe=verify){
  const routes=(...args)=>vc(s,"routes",...args,"--project",s.project);
  const target=origin?origin+"/$1":null;
  const state=routes("list","--json");
  // Accept the exact pre-regions player rule only as the source of this upgrade.
  // The staged diff must always match the new allowlist.
  const previous=playerPattern.replace("map|regions|search|","map|search|");
  const upgrading=s===sites.api&&state.routes[1]?.route?.src===previous;
  const current=validate(upgrading?{...s,pattern:previous}:s,state);
  if(origin)await probe(origin,run);
  if(current.src!==s.pattern||(current.dest??null)!==target){
    const route={src:s.pattern,headers:{"Cache-Control":"private, no-store"},...(target?{dest:target}:{status:503})};
    const update=vc(s,"api","/v1/projects/"+s.project+"/routes/"+s.id+"?teamId="+team,
      "-X","PATCH","--input","-",{body:{route:{name:s.rule,enabled:true,srcSyntax:"regex",route}}});
    const diff=routes("list","--diff","--json");
    const rule=validate(s,diff,true);
    const version=diff.version?.id;
    guard(version&&/^[0-9a-f-]{36}$/.test(version)&&update.version?.id===version&&
        (rule.dest??null)===target,"UNEXPECTED_DIFF");
    if(origin)await probe(origin,run);
    // Promote only the reviewed snapshot, never the latest draft by default.
    const promoted=vc(s,"api","/v1/projects/"+s.project+"/routes/versions?teamId="+team,
      "-X","POST","-f","id="+version,"-f","action=promote");
    guard(promoted.version?.id===version,"PUBLISH_FAILED");
  }
}
async function confirm(s,origin,run){
  const url="https://"+s.name+".vercel.app";
  for(let i=0;i<6;i++){
    try{
      if(origin){
        await health(url,run);
        const [info]=await Promise.all([request(url,"/api/v1/site/info",200),request(url,"/api/v1/admin/me",404),request(url,"/swagger",404)]);
        guard(typeof info.available==="boolean","PLAYER_FAILED");
      }else await request(url,"/health",503);
      return;
    }catch(e){if(i===5)throw e;await new Promise(r=>setTimeout(r,1200))}
  }
}
export async function reconcile(s,origin,run,change=switchSite,check=confirm){
  await change(s,origin,run);
  try{await check(s,origin,run)}
  catch(e){
    if(origin){await change(s,null,run);await check(s,null,run)}
    throw e;
  }
}
async function cliMain(){
  const [mode,name,run]=process.argv.slice(2);
  const s=sites[name];
  guard(s&&["online","offline","check"].includes(mode),"INVALID_COMMAND");
  if(mode==="check"){
    validate(s,command(s,"routes","list","--json","--project",s.project));return;
  }
  await reconcile(s,mode==="online"?process.env.LUMI_VERIFIED_ORIGIN||"missing":null,run);
}
if(process.argv[1]===fileURLToPath(import.meta.url)){
  cliMain().catch(e=>{console.log(/^[A-Z_]+$/.test(e.message)?e.message:"CHECK_FAILED");process.exitCode=1});
}
