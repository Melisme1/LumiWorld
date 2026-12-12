import {$,api,block,empty,esc,icon,num,pill,stamp,table,today,url} from "./shared.js?v=15";

const root="/api/v1/admin/commerce/";
const states={
  Pending:"Chờ xử lý",Paid:"Đã thanh toán",Failed:"Thất bại",Cancelled:"Đã hủy",Expired:"Hết hạn",
  Active:"Đang bán",Sold:"Đã bán",Accepted:"Đã chấp nhận",Declined:"Đã từ chối"
};
const environments={sandbox:"Sandbox",live:"Thật",unknown:"Chưa phân loại"};
const providers={vnpay:"VNPay",sepay:"SePay"};
const reasons={topup:"Nạp Gem",spend:"Tiêu Gem",achievement:"Thưởng",admin:"Điều chỉnh"};
const issues={
  missing:"Thiếu bút toán",amount:"Sai số Gem",mismatch:"Bút toán không khớp đơn",overdue:"Đơn chờ quá hạn",timestamp:"Sai thời điểm thanh toán",
  wallet_missing:"Thiếu ví",no_ledger:"Chưa đủ dữ liệu",opening:"Số dư đầu âm",chain:"Đứt quãng số dư",orphan:"Nạp thiếu mã đơn",balance:"Lệch số dư"
};
const tabs={
  orders:{title:"Đơn nạp Gem",hint:"Mã đơn, tài khoản hoặc ID",unit:"đơn",states:["Pending","Paid","Failed","Cancelled","Expired"],issues:["missing","amount","mismatch","overdue","timestamp"]},
  wallets:{title:"Đối soát ví Gem",hint:"Tài khoản hoặc ID người chơi",unit:"ví",issues:["balance","chain","orphan","wallet_missing","opening","no_ledger"]},
  market:{title:"Lô hàng",hint:"Mã lô, vật phẩm, người bán hoặc mua",unit:"lô",states:["Active","Sold","Cancelled","Expired"]},
  trades:{title:"Đổi thẻ",hint:"Mã giao dịch, mã thẻ hoặc tài khoản",unit:"giao dịch",states:["Pending","Accepted","Declined","Cancelled","Expired"]}
};
const events={"market.list":"Đăng bán","market.buy":"Mua lô hàng","market.cancel":"Hủy bán","trade.offer":"Gửi đề nghị","trade.accepted":"Chấp nhận","trade.declined":"Từ chối","trade.cancelled":"Hủy đề nghị","trade.expired":"Hết hạn"};
const date=value=>value?stamp(value,{day:"2-digit",month:"2-digit",year:"numeric",hour:"2-digit",minute:"2-digit"}):"—";
const amount=n=>n==null?"—":num(n);
const signed=n=>n==null?"—":(n>0?"+":"")+num(n);
const badge=status=>pill(states[status],["Paid","Sold","Accepted"].includes(status)?"green":["Pending","Active"].includes(status)?"amber":"gray");
const env=e=>pill(environments[e],e==="live"?"green":e==="sandbox"?"purple":"gray");
const flags=row=>row.issues.length?row.issues.map(i=>pill(issues[i],"amber")).join(" "):pill("Khớp");
const action=(row,text)=>`<button class="inspect" data-record="${row.id}">${esc(text)} ${icon("next")}</button>`;
const pair=(main,sub)=>`${esc(main)}<small>${esc(sub)}</small>`;
const facts=items=>`<dl class="facts">${items.map(([title,value])=>`<div><dt>${title}</dt><dd>${esc(value??"—")}</dd></div>`).join("")}</dl>`;
const cells=(...values)=>"<tr>"+values.map(v=>`<td>${v}</td>`).join("")+"</tr>";
const metric=(title,value,unit="")=>`<div><small>${title}</small><b>${amount(value)}</b> ${unit}</div>`;
function totals(section,d){
  const total=metric("Kết quả",d.total,tabs[section].unit);
  if(section==="orders")return total+metric("Cần kiểm tra",d.flagged)+
    [["live","Thật"],["sandbox","Sandbox"],["unknown","Chưa phân loại"]].map(([key,label])=>metric("Đã trả · "+label,d[key],"₫")).join("");
  if(section==="wallets")return total+metric("Cần kiểm tra",d.flagged)+metric("Lệch số dư",d.different);
  if(section==="market")return total+metric("Đã bán",d.sold)+metric("Giá trị đã bán",d.coins,"Coins")+metric("Phí đã ghi nhận",d.fees,"Coins")+metric("Thiếu dữ liệu phí",d.unknownFees);
  return total+metric("Đã chấp nhận",d.accepted)+metric("Đang chờ",d.pending);
}
function grid(section,items){
  if(!items.length)return empty("Không có dữ liệu phù hợp với bộ lọc.");
  const label=tabs[section].title;
  switch(section){
    case "orders":return table(["Đơn nạp · Ngày tạo","Tài khoản","Gói nạp","Kênh","Trạng thái","Đối soát","Ngày thanh toán"],items.map(r=>cells(
      action(r,r.order_code)+"<small>"+date(r.created_at)+"</small>",esc(r.username),
      pair(num(r.amount_vnd)+" ₫",num(r.gems)+" Gem"),providers[r.provider]+"<small>"+env(r.payment_environment)+"</small>",
      badge(r.status),r.issues.length?flags(r):r.status==="Paid"?pill("Khớp"):"—",date(r.paid_at))),label);
    case "wallets":return table(["Người chơi","Đầu sổ","Nạp","Thưởng","Tiêu","Khác","Theo sổ","Trong ví","Đối soát"],items.map(r=>cells(
      action(r,r.username),amount(r.opening),signed(r.topups),signed(r.rewards),signed(r.spending),signed(r.adjustments),
      amount(r.expected),amount(r.balance),flags(r))),label);
    case "market":return table(["Mặt hàng","Người bán","Người mua","Giá lô (Coins)","Phí (Coins)","Trạng thái","Ngày đăng"],items.map(r=>cells(
      action(r,r.resource_id)+"<small>Số lượng · "+num(r.amount)+"</small>",esc(r.seller),esc(r.buyer||"—"),num(r.price_coins),
      amount(r.fee),badge(r.status),date(r.created_at))),label);
    case "trades":return table(["Bên gửi","Bên nhận","Thẻ đề nghị","Thẻ yêu cầu","Trạng thái","Ngày gửi"],items.map(r=>cells(
      action(r,r.sender),esc(r.recipient),pair(r.offer_card_id,"× "+num(r.offer_count)),pair(r.request_card_id,"× "+num(r.request_count)),
      badge(r.status),date(r.created_at))),label);
  }
}

function orderDetail(r){
  const channel={"ipn":"IPN","return":"Return","return-signed":"Return có chữ ký","querydr":"QueryDR"};
  return `<div class="commerce-id"><b>${esc(r.order_code)}</b>${badge(r.status)}${env(r.payment_environment)}</div>
    ${facts([["Người chơi",r.username],["Mã gói khi tạo",r.package_id],["Giá đã chốt",num(r.amount_vnd)+" ₫"],["Gem đã chốt",num(r.gems)],
      ["Tạo đơn",date(r.created_at)],["Thanh toán",date(r.paid_at)],["Hạn thanh toán",date(r.expires_at)],["Đóng đơn",date(r.closed_at)],
      ["Nhà cung cấp",providers[r.provider]],["Mã giao dịch",r.transaction]])}
    <h3>Đối soát Gem</h3>
    <div class="evidence">${r.issues.length||r.status==="Paid"?flags(r):"Chưa có thanh toán thành công."}
    ${r.amount_mismatch?pill("Từng nhận sai số tiền","amber"):""}</div>
    ${r.ledger_id?facts([["Dòng sổ cái","#"+r.ledger_id],["Chủ bút toán",r.ledger_owner],["Loại",reasons[r.ledger_reason]],
      ["Thay đổi",signed(r.delta)+" Gem"],["Số dư sau",num(r.balance_after)+" Gem"],["Ghi sổ",date(r.ledger_at)]]):'<p class="muted">Chưa có bút toán gắn với đơn này.</p>'}
    <a href="${url("wallets",{playerId:r.player_id})}">Đối soát ví của ${esc(r.username)} ${icon("arrow")}</a>
    ${r.provider==="vnpay"?`<h3>Bằng chứng VNPay</h3>
      <small>Hệ thống lưu nguồn phản hồi gần nhất. Chưa có bằng chứng không đồng nghĩa với chưa nhận phản hồi.</small>
      ${facts([["Nguồn ghi nhận",channel[r.source]||"Chưa có bằng chứng"],["Mã phản hồi",r.response],["Mã trạng thái",r.transaction_status]])}
      <div class="evidence">${["Return","IPN","QueryDR"].map(k=>pill(k+" · "+(channel[r.source]?.startsWith(k)?"Có ghi nhận":"Chưa rõ"),channel[r.source]?.startsWith(k)?"green":"gray")).join("")}</div>`:""}`;
}
function walletDetail(r,page){
  return `<div class="commerce-id"><b>${esc(r.username)}</b>${flags(r)}</div>
    ${facts([["Đầu sổ (suy ra)",amount(r.opening)],["Biến động ròng",signed(r.net)],["Dự kiến",amount(r.expected)],["Thực tế",amount(r.balance)],
      ["Lần đứt quãng",amount(r.breaks)],["Nạp thiếu đơn",amount(r.orphaned)]])}
    <small>Đầu sổ bằng số dư sau dòng đầu tiên trừ biến động của dòng đó. Số dự kiến tính trên toàn bộ sổ, gồm nạp, thưởng, tiêu và điều chỉnh.</small>
    <h3>Sổ cái · ${num(r.entries)} dòng</h3>
    ${r.lines.length?table(["Dòng","Nghiệp vụ","Gem","Sau ghi","Thời gian"],r.lines.map(l=>cells("#"+esc(l.ledger_id),
      reasons[l.reason]+(l.order_code?`<small><a href="${esc(url("orders",{search:l.order_code}))}">${esc(l.order_code)}</a></small>`:""),
      signed(l.delta),num(l.balance_after),date(l.at))),"Sổ Gem"):'<p>Chưa có bút toán để xác định số dư đầu kỳ.</p>'}
    ${r.entries>20?pager(page,r.entries):""}`;
}
function marketDetail(r,trade){
  const items=trade?[["Người gửi",r.sender],["Người nhận",r.recipient],
    ["Thẻ đề nghị",r.offer_card_id+" × "+r.offer_count],["Thẻ yêu cầu",r.request_card_id+" × "+r.request_count],
    ["Thanh toán","Trao đổi thẻ"],["Phí","Không tính phí"]]:
    [["Người bán",r.seller],["Người mua",r.buyer],["Vật phẩm",r.resource_id],["Số lượng",num(r.amount)],
    ["Giá cả lô",num(r.price_coins)+" Coins"],["Phí thực thu",r.fee==null?r.status==="Sold"?"Chưa có dữ liệu":"—":num(r.fee)+" Coins"],
    ["Người bán nhận",r.fee==null?"—":num(r.price_coins-r.fee)+" Coins"]];
  return `<div class="commerce-id">${badge(r.status)}<code>${esc(r.id)}</code></div>
    ${facts([...items,["Tạo lúc",date(r.created_at)],["Hết hạn",date(r.expires_at)],
      ...(trade?[["Phản hồi",date(r.resolved_at)]]:[["Bán lúc",date(r.sold_at)],["Đóng lô",date(r.closed_at)]])])}
    <h3>Lịch sử ghi nhận</h3>
    ${r.history.length?r.history.map(e=>`<p class="record-line"><b>${events[e.action]}</b> · ${esc(e.username||"Hệ thống")}<small>${date(e.at)}</small></p>`).join(""):'<p class="muted">Chưa có dòng nhật ký liên kết.</p>'}`;
}
function pager(page,count){
  const pages=Math.max(1,Math.ceil(count/20));
  return `<div class="pager"><span>${num(count)} kết quả</span><button data-page="${page-1}" ${page===1?"disabled":""}>Trước</button>
    Trang ${page} / ${pages}<button data-page="${page+1}" ${page>=pages?"disabled":""}>Sau</button></div>`;
}
function inspect(section,id,page=1){
  const dialog=$("commerce-detail"),node=$("commerce-content");
  $("commerce-title").textContent=({orders:"Chi tiết đơn nạp",market:"Chi tiết lô hàng",trades:"Chi tiết đổi thẻ",wallets:"Sổ cái Gem"})[section];
  $("commerce-close").onclick=()=>dialog.close();
  dialog.onclose=()=>{node.run=null;node.replaceChildren()};
  if(!dialog.open)dialog.showModal();
  return block(node,()=>api(root+section+"/"+id+"?page="+page),data=>{
    node.innerHTML=section==="orders"?orderDetail(data):section==="wallets"?walletDetail(data,page):marketDetail(data,section==="trades");
    for(const b of node.querySelectorAll("[data-page]"))b.onclick=()=>inspect(section,id,Number(b.dataset.page));
    dialog.scrollTop=0;
  }).then(()=>{
    const retry=node.querySelector(".error button");
    if(retry)retry.onclick=()=>inspect(section,id,page);
  });
}

function select(name,label,values,q,first="Tất cả"){
  return `<label>${label}<select name="${name}">${first?`<option value="">${first}</option>`:""}${Object.entries(values).map(([key,text])=>
    `<option value="${key}" ${q.get(name)===key?"selected":""}>${text}</option>`).join("")}</select></label>`;
}
const subset=(dict,names)=>Object.fromEntries(names.map(name=>[name,dict[name]]));
export function commerce(section,params){
  const tab=tabs[section],q=new URLSearchParams(params),orders=section==="orders",wallets=section==="wallets";
  // Dashboard links use the payment day. The outstanding queue includes all open orders.
  if(orders&&q.has("kind")){
    const kind=q.get("kind");
    if(kind==="paid"){q.set("status","Paid");q.set("dateField","paid")}
    else {q.delete("from");q.delete("to");if(["missing","overdue"].includes(kind))q.set("issue",kind)}
    q.delete("kind");
  }
  const page=Math.max(1,Math.min(1000000,Number.parseInt(q.get("page"))||1));
  const player=q.get("playerId");
  const view=$("view");
  const links=orders||wallets?["orders","wallets"]:["market","trades"];
  view.innerHTML=`<section class="commerce" data-view="${section}">
    <div class="commerce-nav"><nav>${links.map(s=>`<a ${s===section?'aria-current="page"':""} href="#${s}">${tabs[s].title}</a>`).join("")}</nav>
      <span>${icon("lock")} Chỉ đọc</span></div>
    <div class="card">
    <form class="commerce-filter" id="filter">
      <label class="search">Tìm kiếm<input name="search" type="search" placeholder="${tab.hint}" maxlength="96" value="${esc(q.get("search"))}"></label>
      ${tab.states?select("status","Trạng thái",subset(states,tab.states),q):""}
      ${orders?select("provider","Nhà cung cấp",providers,q)+select("environment","Môi trường",environments,q):""}
      ${tab.issues?select("issue","Đối soát",{flagged:"Cần kiểm tra",...subset(issues,tab.issues)},q):""}
      ${orders?select("dateField","Mốc thời gian",{created:"Ngày tạo",paid:"Ngày thanh toán"},q,""):""}
      ${wallets?"":`<label>Từ ngày<input name="from" type="date" max="${today()}" value="${esc(q.get("from"))}"></label>
        <label>Đến ngày<input name="to" type="date" max="${today()}" value="${esc(q.get("to"))}"></label>`}
      <div class="actions"><button type="submit" class="primary">Áp dụng</button><a href="#${section}">Đặt lại</a></div>
    </form>
    <div class="caption">${player?`Lọc theo ID người chơi · ${esc(player)}<br>`:""}${wallets?"Toàn bộ sổ cái · Đơn vị Gem": "Giờ Việt Nam · Bỏ trống cả hai ngày để xem toàn bộ, hoặc chọn tối đa 90 ngày."}</div>
    <p class="error" id="filter-error" role="alert"></p>
    <div id="records"></div></div></section>`;
  const form=$("filter");
  function options(n){
    const data=new URLSearchParams(new FormData(form));
    for(const key of [...data.keys()])if(!data.get(key))data.delete(key);
    if(player)data.set("playerId",player);
    data.set("page",n);
    return data;
  }
  const applied=options(page);
  function go(data){
    const dest=url(section,data);
    if(location.hash===dest)$("refresh").click();else location.hash=dest;
  }
  form.onsubmit=e=>{
    e.preventDefault();
    const data=options(1),a=data.get("from"),b=data.get("to");
    if((a||b)&&(!a||!b||a>b||Date.parse(b)-Date.parse(a)>=90*86400000)){
      $("filter-error").textContent="Chọn đủ hai ngày theo thứ tự, tối đa 90 ngày.";return;
    }
    go(data);
  };
  return block($("records"),()=>api(root+section+"?"+applied),d=>{
    $("records").innerHTML=`<div class="commerce-totals">${totals(section,d)}</div>`+grid(section,d.items)+pager(page,d.total);
    const heads=$("records").querySelectorAll("th");
    for(const row of $("records").querySelectorAll("tbody tr")){
      heads.forEach((th,i)=>{row.cells[i].dataset.label=th.textContent});
    }
    for(const btn of $("records").querySelectorAll("[data-record]"))btn.onclick=()=>inspect(section,btn.dataset.record);
    for(const btn of $("records").querySelectorAll("[data-page]"))btn.onclick=()=>{
      const data=new URLSearchParams(applied);data.set("page",btn.dataset.page);go(data);
    };
  });
}
