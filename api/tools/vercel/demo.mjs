import {$,today,shift,history,table,pill} from "./shared.js?v=15";
import {overview,reports,logTable} from "./overview.js?v=15";
const names={overview:"Tổng quan hoạt động",history:"Nhật ký quản trị",players:"Tài khoản mẫu",orders:"Đơn nạp Gem",reports:"Báo cáo theo ngày",cases:"Hồ sơ vi phạm"};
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
function render(){
  menu(false);
  const [name,query]=location.hash.slice(1).split("?");
  const page=Object.hasOwn(names,name)?name:"overview";
  const q=new URLSearchParams(query);
  const dates={from:shift(today(),1-Number($("range").value)),to:today()};
  for(const link of document.querySelectorAll("[data-tab]")){
    if(link.dataset.tab===page)link.setAttribute("aria-current","page");else link.removeAttribute("aria-current");
  }
  $("period").hidden=!["overview","reports"].includes(page);
  $("screen-title").textContent=$("section-title").textContent=names[page];
  $("subtitle").textContent="Dữ liệu minh họa · Giờ Việt Nam";
  window.scrollTo(0,0);
  if(page==="overview")return overview(dates);
  if(page==="reports")return reports(dates);
  let content;
  if(page==="history")content=logTable(history);
  if(page==="players")content=table(["Tài khoản minh họa","Trạng thái"],["Mai","Trà","Sen","Đào"].slice(q.has("locked")?2:0).map((s,i,a)=>"<tr><td>"+s+"</td><td>"+(i>=a.length-2?pill("Đã khóa","amber"):pill("Hoạt động"))+"</td></tr>"),"Mẫu tài khoản");
  if(page==="orders"){
    const data=[["M01","50.000"],["M02","30.000"],["M03","100.000"],["M04","20.000"]];
    content=table(["Đơn thử","Số tiền (VND)","Trạng thái"],data.flatMap(([id,v],i)=>{
      const kind=i===3?"overdue":"paid";
      return q.has("kind")&&kind!==q.get("kind")?[]:["<tr><td>"+id+"</td><td>"+v+"</td><td>"+(i===3?pill("Quá hạn","amber"):pill("Đã thanh toán"))+"</td></tr>"];
    }),"Đơn minh họa");
    if(q.get("kind")==="missing")content='<p class="empty">Không có đơn thiếu Gem trong dữ liệu mẫu.</p>';
  }
  if(page==="cases")content=table(["Hồ sơ","Trạng thái"],["M01","M02"].map(id=>"<tr><td>"+id+"</td><td>"+pill("Đang xem xét","amber")+"</td></tr>"),"Hồ sơ mẫu");
  $("view").innerHTML='<section class="card">'+content+'</section>';
}
$("refresh").onclick=$("range").onchange=render;
document.querySelector("nav").addEventListener("click",()=>menu(false));
window.addEventListener("hashchange",render);
render();
