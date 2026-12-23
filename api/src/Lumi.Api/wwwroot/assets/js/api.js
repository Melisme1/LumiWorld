const MESSAGES = {
  REAUTH_REQUIRED: "Mật khẩu chưa đúng. Vui lòng thử lại.",
  WEB_CONTEXT: "Phiên đã thay đổi. Vui lòng đăng nhập lại ở tab này.",
  STORAGE: "Hãy cho phép cookie và bộ nhớ phiên rồi đăng nhập bằng HTTPS.",
  USERNAME_TAKEN: "Tên tài khoản này đã có người dùng. Hãy chọn tên khác.",
  USERNAME_INVALID: "Tên tài khoản dài 3–20 ký tự, chỉ gồm chữ không dấu, số và dấu gạch dưới (_).",
  PASSWORD_TOO_SHORT: "Mật khẩu phải dài từ 8 đến 128 ký tự.",
  PASSWORD_MISMATCH: "Mật khẩu xác nhận không khớp.",
  BIRTH_YEAR_INVALID: "Vui lòng chọn năm sinh hợp lệ.",
  ADS_DISABLED: "Tính năng xem quảng cáo nhận thưởng đang tạm tắt.",
  AD_TICKET_NOT_FOUND: "Liên kết xem quảng cáo không hợp lệ.",
  AD_TICKET_EXPIRED: "Liên kết xem quảng cáo đã hết hạn.",
  AD_TICKET_USED: "Lượt quảng cáo này đã được nhận thưởng.",
  AD_NOT_STARTED: "Bạn chưa bắt đầu xem quảng cáo.",
  AD_NOT_FINISHED: "Chưa xem đủ thời gian.",
  TERMS_NOT_ACCEPTED: "Bạn cần đồng ý Điều khoản sử dụng và Chính sách bảo mật để tạo tài khoản.",
  INVALID_CREDENTIALS: "Sai tên tài khoản hoặc mật khẩu.",
  ACCOUNT_SUSPENDED: "Tài khoản này đang bị khoá. Liên hệ bộ phận hỗ trợ nếu bạn cho rằng đây là nhầm lẫn.",
  TOO_MANY_REQUESTS: "Bạn đã thử quá nhiều lần. Vui lòng chờ khoảng 1 phút rồi thử lại.",
  UNAUTHORIZED: "Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.",
  TOKEN_REVOKED: "Bạn đã được đăng xuất. Vui lòng đăng nhập lại.",
  ADMIN_TOKEN_NOT_ALLOWED: "Tài khoản quản trị không dùng được ở đây. Hãy đăng nhập bằng tài khoản người chơi.",
  BAD_REQUEST: "Dữ liệu gửi lên chưa hợp lệ. Vui lòng kiểm tra lại.",
  VALIDATION: "Dữ liệu gửi lên chưa hợp lệ. Vui lòng kiểm tra lại các ô đã nhập.",
  NOT_FOUND: "Không tìm thấy dữ liệu yêu cầu.",
  NETWORK: "Không kết nối được máy chủ LumiWorld. Kiểm tra mạng rồi thử lại.",
  SERVER_ERROR: "Máy chủ đang gặp sự cố. Vui lòng thử lại sau ít phút."
};

export function messageFor(code, status) {
  if (MESSAGES[code]) return MESSAGES[code];
  if ([502, 503, 504, 530].includes(status)) return "Máy chủ LumiWorld đang ngoại tuyến. Vui lòng thử lại sau.";
  if (status >= 500) return MESSAGES.SERVER_ERROR;
  return "Có lỗi xảy ra" + (code ? " (mã " + code + ")" : "") + ". Vui lòng thử lại.";
}

export class ApiError extends Error {
  constructor(status, code, message) {
    super(message);
    this.name = "ApiError";
    this.status = status;
    this.code = code;
  }
}


// Store only routing metadata. The credential is an HttpOnly host cookie.
// Player web: one session shared by every tab of this site (cookie selected by "web"); a tab learns it
// from /api/v1/auth/web/session. Admin: one session per tab, kept in sessionStorage and a Web Lock.
const admin = new URL(import.meta.url).searchParams.get("scope") === "admin";
const KEY = admin ? "lumi.admin.context" : "lumi.web.context";
let current = null;
let releaseLock;
let signedOut;
let channel;
try { channel = new BroadcastChannel("lumi.sessions.v1"); } catch { /* polling still works */ }

function read() {
  if (!admin) return null;
  try { return JSON.parse(sessionStorage.getItem(KEY)); } catch { return null; }
}
const WEB = "web";
function storageError() { return new ApiError(0, "STORAGE", MESSAGES.STORAGE); }
function changed() { return new ApiError(409, "WEB_CONTEXT", MESSAGES.WEB_CONTEXT); }
export function getSession() { return current; }
export function setSignedOutHandler(fn) { signedOut = fn; }
export function assertSession(session) {
  if (!admin) {
    if (!session || session !== current || session.tab !== WEB) throw changed();
    return;
  }
  const stored = read();
  if (!session || session !== current || stored?.sessionId !== session.sessionId ||
      stored?.playerId !== session.playerId || stored?.tab !== session.tab) throw changed();
}

// An opener/duplicate can inherit sessionStorage. Only one live document may use a selector.
async function claim(data) {
  if (!data?.sessionId || !data.playerId || !data.tab || !navigator.locks) throw storageError();
  return new Promise((resolve, reject) => {
    navigator.locks.request("lumi.web." + data.tab, { ifAvailable: true }, lock => {
      if (!lock) {
        sessionStorage.removeItem(KEY);
        resolve(false);
        return;
      }
      current = Object.freeze({ tab: data.tab, sessionId: data.sessionId, playerId: data.playerId, ...(admin ? {csrf:data.csrf} : {}) });
      resolve(true);
      return new Promise(release => { releaseLock = release; });
    }).catch(() => reject(storageError()));
  });
}

function release() {
  current = null;
  releaseLock?.();
  releaseLock = null;
}

function forget(session, manual = false) {
  if (!session || session !== current) return;
  if (admin && read()?.tab === session.tab) sessionStorage.removeItem(KEY);
  release();
  signedOut?.(manual);
  // The shared cookie may now hold another account signed in from a different tab.
  if (!admin && !manual) setTimeout(rejoin, 0);
}

export function notifyRevoked(id) {
  channel?.postMessage({ revoked: id });
}

// A page doing something that must not be cut off (an ad countdown) can hold the reload.
let holdReload = () => false;
export function setReloadHold(fn) { holdReload = fn; }
function reloadForSession() { if (!holdReload()) location.reload(); }

if (channel) channel.onmessage = async e => {
  if (current && e.data?.revoked === current.sessionId) verify();
  // Another tab signed in (or switched account): this tab shows that session too
  if (!admin && e.data?.login) {
    await contextReady;
    if (e.data.login !== current?.sessionId) reloadForSession();
  }
};

// Ask which shared web session the cookie holds: the session, null (signed out) or undefined (not known:
// network or server error). One request at a time.
let asking;
let unknown = false;
function lookup() {
  return asking ??= (async () => {
    try {
      const response = await fetch("/api/v1/auth/web/session", {
        headers: { Accept: "application/json", "X-Lumi-Web": "1", "X-Lumi-Tab": WEB },
        credentials: "same-origin", mode: "same-origin", cache: "no-store", redirect: "error"
      });
      if (response.status === 401 || response.status === 403) return null;
      if (!response.ok) return undefined;
      const data = await response.json();
      if (data?.tab !== WEB || typeof data.sessionId !== "string" || typeof data.playerId !== "string") return undefined;
      return Object.freeze({ tab: WEB, sessionId: data.sessionId, playerId: data.playerId });
    } catch { return undefined; } finally { asking = null; }
  })();
}
async function bootstrap() {
  const found = await lookup();
  unknown = found === undefined;
  if (found && !current) current = found;
  return !!found;
}
// A guest tab picks up a sign-in made in another tab (missed message, account switch, network back).
async function rejoin() {
  if (admin || document.hidden) return;
  await contextReady;
  if (current) return;
  const found = await lookup();
  unknown = found === undefined;
  if (found && !current) reloadForSession();
}

async function verify() {
  if (!current) return;
  try {
    const profile=await api(admin ? "/api/v1/admin/me" : "/api/v1/auth/me");
    if (!admin) document.dispatchEvent(new CustomEvent("lumi:profile",{detail:profile}));
    else document.dispatchEvent(new Event("lumi:admin-online"));
  } catch {
    if(admin) document.dispatchEvent(new Event("lumi:admin-offline"));
    document.dispatchEvent(new Event("lumi:forbidden"));
  }
}

const stored = read();
// Per-tab web context written by earlier versions is no longer used.
if (!admin) { try { sessionStorage.removeItem(KEY); } catch { /* storage blocked */ } }
export const contextReady = admin ? (stored ? claim(stored).catch(() => false) : Promise.resolve(false)) : bootstrap();
window.addEventListener("pagehide", () => {
  // Scrub sensitive DOM and invalidate outstanding requests before the page can enter bfcache.
  document.documentElement.hidden = true;
  release();
  channel?.close();
});
window.addEventListener("pageshow", e => { if (e.persisted) location.reload(); });
window.addEventListener("focus", () => { verify(); rejoin(); });
document.addEventListener("visibilitychange", () => { if (!document.hidden) { verify(); rejoin(); } });
setInterval(() => { if (!document.hidden) verify(); }, 15000);

export function clearAdminTab() {
  if (!admin) throw changed();
  sessionStorage.removeItem(KEY);
  release();
}
export async function acceptAdmin(grant) {
  if (!admin || !grant.csrf) throw changed();
  clearAdminTab();
  if (!await claim(grant)) throw changed();
  sessionStorage.setItem(KEY,JSON.stringify(current));
}
export async function webLogin(mode, body) {
  if (admin) throw changed();
  await contextReady;
  // Not known whether this browser is already signed in: do not replace a session that may be there.
  if (!current && unknown) await bootstrap();
  if (unknown) throw new ApiError(0, "NETWORK", MESSAGES.NETWORK);
  if (current) throw changed();
  const agent = navigator.userAgent;
  const browser = /Edg/.test(agent) ? "Edge" : /Firefox/.test(agent) ? "Firefox" :
    /Chrome/.test(agent) ? "Chrome" : /Safari/.test(agent) ? "Safari" : "Web";
  const platform = /Android/.test(agent) ? "Android" : /iPhone|iPad/.test(agent) ? "iOS" :
    /Windows/.test(agent) ? "Windows" : /Macintosh/.test(agent) ? "macOS" : "Web";
  const auth = await api("/api/v1/auth/web/" + mode, {
    method: "POST", auth: false, body: { ...body, deviceLabel: browser + " - " + platform }
  });
  if (current || auth?.tab !== WEB || !auth.sessionId || !auth.playerId) throw changed();
  current = Object.freeze({ tab: WEB, sessionId: auth.sessionId, playerId: auth.playerId });
  const me = await api("/api/v1/auth/me");
  if (!me || me.playerId !== auth.playerId) throw changed();
  channel?.postMessage({ login: auth.sessionId });
  return me;
}

export async function logoutSession() {
  const session = current;
  if (!session) return;
  await api(admin ? "/api/v1/admin/logout" : "/api/v1/auth/logout-current", { method: "POST" });
  notifyRevoked(session.sessionId);
  forget(session, true);
}

export function endAll(session, ids) {
  assertSession(session);
  for (const id of ids) notifyRevoked(id);
  forget(session, true);
}

export async function api(path, { method = "GET", body, auth = true, key } = {}) {
  const headers = { Accept: "application/json" };
  const session = auth ? current : null;
  if (auth) {
    assertSession(session);
    if (admin && session.csrf) headers["X-Lumi-CSRF"] = session.csrf;
    headers["X-Lumi-Tab"] = session.tab;
    headers["X-Lumi-Player"] = session.playerId;
    headers["X-Lumi-Session"] = session.sessionId;
  }
  if (auth || path.startsWith("/api/v1/auth/web/") || admin) headers["X-Lumi-Web"] = "1";
  if (body !== undefined) headers["Content-Type"] = "application/json";
  if (key) headers["Idempotency-Key"] = key;
  let response, data;
  try {
    response = await fetch(path, {
      method, headers, credentials: "same-origin", mode: "same-origin",
      cache: "no-store", redirect: "error",
      body: body === undefined ? undefined : JSON.stringify(body)
    });
    data = response.status === 204 ? null : await response.json().catch(() => null);
  } catch {
    if (auth) assertSession(session);
    throw new ApiError(0, "NETWORK", MESSAGES.NETWORK);
  }
  if (auth) assertSession(session);
  if (response.ok) {
    if (response.status !== 204 && data === null) throw new ApiError(502, "SERVER_ERROR", MESSAGES.SERVER_ERROR);
    if (auth && (path === "/api/v1/auth/me" || path === "/api/v1/admin/me") && data?.playerId !== session.playerId) {
      forget(session);
      throw changed();
    }
    return data;
  }
  let code = data?.code || "HTTP_" + response.status;
  if (data?.errors && (code === "BAD_REQUEST" || code === "HTTP_400")) code = "VALIDATION";
  if (session && (response.status === 401 || code === "ACCOUNT_SUSPENDED")) forget(session);
  if (response.status === 403) document.dispatchEvent(new Event("lumi:forbidden"));
  if (admin && code==="STEP_UP" && !path.endsWith("/role") && !path.startsWith("/api/v1/admin/config") && path !== "/api/v1/admin/verify") {
    const proof=window.prompt("Nhập mã xác minh mới để tiếp tục thao tác nhạy cảm.");
    if (proof) {
      await api("/api/v1/admin/verify",{method:"POST",body:{proof:proof.trim()}});
      assertSession(session);
      return api(path,{method,body,auth,key});
    }
  }
  const message = admin && data?.detail ? data.detail : messageFor(code, response.status);
  throw new ApiError(response.status, code, message);
}
