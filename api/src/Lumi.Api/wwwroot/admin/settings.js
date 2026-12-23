import {$,api,esc,pill,stamp,shortDate,block} from "./shared.js?v=15";
import {releases,notices} from "./publishing.js?v=15";

const route="/api/v1/admin/config";
const groups={game:"Trò chơi",economy:"Kinh tế",ads:"Quảng cáo",media:"Video"};
const impact={
  world:"Giới hạn số ô trên đảo. Kiểm tra kích thước các đảo hiện có trước khi giảm.",
  save:"Đổi khoảng cách giữa các lần tải bản lưu lên máy chủ.",
  sync:"Đổi chu kỳ kiểm tra hộp thư. Chu kỳ ngắn làm tăng số yêu cầu.",
  obstacle:"Áp dụng cho các lần gửi chướng ngại vật sau khi lưu.",
  trade:"Áp dụng giới hạn cho các đề nghị đổi thẻ mới.",
  market:"Ảnh hưởng đến quy tắc đăng bán và giao dịch trên chợ.",
  payment:"Áp dụng khi tạo đơn nạp Gem mới. Không sửa đơn đã tạo.",
  ads:"Thay đổi điều kiện xem quảng cáo có thưởng. Hạn vé phải dài hơn thời gian xem.",
  site:"Đổi thư mục video trên website. Để trống để chỉ dùng hình ảnh."
};
const settingsNames={
  "site.media.baseUrl":"Thư mục video giới thiệu",
  "ads.dailyLimit": "Lượt quảng cáo mỗi ngày",
  "ads.directLinkUrl": "Liên kết quảng cáo",
  "ads.enabled": "Quảng cáo có thưởng",
  "ads.ticketMinutes": "Hạn vé quảng cáo (phút)",
  "ads.watchSeconds": "Thời gian xem (giây)",
  "market.feePercent": "Phí chợ (%)",
  "market.listingHours": "Thời gian đăng bán (giờ)",
  "market.maxActiveCardListings": "Số tin bán thẻ tối đa",
  "market.maxActiveListings": "Số tin bán tối đa",
  "market.maxCardsPerListing": "Số thẻ tối đa mỗi tin",
  "market.maxPriceFactor": "Hệ số giá tối đa",
  "market.minPriceFactor": "Hệ số giá tối thiểu",
  "obstacle.allowedKinds": "Loại chướng ngại vật cho phép",
  "obstacle.dailyLimit": "Giới hạn mỗi ngày",
  "obstacle.feeCoins": "Phí (Coins)",
  "obstacle.maxPendingPerWorld": "Số chướng ngại đang chờ tối đa mỗi đảo",
  "obstacle.newPlayerProtectionHours": "Bảo vệ người chơi mới (giờ)",
  "payment.maxPendingOrders": "Giới hạn đơn chờ",
  "payment.orderMinutes": "Hạn thanh toán (phút)",
  "save.uploadSeconds": "Chu kỳ tải bản lưu (giây)",
  "sync.inboxSeconds": "Chu kỳ đồng bộ hộp thư (giây)",
  "trade.maxCardsPerSide": "Số thẻ tối đa mỗi bên",
  "trade.maxPendingOutgoing": "Giới hạn đề nghị đang chờ",
  "trade.offerHours": "Hạn đề nghị (giờ)",
  "world.maxTiles": "Số ô tối đa"
};
const obstacleNames={ForestFire:"Cháy rừng",Cyclone:"Lốc xoáy",Drought:"Hạn hán",RainSquall:"Mưa giông",DampMist:"Sương ẩm",MonsoonTempest:"Giông bão nhiệt đới",Sandstorm:"Bão cát",Heatwave:"Sóng nhiệt",
  VolcanicEruption:"Núi lửa phun",FrostGale:"Gió rét",Blizzard:"Bão tuyết",Hailstorm:"Mưa đá"};
const label=k=>settingsNames[k]||"Giá cơ sở · "+k.split(".").at(-1);
const show=v=>v===""?"Để trống":v==="true"?"Bật":v==="false"?"Tắt":
  /^[A-Za-z]+(,[A-Za-z]+)*$/.test(v)&&v.split(",").every(k=>obstacleNames[k])?v.split(",").map(k=>obstacleNames[k]).join(", "):v;
let last=0,lastPanel="",state="loading",group="game";
function service(){
  const el=$("service-state");
  const age=last?Math.max(0,Math.floor((Date.now()-last)/1000)):0;
  const status=!navigator.onLine?"Ngoại tuyến":state==="loading"?"Đang kiểm tra":state==="error"?"API gián đoạn":"API đã kết nối";
  el.innerHTML=`${pill(status,status==="API đã kết nối"?"green":"amber")}
    <span>${last?"Kết quả gần nhất · "+stamp(last):"Chưa nhận dữ liệu"}</span>
    <span>${last?(age>60?"Dữ liệu đã cũ · ":"")+(age<60?age+" giây":Math.floor(age/60)+" phút")+" trước":"Đang chờ phản hồi"}</span>`;
}
setInterval(()=>{if(!$("tab-config").hidden)service()},5000);
for(const event of ["online","offline"])window.addEventListener(event,()=>{state="error";service()});
document.addEventListener("lumi:admin-offline",()=>{state="error";service()});
document.addEventListener("lumi:admin-online",()=>{if(state==="error"){state="ok";service()}});
export async function loadConfig(q){
  const panel=["releases","notices"].includes(q.get("panel"))?q.get("panel"):"rules";
  for(const link of document.querySelectorAll("[data-panel]")){
    if(link.dataset.panel===panel)link.setAttribute("aria-current","page");
    else link.removeAttribute("aria-current");
  }
  if(panel!==lastPanel)last=0;
  lastPanel=panel;state="loading";service();
  $("config-status").textContent="";
  const host=$("setting-content");
  const page=Number(q.get("page"))||1;
  const endpoint=panel==="releases"?"/api/v1/admin/releases/status":panel==="notices"?"/api/v1/admin/notices?page="+page:route;
  const result=block(host,()=>api(endpoint),data=>{
    state="ok";last=Date.now();service();
    if(panel==="releases")releases(host,data);
    else if(panel==="notices")notices(host,data,page);
    else render(host,data.items);
  });
  const run=host.run;
  await result;
  if(host.run===run&&state==="loading"){state="error";service()}
}

function render(host,items){
  host.innerHTML=`<div class="section-head">
    <div class="setting-buttons">${Object.entries(groups).map(([id,name])=>`<button data-group="${id}">${name} <small>${items.filter(i=>i.rule.group===id).length}</small></button>`).join("")}</div>
    <input id="config-filter" type="search" placeholder="Tìm trong tất cả tham số" aria-label="Tìm trong tất cả tham số">
  </div><p id="no-settings" class="empty card" hidden>Không tìm thấy tham số.</p><div id="config-groups"></div>`;
  const filter=$("config-filter");
  function draw(){
    const term=filter.value.trim().toLowerCase();
    for(const b of host.querySelectorAll("[data-group]"))b.setAttribute("aria-pressed",String(!term&&group===b.dataset.group));
    const rows=items.filter(i=>term?(i.key+" "+label(i.key)).toLowerCase().includes(term):i.rule.group===group)
      .sort((a,b)=>Number(!settingsNames[a.key])-Number(!settingsNames[b.key]));
    $("no-settings").hidden=rows.length>0;
    $("config-groups").innerHTML=rows.length?`<div class="card cfg-list">
      <div class="cfg-line cfg-head"><span>Tham số</span><span>Giá trị hiện tại</span><span>Cập nhật</span><span>Thao tác</span></div>
      ${rows.map(i=>`<div class="cfg-line config-row" data-key="${esc(i.key)}">
        <div><b>${esc(label(i.key))}</b><small>${esc(i.key)}</small></div>
        <strong>${esc(show(i.value))}</strong><span class="muted">${shortDate(i.updatedAt)}</span>
        <div class="actions"><button data-edit data-write>Chỉnh sửa</button><button data-history>Lịch sử</button></div>
      </div>`).join("")}</div>`:"";
    host.querySelectorAll(".config-row").forEach((row,n)=>{
      row.querySelector("[data-edit]").onclick=()=>edit(rows[n],items);
      row.querySelector("[data-history]").onclick=()=>historyOf(rows[n],items);
    });
  }
  host.querySelectorAll("[data-group]").forEach(b=>b.onclick=()=>{group=b.dataset.group;filter.value="";draw()});
  filter.oninput=draw;draw();
}
function historyOf(item,items,page=1){
  const dialog=$("setting-editor");
  dialog.innerHTML=`<header><h2 id="edit-title">Lịch sử thay đổi</h2><button id="cfg-close">Đóng</button></header>
    <p>${esc(label(item.key))} · Hiện tại <b>${esc(show(item.value))}</b></p><div id="cfg-history"></div>`;
  $("cfg-close").onclick=()=>dialog.close();
  if(!dialog.open)dialog.showModal();
  const log=$("cfg-history");
  block(log,()=>api(route+"/history?key="+encodeURIComponent(item.key)+"&page="+page),data=>{
    log.innerHTML=data.items.length?data.items.map(c=>`<article>
        ${pill(c.restoredFrom?"Khôi phục":"Chỉnh sửa")} <b>${esc(c.username)}</b> · ${stamp(c.at)}
        <p>${esc(show(c.previous))} → <b>${esc(show(c.value))}</b></p>
        <small>Phiên bản ${esc(c.priorVersion)} → ${esc(c.version)}</small>
        <p>${esc(c.reason)}</p>
        <button data-write data-restore ${c.previous===item.value?"disabled":""}>Khôi phục bản ${esc(c.priorVersion)}</button></article>`).join(""):"<p>Chưa có thay đổi được ghi từ khi bật lịch sử.</p>";
    log.querySelectorAll("[data-restore]").forEach((b,n)=>b.onclick=()=>edit(item,items,data.items[n]));
    if(page>1||data.more){
      log.insertAdjacentHTML("beforeend",`<div class="actions"><button id="prev-log" ${page===1?"disabled":""}>Trước</button>Trang ${page}<button id="next-log" ${data.more?"":"disabled"}>Sau</button></div>`);
      $("prev-log").onclick=()=>historyOf(item,items,page-1);$("next-log").onclick=()=>historyOf(item,items,page+1);
    }
  });
}
function edit(item,items,source){
  const {key,rule,version,value}=item;
  const dialog=$("setting-editor");
  const related=key.includes("PriceFactor")?["market.minPriceFactor","market.maxPriceFactor"]:
    ["ads.ticketMinutes","ads.watchSeconds"].includes(key)?["ads.ticketMinutes","ads.watchSeconds"]:[];
  const pair=items.find(i=>related.includes(i.key)&&i.key!==key);
  const options=rule.type==="bool"?["true","false"]:null;
  const action=source?"Khôi phục":"Chỉnh sửa";
  const hint=rule.type==="int"?`Số nguyên từ ${rule.min} đến ${rule.max}`:rule.type==="factor"?"Lớn hơn 0 đến 100, dùng dấu chấm thập phân":rule.type==="url"?"Liên kết HTTPS hoặc để trống":rule.type==="kinds"?"Tên cách nhau bằng dấu phẩy: "+Object.keys(obstacleNames).join(","):"Chọn một giá trị";
  dialog.innerHTML=`<form id="cfg-form">
    <header><h2 id="edit-title">${action} cấu hình</h2>${pill(groups[rule.group])}</header>
    <div><b>${esc(label(key))}</b><small>${esc(key)} · Phiên bản ${esc(version)}</small></div>
    <div class="cfg-note">${impact[key.split(".")[0]]}${pair?`<br>${label(pair.key)} hiện là <b>${esc(pair.value)}</b>.`:""}
      ${source?`<br>Khôi phục từ bản ${esc(source.priorVersion)} sẽ tạo một phiên bản mới.`:""}</div>
    <div class="cfg-pair"><label>Hiện tại<strong>${esc(show(value))}</strong></label>
      <label>Giá trị mới${options?`<select id="cfg-value">${options.map(x=>`<option value="${x}">${show(x)}</option>`).join("")}</select>`:`<input id="cfg-value" type="${rule.type==="url"?"url":"text"}" maxlength="500" ${rule.type==="url"?"":"required"}>`}</label></div>
    <small>${hint}</small>
    <label>Lý do thay đổi<input id="cfg-reason" required maxlength="200" placeholder="Nhập lý do để ghi nhật ký"></label>
    <label id="cfg-auth" hidden>Mã xác minh mới hoặc mã khôi phục<input id="cfg-proof" type="password" maxlength="32" autocomplete="one-time-code"></label>
    <p id="cfg-error" role="alert"></p>
    <div class="actions"><button type="button" id="cfg-cancel">Hủy</button><button data-write class="primary" id="cfg-submit">${source?"Xác nhận khôi phục":"Lưu thay đổi"}</button></div>
  </form>`;
  const input=$("cfg-value"),reason=$("cfg-reason"),submit=$("cfg-submit"),cancel=$("cfg-cancel"),error=$("cfg-error"),proof=$("cfg-proof");
  input.value=source?source.previous:value;input.disabled=!!source;
  const check=()=>{submit.disabled=input.value.trim()===value||!reason.value.trim()};
  input.oninput=reason.oninput=check;check();
  cancel.onclick=()=>dialog.close();
  if(!dialog.open)dialog.showModal();
  (source?reason:input).focus();
  $("cfg-form").onsubmit=async e=>{
    e.preventDefault();
    if(submit.disabled)return;
    const body={key,version,reason:reason.value.trim(),...(source?{changeId:source.id}:{value:input.value.trim()})};
    dialog.oncancel=e=>e.preventDefault();
    submit.disabled=cancel.disabled=reason.disabled=input.disabled=true;error.textContent="";
    try{
      if(proof.required)await api("/api/v1/admin/verify",{method:"POST",body:{proof:proof.value.trim()}});
      const result=await api(route+(source?"/restore":""),{method:source?"POST":"PUT",body});
      if(!submit.isConnected||!dialog.open)return;
      dialog.close();
      const term=$("config-filter")?.value||"";
      if($("tab-config").hidden)return;
      await loadConfig(new URLSearchParams());
      if($("config-filter")){$("config-filter").value=term;$("config-filter").oninput()}
      $("config-status").textContent=label(key)+" · "+(source?"Đã khôi phục":"Đã lưu")+" phiên bản "+result.version+".";
    }catch(err){
      if(!submit.isConnected)return;
      if(err.code==="STEP_UP"){$("cfg-auth").hidden=false;proof.required=true;proof.focus()}
      error.textContent=err.message;
      if(err.status===409){
        const fresh=(await api(route).catch(()=>null))?.items.find(i=>i.key===key);
        error.textContent+=fresh?" Hiện tại là "+show(fresh.value)+". Bạn đề xuất "+show(body.value??source.previous)+".":"";
        error.textContent+=" Đóng và bấm Làm mới để xem lại.";
        return;
      }
      reason.disabled=false;input.disabled=!!source;check();
    }finally{dialog.oncancel=null;cancel.disabled=false;proof.value=""}
  };
}

