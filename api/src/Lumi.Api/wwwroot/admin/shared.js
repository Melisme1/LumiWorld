import {api as request} from "/assets/js/api.js?v=15&scope=admin";

const $=id=>document.getElementById(id);
const icon=id=>`<svg class="ico" viewBox="0 0 24 24" aria-hidden="true"><use href="#i-${id}"/></svg>`;
const esc=v=>String(v??"").replace(/[<>&"']/g,c=>({"<":"&lt;",">":"&gt;","&":"&amp;",'"':"&quot;","'":"&#39;"}[c]));
const fmt=new Intl.NumberFormat("vi-VN"), num=n=>fmt.format(n);
const TIME_ZONE="Asia/Ho_Chi_Minh";
const stamp=(t,opts)=>new Date(t).toLocaleString("vi-VN",{...opts,timeZone:TIME_ZONE});
const shortDate=t=>t?stamp(t,{dateStyle:"short",timeStyle:"short"}):"Chưa có";
const today=()=>new Date(Date.now()+7*3600000).toISOString().slice(0,10);
const day=d=>d.slice(8)+"/"+d.slice(5,7);
const shift=(d,n)=>new Date(Date.parse(d)+86400000*n).toISOString().slice(0,10);
const url=(view,q={})=>"#"+view+"?"+new URLSearchParams(q);
const table=(heads,rows,label)=>`<div class="table-wrap" tabindex="0" aria-label="${esc(label)}"><table class="data"><caption class="sr">${esc(label)}</caption><thead><tr>${heads.map(h=>`<th scope="col" class="${h.startsWith("~")?"num":""}">${esc(h.replace(/^~/,""))}</th>`).join("")}</tr></thead><tbody>${rows.join("")}</tbody></table></div>`;
const pill=(text,tone="green")=>`<span class="pill ${tone}">${esc(text)}</span>`;
const avatar=name=>`<span class="avatar" aria-hidden="true">${esc(name[0]?.toUpperCase())}</span>`;
const empty=label=>`<div class="empty">${esc(label)}</div>`;
let busy=0, online=navigator.onLine, syncAt=0, uncertain=false, recentError=false;
function status(){
  $("api-state").textContent=!online?"Mất kết nối":uncertain?"Cần kiểm tra":recentError?"API gián đoạn":busy?"Đang tải":"API ổn định";
  $("api-state").className=!online||recentError||uncertain?"warn":"";
  $("updated").textContent=syncAt?"Cập nhật "+stamp(syncAt,{timeStyle:"medium"}):"Chưa đồng bộ";
  $("banner").hidden=online&&!uncertain&&!recentError;
  $("banner").textContent=!online?"Đang ngoại tuyến. Dữ liệu có thể đã cũ. Tạm ngừng các thao tác ghi.":uncertain?
   "Chưa xác nhận kết quả thao tác. Bấm Làm mới và kiểm tra dữ liệu trước khi thử lại.":"Có dữ liệu chưa tải được. Bấm Làm mới để kiểm tra lại.";
  document.body.classList.toggle("readonly",!online||uncertain||recentError);
  for(const el of document.querySelectorAll("[data-write],#board-rows button,#hidden-rows button"))el.setAttribute("aria-disabled",String(!online||uncertain||recentError));
}
function report(e){
  const labels={CONFIG_VALUE_INVALID:"Kiểm tra giới hạn, định dạng và tham số liên quan.",VERSION_REQUIRED:"Tải lại phiên bản trước khi lưu.",CASE_INVALID:"Kiểm tra trạng thái và mã nhật ký của tài khoản.",INVALID_UNTIL:"Thời hạn phải ở tương lai.",USERNAME_CONFIRM:"Nhập đúng tên tài khoản để xác nhận.",STEP_UP:"Cần xác minh lại để tiếp tục.",OTP_INVALID:"Mã xác minh không đúng hoặc đã dùng.",TRANSFER_EXPIRED:"Yêu cầu hết hạn hoặc đã dùng. Hãy về website để thử lại.",REAUTH_REQUIRED:"Mật khẩu xác nhận không đúng.",REASON_REQUIRED:"Cần nhập lý do xử lý.",ADMIN_SELF:"Không thể thay đổi quyền của chính mình."};
  return labels[e.code]||({400:"Dữ liệu không hợp lệ. Hãy kiểm tra lại.",401:"Phiên đã hết hạn.",403:"Bạn không có quyền thực hiện thao tác này.",404:"Không tìm thấy dữ liệu.",409:"Dữ liệu đã thay đổi ở phiên khác. Hãy kiểm tra lại.",429:"Quá nhiều yêu cầu. Hãy thử lại sau một phút."})[e.status]||"Không thể tải dữ liệu. Vui lòng thử lại.";
}
const pendingWrites=new Set();
async function api(path,opts={}){
  const write=opts.method && opts.method!=="GET" && !path.endsWith("/exchange");
  if(write && (!online||uncertain||recentError||pendingWrites.has(path))) throw Error("Thao tác đang chờ hoặc cần đồng bộ lại dữ liệu.");
  if(write) pendingWrites.add(path);
  busy++;status();
  try{
    const response=await request(path,opts);
    syncAt=Date.now();
    return response;
  }catch(e){
    if(!e.status||e.status>=500){ recentError=true;if(write)uncertain=true; }
    if(e.status===409 && write) uncertain=true;
    throw Object.assign(Error(report(e)),{status:e.status,code:e.code});
  }finally{
    busy--;pendingWrites.delete(path);status();
  }
}
function resetSync(){online=navigator.onLine;recentError=false;uncertain=false;status()}
document.addEventListener("lumi:forbidden",()=>{if(!busy&&!$("app").hidden){recentError=true;status()}});
window.addEventListener("offline",()=>{online=false;status()});
window.addEventListener("online",()=>{online=true;recentError=true;status()});
async function block(node,load,draw){
  const run=Symbol();
  node.run=run;
  node.setAttribute("aria-busy","true");
  node.innerHTML='<div class="empty" role="status">Đang tải…</div>';
  const timer=setTimeout(()=>{if(node.run===run)node.innerHTML=empty("Kết nối chậm, vẫn đang tải…")},1800);
  try{
    const value=await load();
    if(node.run===run&&node.isConnected)draw(value);
  }catch(e){
    if(node.run!==run||!node.isConnected)return;
    node.innerHTML=`<div class="empty error" role="alert">${esc(e.message)} <button>Thử lại</button></div>`;
    node.querySelector("button").onclick=()=>$("refresh").click();
  }finally{
    clearTimeout(timer);
    if(node.run===run)node.removeAttribute("aria-busy");
  }
}
function stats(section,dates,options={}) {
  return api("/api/v1/admin/dashboard/"+section+"?"+new URLSearchParams({...dates,...options}));
}

export {$,icon,esc,fmt,num,stamp,shortDate,today,day,shift,url,table,pill,avatar,empty,api,block,resetSync,stats,report};
