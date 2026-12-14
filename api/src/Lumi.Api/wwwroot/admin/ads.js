import {$,icon,esc,num,shortDate,day,url,table,pill,avatar,empty,block,stats} from "./shared.js?v=15";

const percent=(n,d)=>d?(100*n/d).toLocaleString("vi-VN",{maximumFractionDigits:1})+"%":"—";
const stages=[["issued","Cấp vé"],["started","Bắt đầu"],["completed","Hoàn tất"],["claimed","Nhận thưởng"]];

function metrics(s){
  const cards=[
    ["Người xem",num(s.viewers),"Tài khoản riêng biệt","people","teal"],
    ["Lượt bắt đầu",num(s.started),num(s.issued)+" vé đã cấp","ads","blue"],
    ["Tỷ lệ hoàn tất",percent(s.completed,s.started),num(s.completed)+" lượt hoàn tất","chart","purple"],
    ["Lượt nhận thưởng",num(s.claimed),"Tăng tốc lai tạo","cup","teal"]
  ];
  return `<div class="ad-metrics">${cards.map(([label,value,hint,i,color])=>
    `<article class="card metric"><div class="row"><h3>${label}</h3><span class="tile ${color}">${icon(i)}</span></div>
    <strong>${value}</strong><span class="caption">${hint}</span></article>`).join("")}</div>`;
}

function funnel(s){
  const pending=s.started-s.completed-s.dropped;
  return `<article class="card ad-funnel"><h3>Từ cấp vé đến nhận thưởng</h3>
    <p class="caption">Tỷ lệ trên tổng số vé đã cấp</p>
    ${stages.map(([key,label])=>`<div class="ad-step"><span>${label}</span><b>${num(s[key])}</b>
      <span>${percent(s[key],s.issued)}</span><progress aria-label="${label}" max="${s.issued||1}" value="${s[key]}"></progress></div>`).join("")}
    <p class="caption"><b>${num(s.dropped)} lượt bỏ dở</b> đã hết hạn sau khi bắt đầu. Còn ${num(pending)} lượt đang chờ hoàn tất.</p>
  </article>`;
}

function trend(days,issued){
  const series=stages.slice(1);
  const step=Math.max(1,Math.ceil(Math.max(...days.map(d=>d.started))/4));
  const width=Math.max(500,days.length*19),group=width/days.length,bar=Math.min(17,group/4);
  const grid=Array.from({length:5},(_,i)=>`<text x="52" y="${176-i*40}" text-anchor="end">${num(step*i)}</text>
    <path class="gridline" d="M62 ${172-i*40}h${width}"/>`).join("");
  const bars=days.map((d,i)=>{
    const center=62+group*(i+.5);
    return `<g><title>${day(d.day)} · ${stages.map(([k,l])=>l+" "+num(d[k])).join(" · ")}</title>
      <rect x="${center-group/2}" width="${group}" height="180" fill="transparent"/>
      ${series.map(([key],j)=>{
        const h=d[key]*40/step;
        return `<rect class="ad-${key}" x="${center+(j-1.5)*bar}" y="${172-h}" width="${bar-1}" height="${h}" rx="2"/>`;
      }).join("")}
      ${i%Math.ceil(48/group)===0?`<text x="${center}" y="194" text-anchor="middle">${day(d.day)}</text>`:""}</g>`;
  }).join("");
  return `<article class="card ad-trend"><h3>Lượt theo ngày cấp vé</h3>
    ${issued?`<div class="ad-legend">${series.map(([k,l])=>`<span class="ad-${k}">${l}</span>`).join("")}</div>
    <div class="ad-plot" tabindex="0" aria-label="Biểu đồ lượt xem theo ngày">
      <svg role="img" aria-label="Lượt bắt đầu, hoàn tất và nhận thưởng theo ngày" viewBox="0 0 ${width+74} 206" width="${width+74}">${grid}${bars}</svg>
    </div>
    <details><summary>Xem bảng số liệu theo ngày</summary>
    ${table(["Ngày",...stages.map(([,l])=>"~"+l)],days.map(d=>`<tr><td>${day(d.day)}</td>${stages.map(([k])=>`<td class="num">${num(d[k])}</td>`).join("")}</tr>`),"Số liệu theo ngày")}</details>`
    :empty("Chưa có vé trong khoảng thời gian này.")}</article>`;
}

function leaders(top,dates){
  const rows=top.map((p,i)=>`<tr><td>${i+1}</td><td><a class="person" href="${esc(url("ads",{...dates,playerId:p.player_id}))}">
    ${avatar(p.username)}${esc(p.username)}</a></td>
    <td class="num">${num(p.started)}</td><td class="num">${num(p.completed)}</td>
    <td class="num">${percent(p.completed,p.started)}</td><td class="num">${num(p.claimed)}</td></tr>`);
  return `<article class="card activity"><div class="row"><h3>Top 10 tài khoản theo lượt bắt đầu</h3>
    <span class="caption">Chọn tài khoản để xem lịch sử</span></div>
    ${rows.length?table(["Hạng","Tài khoản","~Bắt đầu","~Hoàn tất","~Tỷ lệ hoàn tất","~Nhận thưởng"],rows,"Người xem nhiều nhất"):empty("Chưa có tài khoản bắt đầu xem.")}</article>`;
}

function state(t){
  if(t.claimed_at)return pill("Đã nhận thưởng");
  if(t.completed_at)return t.expired?pill("Hết hạn nhận thưởng","gray"):pill("Chờ nhận thưởng","purple");
  if(t.expired)return pill(t.started_at?"Bỏ dở":"Chưa mở, hết hạn","gray");
  return t.started_at?pill("Đã bắt đầu","blue"):pill("Đã cấp vé","gray");
}

function history({items,total},dates,filter){
  const {page,size,playerId,search}=filter;
  const pages=Math.max(1,Math.ceil(total/size));
  const rows=items.map(t=>`<tr><td>${esc(t.username)}</td><td>${state(t)}</td>
    ${["created_at","started_at","completed_at","claimed_at"].map(k=>`<td>${t[k]?esc(shortDate(t[k])):"—"}</td>`).join("")}</tr>`);
  const link=p=>esc(url("ads",{...dates,...filter,page:p}));
  return `<article id="ad-history" class="card activity"><div class="row"><h3>Lịch sử vé${playerId&&items.length?" · "+esc(items[0].username):""}</h3>
    <span class="caption">${num(total)} vé</span></div>
    <form class="filters" id="ad-search"><input name="search" type="search" maxlength="96" aria-label="Tên tài khoản" placeholder="Tìm theo tên tài khoản" value="${esc(search)}">
    <button class="primary">Tìm</button>${playerId||search?`<a href="${esc(url("ads",dates))}">Xóa bộ lọc</a>`:""}</form>
    ${rows.length?table(["Tài khoản","Trạng thái","Cấp vé","Bắt đầu","Hoàn tất","Nhận thưởng"],rows,"Lịch sử vé quảng cáo"):empty("Không có vé phù hợp.")}
    ${pages>1||page>1?`<div class="pager"><span>Trang ${num(page)} / ${num(pages)}</span>
      ${page>1?`<a href="${link(Math.min(page-1,pages))}">← Trang trước</a>`:""}
      ${page<pages?`<a href="${link(page+1)}">Trang sau →</a>`:""}</div>`:""}</article>`;
}

export async function ads(dates,q){
  const filter={page:Number(q.get("page"))||1,size:15,search:q.get("search")||""};
  if(q.get("playerId"))filter.playerId=q.get("playerId");
  $("view").innerHTML='<div id="ad-report"></div>';
  const root=$("ad-report");
  await block(root,()=>stats("ads",dates,filter),data=>{
    root.innerHTML=`${metrics(data.summary)}
      <p class="ad-note">Mỗi tài khoản bắt đầu xem được tính một lần trong kỳ. Số liệu theo ngày cấp vé, gồm cả lượt thử. Tỷ lệ hoàn tất là số lượt đếm đủ thời gian chia cho số lượt bắt đầu. Mạng quảng cáo chưa xác nhận lượt xem thực tế.</p>
      <div class="ad-analysis">${trend(data.daily,data.summary.issued)}${funnel(data.summary)}</div>
      ${leaders(data.top,dates)}${history(data,dates,filter)}`;
    $("ad-search").onsubmit=e=>{
      e.preventDefault();
      location.hash=url("ads",{...dates,search:e.currentTarget.elements.search.value.trim()});
    };
    if(filter.playerId||q.has("search")||q.has("page"))$("ad-history").scrollIntoView({block:"start"});
  });
}
