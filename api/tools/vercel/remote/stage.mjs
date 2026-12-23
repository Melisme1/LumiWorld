import {cpSync,readFileSync,writeFileSync,mkdirSync,readdirSync,existsSync} from "node:fs";
import {fileURLToPath} from "node:url";
import {dirname} from "node:path";
import {requireValid,web as homeWeb} from "./lib/channel.mjs";
const base="D:/LumiDeploy",src=fileURLToPath(new URL("../../../src/Lumi.Api/wwwroot/",import.meta.url));
const site=base+"/portal",out=base+"/AdminRemote",web=out+"/web",admin=out+"/portal",code=dirname(fileURLToPath(import.meta.url));
const read=p=>readFileSync(p,"utf8");
function copy(from,to,file){mkdirSync(dirname(to+"/"+file),{recursive:true});cpSync(from+"/"+file,to+"/"+file,{recursive:true})}
function write(file,s){mkdirSync(dirname(file),{recursive:true});writeFileSync(file,s)}
function patch(file,a,b){const s=read(file);const t=s.replace(a,b);requireValid(s!==t);write(file,t)}
requireValid(!existsSync(site+"/public/admin")&&!existsSync(site+"/public/.env"));
for(const f of ["public","vercel.json","vercel-launcher.mjs","distribution.json","previous-setups.json",".vercelignore",".vercel/project.json"])copy(site,web,f);
for(const f of ["assets/js/api.js","assets/js/session.js","topup"])copy(src,web+"/public",f);
// Từ điển của portal đã đóng gói có chữ bản launcher (i18n-launcher.mjs): giữ nguyên, chỉ chép khi portal chưa có.
for(const f of ["assets/js/i18n.js","assets/js/i18n"])if(!existsSync(web+"/public/"+f))copy(src,web+"/public",f);
const css=web+"/public/assets/css/site.css";
const styles=read(src+"/assets/css/site.css");
if(!read(css).includes(".admin-desktop"))write(css,read(css)+"\n"+styles.slice(styles.indexOf("[data-admin-entry][hidden]")));
for(const f of readdirSync(web+"/public",{recursive:true})){
  const path=web+"/public/"+f;
  if(!/\.(html|js)$/.test(f))continue;
  let s=read(path);
  if(s.includes('id="userChip"')&&!s.includes("data-admin-entry")){
    s=s.replace("</nav>",'<button type="button" class="btn btn-ghost btn-sm admin-mobile" data-admin-entry hidden>Vào trang quản trị</button></nav>')
      .replace('<button id="logoutBtn"','<button type="button" class="btn btn-ghost btn-sm admin-desktop" data-admin-entry hidden>Vào trang quản trị</button>\n        <button id="logoutBtn"')
      .replace("</header>",'</header>\n<p id="adminNotice" class="container admin-notice" role="status" hidden></p>');
    requireValid(s.includes("admin-desktop"));
  }
  write(path,s.replace(/\?v=(9|11|16)\b/g,"?v=18"));
}
copy(base+"/admin-portal",admin,".vercel/project.json");
// Trang quản trị: api.js?scope=admin không tải i18n.js (câu tiếng Việt nằm trong api.js); chép kèm cho đủ bộ.
for(const f of ["admin","assets/js/api.js","assets/js/i18n.js","assets/js/i18n","assets/fonts","assets/img/favicon.svg"])copy(src,admin+"/public",f);
for(const f of ["lib/channel.mjs","api/bridge.mjs","lib/check.mjs","verify.mjs"])copy(code,admin,f);
const js=admin+"/public/assets/js/api.js";
patch(js,"response = await fetch(path, {", 'if(!admin || !path.startsWith("/api/v1/admin/"))throw Error("Admin only");\n    headers["Content-Type"]="application/json";\n    response = await fetch("/api/bridge", {');
patch(js,'method, headers, credentials:', 'method:"POST", headers, credentials:');
patch(js,'body: body === undefined ? undefined : JSON.stringify(body)','body: JSON.stringify({path,method,body})');
patch(js,/  if \(admin && code==="STEP_UP"[\s\S]*?(?=  throw new ApiError\(response\.status)/,'');
for(const name of ["settings","moderation"]){
  const path=admin+"/public/admin/"+name+".js";
  patch(path,/Mã (OTP|xác minh) mới hoặc mã khôi phục/g,"Mật khẩu LumiWorld hiện tại");
  patch(path,/autocomplete="one-time-code"/g,'autocomplete="current-password"');
  patch(path,/maxlength="32"/g,'maxlength="128"');
  patch(path,/(\$\("proof"\)|proof)\.value\.trim\(\)/g,"$1.value");
}
const pages=admin+"/public/admin/";
patch(pages+"moderation.js","Cần đăng nhập web lại và có OTP riêng mới vào được quản trị.","Cần đăng nhập lại trên website và có quyền truy cập cổng trên Vercel.");
patch(pages+"moderation.js","Máy chủ yêu cầu mã mới","Máy chủ yêu cầu xác nhận lại mật khẩu");
patch(pages+"index.html",/<h1>Xác minh danh tính<\/h1>[\s\S]*?<\/form>/,'<h1>Kiểm tra phiên quản trị</h1>');
// Before admin.js runs (or if it cannot), Cancel leads to the default website.
patch(pages+"index.html",'<a id="cancel">','<a id="cancel" href="'+homeWeb+'/tai-khoan/">');
patch(pages+"admin.js",/  \$\("login-button"\)\.disabled=true;/,"");
patch(pages+"admin.js",/    if \(result\.needsProof\) \{[\s\S]*?    \}/,'    if(result.needsProof) throw Error("Máy chủ không khớp cấu hình quản trị từ xa.");');
patch(pages+"admin.js",/    if \(e.status===409 \|\| e.status===429\)[\s\S]*?(?=setSignedOutHandler\()/,'    message(e.message);\n  }\n}\n');
const headers={"Content-Security-Policy":"default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; connect-src 'self'; object-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'self'","X-Content-Type-Options":"nosniff","X-Frame-Options":"DENY","X-Robots-Tag":"noindex, nofollow","Cache-Control":"private, no-store","Referrer-Policy":"no-referrer"};
write(admin+"/vercel.json",JSON.stringify({framework:null,buildCommand:"node verify.mjs",outputDirectory:"public",redirects:[{source:"/",destination:"/admin/",permanent:false}],headers:[{source:"/(.*)",headers:Object.entries(headers).map(([key,value])=>({key,value}))}]},null,2));
write(admin+"/.vercelignore",".env*\n*.log\n.git\nnode_modules\n");
