// Trang /xem-quang-cao/: game mở trang này kèm vé sau dấu # (#t=<vé>), vé không đi vào log server.
// Đọc vé rồi xoá khỏi thanh địa chỉ; giữ trong sessionStorage để tải lại trang vẫn xem tiếp được.
// Bấm "Mở quảng cáo" → server ghi lúc bắt đầu, mở quảng cáo ở tab mới, đếm ngược → báo server xem xong.
// Server tự kiểm tra đủ thời gian; phần thưởng nhận trong game, trang này không cộng gì.
import "./session.js?v=11";
import { api } from "./api.js?v=11";

const $ = (id) => document.getElementById(id);
const TICKET_KEY = "lumiAdTicket";
const TICKET_RULE = /^[A-Za-z0-9_-]{20,100}$/;

const status = $("adStatus");
const startButton = $("adStart");
let busy = false;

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
  startButton.hidden = true;
  if (error.code !== "ADS_DISABLED") sessionStorage.removeItem(TICKET_KEY);
}

function showDone() {
  sessionStorage.removeItem(TICKET_KEY);
  startButton.hidden = true;
  $("adReopen").hidden = true;
  $("adProgress").hidden = false;
  $("adCountdown").textContent = "Hoàn tất ✓";
  setBar(1);
  setStatus("Đã xem đủ thời gian! Quay lại LumiWorld và bấm Claim Reward để tăng tốc ấp trứng.", "ok");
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

async function start() {
  if (busy || !ticket) return;
  busy = true;
  startButton.disabled = true;

  try {
    const info = await api("/api/v1/ads/tickets/start", { method: "POST", auth: false, body: { ticket } });
    if (info.status === "Completed") { showDone(); return; }

    if (info.adUrl && /^https:\/\//i.test(info.adUrl)) {
      // Vẫn trong vài giây sau cú bấm nên trình duyệt cho mở tab; bị chặn thì người chơi bấm link dự phòng
      window.open(info.adUrl, "_blank", "noopener,noreferrer");
      const again = $("adReopen");
      again.href = info.adUrl;
      again.hidden = false;
      setStatus("Quảng cáo đã mở ở tab mới. Giữ trang này mở tới khi đếm ngược xong.", null);
    } else {
      $("adPromo").hidden = false;   // chế độ thử: chưa có link quảng cáo
      setStatus("Chế độ thử: đang chiếu giới thiệu LumiWorld. Giữ trang này mở tới khi đếm ngược xong.", null);
    }
    startButton.hidden = true;

    await countdown(info.watchSeconds, info.remainingSeconds);
    setStatus("Đang xác nhận với máy chủ...", null);
    await complete();
  } catch (error) {
    if (TICKET_ERRORS[error.code]) failTicket(error);
    else {
      setStatus(error.message, "error");
      startButton.disabled = false;
    }
  } finally {
    busy = false;
  }
}

if (!ticket) {
  setStatus(TICKET_ERRORS.AD_TICKET_NOT_FOUND, "error");
} else {
  setStatus("Bấm nút bên dưới để mở quảng cáo. Xem đủ thời gian rồi quay lại game để nhận tăng tốc.", null);
  startButton.hidden = false;
  startButton.addEventListener("click", start);
}
