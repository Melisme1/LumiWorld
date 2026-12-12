// Trang /xep-hang/: 2 bảng Harmony và Thành tựu (top 50 công khai). Đã đăng nhập thì hiện thêm hạng của mình.
import { api } from "./api.js?v=11";
import { ready } from "./session.js?v=11";

const $ = (id) => document.getElementById(id);
const number = new Intl.NumberFormat("vi-VN");

const BOARDS = {
  harmony: { title: "Harmony", score: "Điểm Harmony", unit: "điểm Harmony" },
  achievements: { title: "Thành tựu", score: "Số thành tựu", unit: "thành tựu" }
};

let current = "harmony";
let me = null;          // /auth/me, null nếu là khách
let requestId = 0;      // bỏ kết quả cũ khi người dùng đổi tab nhanh

function cell(text, className) {
  const td = document.createElement("td");
  td.textContent = text;
  if (className) td.className = className;
  return td;
}

function renderRows(items) {
  const rows = $("boardRows");
  rows.replaceChildren();
  if (!items.length) {
    const tr = document.createElement("tr");
    const td = cell("Chưa có người chơi nào trên bảng này.", "muted");
    td.colSpan = 3;
    tr.append(td);
    rows.append(tr);
    return;
  }
  // Trên web, đánh số theo thứ tự server đã sắp xếp, kể cả khi bằng điểm.
  for (const [index, item] of items.entries()) {
    const tr = document.createElement("tr");
    const position = index + 1;
    const isMe = item.isMe === true;
    if (isMe) tr.className = "row-me";
    const rank = cell("#" + position, "num rank");
    if (position <= 3) rank.classList.add("top-" + position);
    tr.append(rank, cell(item.displayName + (isMe ? " (bạn)" : "")), cell(number.format(item.score), "num"));
    rows.append(tr);
  }
}

function renderMine(board) {
  const box = $("myRank");
  $("guestHint").hidden = !!me;
  if (!me) {
    box.hidden = true;
    return;
  }
  box.hidden = false;
  if (!board) {
    box.textContent = "Chưa tải được hạng của bạn.";
    return;
  }
  if (!board.me) {
    box.textContent = `Bạn chưa có ${BOARDS[current].unit} trên bảng này. Chơi tiếp để ghi tên nhé!`;
    return;
  }
  const position = board.items.findIndex(item => item.isMe) + 1;
  const place = position ? "#" + number.format(position) : "Ngoài top 50";
  box.textContent = `Hạng của bạn: ${place} · ${number.format(board.me.score)} ${BOARDS[current].unit}`;
}

async function load(board) {
  current = board;
  const id = ++requestId;
  const info = BOARDS[board];
  for (const tab of document.querySelectorAll("[data-board]")) {
    const active = tab.dataset.board === board;
    tab.classList.toggle("active", active);
    tab.setAttribute("aria-selected", String(active));
    tab.tabIndex = active ? 0 : -1;
  }
  $("scoreHeader").textContent = info.score;
  $("boardCaption").textContent = "Bảng xếp hạng " + info.title;
  $("boardStatus").hidden = false;
  $("boardStatus").textContent = "Đang tải bảng xếp hạng...";

  try {
    const personal = me ? await api(`/api/v1/leaderboards/${board}?limit=50`).catch(() => null) : null;
    const result = personal ?? await api(`/api/v1/leaderboards/${board}/public`, { auth: false });
    if (id !== requestId) return;
    renderRows(result.items);
    renderMine(personal);
    $("boardStatus").hidden = true;
  } catch (error) {
    if (id !== requestId) return;
    $("boardStatus").textContent = error.message;
  }
}

const tabs = [...document.querySelectorAll("[data-board]")];
for (const tab of tabs) {
  tab.addEventListener("click", () => load(tab.dataset.board));
  tab.addEventListener("keydown", (event) => {
    if (event.key !== "ArrowRight" && event.key !== "ArrowLeft") return;
    const next = tabs[(tabs.indexOf(tab) + 1) % tabs.length];
    load(next.dataset.board);
    next.focus();
  });
}
document.addEventListener("lumi:signed-out", () => { me = null; load(current); });

ready.then((user) => {
  me = user;
  load(current);
});
