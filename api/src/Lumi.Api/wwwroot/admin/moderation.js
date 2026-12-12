import {$,api,esc,shortDate,url,block,pill,avatar,empty,num,stats,today} from "./shared.js?v=15";

const stateNames={new:"Mới",review:"Đang xem xét",resolved:"Đã xử lý",dismissed:"Bác bỏ"};
const titles={suspend:"Khóa tài khoản",unsuspend:"Mở khóa",hide:"Ẩn xếp hạng",show:"Hiện xếp hạng",
  new:"Tạo hồ sơ vi phạm",review:"Bắt đầu xem xét",resolved:"Đánh dấu đã xử lý",dismissed:"Bác bỏ vi phạm"};
const effects={
  suspend:"Thu hồi mọi phiên ngay. Có thể mở khóa sớm. Người chơi phải đăng nhập lại.",
  unsuspend:"Cho phép đăng nhập lại. Các phiên cũ vẫn hết hiệu lực. Có thể khóa lại khi cần.",
  hide:"Ẩn tài khoản trên tất cả bảng xếp hạng. Không khóa tài khoản. Có thể hiện lại.",
  show:"Bỏ ẩn trên tất cả bảng. Tài khoản bị khóa hoặc chưa có điểm vẫn không xuất hiện. Có thể ẩn lại.",
  new:"Hồ sơ sẽ được lưu vào nhật ký. Chưa áp dụng hình thức xử lý. Có thể bác bỏ sau bước xem xét.",
  review:"Chuyển hồ sơ sang bước xem xét. Tiếp theo cần xử lý hoặc bác bỏ.",
  resolved:"Đóng hồ sơ và lưu quyết định. Không tự động khóa tài khoản. Không thể mở lại hồ sơ.",
  dismissed:"Đóng hồ sơ dưới dạng bác bỏ. Các hành động đã thực hiện vẫn giữ nguyên. Không thể mở lại hồ sơ."
};
export function receipt(node,message,result){
  node.textContent=message+" ";
  const a=document.createElement("a");
  a.href=url("history",{requestId:result.requestId});
  a.textContent="Xem nhật ký";
  node.append(a);
}
const modal=$("decision");
let sending=false;
modal.oncancel=e=>{if(sending)e.preventDefault()};
modal.onclose=()=>{modal.replaceChildren()};
export function decide(player,operation,done,item=null){
  const role=operation==="role", promote=player.role==="player", lock=operation==="suspend";
  const title=role?(promote?"Cấp quyền quản trị":"Gỡ quyền quản trị"):titles[operation];
  const impact=role?(promote?
    "Người chơi → Quản trị viên. Thu hồi phiên web cũ. Cần đăng nhập web lại và có OTP riêng mới vào được quản trị. Game và launcher vẫn hoạt động. Có thể gỡ quyền.":
    "Quản trị viên → Người chơi. Thu hồi ngay phiên quản trị. Phiên người chơi vẫn hoạt động. Có thể cấp lại quyền."):effects[operation];
  const visibility=["hide","show"].includes(operation);
  const endpoint=visibility?"leaderboard":Object.hasOwn(stateNames,operation)?"cases"+(item?"/"+item.id:""):operation;
  modal.innerHTML=`<header><h2 id="decision-title">${title}</h2></header>
    <div class="identity-box">${avatar(player.username)}<div><b>${esc(player.username)}</b><small>${esc(player.playerId)}</small></div></div>
    ${item?`<p class="case-note">Hồ sơ #${item.id.slice(0,8)} · ${esc(item.reason)}</p>`:""}
    <p class="impact">${impact}</p>
    <form autocomplete="off">
      ${lock?`<label>Thời hạn<select id="duration"><option value="60">1 giờ</option><option value="1440">1 ngày</option><option value="10080">7 ngày</option><option value="custom">Chọn thời điểm</option><option value="forever">Vô thời hạn</option></select></label>
        <label hidden id="until-field">Đến ngày giờ (UTC+7)<input type="datetime-local" id="until"></label>`:""}
      ${lock||operation==="unsuspend"?`<label>Nhóm lý do<select id="category"><option value="">Lý do khác</option><option>Gian lận</option><option>Quấy rối</option><option>Vi phạm điều khoản</option><option>Hỗ trợ tài khoản</option><option>Điều chỉnh quyết định</option></select></label>`:""}
      ${operation==="resolved"?'<label>Liên kết thao tác đã thực hiện (nếu có)<input id="action-id" inputmode="numeric" pattern="[1-9][0-9]{0,18}" placeholder="Mã dòng nhật ký của tài khoản này"></label>':""}
      <label>${item?"Lý do quyết định":"Lý do xử lý"}<textarea id="reason" required rows="3" maxlength="200" placeholder="Ghi rõ căn cứ, không nhập mật khẩu hoặc mã xác minh"></textarea></label>
      <small id="length"></small>
      ${role?`<label>Nhập chính xác tên tài khoản <b>${esc(player.username)}</b><input required id="confirm-user" maxlength="32" autocapitalize="off"></label>
        <label id="proof-field" hidden>Mã OTP mới hoặc mã khôi phục<input id="proof" type="password" autocomplete="one-time-code" maxlength="32"></label>
        <small>Máy chủ yêu cầu mã mới nếu đã quá 5 phút từ lần xác minh gần nhất.</small>`:""}
      <p id="decision-error" role="alert" class="error"></p>
      <div class="form-actions"><button type="button" id="cancel-decision">Hủy</button>
      <button id="confirm-decision" type="submit" data-write class="${lock||role?"danger":"primary"}">${title}</button></div>
    </form>`;
  const form=modal.querySelector("form"),error=$("decision-error"),submit=$("confirm-decision");
  const reason=()=>($("category")?.value?$("category").value+" · ":"")+$("reason").value.trim();
  function count(){
    $("length").textContent=reason().length+" / 200 ký tự, bao gồm nhóm lý do";
    $("reason").setCustomValidity(reason().length>200?"Rút ngắn lý do còn tối đa 200 ký tự.":"");
  }
  form.oninput=count;count();
  if(lock)$("duration").onchange=()=>{$("until").required=$("duration").value==="custom";$("until-field").hidden=!$("until").required};
  $("cancel-decision").onclick=()=>modal.close();
  form.onsubmit=async e=>{
    e.preventDefault();
    if(sending)return;
    const body={version:player.version,reason:reason()};
    if(!$("reason").value.trim())return error.textContent="Hãy ghi rõ lý do.";
    if(role){
      body.role=promote?"admin":"player";
      body.confirmUsername=$("confirm-user").value;
      if(body.confirmUsername!==player.username)return error.textContent="Tên xác nhận chưa khớp với tài khoản.";
    }
    if(lock){
      const duration=$("duration").value;
      if(duration!=="forever"){
        const until=duration==="custom"?Date.parse($("until").value+"+07:00"):Date.now()+Number(duration)*60000;
        if(!(until>Date.now()))return error.textContent="Chọn thời điểm trong tương lai.";
        body.until=new Date(until).toISOString();
      }
    }
    if(visibility)body.hidden=operation==="hide";
    if(Object.hasOwn(stateNames,operation))Object.assign(body,{status:operation,revision:item?.revision,actionId:$("action-id")?.value||null});
    sending=true;
    error.textContent="";
    $("cancel-decision").disabled=submit.disabled=true;
    try{
      if(role&&!$("proof-field").hidden){
        const proof=$("proof").value.trim();$("proof").value="";
        await api("/api/v1/admin/verify",{method:"POST",body:{proof}});
      }
      const result=await api("/api/v1/admin/players/"+player.playerId+"/"+endpoint,{method:"POST",body});
      if(!form.isConnected||!modal.open)return;
      modal.close();
      await done(result);
    }catch(err){
      if(!form.isConnected)return;
      error.textContent=err.message;
      if(err.code==="STEP_UP"&&role){
        $("proof-field").hidden=false;$("proof").required=true;$("proof").focus();
      }
      if(err.status===409||!err.status||err.status>=500){
        error.textContent+=" Hãy kiểm tra lại dữ liệu trước khi xác nhận lần nữa.";
        submit.hidden=true;
        $("cancel-decision").textContent="Tải lại dữ liệu";
        $("cancel-decision").onclick=()=>{modal.close();$("refresh").click()};
      }
    }finally{
      sending=false;
      if(form.isConnected){$("cancel-decision").disabled=submit.disabled=false;if(role)$("proof").value=""}
    }
  };
  modal.showModal();$("reason").focus();
}

export async function cases(params,open){
  const search=(params.get("search")||"").slice(0,64);
  const page=Math.max(1,Math.min(1000000,parseInt(params.get("page"))||1));
  const status=params.get("status")||"";
  $("view").innerHTML=`<div class="card"><form id="case-filter" class="filters">
    <input type="search" aria-label="Tài khoản hoặc mã hồ sơ" placeholder="Tài khoản, ID hoặc mã hồ sơ" name="search" maxlength="64" value="${esc(search)}">
    <select aria-label="Trạng thái" name="status"><option value="">Mọi trạng thái</option>${Object.entries(stateNames).map(([key,label])=>`<option value="${key}" ${status===key?"selected":""}>${label}</option>`).join("")}</select>
    <button class="primary">Tìm kiếm</button><a href="#cases">Đặt lại</a><a href="#players">Tạo từ tài khoản</a>
  </form><div id="case-feedback" role="status"></div><div id="records"></div></div>`;
  const form=$("case-filter");
  function go(n){
    const q=new URLSearchParams(new FormData(form));q.set("page",n);
    location.hash=url("cases",q);
  }
  form.onsubmit=e=>{e.preventDefault();go(1)};
  form.onchange=e=>{if(e.target.tagName==="SELECT")go(1)};
  await block($("records"),()=>api("/api/v1/admin/players/cases?"+new URLSearchParams({page,status,search})),({items,total})=>{
    $("records").innerHTML=(items.length?items.map((c,i)=>`<article class="case-row">
      <div class="row"><button class="person" data-player="${i}">${avatar(c.username)}${esc(c.username)}</button>
      ${pill(stateNames[c.status],({new:"amber",review:"purple",dismissed:"gray"})[c.status])}</div>
      <small>${esc(c.id)} · ${esc(c.author)} tạo lúc ${shortDate(c.openedAt)}</small>
      <p>${esc(c.reason)}</p>${c.decision?`<p><b>Quyết định</b> · ${esc(c.decision)}</p>`:""}
      <div class="actions"><small>${esc(c.reviewer)} · ${shortDate(c.updatedAt)}</small>
      <a href="${url("history",{target:c.playerId})}">Lịch sử xử lý</a>
      ${c.actionId?`<a href="#history?logId=${c.actionId}">Thao tác #${c.actionId}</a>`:""}
      ${(c.status==="new"?["review"]:c.status==="review"?["resolved","dismissed"]:[]).map(s=>`<button data-write data-case="${i}" data-state="${s}">${titles[s]}</button>`).join("")}</div>
    </article>`).join(""):empty("Chưa có hồ sơ phù hợp. Tạo hồ sơ từ chi tiết tài khoản."))+
    `<div class="pager"><span>${num(total)} hồ sơ</span><button id="prev" ${page===1?"disabled":""}>Trước</button>Trang ${page}<button id="next" ${page*20>=total?"disabled":""}>Sau</button></div>`;
    $("prev").onclick=()=>go(page-1);$("next").onclick=()=>go(page+1);
    for(const btn of form.parentNode.querySelectorAll("[data-player]"))btn.onclick=()=>open(items[btn.dataset.player].playerId);
    for(const btn of form.parentNode.querySelectorAll("[data-case]")){
      const item=items[btn.dataset.case];
      btn.onclick=()=>decide(item,btn.dataset.state,async result=>{
        if(!form.isConnected)return;
        await cases(params,open);
        if($("case-feedback"))receipt($("case-feedback"),item.username+" · "+stateNames[result.status],result);
      },item);
    }
  });
}
