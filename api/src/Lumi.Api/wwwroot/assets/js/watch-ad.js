// Trang /xem-quang-cao/: game mở trang này kèm vé sau dấu # (#t=<vé>), vé không đi vào log server.
// Đọc vé rồi xoá khỏi thanh địa chỉ; giữ trong sessionStorage để tải lại trang vẫn xem tiếp được.
// Đếm giờ bằng vé trên server. Người chơi tự chọn mở liên kết tài trợ ở tab khác.
// Server tự kiểm tra đủ thời gian; phần thưởng nhận trong game, trang này không cộng gì.
import "./session.js?v=12";
import { api, setReloadHold } from "./api.js?v=12";

const $ = (id) => document.getElementById(id);
const TICKET_KEY = "lumiAdTicket";
const TICKET_RULE = /^[A-Za-z0-9_-]{20,100}$/;

const status = $("adStatus");
const startButton = $("adStart");
const skipButton = $("adSkip");
let busy = false;
let done = false;
// A sign-in in another tab must not reload this page during or after the countdown.
setReloadHold(() => busy || done);

function setStatus(text, kind) {
  status.textContent = text;
  status.classList.toggle("err", kind === "error");
  status.classList.toggle("ok", kind === "ok");
}

function readTicket() {
  const hash = new URLSearchParams(location.hash.slice(1));
  const fromHash = hash.get("t");
  if (fromHash && TICKET_RULE.test(fromHash)) {
    sessionStorage.setItem(TICKET_KEY, fromHash);
    history.replaceState(null, "", location.pathname + location.search);
    return fromHash;
  }
  if (location.hash) history.replaceState(null, "", location.pathname + location.search);
  const saved = sessionStorage.getItem(TICKET_KEY);
  return saved && TICKET_RULE.test(saved) ? saved : null;
}

const ticket = readTicket();

// Lỗi vé: thông báo tiếng Việt theo mã server, không cho bấm tiếp
const TICKET_ERRORS = {
  AD_TICKET_NOT_FOUND: "Liên kết xem quảng cáo không hợp lệ. Hãy mở lại từ trong game (Creation Lab → Speed Up → Watch Ad).",
  AD_TICKET_EXPIRED: "Liên kết đã hết hạn. Hãy quay lại game và bấm xem quảng cáo lần nữa.",
  AD_TICKET_USED: "Lượt quảng cáo này đã được nhận thưởng rồi.",
  ADS_DISABLED: "Tính năng xem quảng cáo nhận thưởng đang tạm tắt. Vui lòng thử lại sau."
};

function failTicket(error) {
  const text = TICKET_ERRORS[error.code] || error.message;
  setStatus(text, "error");
  startButton.hidden = skipButton.hidden = true;
  if (error.code !== "ADS_DISABLED") sessionStorage.removeItem(TICKET_KEY);
}

function showDone() {
  done = true;
  sessionStorage.removeItem(TICKET_KEY);
  startButton.hidden = skipButton.hidden = true;
  $("adSponsor").hidden = true;
  $("adProgress").hidden = false;
  $("adCountdown").textContent = "Hoàn tất ✓";
  setBar(1);
  setStatus("Đã đủ thời gian! Quay lại LumiWorld và bấm Claim Reward để tăng tốc ấp trứng.", "ok");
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
      await api("/api/v1/ads/tickets/complete", { method: "POST", auth: false, body: { ticket } });
      showDone();
      return;
    } catch (error) {
      if (error.code === "AD_NOT_FINISHED") {
        setStatus("Gần xong rồi, chờ thêm vài giây...", null);
        await wait(3000);
        continue;
      }
      if (TICKET_ERRORS[error.code]) { failTicket(error); return; }
      setStatus(error.message, "error");
      await wait(3000);
    }
  }
  setStatus("Chưa báo được cho máy chủ. Kiểm tra mạng rồi tải lại trang này.", "error");
}

function countdown(total, remaining) {
  $("adProgress").hidden = false;
  return new Promise((resolve) => {
    const end = Date.now() + remaining * 1000;
    const tick = () => {
      const left = Math.max(0, Math.ceil((end - Date.now()) / 1000));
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
    tab.document.title = "LumiWorld · Quảng cáo";
    tab.document.body.textContent = "Đang lấy liên kết quảng cáo từ LumiWorld…";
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
    setStatus("Đang xác nhận lượt tăng tốc…", null);
    const info = await api("/api/v1/ads/tickets/start", { method: "POST", auth: false, body: { ticket } });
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
        link.textContent = "Mở quảng cáo";
        tab.document.body.replaceChildren(link);
        link.click();
        tab = null;
        setStatus("Giữ trang này mở trong khi xem quảng cáo ở tab mới.", null);
      } else {
        setStatus("Tab quảng cáo chưa mở. Bấm liên kết bên dưới để mở lại. Bộ đếm vẫn chạy.", null);
      }
    } else {
      tab?.close();
      tab = null;
      $("adPromo").hidden = !withSponsor;
      setStatus(withSponsor ? "Hiện chưa có quảng cáo. Giữ trang này mở đến khi hết giờ." :
        "Giữ trang này mở đến khi hết giờ.", null);
    }
    await countdown(info.watchSeconds, info.remainingSeconds);
    setStatus("Đang xác nhận với máy chủ...", null);
    await complete();
  } catch (error) {
    if (TICKET_ERRORS[error.code]) failTicket(error);
    else {
      setStatus(error.message, "error");
      startButton.disabled = skipButton.disabled = false;
      startButton.hidden = skipButton.hidden = false;
    }
  } finally {
    tab?.close();
    busy = false;
  }
}

if (!ticket) {
  setStatus(TICKET_ERRORS.AD_TICKET_NOT_FOUND, "error");
} else {
  setStatus("Bấm Xem quảng cáo để mở tab mới và bắt đầu đếm giờ. Giữ trang này mở đến khi có xác nhận.", null);
  startButton.hidden = skipButton.hidden = false;
  startButton.addEventListener("click", () => start(true));
  skipButton.addEventListener("click", () => start(false));
}
