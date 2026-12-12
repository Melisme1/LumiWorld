import {readFileSync,writeFileSync,mkdirSync,copyFileSync,readdirSync} from "node:fs";
import {join,dirname,resolve} from "node:path";
import {fileURLToPath} from "node:url";

const tools=dirname(fileURLToPath(import.meta.url)),src=resolve(tools,"../../src/Lumi.Api/wwwroot");
const out=resolve(process.argv[2]),read=file=>readFileSync(join(src,"admin",file),"utf8");
const target=JSON.parse(readFileSync(join(out,".vercel/project.json")));
if(target.projectName!=="lumiworld-admin-tanh"||target.projectId!=="prj_Qadz2Yac8fUv8bCTQuLaK327aBZf"||
    target.orgId!=="team_QuJ6plOY7uC4BIHRG9FlfJaE")throw Error("Wrong admin project");
const allowed=new Set([".vercel",".gitignore",".env.local"]);
const put=(file,s)=>{
  allowed.add(file);
  const dest=join(out,file);
  mkdirSync(dirname(dest),{recursive:true});writeFileSync(dest,s);
};
const headers={"Cache-Control":"private, no-store","X-Robots-Tag":"noindex, nofollow","X-Content-Type-Options":"nosniff",
  "Referrer-Policy":"no-referrer","X-Frame-Options":"DENY",
  "Content-Security-Policy":"default-src 'none'; script-src 'self'; style-src 'self'; font-src 'self'; img-src 'self'; connect-src 'none'; form-action 'none'; base-uri 'none'; frame-ancestors 'none'"};
put("vercel.json",JSON.stringify({framework:null,outputDirectory:"public",headers:[{source:"/(.*)",headers:Object.entries(headers).map(([key,value])=>({key,value}))}],
  redirects:[{source:"/",destination:"/admin/",permanent:false}]},null,2));
put(".vercelignore",".env*\n.git*\nnode_modules\n*.log\n*.ps1\n");
for(const name of readdirSync(join(src,"assets/fonts")).filter(x=>/^BeVietnamPro-[4-8]00-(latin|vietnamese)\.woff2$/.test(x)))
  put("public/assets/fonts/"+name,readFileSync(join(src,"assets/fonts",name)));
put("public/assets/img/favicon.svg",readFileSync(join(src,"assets/img/favicon.svg")));
put("public/admin/admin.css",read("admin.css"));
const index=read("index.html").split('    <section id="tab-leaderboard"')[0]
  .replace(/<main class="login"[\s\S]*?<div id="app" hidden>/,'<div id="app">')
  .replace(/<link rel="stylesheet" href="settings.*\n/,"")
  .replace(/<button id="logout".*<\/button>/,"")
  .replace(/<form id="custom".*<\/form>/,"")
  .replace(/<option value="custom".*?<\/option>/,"")
  .replace(/<a data-tab="(?:leaderboard|wallets|market|config)".*?<\/a>/g,"")
  .replace('id="back"','id="back" href="https://lumiworld-tanh.vercel.app/"')
  .replace('id="banner" role="status" hidden></div>','id="banner" role="status">Bản minh họa chỉ đọc · Số liệu giả lập, không kết nối máy chủ trò chơi.</div>')
  .replace('id="env" class="pill amber"></span>','id="env" class="pill amber">DEMO</span>')
  .replace('Đang kết nối','Dữ liệu mẫu').replace('Chưa đồng bộ','Chỉ xem')
  .replace('id="monogram"></b>','id="monogram">M</b>').replace('id="who-name"></strong>','id="who-name">Minh họa</strong>')+
  '</main></div></div></body></html>';
if(/<form|type="password"|login-form|<dialog|tab-leaderboard/.test(index)||!index.includes('id="view"'))throw Error("Check dashboard shell");
put("public/admin/index.html",index);
const shared=read("shared.js").split("let busy=")[0].replace(/^import.*\n/,"");
const overview=read("overview.js").replace('import {logTable} from "./lists.js?v=15";','')
  .replace(/const daily=.*;/,'const daily=dates=>api("daily",dates);')
  .replace('$("env").textContent==="Sandbox"','true').replace("Thật ·","Mô phỏng ·")
  .replace("export {overview,reports};","export {overview,reports,logTable};");
const lists=read("lists.js").split("function playersTable")[0].split("const actions=")[1];
const dashboard=overview.replace("{$,icon,esc,num,today,day,url,table,pill,empty,api,block,stats}","{$,icon,esc,num,today,day,url,table,pill,empty,api,block,stats,shortDate,avatar}")+"\nconst actions="+lists;
const sample=readFileSync(join(tools,"sample.mjs"),"utf8");
const app=readFileSync(join(tools,"demo.mjs"),"utf8");
for(const [file,code] of Object.entries({"overview.js":dashboard,"shared.js":shared+sample,"admin.js":app})){
  if(/fetch\(|XMLHttpRequest|\/api\/|sessionStorage|localStorage|document\.cookie|trycloudflare|process\.env/.test(code))throw Error("Network or session dependency: "+file);
  put("public/admin/"+file,code);
}
function audit(dir=""){
  for(const entry of readdirSync(join(out,dir),{withFileTypes:true})){
    const rel=dir?dir+"/"+entry.name:entry.name;
    if(entry.isSymbolicLink())throw Error("Link in output");
    if(!allowed.has(rel)){
      if(entry.isDirectory()&&rel.startsWith("public"))audit(rel);
      else throw Error("Unexpected file "+rel);
    }
  }
}
audit();
console.log("Checked static demo. No API client, credentials or server files.");
