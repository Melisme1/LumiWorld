// Trang /xep-hang/: 2 bảng Harmony và Thành tựu (top 50 công khai). Đã đăng nhập thì hiện thêm hạng của mình.
import { api } from "./api.js?v=30";
import { ready } from "./session.js?v=30";
import { t, bind, say, fmt, onLang } from "./i18n.js?v=30";

const $ = (id) => document.getElementById(id);

// Khoá từ điển: rank.<bảng>.title / .score / .unit
const board = (name, part) => t("rank." + name + "." + part);
let lastItems = null, lastPersonal;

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
  lastItems = items;
  const rows = $("boardRows");
  rows.replaceChildren();
  if (!items.length) {
    const tr = document.createElement("tr");
    const td = cell(t("rank.empty"), "muted");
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
    tr.append(rank, cell(item.displayName + (isMe ? " " + t("rank.you") : "")), cell(fmt.num(item.score), "num"));
    rows.append(tr);
  }
}

function renderMine(personal) {
  lastPersonal = personal;
  const box = $("myRank");
  $("guestHint").hidden = !!me;
  if (!me) {
    box.hidden = true;
    return;
  }
  box.hidden = false;
  if (!personal) {
    box.textContent = t("rank.mine_failed");
    return;
  }
  if (!personal.me) {
    box.textContent = t("rank.mine_none", { unit: board(current, "unit") });
    return;
  }
  const position = personal.items.findIndex(item => item.isMe) + 1;
  const place = position ? "#" + fmt.num(position) : t("rank.outside");
  box.textContent = t("rank.mine", { place, score: fmt.num(personal.me.score), unit: board(current, "unit") });
}

function renderHeads() {
  $("scoreHeader").textContent = board(current, "score");
  $("boardCaption").textContent = t("rank.caption", { title: board(current, "title") });
}

async function load(name) {
  current = name;
  const id = ++requestId;
  for (const tab of document.querySelectorAll("[data-board]")) {
    const active = tab.dataset.board === name;
    tab.classList.toggle("active", active);
    tab.setAttribute("aria-selected", String(active));
    tab.tabIndex = active ? 0 : -1;
  }
  renderHeads();
  lastItems = null;
  $("boardStatus").hidden = false;
  say($("boardStatus"), "rank.loading");

  try {
    const personal = me ? await api(`/api/v1/leaderboards/${name}?limit=50`).catch(() => null) : null;
    const result = personal ?? await api(`/api/v1/leaderboards/${name}/public`, { auth: false });
    if (id !== requestId) return;
    renderRows(result.items);
    renderMine(personal);
    $("boardStatus").hidden = true;
  } catch (error) {
    if (id !== requestId) return;
    bind($("boardStatus"), () => error.message);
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

onLang(() => {
  renderHeads();
  if (lastItems) { renderRows(lastItems); renderMine(lastPersonal); }
});

renderHeads(); // nhãn bảng đúng ngôn ngữ ngay, không chờ xác minh phiên
ready.then((user) => {
  me = user;
  load(current);
});
