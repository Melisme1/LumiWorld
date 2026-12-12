import {$,today,icon,esc,num,shortDate,day,url,table,pill,avatar,empty,api,block,stats} from "./shared.js?v=15";

import {decide,receipt} from "./moderation.js?v=15";
const actions={
  "admin.case.create":"Tạo hồ sơ vi phạm","admin.case.update":"Chuyển trạng thái hồ sơ","admin.access.denied":"Từ chối truy cập",
  "admin.reauth.ok":"Xác nhận mật khẩu","admin.reauth.failed":"Xác nhận mật khẩu","admin.enter":"Vào trang quản trị","admin.mfa.ok":"Xác minh hai bước","admin.mfa.failed":"Xác minh hai bước","admin.recovery.used":"Dùng mã khôi phục","admin.rejected":"Yêu cầu quản trị",
  "admin.login":"Đăng nhập quản trị","admin.logout":"Thoát quản trị","admin.config.restore":"Khôi phục cấu hình","admin.notice.draft":"Lưu nháp thông báo","admin.config.update":"Cập nhật cấu hình","admin.role":"Đổi quyền",
  "admin.sessions.view":"Xem phiên đăng nhập","admin.sessions.revoke":"Thu hồi một phiên","admin.sessions.revoke_all":"Thu hồi mọi phiên",
  "admin.suspend":"Khóa tài khoản","admin.unsuspend":"Mở khóa tài khoản","admin.leaderboard_hide":"Ẩn khỏi bảng xếp hạng","admin.leaderboard_show":"Hiện trên bảng xếp hạng"
};
function snapshot(value){
  if(!value)return "—";
  const labels={draftId:"Mã bản nháp",changeId:"Mã thay đổi",restoredFrom:"Nguồn khôi phục",version:"Phiên bản",configKey:"Tham số",Role:"Quyền",Suspended:"Khóa",Until:"Thời hạn",hidden:"Ẩn xếp hạng",status:"Trạng thái",count:"Số phiên",channel:"Kênh",scope:"Phạm vi",caseId:"Hồ sơ",actionId:"Thao tác"};
  const names={draft:"Bản nháp",true:"Có",false:"Không",player:"Người chơi",admin:"Quản trị viên",new:"Mới",review:"Đang xem xét",dismissed:"Bác bỏ",resolved:"Đã xử lý",one:"Một phiên",all:"Tất cả",web:"Website",game:"Game",launcher:"Launcher"};
  return Object.entries(value).map(([k,v])=>esc(labels[k]||k)+" · "+esc(k==="Until"?shortDate(v):names[v]??v)).join("<br>");
}
function logTable(items,full=false){
  if(!items.length)return empty("Chưa có hoạt động phù hợp.");
  return table(["Thời gian","Quản trị viên","Thao tác","Đối tượng","Kết quả"],items.map(r=>{
    const summary=esc(actions[r.action]||"Thao tác quản trị");
    return `<tr><td>${shortDate(r.at)}</td><td><div class="person">${avatar(r.username)}${esc(r.username)}</div></td>
      <td>${full?`<details class="audit"><summary>${summary} · #${r.logId}</summary>
        <dl>${[["Thời điểm UTC",new Date(r.at).toISOString()],["Mã yêu cầu",r.requestId],["Môi trường",r.environment],["ID người thực hiện",r.actorId],["ID đối tượng",r.targetId],["Tuyến",r.operation],["Lý do",r.reason],["Kết quả",r.success?"Thành công":"Từ chối "+(r.result||"")]].map(([k,v])=>`<dt>${k}</dt><dd>${esc(v||"—")}</dd>`).join("")}
        <dt>Trước</dt><dd>${snapshot(r.before)}</dd><dt>Sau</dt><dd>${snapshot(r.after)}</dd></dl>
        </details>`:summary}</td><td>${esc(r.target||"—")}</td>
      <td>${r.success?pill("Thành công"):pill("Bị từ chối","amber")}</td></tr>`;
  }),"Nhật ký quản trị");
}
function playersTable(items){
  return table(["Người chơi","Quyền","Trạng thái","Ngày tạo","Đăng nhập gần nhất","~Điểm","Chi tiết"],items.map(r=>`<tr>
    <td><button class="person" data-id="${r.playerId}">${avatar(r.username)}<span><b>${esc(r.username)}</b><small>${esc(r.displayName)}</small></span></button></td>
    <td>${r.role==="admin"?pill("Quản trị viên","purple"):"Người chơi"}</td>
    <td>${r.isSuspended?pill("Đã khóa","amber"):pill("Hoạt động")}</td>
    <td>${shortDate(r.createdAt)}</td><td>${shortDate(r.lastLoginAt)}</td><td class="num">${r.score==null?"—":num(r.score)}</td>
    <td><button class="icon-btn" data-id="${r.playerId}" aria-label="Chi tiết ${esc(r.username)}">${icon("next")}</button></td></tr>`),"Danh sách tài khoản");
}
const fields={
  players:{role:{"":"Mọi quyền",player:"Người chơi",admin:"Quản trị viên"},locked:{"":"Mọi trạng thái",true:"Đã khóa",false:"Hoạt động"},sort:{recent:"Mới nhất",oldest:"Cũ nhất",username:"Tên A–Z",login:"Đăng nhập gần nhất"}},
  history:{kind:{all:"Mọi kết quả",ok:"Thành công",failed:"Bị từ chối"}}
};
const labels={role:"Quyền",sort:"Sắp xếp",locked:"Trạng thái",kind:"Bộ lọc"};
function list(screen,params,dates,onOpen){
  const players=screen==="players",audit=screen==="history",size=20;
  const page=Math.min(1000000,Math.max(1,parseInt(params.get("page"))||1));
  const search=(params.get("search")||"").slice(0,players?64:96);
  const period=(players||audit)&&params.has("from")&&params.has("to");
  const filters={};
  const extra=audit?["actor","target","requestId","logId"]:[];
  for(const field of extra)if(params.get(field))filters[field]=params.get(field).slice(0,96);
  if(audit)filters.period=period;
  const controls=Object.entries(fields[screen]).map(([key,all])=>{
    const value=Object.hasOwn(all,params.get(key))?params.get(key):Object.keys(all)[0];
    if(value)filters[key==="locked"?"suspended":key]=value;
    return `<select name="${key}" aria-label="${labels[key]}">${Object.entries(all).map(([k,v])=>`<option value="${k}" ${k===value?"selected":""}>${v}</option>`).join("")}</select>`;
  }).join("");
  const hint=players?"Tên, tài khoản hoặc ID":"Mã nhật ký, yêu cầu hoặc tên";
  $("view").innerHTML=`<div class="card">
    ${players?`<div class="quick"><a href="#players">Tất cả tài khoản</a><a href="#players?role=admin">Quản trị viên</a><a href="#players?role=player&locked=false">Có thể cấp quyền</a><a href="#players?locked=true">Đang khóa</a></div>`:""}
    <form class="filters" id="filter"><input name="search" placeholder="${hint}" aria-label="${hint}" maxlength="${players?64:96}" type="search" value="${esc(search)}">${controls}
    ${audit?["actor","target"].map((key,i)=>`<input type="search" maxlength="64" name="${key}" aria-label="${i?"Đối tượng":"Người thực hiện"}" placeholder="${i?"Đối tượng":"Người thực hiện"} · Tên hoặc ID" value="${esc(filters[key])}">`).join(""):""}
    ${players||audit?`<label>Từ ngày<input name="from" type="date" max="${today()}" value="${period?dates.from:""}"></label><label>Đến ngày<input name="to" type="date" max="${today()}" value="${period?dates.to:""}"></label>`:""}
    <button type="submit" class="primary">Tìm kiếm</button><a href="#${screen}">Đặt lại</a></form>
    ${filters.requestId||filters.logId||filters.playerId?`<p class="caption">Đang lọc theo ${filters.playerId?"ID tài khoản":filters.logId?"dòng nhật ký":"mã yêu cầu"} · ${esc(filters.playerId||filters.logId||filters.requestId)}</p>`:""}
    <p id="filter-error" class="error" role="alert"></p>
    <div id="records"></div></div>`;
  const form=$("filter");
  function change(p=1){
    const q=new URLSearchParams(new FormData(form));
    {
      const a=q.get("from"),b=q.get("to");
      if(a||b){
        if(!a||!b||a>b||Date.parse(b)-Date.parse(a)>=90*86400000)
          return $("filter-error").textContent="Chọn đủ hai ngày, tối đa 90 ngày.";
      }else{q.delete("from");q.delete("to")}
    }
    for(const key of ["playerId","requestId","logId"])if(filters[key])q.set(key,filters[key]);
    q.set("page",p);
    const next=url(screen,q);
    if(next===location.hash)$("refresh").click();else location.hash=next;
  }
  form.onsubmit=e=>{e.preventDefault();change()};
  form.onchange=e=>{if(e.target.tagName==="SELECT")change()};
  return block($("records"),()=>players?
    api("/api/v1/admin/players/?"+new URLSearchParams({page,pageSize:size,search,...filters,...(period?dates:{})})):
    stats(screen,dates,{...filters,search,page,size}),data=>{
    const {items,total}=data;
    const pages=Math.max(1,Math.ceil(total/size));
    $("records").innerHTML=(items.length?(players?playersTable:logTable)(items,true):empty("Không có dữ liệu phù hợp với bộ lọc."))+
    `<div class="pager"><span>${num(total)} kết quả</span><button id="prev" ${page===1?"disabled":""}>Trước</button>Trang ${page} / ${pages}<button id="next" ${page>=pages?"disabled":""}>Sau</button></div>`;
    $("prev").onclick=()=>change(page-1);$("next").onclick=()=>change(page+1);
    for(const button of document.querySelectorAll("[data-id]"))button.onclick=()=>onOpen(button.dataset.id);
  });
}
let detailSeq=0;
async function detail(id,me,sessions,reload){
  const box=$("detail"),node=$("profile"),seq=++detailSeq;
  if(!box.open)box.showModal();
  const load=()=>api("/api/v1/admin/players/?playerId="+encodeURIComponent(id));
  await block(node,load,({items})=>{
    const r=items[0];
    if(!r){node.innerHTML=empty("Không tìm thấy tài khoản.");return}
    const self=me.playerId===id,admin=r.role==="admin";
    const facts=[["Quyền",admin?"Quản trị viên":"Người chơi"],["Hạn khóa",r.isSuspended?(r.until?shortDate(r.until)+" (UTC+7)":"Vô thời hạn"):"—"],["Ngày tạo",shortDate(r.createdAt)],["Đăng nhập gần nhất",shortDate(r.lastLoginAt)],["Bản lưu gần nhất",shortDate(r.savedAt)],["Phiên bản lưu",r.revision??"Chưa có"],["Số dư Gem",r.gems==null?"Chưa có ví":num(r.gems)+" Gem"],["Điểm",r.score==null?"Chưa có":num(r.score)],["Xếp hạng",r.hidden?"Đã ẩn":r.isSuspended?"Tạm dừng":"Cho phép hiển thị"]];
    node.innerHTML=`<div class="person">${avatar(r.username)}<div><h3>${esc(r.username)}</h3><p>${esc(r.displayName)}</p></div></div>
    <div class="row">${r.isSuspended?pill("Đã khóa","amber"):pill("Hoạt động")}<button id="copy">${icon("copy")} Sao chép ID</button></div><code>${esc(id)}</code>
    <dl>${facts.map(([k,v])=>`<div><dt>${k}</dt><dd>${esc(v)}</dd></div>`).join("")}</dl>
    <nav class="quick">
      <a href="#orders?playerId=${id}">Đơn nạp</a>
      <a href="#wallets?playerId=${id}">Sổ Gem</a>
      <a href="#market?playerId=${id}">Lô hàng</a>
      <a href="#trades?playerId=${id}">Đổi thẻ</a>
      <a href="#history?target=${id}">Lịch sử xử lý</a>
      <a href="#cases?search=${id}">Hồ sơ vi phạm</a>
    </nav>
    <div class="actions">${self?"Tài khoản của bạn":`${admin?"":`<button id="sessions-open">Quản lý phiên</button><button data-write id="lock" class="${r.isSuspended?"":"danger"}">${r.isSuspended?"Mở khóa":"Khóa tài khoản"}</button>`}
    ${r.isSuspended?"":`<button data-write id="role">${admin?"Gỡ quyền quản trị":"Cấp quyền quản trị"}</button>`}`}</div>
    <div class="actions"><button id="create-case" data-write>Tạo hồ sơ vi phạm</button>
      <button data-write id="visibility">${r.hidden?"Hiện xếp hạng":"Ẩn xếp hạng"}</button></div>
    <p role="status" id="feedback"></p>`;
    $("copy").onclick=async()=>{try{await navigator.clipboard.writeText(id);$("copy").textContent="Đã sao chép"}catch{$("feedback").textContent="Hãy chọn và sao chép ID thủ công."}};
    if($("sessions-open"))$("sessions-open").onclick=()=>sessions(r);
    for(const btn of node.querySelectorAll("[data-write]"))btn.onclick=()=>{
      const action=({"create-case":"new",role:"role",lock:r.isSuspended?"unsuspend":"suspend",visibility:r.hidden?"show":"hide"})[btn.id];
      decide(r,action,async result=>{
        if(seq!==detailSeq||!box.open)return;
        await reload();
        if(seq!==detailSeq||!box.open)return;
        await detail(id,me,sessions,reload);
        const message={new:"Đã tạo hồ sơ mới.",suspend:"Đã khóa tài khoản.",unsuspend:"Đã mở khóa.",role:admin?"Đã hạ quyền về người chơi.":"Đã cấp quyền quản trị.",hide:"Đã ẩn mọi xếp hạng.",show:"Đã bỏ ẩn mọi xếp hạng."};
        if($("feedback"))receipt($("feedback"),message[action],result);
      });
    };
  });
  if(node.querySelector(".error button"))node.querySelector(".error button").onclick=()=>detail(id,me,sessions,reload);
}

export {logTable,list,detail};
