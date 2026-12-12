import {$,api,esc,pill,stamp,shortDate,url} from "./shared.js?v=15";

const status={verified:"Chữ ký hợp lệ",test:"Chữ ký thử",invalid:"Không xác minh được",missing:"Sắp ra mắt",offline:"Không kết nối được",snapshot:"Thông tin website",unconfigured:"Chưa cấu hình"};
const compare={unknown:"Chưa đủ dữ liệu",match:"Trùng khớp",different:"Có chênh lệch"};
const mb=n=>n.toLocaleString("vi-VN")+" byte";
function releaseCard(title,desc,r,hashLabel){
  const good=["snapshot","verified"].includes(r.state);
  const fields=[
    ["Phiên bản",r.version],["Launcher tối thiểu",r.minimum],
    ["Ngày phát hành",r.date],["Dung lượng tải",r.size||(r.bytes?mb(r.bytes):null)],
    ["Sau khi cài",r.installed?mb(r.installed):null],
    ["Đăng nhập chung",r.login==null?null:r.login?"Có hỗ trợ":"Không hỗ trợ"],
    ["SHA-256 · "+hashLabel,r.hash]
  ];
  return `<article class="card release-box"><div class="section-head"><h3>${title}</h3>${pill(status[r.state],good?"green":"amber")}</div>
    <p class="muted">${desc}</p>${r.version?`<dl>${fields.filter(([,v])=>v).map(([k,v])=>`<dt>${k}</dt><dd>${esc(v)}</dd>`).join("")}</dl>`:`<div class="cfg-note">${r.state==="missing"?"Chưa có bản phát hành trên kênh này.":"Chưa thể xác nhận phiên bản."}</div>`}</article>`;
}
export function releases(host,d){
  if(d.state!=="ready"){host.innerHTML=`<p class="empty card">${status[d.state]} · Không thể đối chiếu bản phát hành.</p>`;return}
  host.innerHTML=`<div class="section-head"><h2>Bản phát hành · Chỉ đọc</h2><span class="muted">Đã kiểm tra lúc ${stamp(d.checkedAt)}</span></div>
    <div class="release-grid">
      ${releaseCard("Game công khai","Kênh ổn định trên R2. Launcher đọc phiên bản từ đây.",d.game,"manifest")}
      ${releaseCard("Game trên máy","Gói cục bộ mới nhất. Chữ ký thử chỉ dùng để kiểm tra trên máy.",d.local,"manifest")}
      <div class="cfg-note">Game trên máy và R2 · ${compare[d.gameComparison]}. Gói ký thử không được dùng để xác nhận bản công khai.</div>
      ${releaseCard("Bộ cài trên website","Thông tin công bố trên trang tải launcher của Vercel.",d.website,"bộ cài")}
      ${releaseCard("Kênh cập nhật launcher","Thông tin từ gói cập nhật đã ký trên Vercel.",d.launcher,"gói cập nhật")}
      <div class="cfg-note">Phiên bản launcher trên website và kho · ${compare[d.comparison]}. Bộ cài và gói cập nhật là hai tệp riêng, mỗi tệp có mã SHA-256 riêng. Chỉ kiểm tra chữ ký metadata, không tải lại tệp.</div>
    </div>`;
}

const channels={web:"Website",game:"Trong game",launcher:"Launcher"};
const vnDate=t=>new Date(new Date(t).getTime()+7*3600000).toISOString().slice(0,16);
export function notices(host,data,page){
  host.innerHTML=`<div class="section-head"><h2>Bản nháp thông báo</h2><button class="primary" id="draft-add" data-write>+ Soạn thông báo</button></div>
    <div class="cfg-note">Chỉ lưu nháp. Thời gian và kênh nhận là dự kiến. Chưa bật gửi cho người chơi.</div>
    <div class="card draft-list">${data.items.map(n=>`<article class="section-head">
      <div>${pill("Bản nháp","amber")} ${channels[n.channel]} · ${shortDate(n.startsAt)} – ${shortDate(n.endsAt)} (giờ Việt Nam)
      <h3>${esc(n.title)}</h3><small>${esc(n.username)} · Sửa lúc ${stamp(n.updatedAt)}</small></div>
      <button data-draft>Mở bản nháp</button></article>`).join("")||'<p class="empty">Chưa có bản nháp nào.</p>'}</div>
    <div class="actions">${page>1?`<a href="${url("config",{panel:"notices",page:page-1})}">Trang trước</a>`:""}
      ${data.more?`<a href="${url("config",{panel:"notices",page:page+1})}">Trang sau</a>`:""}</div>`;
  $("draft-add").onclick=()=>draft();
  host.querySelectorAll("[data-draft]").forEach((b,i)=>b.onclick=()=>draft(data.items[i]));
}
function draft(n={}){
  const dialog=$("setting-editor");
  dialog.innerHTML=`<form id="draft-form">
    <header><h2 id="edit-title">Soạn thông báo</h2>${pill("Bản nháp","amber")}</header>
    <label>Tiêu đề<input id="draft-title" maxlength="120" required></label>
    <label>Nội dung<textarea rows="4" id="draft-body" maxlength="2000" required></textarea></label>
    <label>Kênh dự kiến<select id="draft-channel">${Object.entries(channels).map(([v,l])=>`<option value="${v}">${l}</option>`).join("")}</select></label>
    <div class="cfg-pair"><label>Bắt đầu (UTC+7)<input type="datetime-local" required id="draft-start"></label>
      <label>Kết thúc (UTC+7)<input type="datetime-local" required id="draft-end"></label></div>
    <div id="draft-preview" class="cfg-note"><small></small><h3></h3><p></p></div>
    <label>Lý do lưu nháp<input required id="draft-reason" maxlength="200"></label>
    <p id="draft-error" role="alert"></p>
    <div class="actions"><button type="button" id="draft-close">Hủy</button><button class="primary" id="draft-save" data-write>Lưu nháp</button></div>
  </form>`;
  const form=$("draft-form"),title=$("draft-title"),body=$("draft-body"),channel=$("draft-channel"),start=$("draft-start"),end=$("draft-end"),preview=$("draft-preview"),save=$("draft-save"),error=$("draft-error");
  title.value=n.title||"";body.value=n.body||"";channel.value=n.channel||"web";
  start.value=vnDate(n.startsAt||Date.now());end.value=vnDate(n.endsAt||Date.now()+86400000);
  function draw(){
    preview.querySelector("small").textContent="Xem trước · "+channels[channel.value]+" · Chưa gửi";
    preview.querySelector("h3").textContent=title.value||"Tiêu đề thông báo";
    preview.querySelector("p").textContent=body.value||"Nội dung sẽ hiển thị tại đây.";
  }
  form.oninput=()=>{if(!save.disabled)error.textContent="";draw()};draw();
  $("draft-close").onclick=()=>dialog.close();
  form.onsubmit=async e=>{
    e.preventDefault();
    if(save.disabled)return;
    if(end.value<=start.value){error.textContent="Giờ kết thúc phải sau giờ bắt đầu.";return}
    dialog.oncancel=e=>e.preventDefault();
    const controls=[...form.elements];
    for(const el of controls)el.disabled=true;
    try{
      await api("/api/v1/admin/notices",{method:"PUT",body:{id:n.id,version:n.version,title:title.value,body:body.value,channel:channel.value,
        startsAt:start.value+":00+07:00",endsAt:end.value+":00+07:00",reason:$("draft-reason").value}});
      if(!form.isConnected||!dialog.open)return;
      dialog.close();
      if(location.hash==="#config?panel=notices")$("refresh").click();
      else location.hash="#config?panel=notices";
      $("config-status").textContent="Đã lưu bản nháp. Chưa gửi thông báo.";
     }catch(e){
      for(const el of controls)el.disabled=false;
      error.textContent=e.message;save.disabled=e.status===409;
    }finally{dialog.oncancel=null}
  };
  dialog.showModal();
}

