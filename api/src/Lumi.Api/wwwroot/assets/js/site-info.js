// Thông tin bản tải (GET /api/v1/site/info) và cách hiển thị dùng chung cho trang chủ và /tai-game/.
import { api } from "./api.js?v=30";
import { fmt } from "./i18n.js?v=30";

export function loadSiteInfo() {
  return api("/api/v1/site/info", { auth: false });
}

/** Cùng đơn vị thập phân với launcher Windows.. */
export function formatSize(bytes) {
  if (!bytes || bytes <= 0) return "—";
  const units = ["B", "KB", "MB", "GB"];
  let value = bytes;
  let unit = 0;
  while (value >= 1000 && unit < units.length - 1) {
    value /= 1000;
    unit++;
  }
  const digits = value >= 100 || unit === 0 ? 0 : unit >= 3 ? 2 : 1;
  return fmt.num(value, { maximumFractionDigits: digits }) + " " + units[unit];
}

/** "2026-12-20" → "20 tháng 12, 2026" / "December 20, 2026" (theo ngày, không lệch múi giờ). */
export const formatDay = (iso) => fmt.day(iso);

/** Chỉ nhận link https (server đã kiểm tra, kiểm lại phía trình duyệt cho chắc). */
export function safeDownloadUrl(url) {
  try {
    const parsed = new URL(url);
    return parsed.protocol === "https:" ? parsed.href : null;
  } catch {
    return null;
  }
}

export function lines(text) {
  return (text || "").split(/\r?\n/).map((line) => line.trim()).filter(Boolean);
}
