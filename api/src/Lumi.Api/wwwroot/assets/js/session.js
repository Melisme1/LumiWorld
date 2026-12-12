// Phiên đăng nhập dùng chung mọi trang (và với /topup): thanh tài khoản trên menu, menu di động,
// đăng xuất. Mở trang thì kiểm tra token bằng /api/v1/auth/me. Chữ từ server đưa vào bằng textContent.
import { api, getToken, clearToken, setSignedOutHandler } from "./api.js?v=6";

const $ = (id) => document.getElementById(id);
const gemFormat = new Intl.NumberFormat("vi-VN");

/** Chỉ nhận đường dẫn nội bộ ("/..."), không nhận "//host" hay "/\host" (trình duyệt hiểu là trang khác). */
export function safeNext(raw, fallback = "/") {
  if (typeof raw !== "string" || raw.length > 512) return fallback;
  if (!raw.startsWith("/") || raw.startsWith("//") || raw.startsWith("/\\")) return fallback;
  if (/[\u0000-\u001f\\]/.test(raw)) return fallback;
  if (raw.startsWith("/dang-nhap")) return fallback;
  return raw;
}

export function currentPath() {
  return location.pathname + location.search + location.hash;
}

export function loginUrl(next = currentPath(), tab) {
  const params = new URLSearchParams();
  if (tab) params.set("tab", tab);
  const safe = safeNext(next, "");
  if (safe && safe !== "/") params.set("next", safe);
  const query = params.toString();
  return "/dang-nhap/" + (query ? "?" + query : "");
}

let user = null;

function renderAccountBar() {
  const chip = $("userChip");
  const guest = $("guestActions");
  if (!chip || !guest) return;
  chip.hidden = !user;
  guest.hidden = !!user;
  if (user) $("userNameLabel").textContent = user.displayName || user.username;
}

async function refreshGems() {
  const pill = $("userGemPill");
  if (!pill || !user) return;
  try {
    const gems = await api("/api/v1/gems/me");
    pill.textContent = "💎 " + gemFormat.format(gems.balance);
    pill.setAttribute("aria-label", gemFormat.format(gems.balance) + " Gem");
  } catch {
    pill.textContent = "💎 --";
  }
}

/** manual = người dùng tự bấm đăng xuất; false = phiên hết hạn / bị thu hồi (api.js báo 401). */
function handleSignedOut(manual) {
  user = null;
  renderAccountBar();
  document.dispatchEvent(new CustomEvent("lumi:signed-out", { detail: { manual: manual === true } }));
}

/** Đăng xuất phía server (thu hồi mọi token game của tài khoản) rồi xoá phiên trên trình duyệt. */
export async function signOut() {
  try {
    if (getToken()) await api("/api/v1/auth/logout", { method: "POST" });
  } catch {
    // Mạng lỗi hoặc token đã hết hạn: vẫn xoá phiên phía trình duyệt
  }
  clearToken();
  handleSignedOut(true);
}

function wireHeader() {
  // Nút Đăng nhập/Đăng ký trên menu: quay lại đúng trang đang xem sau khi xong
  for (const link of document.querySelectorAll("[data-auth-link]")) {
    link.href = loginUrl(currentPath(), link.dataset.authLink === "register" ? "dang-ky" : undefined);
  }

  const logout = $("logoutBtn");
  if (logout) {
    logout.addEventListener("click", async () => {
      logout.disabled = true;
      await signOut();
      logout.disabled = false;
    });
  }

  const toggle = $("navToggle");
  const nav = $("mainNav");
  if (toggle && nav) {
    toggle.addEventListener("click", () => {
      const open = nav.classList.toggle("open");
      toggle.setAttribute("aria-expanded", String(open));
    });
    document.addEventListener("keydown", (event) => {
      if (event.key === "Escape" && nav.classList.contains("open")) {
        nav.classList.remove("open");
        toggle.setAttribute("aria-expanded", "false");
        toggle.focus();
      }
    });
  }

  // Đánh dấu mục menu của trang hiện tại
  for (const link of document.querySelectorAll(".nav-links a")) {
    const target = new URL(link.href, location.href);
    if (!target.hash && target.pathname !== "/" && location.pathname.startsWith(target.pathname)) {
      link.setAttribute("aria-current", "page");
    }
  }

  // Quay lại tab (ví dụ sau khi nạp Gem ở /topup): cập nhật số Gem
  document.addEventListener("visibilitychange", () => {
    if (document.visibilityState === "visible" && user) refreshGems();
  });
}

async function start() {
  setSignedOutHandler(() => handleSignedOut(false));
  wireHeader();
  if (!getToken()) {
    renderAccountBar();
    return null;
  }
  try {
    user = await api("/api/v1/auth/me");
  } catch (error) {
    // 401: api.js đã xoá token. Lỗi mạng: giữ token, chỉ chưa hiện được tài khoản
    if (error.status === 401 || error.code === "ACCOUNT_SUSPENDED") clearToken();
    user = null;
  }
  renderAccountBar();
  if (user) refreshGems();
  return user;
}

/** Resolve ra thông tin /auth/me (hoặc null nếu chưa đăng nhập) sau khi trang kiểm tra phiên xong. */
export const ready = start();
export { refreshGems };
