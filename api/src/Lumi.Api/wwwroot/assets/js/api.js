// Gọi API LumiServer theo đường dẫn tương đối (website chạy cùng nguồn với API: không cần CORS,
// đổi link tunnel vẫn chạy). Lỗi server là problem+json có trường "code": đổi sang câu tiếng Việt.
"use strict";

// Dùng chung khoá với trang /topup (wwwroot/topup/topup.js): đăng nhập ở web là sang /topup không phải đăng nhập lại.
// sessionStorage: đóng tab là mất phiên, không lưu token lâu dài trên máy.
export const TOKEN_KEY = "lumiTopupToken";

export function getToken() {
  try { return sessionStorage.getItem(TOKEN_KEY); } catch { return null; }
}

export function setToken(token) {
  sessionStorage.setItem(TOKEN_KEY, token);
}

export function clearToken() {
  try { sessionStorage.removeItem(TOKEN_KEY); } catch { /* bộ nhớ bị chặn: không có gì để xoá */ }
}

const MESSAGES = {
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

// Trang đăng ký hàm này để biết khi nào phiên hết (401): session.js xoá token và cập nhật thanh tài khoản
let onSignedOut = null;
export function setSignedOutHandler(handler) { onSignedOut = handler; }

/**
 * Gọi API. path là đường dẫn tương đối ("/api/v1/..."). Trả JSON (hoặc null nếu 204).
 * Lỗi ném ApiError có status, code (theo server) và message tiếng Việt.
 */
export async function api(path, { method = "GET", body, auth = true } = {}) {
  const headers = { Accept: "application/json" };
  const token = auth ? getToken() : null;
  if (token) headers.Authorization = "Bearer " + token;
  if (body !== undefined) headers["Content-Type"] = "application/json";

  let response;
  try {
    response = await fetch(path, {
      method,
      headers,
      body: body === undefined ? undefined : JSON.stringify(body),
      credentials: "same-origin",
      cache: "no-store"
    });
  } catch {
    throw new ApiError(0, "NETWORK", MESSAGES.NETWORK);
  }

  if (response.status === 204) return null;
  const data = await response.json().catch(() => null);
  if (response.ok) return data;

  let code = data && typeof data.code === "string" ? data.code : "HTTP_" + response.status;
  // Lỗi kiểm tra dữ liệu dạng ValidationProblem (trường "errors") không có mã riêng
  if (data && data.errors && (code === "BAD_REQUEST" || code === "HTTP_400")) code = "VALIDATION";

  if (token && (response.status === 401 || code === "ACCOUNT_SUSPENDED")) {
    clearToken();
    if (onSignedOut) onSignedOut(code);
  }
  throw new ApiError(response.status, code, messageFor(code, response.status));
}
