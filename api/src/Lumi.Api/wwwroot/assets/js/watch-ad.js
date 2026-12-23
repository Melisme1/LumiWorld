// Trang /xem-quang-cao/: game mở trang này kèm vé sau dấu # (#t=<vé>), vé không đi vào log server.
// Đọc vé rồi xoá khỏi thanh địa chỉ; giữ trong sessionStorage để tải lại trang vẫn xem tiếp được.
// Đếm giờ bằng vé trên server. Người chơi tự chọn mở liên kết tài trợ ở tab khác.
// Server tự kiểm tra đủ thời gian; phần thưởng nhận trong game, trang này không cộng gì.
// Trang mở từ game, tách khỏi phiên đăng nhập web: không nạp session.js/api.js, không gửi cookie,
// không đọc hay đổi phiên web, nên đăng nhập/đăng xuất ở tab khác không ảnh hưởng lượt đang đếm.
// Chỉ nạp i18n.js (từ điển), không nạp gì liên quan đến phiên: đổi ngôn ngữ không làm gián đoạn bộ đếm.
import { t, bind } from "./i18n.js?v=30";

const $ = (id) => document.getElementById(id);
const TICKET_KEY = "lumiAdTicket";
const TICKET_RULE = /^[A-Za-z0-9_-]{20,100}$/;

const status = $("adStatus");
const startButton = $("adStart");
const skipButton = $("adSkip");
let busy = false;

// Lỗi chung (dùng chung khoá err.* với các trang khác); mã lạ thì báo như lỗi máy chủ
const GENERAL = new Set(["NETWORK", "TOO_MANY_REQUESTS", "SERVER_ERROR"]);
const failure = (code) => ({ code, get message() { return t("err." + (GENERAL.has(code) ? code : "SERVER_ERROR")); } });

/** Gọi API vé không kèm cookie hay phiên web; lỗi trả về dạng { code, message }. */
async function post(path, body) {
  let response, data;
  try {
    response = await fetch(path, {
      method: "POST", credentials: "omit", mode: "same-origin", cache: "no-store", redirect: "error",
      headers: { Accept: "application/json", "Content-Type": "application/json" },
      body: JSON.stringify(body)
    });
    data = await response.json().catch(() => null);
  } catch {
    throw failure("NETWORK");
  }
  if (response.ok && data) return data;
  const code = data?.code || (response.status === 429 ? "TOO_MANY_REQUESTS" : response.ok || response.status >= 500 ? "SERVER_ERROR" : "HTTP_" + response.status);
  throw failure(code);
}

/** Câu trạng thái theo khoá (tự đổi khi đổi ngôn ngữ). */
function setStatus(key, kind) {
  bind(status, () => t(key));
  status.classList.toggle("err", kind === "error");
  status.classList.toggle("ok", kind === "ok");
}
function showError(error) {
  bind(status, () => error.message);
  status.classList.add("err");
  status.classList.remove("ok");
}

// sessionStorage có thể bị chặn: khi đó vé chỉ giữ trong trang, tải lại thì cần mở lại từ game.
const store = {
  get() { try { return sessionStorage.getItem(TICKET_KEY); } catch { return null; } },
  set(value) { try { sessionStorage.setItem(TICKET_KEY, value); } catch { /* bộ nhớ phiên bị chặn */ } },
  // Chỉ xoá đúng vé của trang này, không xoá vé mới hơn đã được lưu.
  drop(value) { try { if (sessionStorage.getItem(TICKET_KEY) === value) sessionStorage.removeItem(TICKET_KEY); } catch { /* bộ nhớ phiên bị chặn */ } }
};
const clearHash = () => history.replaceState(null, "", location.pathname + location.search);

function readTicket() {
  const fromHash = new URLSearchParams(location.hash.slice(1)).get("t");
  if (location.hash) clearHash();
  if (fromHash && TICKET_RULE.test(fromHash)) {
    store.set(fromHash);
    return fromHash;
  }
  const saved = store.get();
  return saved && TICKET_RULE.test(saved) ? saved : null;
}

const ticket = readTicket();
let switching = false;

// Game mở link vé mới mà trình duyệt dùng lại tab này (chỉ phần # đổi): tải lại trang với vé mới trong #.
window.addEventListener("hashchange", () => {
  const next = new URLSearchParams(location.hash.slice(1)).get("t");
  if (next && TICKET_RULE.test(next) && next !== ticket) {
    switching = true;
    location.reload();
    return;
  }
  if (location.hash) clearHash();
});

// Lỗi vé: thông báo theo mã server (khoá ad.err.<MÃ>), không cho bấm tiếp
const TICKET_ERRORS = new Set(["AD_TICKET_NOT_FOUND", "AD_TICKET_EXPIRED", "AD_TICKET_USED", "ADS_DISABLED", "GAME_SESSION_REPLACED"]);

function failTicket(error) {
  if (switching) return;
  setStatus("ad.err." + error.code, "error");
  startButton.hidden = skipButton.hidden = true;
  if (error.code !== "ADS_DISABLED") store.drop(ticket);
}

function showDone() {
  if (switching) return;
  store.drop(ticket);
  startButton.hidden = skipButton.hidden = true;
  $("adSponsor").hidden = true;
  $("adProgress").hidden = false;
  bind($("adCountdown"), () => t("ad.done_badge"));
  setBar(1);
  setStatus("ad.done", "ok");
}

function setBar(fraction) {
  const pct = Math.round(Math.min(1, Math.max(0, fraction)) * 100);
  $("adBarFill").style.width = pct + "%";
  $("adBar").setAttribute("aria-valuenow", String(pct));
}

const wait = (ms) => new Promise((resolve) => setTimeout(resolve, ms));

/** Báo xem xong; server từ chối khi chưa đủ giờ (đồng hồ máy lệch) thì chờ thêm rồi thử lại vài lần. */
async function complete() {
  for (let attempt = 0; attempt < 4; attempt++) {
    try {
      await post("/api/v1/ads/tickets/complete", { ticket });
      showDone();
      return;
    } catch (error) {
      if (switching) return;
      if (error.code === "AD_NOT_FINISHED") {
        setStatus("ad.almost", null);
        await wait(3000);
        continue;
      }
      if (error.code === "TOO_MANY_REQUESTS") {
        setStatus("ad.busy", null);
        await wait(20000);
        continue;
      }
      if (TICKET_ERRORS.has(error.code)) { failTicket(error); return; }
      showError(error);
      await wait(3000);
    }
  }
  setStatus("ad.report_failed", "error");
}

function countdown(total, remaining) {
  $("adProgress").hidden = false;
  return new Promise((resolve) => {
    const end = Date.now() + remaining * 1000;
    const tick = () => {
      const left = Math.max(0, Math.ceil((end - Date.now()) / 1000));
      bind($("adCountdown"), null);
      $("adCountdown").textContent = left + "s";
      setBar((total - left) / total);
      if (left <= 0) resolve();
      else setTimeout(tick, 250);
    };
    tick();
  });
}

// Reserve the tab inside the user's click. The API supplies the actual URL after validating the ticket.
function openSponsorTab() {
  const tab = window.open("about:blank", "_blank");
  if (tab) {
    tab.opener = null;
    tab.document.title = t("ad.tab_title");
    tab.document.body.textContent = t("ad.tab_loading");
    const meta = tab.document.createElement("meta");
    meta.name = "referrer";
    meta.content = "no-referrer";
    tab.document.head.append(meta);
  }
  return tab;
}

async function start(withSponsor) {
  if (busy || !ticket) return;
  busy = true;
  startButton.disabled = skipButton.disabled = true;
  let tab;
  try {
    if (withSponsor) tab = openSponsorTab();
    setStatus("ad.confirming", null);
    const info = await post("/api/v1/ads/tickets/start", { ticket });
    if (info.status === "Completed") { showDone(); return; }

    startButton.hidden = skipButton.hidden = true;
    if (withSponsor && info.adUrl && /^https:\/\//i.test(info.adUrl)) {
      const sponsor = $("adSponsor");
      sponsor.href = info.adUrl;
      sponsor.hidden = false;
      if (tab && !tab.closed) {
        const link = tab.document.createElement("a");
        link.href = info.adUrl;
        link.rel = "sponsored noopener noreferrer";
        link.textContent = t("ad.open");
        tab.document.body.replaceChildren(link);
        link.click();
        tab = null;
        setStatus("ad.keep_open_watching", null);
      } else {
        setStatus("ad.tab_blocked", null);
      }
    } else {
      tab?.close();
      tab = null;
      $("adPromo").hidden = !withSponsor;
      setStatus(withSponsor ? "ad.no_ad" : "ad.keep_open", null);
    }
    await countdown(info.watchSeconds, info.remainingSeconds);
    setStatus("ad.reporting", null);
    await complete();
  } catch (error) {
    if (TICKET_ERRORS.has(error.code)) failTicket(error);
    else {
      showError(error);
      startButton.disabled = skipButton.disabled = false;
      startButton.hidden = skipButton.hidden = false;
    }
  } finally {
    tab?.close();
    busy = false;
  }
}

if (!ticket) {
  setStatus("ad.open_from_game", "error");
} else {
  setStatus("ad.ready", null);
  startButton.hidden = skipButton.hidden = false;
  startButton.addEventListener("click", () => start(true));
  skipButton.addEventListener("click", () => start(false));
}
