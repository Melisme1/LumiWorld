import {$,fmt,shortDate,api,resetSync} from "./shared.js?v=15";
import {decide,receipt} from "./moderation.js?v=15";
import {notifyRevoked} from "/assets/js/api.js?v=15&scope=admin";
const TIME_ZONE="Asia/Ho_Chi_Minh";
function cell(text, className) {
  const td = document.createElement("td");
  td.textContent = text;
  if (className) td.className = className;
  return td;
}
function badge(text, className) {
  const span = document.createElement("span");
  span.className = "badge " + (className || "");
  span.textContent = text;
  return span;
}

function actionButton(text, onClick, className) {
  const button = document.createElement("button");
  button.textContent = text;
  if (className) button.className = className;
  button.addEventListener("click", async event=>{
    if(button.disabled)return;
    button.disabled=true;
    try{await onClick(event)}finally{button.disabled=false}
  });
  return button;
}

// The server binds each revision to the selected player's live session set.
let support = null, pending = null, submitting = false;
const dialog = $("sessions");
const date = new Intl.DateTimeFormat("vi-VN", {dateStyle:"medium", timeStyle:"medium", timeZone:TIME_ZONE});
const describe = item => ({web:"Website",admin:"Quản trị",game:"Game",launcher:"Launcher"}[item.channel]||item.channel) + " · " + item.deviceLabel.slice(0,36) + (item.deviceLabel.length>36?"…":"") + " · #" + item.id.slice(0, 6).toUpperCase();

function cancelRevoke() {
  pending = null;
  $("revoke").reset();
  $("revoke").hidden = true;
  $("session-list").hidden = false;
}

async function showSessions(player, notice = "") {
  const state = support = {player, path: "/api/v1/admin/players/" + player.playerId + "/sessions"};
  cancelRevoke();
  $("session-receipt").replaceChildren();
  $("sessions-all").disabled = true;
  $("session-title").textContent = "Phiên đăng nhập · " + player.username;
  $("session-rows").replaceChildren();
  $("sessions-note").textContent = "Đang lấy danh sách phiên…";
  if (!dialog.open) dialog.showModal();
  try {
    const result = await api(state.path);
    if (state !== support || !dialog.open) return;
    state.snapshot = result;
    for (const item of result.items) {
      const row = document.createElement("li");
      const info = document.createElement("div");
      info.textContent = describe(item);
      const time = document.createElement("small");
      const status = item.activeGame ? item.stale ? "Mất kết nối · " : "Đang chơi · " : "";
      time.textContent = status + "Hoạt động gần nhất " + date.format(new Date(item.lastSeenAt)) + " (UTC+7)";
      info.append(time);
      row.append(info, actionButton("Buộc đăng xuất", () => selectSession(state,item), "danger"));
      $("session-rows").append(row);
    }
    $("sessions-all").disabled = result.items.length === 0;
    $("sessions-note").textContent = notice + result.items.length + " phiên đang hoạt động";
  } catch (e) {
    if (state === support) $("sessions-note").textContent = notice + e.message;
  }
}

function selectSession(state, item) {
  if (!state?.snapshot || state !== support || submitting) return;
  pending = {state, item};
  $("session-list").hidden = true;
  $("revoke").hidden = false;
  $("sessions-note").textContent = "Kiểm tra tài khoản và phạm vi trước khi xác nhận.";
  $("revoke-target").textContent = state.player.username + " · " + state.player.playerId + " · " +
    (item ? describe(item) : "Tất cả " + state.snapshot.items.length + " phiên");
  $("revoke-impact").textContent = !item
    ? "Mọi phiên web, game và launcher sẽ kết thúc. Tiến trình chưa đồng bộ có thể còn trên thiết bị."
    : item.channel === "game" ? "Game sẽ ngừng đồng bộ. Tiến trình cục bộ vẫn còn trên thiết bị."
    : item.channel === "launcher" ? "Vé mở game chưa dùng sẽ hết hiệu lực. Game đang chạy vẫn mở."
    : "Chỉ kết thúc phiên web này.";
  $("revoke-impact").textContent+=" Không thể khôi phục phiên cũ. Người chơi có thể đăng nhập lại.";
  $("revoke-reason").focus();
}

$("sessions-close").onclick = () => dialog.close();
dialog.oncancel = event => { if (submitting) event.preventDefault(); };
dialog.onclose = () => { support = null; cancelRevoke(); };
$("sessions-refresh").onclick = () => showSessions(support.player);
$("sessions-all").onclick = () => selectSession(support,null);
$("revoke-cancel").onclick = () => showSessions(support.player);
$("revoke").onsubmit = async event => {
  event.preventDefault();
  if (!pending || submitting) return;
  const {state, item} = pending;
  const reason = $("revoke-reason").value.trim();
  if (!reason) { $("sessions-note").textContent = "Vui lòng nhập lý do."; return; }
  submitting = true;
  const buttons = ["sessions-close","revoke-cancel","revoke-confirm"].map($);
  buttons.forEach(b => b.disabled = true);
  try {
    const result = await api(state.path + "/revoke", {method:"POST", body:{
      scope:item ? "one" : "all", sessionId:item?.id, reason,
      password:$("revoke-pass").value, version:state.snapshot.version
    }});
    result.revoked.forEach(notifyRevoked);
    if (support === state) {
      await showSessions(state.player);
      if(dialog.open && support?.player===state.player)receipt($("session-receipt"),"Đã đăng xuất "+result.revoked.length+" phiên.",result);
    }
  } catch (e) {
    if (support !== state) return;
    if (e.status===409 || e.status===404) {
      await showSessions(state.player,e.message+" ");
      if(support?.player===state.player && support?.snapshot){
        resetSync();
        $("revoke-reason").value=reason;
      }
    }
    else $("sessions-note").textContent = e.message;
  } finally {
    $("revoke-pass").value = "";
    submitting = false;
    buttons.forEach(b => b.disabled = false);
  }
};

function askReason(action) {
  const reason = prompt(action + "\nNhập lý do xử lý (1–200 ký tự)")?.trim();
  if (!reason || reason.length > 200) return null;
  return reason;
}
let board = "harmony",boardSeq=0;

async function loadBoard() {
  const status = $("board-status");
  const selected=++boardSeq;
  $("board-rows").replaceChildren();$("hidden-rows").replaceChildren();
  status.textContent = "Đang tải…";
  try {
    const result = await api(`/api/v1/admin/leaderboards/${board}?limit=200&search=${encodeURIComponent($("hidden-search").value.trim())}`);
    if (selected!==boardSeq)return;
    renderBoard(result.items);
    renderHidden(result.hidden);
    status.textContent = `${fmt.format(result.total)} người chơi có thứ hạng` +
      (result.total > result.items.length ? ` (hiển thị nhóm dẫn đầu gồm ${result.items.length})` : "");
  } catch (error) {
    if(selected===boardSeq)status.textContent = error.message;
  }
}

function renderBoard(items) {
  const rows = $("board-rows");
  rows.replaceChildren();
  for (const entry of items) {
    const tr = document.createElement("tr");
    const actions = document.createElement("td");
    actions.className = "actions";
    actions.append(actionButton("Ẩn", () => setHidden(entry, true), "danger"));
    tr.append(
      cell("#" + fmt.format(entry.rank), "num"),
      cell(entry.username),
      cell(entry.displayName),
      cell(fmt.format(entry.score), "num"),
      cell(shortDate(entry.reachedAt)),
      actions
    );
    rows.append(tr);
  }
}

function renderHidden(items) {
  const rows = $("hidden-rows");
  rows.replaceChildren();
  $("hidden-empty").hidden = items.length > 0;
  for (const entry of items) {
    const tr = document.createElement("tr");
    const state = document.createElement("td");
    state.append(entry.isSuspended ? badge("Đã khóa", "suspended") : badge("Hoạt động"));
    const actions = document.createElement("td");
    actions.className = "actions";
    actions.append(actionButton("Hiện lại", () => setHidden(entry, false)));
    tr.append(cell(entry.username), cell(entry.displayName), cell(fmt.format(entry.score), "num"), state, actions);
    rows.append(tr);
  }
}

function setHidden(entry,hidden){
  decide(entry,hidden?"hide":"show",async result=>{
    await loadBoard();
    receipt($("board-status"),entry.username+(hidden?" đã ẩn khỏi mọi bảng.":" đã bỏ ẩn trên mọi bảng."),result);
  });
}

function wireOperations(){
  $("hidden-filter").onsubmit=e=>{e.preventDefault();loadBoard()};
  for (const button of document.querySelectorAll("[data-board]")) {
    button.addEventListener("click", () => {
      board = button.dataset.board;
      for (const other of document.querySelectorAll("[data-board]")) other.classList.toggle("active", other === button);
      loadBoard();
    });
  }

}
export {wireOperations,loadBoard,showSessions};
