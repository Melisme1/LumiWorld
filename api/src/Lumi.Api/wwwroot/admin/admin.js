import {clearAdminTab, acceptAdmin, contextReady, getSession, setSignedOutHandler, logoutSession} from "/assets/js/api.js?v=15&scope=admin";
import {$,day,stamp,today,shift,url,api,resetSync} from "./shared.js?v=15";
import {list,detail} from "./lists.js?v=15";
import {ads} from "./ads.js?v=1";
import {overview,reports} from "./overview.js?v=15";
import {wireOperations,loadBoard,showSessions} from "./operations.js?v=15";
import {cases} from "./moderation.js?v=15";
import {commerce} from "./commerce.js?v=15";
import {loadConfig} from "./settings.js?v=16";
let me=null;
const pendingKey = "lumi.admin.proof";
const params = new URLSearchParams(location.hash.slice(1));
if (params.has("code") || params.has("start")) history.replaceState(null, "", "/admin/");
let entry;
let exchange;
function message(text) {
  $("login").hidden = false;
  $("app").hidden = true;
  $("login-error").textContent = text;
}
const webKey = "lumi.admin.web";
// Exact website origins of the live admin, used before (or without) the server's entry answer.
const liveWebs = location.origin === "https://lumiworld-admin-tanh.vercel.app"
  ? ["https://lumiworld.id.vn", "https://lumiworld-tanh.vercel.app"] : [];
// Return to the website the admin came from, only if it is one of the exact listed origins.
// Blocked storage must not stop the page: the links then lead to the default website.
function savedWeb() { try { return sessionStorage.getItem(webKey); } catch { return null; } }
function home() {
  const saved = savedWeb();
  if (!entry) return liveWebs.includes(saved) ? saved : liveWebs[0];
  return Array.isArray(entry.webs) && entry.webs.includes(saved) ? saved : entry.web;
}
function setHomeLinks() {
  const web = home();
  if (web) $("back").href = $("cancel").href = web + "/tai-khoan/";
}
function toWeb() { location.replace(home() + "/tai-khoan/?admin=1"); }
function encode(bytes) {
  return btoa(String.fromCharCode(...bytes)).replaceAll("+","-").replaceAll("/","_").replaceAll("=","");
}
async function init() {
  // Cancel and "Về website" must lead back even if the entry request below fails.
  if (params.has("start") && liveWebs.includes(params.get("web"))) { try { sessionStorage.setItem(webKey, params.get("web")); } catch {} }
  setHomeLinks();
  await contextReady;
  try {
    entry = await api("/api/v1/admin/entry",{auth:false});
    if (entry.callback !== location.origin+"/admin/") throw new Error("Sai cổng quản trị.");
    if (params.has("start")) {
      const from = params.get("web");
      if (Array.isArray(entry.webs) && entry.webs.includes(from)) sessionStorage.setItem(webKey, from);
      else sessionStorage.removeItem(webKey);
    }
    setHomeLinks();
    if (params.has("start")) {
      const state=params.get("start");
      if (!/^[\w-]{43}$/.test(state)) return toWeb();
      const verifier=encode(crypto.getRandomValues(new Uint8Array(32)));
      const challenge=encode(new Uint8Array(await crypto.subtle.digest("SHA-256",new TextEncoder().encode(verifier))));
      sessionStorage.setItem(pendingKey,JSON.stringify({state,verifier}));
      return location.replace(home()+"/tai-khoan/#"+new URLSearchParams({state,challenge}));
    }
    if (params.has("code")) {
      const saved=JSON.parse(sessionStorage.getItem(pendingKey));
      sessionStorage.removeItem(pendingKey);
      if (!saved || saved.state!==params.get("state")) return message("Yêu cầu không khớp với tab này. Hãy trở về website.");
      exchange={...saved,code:params.get("code"),callback:entry.callback};
      return await submitProof("");
    }
    if (!getSession()) return toWeb();
    startApp(await api("/api/v1/admin/me"));
  } catch (err) {
    if (err.status===401 && entry) return toWeb();
    message(err.message || "Không thể mở quản trị. Hãy thử lại từ website.");
  }
}
async function submitProof(proof) {
  $("login-button").disabled=true;
  try {
    const result=await api("/api/v1/admin/exchange",{method:"POST",auth:!!getSession(),body:{...exchange,proof}});
    if (result.needsProof) {
      await clearAdminTab();
      message("");
      $("login-form").hidden=false;
      $("otp").focus();
      return;
    }
    if (!result.reused) await acceptAdmin(result);
    exchange=null;
    startApp(await api("/api/v1/admin/me"));
  } catch(e) {
    if (e.status===409 || e.status===429) $("login-form").hidden=true;
    message(e.message);
  } finally { $("otp").value=""; $("login-button").disabled=false; }
}
$("login-form").addEventListener("submit",event=>{
  event.preventDefault();
  if (exchange) submitProof($("otp").value.trim());
});
setSignedOutHandler(() => {
  me=null;
  $("app").hidden=true;
  for(const d of document.querySelectorAll("dialog[open]")) d.close();
  if (entry && !exchange) toWeb();
});
async function logOut() {
  try { await logoutSession(); }
  catch(e) { if (getSession()) alert("Chưa đăng xuất được. " + e.message); }
}


const titles={cases:"Hồ sơ vi phạm",overview:"Tổng quan",players:"Tài khoản",orders:"Đơn nạp Gem",wallets:"Đối soát ví Gem",market:"Chợ và giao dịch",trades:"Chợ và giao dịch",history:"Nhật ký quản trị",config:"Cấu hình",ads:"Thống kê quảng cáo",reports:"Báo cáo ngày",leaderboard:"Bảng xếp hạng"};
const names={cases:"Xử lý vi phạm",overview:"Tổng quan hoạt động",players:"Quản lý tài khoản",orders:"Đơn nạp Gem",wallets:"Đối soát ví Gem",market:"Chợ và giao dịch",trades:"Chợ và giao dịch",history:"Nhật ký quản trị",config:"Cấu hình hệ thống",ads:"Thống kê quảng cáo",reports:"Báo cáo theo ngày",leaderboard:"Bảng xếp hạng"};
function startApp(profile) {
  me=profile;
  $("who-name").textContent=profile.username;
  $("who-name").title=profile.displayName;
  $("monogram").textContent=profile.username[0].toUpperCase();
  $("env").textContent=entry.environment||"Nội bộ";
  $("login").hidden=true;$("app").hidden=false;
  route();
}
function menu(open){
  $("sidebar").classList.toggle("open",open);
  $("menu").setAttribute("aria-expanded",String(open));
  $("shade").hidden=!open;
  document.querySelector(".workspace").inert=open;
  if(open)$("close-nav").focus();
}
$("menu").onclick=()=>menu(true);
$("close-nav").onclick=$("shade").onclick=()=>{menu(false);$("menu").focus()};
document.onkeydown=e=>{if(e.key==="Escape"&&!$("shade").hidden)$("close-nav").click()};
matchMedia("(min-width:1024px)").onchange=()=>menu(false);
$("logout").onclick=logOut;
$("close-detail").onclick=()=>$("detail").close();
let screen="",sequence=0,dates={from:shift(today(),-6),to:today()};
const render=async()=>{
  if(!me)return;
  const id=++sequence;
  const [dest,query]=location.hash.slice(1).split("?");
  const q=new URLSearchParams(query);
  screen=Object.hasOwn(names,dest)?dest:"overview";
  const valid=(a,b)=>[a,b].every(d=>/^\d{4}-\d\d-\d\d$/.test(d)&&Number.isFinite(Date.parse(d)))&&a<=b&&b<=today()&&Date.parse(b)-Date.parse(a)<90*86400000;
  if(valid(q.get("from"),q.get("to")))dates={from:q.get("from"),to:q.get("to")};
  const length=(Date.parse(dates.to)-Date.parse(dates.from))/86400000+1;
  $("range").value=dates.to===today()&&[1,7,30,90].includes(length)?String(length):"custom";
  $("from").value=dates.from;$("to").value=dates.to;
  $("from").max=$("to").max=today();
  const inPeriod=screen==="overview"||screen==="reports"||screen==="ads";
  $("period").hidden=!inPeriod;$("custom").hidden=true;
  $("section-title").textContent=names[screen];
  $("screen-title").textContent=titles[screen];
  document.title=titles[screen]+" · Quản trị LumiWorld";
  for(const a of document.querySelectorAll("[data-tab]")){
    if(a.dataset.tab===(screen==="trades"?"market":screen))a.setAttribute("aria-current","page");else a.removeAttribute("aria-current");
  }
  const time=stamp(Date.now(),{dateStyle:"long"});
  const info={cases:"Hồ sơ do quản trị viên tạo từ tài khoản. Chưa kết nối báo cáo trong game.",players:"Tìm, xem hồ sơ và quản lý phiên đăng nhập.",orders:"Tra cứu thanh toán và kiểm tra bút toán nạp Gem.",wallets:"So sánh số dư trong ví với toàn bộ sổ cái.",market:"Theo dõi giá bán cả lô và phí ghi nhận bằng Coins.",trades:"Tra cứu đổi thẻ giữa người chơi, không thu phí.",leaderboard:"Thứ hạng toàn thời gian",history:"Các thao tác mới nhất trên hệ thống",config:"Tham số game, bản phát hành và thông báo vận hành"};
  $("subtitle").textContent=(screen==="overview"?`Hôm nay, ${time} · Giờ Việt Nam (UTC+7)`:
    inPeriod?`${day(dates.from)}/${dates.from.slice(0,4)} – ${day(dates.to)}/${dates.to.slice(0,4)} · Giờ Việt Nam`:info[screen] );
  const fixed=["config","leaderboard"].includes(screen);
  $("view").hidden=fixed;
  for (const tab of document.querySelectorAll(".tab"))tab.hidden=tab.id!=="tab-"+screen;
  $("refresh").disabled=true;
  resetSync();
  try{
    if(screen==="overview")await overview(dates);
    else if(screen==="ads")await ads(dates,q);
    else if(screen==="reports")await reports(dates);
    else if(["orders","wallets","market","trades"].includes(screen))await commerce(screen,q);
    else if(screen==="cases")await cases(q,id=>detail(id,me,showSessions,render));
    else if(screen==="config")await loadConfig(q);
    else if(screen==="leaderboard")await loadBoard();
    else await list(screen,q,dates,id=>detail(id,me,showSessions,render));
  }finally{if(id===sequence)$("refresh").disabled=false}
};
function route(){
  menu(false);
  for(const d of document.querySelectorAll("dialog[open]"))d.close();
  window.scrollTo(0,0);
  render();
}
function period(d){
  dates=d;
  const q=new URLSearchParams(location.hash.split("?")[1]);
  q.delete("page");
  const dest=url(screen,{...Object.fromEntries(q),...d});
  if(location.hash===dest)render();else location.hash=dest;
}
$("range").onchange=e=>{
  if(e.target.value==="custom"){$("custom").hidden=false;$("from").focus()}
  else period({from:shift(today(),1-Number(e.target.value)),to:today()});
};
$("custom").onsubmit=e=>{
  e.preventDefault();
  const from=$("from").value,to=$("to").value;
  if(from>to||Date.parse(to)-Date.parse(from)>=90*86400000||from<"2000-01-01"){
    $("to").setCustomValidity("Chọn ngày kết thúc từ ngày bắt đầu, tối đa 90 ngày.");
    $("to").reportValidity();return;
  }
  period({from,to});
};
$("custom").oninput=()=>$("to").setCustomValidity("");
$("refresh").onclick=()=>{
  if($("detail").open)$("detail").close();
  render();
};
window.addEventListener("hashchange",route);
wireOperations();
init();
