import {$,icon,esc,num,today,day,url,table,pill,empty,api,block,stats} from "./shared.js?v=15";
import {logTable} from "./lists.js?v=15";

function delta(n,prev){
  const diff=n-prev;
  return `<strong class="change ${diff<0?"down":""}">${diff===0?"Không đổi":(diff>0?"+":"−")+num(Math.abs(diff))}</strong>`;
}
function metric(id,title,i,tone){
  return `<article class="card metric"><div class="row"><h3>${title}</h3><span class="tile ${tone}">${icon(i)}</span></div><div id="${id}"></div></article>`;
}
function value(el,n,target,note,caption){
  el.innerHTML=`<a href="${esc(target)}" title="${esc(caption)}" aria-label="${esc(caption)}"><b>${num(n)}</b>${icon("next")}</a><div class="hint">${note}</div>`;
}
function plot(node,days,dates){
  if(!days.length){node.innerHTML=empty("Không có dữ liệu trong kỳ");return}
  const w=Math.max(250,node.clientWidth),h=222,left=32,right=w-18,bottom=h-30;
  const max=Math.max(...days.map(d=>Math.max(d.players.active,d.players.new)),4);
  const step=Math.ceil(max/4),n=days.length;
  const x=i=>n===1?(right+left)/2:left+i*(right-left)/(n-1);
  const y=v=>bottom-v/(step*4)*(bottom-15);
  const path=k=>days.map((d,i)=>`${i?"L":"M"}${x(i)} ${y(d.players[k])}`).join(" ");
  const lines=Array.from({length:5},(_,i)=>`<path class="gridline" d="M${left} ${y(i*step)} H${right}"/><text x="${left-9}" y="${y(i*step)+4}" text-anchor="end">${num(i*step)}</text>`).join("");
  const tick=Math.max(1,Math.ceil((n-1)/Math.max(2,Math.floor((right-left)/60))));
  const series=["active","new"].map(k=>`<g class="${k}"><path class="series" d="${path(k)}"/>${
    days.map((d,i)=>`<circle cx="${x(i)}" cy="${y(d.players[k])}" r="${n<15?3.8:1.8}"><title>${day(d.day)} · ${k==="active"?"Hoạt động":"Đăng ký"} ${num(d.players[k])}</title></circle>`).join("")}</g>`).join("");
  node.innerHTML=`<svg role="img" aria-label="Tài khoản hoạt động và đăng ký mới từ ${day(dates.from)} đến ${day(dates.to)}" viewBox="0 0 ${w} ${h}">
    <defs><linearGradient id="fill" x1="0" y1="0" x2="0" y2="1"><stop stop-color="#0aab86" stop-opacity=".19"/><stop offset="100%" stop-color="#0aab86" stop-opacity=".015"/></linearGradient></defs>
    ${lines}<path fill="url(#fill)" d="${path("active")} L${x(n-1)} ${bottom} L${x(0)} ${bottom} Z"/>${series}
    ${days.map((d,i)=>i===n-1||i%tick===0&&n-1-i>=tick*.65?`<text x="${x(i)}" y="${h-5}" text-anchor="middle">${day(d.day)}</text>`:"").join("")}
    </svg><output hidden></output>`;
  const tip=node.querySelector("output");
  node.onpointermove=e=>{
    const i=Math.min(n-1,Math.max(0,Math.round((e.clientX-node.getBoundingClientRect().left-left)/(right-left)*(n-1))));
    const d=days[i];tip.hidden=false;
    tip.textContent=`${day(d.day)} · ${num(d.players.active)} hoạt động · ${num(d.players.new)} mới`;
    tip.style.left=Math.max(0,Math.min(w-tip.offsetWidth,x(i)-tip.offsetWidth/2))+"px";
  };
  node.onpointerleave=()=>tip.hidden=true;
}
function queueRow(title,key,count,i,tone,dates){
  return `<a class="task" href="${esc(url("orders",{...dates,kind:key}))}"><span class="tile ${tone}">${icon(i)}</span><span>${title}</span><b>${num(count)}</b>${icon("next")}</a>`;
}
let resize;
function overview(dates){
  const link=esc(url("reports",dates));
  $("view").innerHTML=`<section class="dashboard">
   ${metric("total","Người chơi","people","teal")}
   ${metric("active","Hoạt động hôm nay","pulse","blue")}
   ${metric("new","Tài khoản mới","add","purple")}
   ${metric("paid","Đơn đã thanh toán","gem","amber")}
   <article class="card graph"><div class="row"><h3>Hoạt động tài khoản</h3><a href="${link}">${icon("table")} Bảng dữ liệu</a></div>
    <div class="legend"><span>Hoạt động</span><span>Đăng ký mới</span></div><div id="chart"></div>
    <p class="caption">Gồm cả quản trị viên. Mỗi tài khoản chỉ tính một lần mỗi ngày, bỏ qua thao tác quản trị.</p></article>
   <article class="card queue"><div class="row"><h3>Cần xử lý</h3>${pill("Hiện tại","gray")}</div><div id="tasks"></div>

    <a class="task" href="#players?role=player&locked=true"><span class="tile purple">${icon("lock")}</span><span>Người chơi bị khóa</span><b id="locked">—</b>${icon("next")}</a>
   </article>
   <article class="card activity"><div class="row"><h3>Hoạt động quản trị gần đây</h3><a href="#history">Xem tất cả ${icon("arrow")}</a></div><div id="recent"></div></article>
   <p class="comparison">Tài khoản mới và đơn đã thanh toán được so với kỳ trước cùng độ dài${dates.to===today()?", tính đến cùng giờ tại Việt Nam":""}. ${$("env").textContent==="Sandbox"?"Số tiền thuộc dữ liệu thử nghiệm.":"Đơn chưa phân loại môi trường."}</p>
   </section>`;
  const account=stats("accounts",dates);
  const locked=$("locked");
  const a=block($("total"),()=>account,data=>{
    locked.textContent=num(data.locked);
    value($("total"),data.total,"#players?role=player",`Không tính quản trị viên`,"Danh sách người chơi, không tính quản trị viên");
  });
  const b=block($("active"),()=>account,data=>value($("active"),data.active,url("reports",{from:today(),to:today()}),delta(data.active,data.yesterday)+" so với cùng giờ hôm qua","Hoạt động hôm nay so với cùng giờ hôm qua"));
  const c=block($("new"),()=>account,data=>value($("new"),data.new,url("players",dates),delta(data.new,data.previous)+" so với kỳ trước","Các tài khoản đăng ký trong kỳ, gồm cả quản trị viên"));
  const pay=block($("paid"),()=>stats("payments",dates),d=>value($("paid"),d.paid,url("orders",{...dates,kind:"paid"}),`Thật · <strong>${num(d.amount)} VND</strong><br>Sandbox · ${num(d.sandbox)} VND<br>Chưa phân loại · ${num(d.unknown)} VND`,"Đơn đã thanh toán theo ngày thanh toán, tách số tiền từng môi trường"));
  const tasks=block($("tasks"),()=>stats("queue",dates),d=>{
    $("tasks").innerHTML=queueRow("Đã thanh toán, thiếu Gem","missing",d.missing,"gem","teal",dates)+queueRow("Đơn chờ quá hạn","overdue",d.overdue,"clock","amber",dates)+
      `<a class="task" href="#cases"><span class="tile gray">${icon("shield")}</span><span>Hồ sơ vi phạm<small>Đang mở · Quản trị tạo</small></span><b>${num(d.openCases)}</b>${icon("next")}</a>`;
  });
  const chart=block($("chart"),()=>daily(dates),d=>{
    const node=$("chart");
    const render=()=>plot(node,d.days,dates);
    render();resize?.disconnect();resize=new ResizeObserver(render);resize.observe(node);
  });
  const log=block($("recent"),()=>stats("history",dates,{kind:"all",size:5}),d=>$("recent").innerHTML=logTable(d.items));
  return Promise.all([a,b,c,pay,tasks,chart,log]);
}
const daily=dates=>api("/api/v1/admin/stats/daily?"+new URLSearchParams(dates));
function reports(dates){
  $("view").innerHTML=`<section class="card"><div class="row"><h3>Chỉ số từng ngày</h3></div><p class="caption">Hoạt động là số tài khoản duy nhất có hành động trong ngày, trừ thao tác quản trị. Cả hai chỉ số tính cả quản trị viên. Coins là tiền trong game.</p><div id="report"></div></section>`;
  return block($("report"),()=>daily(dates),d=>{
    $("report").innerHTML=table(["Ngày","~Hoạt động","~Đăng ký","~Lượt bán","~Coins giao dịch","~Chia sẻ đảo","~Ghé thăm","~Nhận thưởng quảng cáo"],d.days.slice().reverse().map(r=>
      `<tr><td>${day(r.day)}/${r.day.slice(0,4)}</td>${[r.players.active,r.players.new,r.market.sold,r.market.coinsTraded,r.world.shares,r.world.visits,r.ads.claimed].map(n=>`<td class="num">${num(n)}</td>`).join("")}</tr>`),"Báo cáo theo ngày");
  });
}

export {overview,reports};
