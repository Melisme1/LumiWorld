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

function renderRows(items, mine) {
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
  for (const item of items) {
    const tr = document.createElement("tr");
    // Bảng công khai không có id: nhận ra dòng của mình qua hạng + tên + điểm
    const isMe = mine && mine.rank === item.rank && mine.displayName === item.displayName && mine.score === item.score;
    if (isMe) tr.className = "row-me";
    const rank = cell("#" + item.rank, "num rank");
    if (item.rank <= 3) rank.classList.add("top-" + item.rank);
    tr.append(rank, cell(item.displayName + (isMe ? " (bạn)" : "")), cell(number.format(item.score), "num"));
    rows.append(tr);
  }
}

function renderMine(mine) {
  const box = $("myRank");
  $("guestHint").hidden = !!me;
  if (!me) {
    box.hidden = true;
    return;
  }
  box.hidden = false;
  box.textContent = mine
    ? `Hạng của bạn: #${number.format(mine.rank)} · ${number.format(mine.score)} ${BOARDS[current].unit}`
    : `Bạn chưa có ${BOARDS[current].unit} trên bảng này. Chơi tiếp để ghi tên nhé!`;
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
    const [publicBoard, personal] = await Promise.all([
      api(`/api/v1/leaderboards/${board}/public`, { auth: false }),
      me ? api(`/api/v1/leaderboards/${board}?limit=1`).catch(() => null) : Promise.resolve(null)
    ]);
    if (id !== requestId) return;
    const mine = personal ? personal.me : null;
    renderRows(publicBoard.items, mine);
    renderMine(mine);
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
