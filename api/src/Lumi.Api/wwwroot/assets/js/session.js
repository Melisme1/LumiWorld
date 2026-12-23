// Phiên đăng nhập dùng chung mọi trang (và với /topup): thanh tài khoản trên menu, menu di động,
// đăng xuất. Mở trang thì kiểm tra token bằng /api/v1/auth/me. Chữ từ server đưa vào bằng textContent.
import { api, getSession, contextReady, logoutSession, setSignedOutHandler } from "./api.js?v=11";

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

const adminButtons = document.querySelectorAll("[data-admin-entry]");
const status = $("adminNotice");
const flowKey = "lumi.admin.intent";
const grant = new URLSearchParams(location.hash.slice(1));
const returning = location.pathname === "/tai-khoan/" && grant.has("challenge");
if (returning) history.replaceState(null,"",location.pathname);
function adminNotice(message) {
  if (!status) return;
  status.hidden = !message;
  status.textContent = message;
}
function showAdmin(profile) {
  for (const button of adminButtons) button.hidden = profile?.role !== "admin";
}
function callback(profile) {
  if (profile?.role !== "admin" || !profile.adminPortal) return null;
  const url = new URL(profile.adminPortal);
  const hosts = new Map([
    ["http://localhost:18120","http://127.0.0.1:18121"],
    ["http://localhost:18130","http://127.0.0.1:18131"],
    ["https://lumiworld-tanh.vercel.app","https://lumiworld-admin-tanh.vercel.app"],
    ["https://lumiworld.id.vn","https://lumiworld-admin-tanh.vercel.app"]
  ]);
  return hosts.has(location.origin) && url.href === hosts.get(location.origin)+"/admin/" ? url.href : null;
}
function nonce() {
  return btoa(String.fromCharCode(...crypto.getRandomValues(new Uint8Array(32))))
    .replaceAll("+","-").replaceAll("/","_").replaceAll("=","");
}
async function enterAdmin() {
  for (const button of adminButtons) button.disabled = true;
  try {
    const profile = await api("/api/v1/auth/me");
    showAdmin(profile);
    const target = callback(profile);
    if (!target) return adminNotice(profile.role === "admin"
      ? "Cổng quản trị đang bảo trì. Vui lòng thử lại sau." : "Tài khoản này không có quyền quản trị.");
    const state = nonce();
    sessionStorage.setItem(flowKey, JSON.stringify({state, id:getSession().sessionId, target}));
    // The admin page returns to this exact website origin; it accepts only origins the server lists.
    location.assign(target + "#" + new URLSearchParams({start:state, web:location.origin}));
  } catch { showAdmin(null); adminNotice("Chưa kiểm tra được quyền. Hãy tải lại trang để thử lại."); }
  finally { for (const button of adminButtons) button.disabled = false; }
}
for (const button of adminButtons) button.addEventListener("click",enterAdmin);
async function finishTransfer(profile) {
  const raw = sessionStorage.getItem(flowKey);
  sessionStorage.removeItem(flowKey);
  try {
    const intent = JSON.parse(raw);
    const target = callback(profile);
    if (!target || !intent || intent.target !== target || intent.state !== grant.get("state") ||
        intent.id !== getSession()?.sessionId) throw new Error();
    const {code} = await api("/api/v1/auth/admin-transfer", {method:"POST",
      body:{challenge:grant.get("challenge"),state:intent.state,callback:target}});
    location.replace(target+"#"+new URLSearchParams({code,state:intent.state}));
  } catch { adminNotice("Yêu cầu không hợp lệ hoặc đã hết hạn. Hãy bấm Vào trang quản trị để thử lại."); }
}
document.addEventListener("lumi:profile", event => showAdmin(event.detail));
document.addEventListener("lumi:forbidden", () => showAdmin(null));

let user = null;

function renderAccountBar() {
  showAdmin(user);
  const chip = $("userChip");
  const guest = $("guestActions");
  if (!chip || !guest) return;
  chip.hidden = !user;
  guest.hidden = !!user;
  $("userNameLabel").textContent = user ? user.displayName || user.username : "";
  if (!user && $("userGemPill")) $("userGemPill").textContent = "";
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
  sessionStorage.removeItem(flowKey);
  renderAccountBar();
  document.dispatchEvent(new CustomEvent("lumi:signed-out", { detail: { manual: manual === true } }));
}

export async function signOut() {
  try { await logoutSession(); }
  catch (error) {
    if (getSession()) window.alert("Chưa xác nhận được đăng xuất trên máy chủ. " + error.message);
  }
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
  setSignedOutHandler(handleSignedOut);
  await contextReady;
  wireHeader();
  if (!getSession()) {
    renderAccountBar();
    return null;
  }
  try {
    user = await api("/api/v1/auth/me");
  } catch (error) {
    user = null;
  }
  renderAccountBar();
  if (returning) await finishTransfer(user);
  else if (user && new URLSearchParams(location.search).has("admin"))
    adminNotice(user.role === "admin" ? "Chọn Vào trang quản trị để tiếp tục." : "Tài khoản này không có quyền quản trị. Bạn vẫn có thể dùng website.");
  if (user) refreshGems();
  return user;
}

/** Resolve ra thông tin /auth/me (hoặc null nếu chưa đăng nhập) sau khi trang kiểm tra phiên xong. */
export const ready = start();
export { refreshGems };
