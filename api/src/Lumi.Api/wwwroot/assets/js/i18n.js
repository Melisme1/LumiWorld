// Song ngữ Việt / Anh cho website người chơi. Đổi ngôn ngữ tại chỗ, không tải lại trang (không mất phiên,
// chữ đang gõ hay lượt quảng cáo đang đếm). Từ điển: i18n/vi.js và i18n/en.js, do
// tools/site/build-site-pages.ps1 tạo từ trang nguồn và tools/site/i18n/*.json (không sửa tay hai file đó).
//
// Trong HTML:  data-i18n="khoa"                  thay nội dung chữ (khoá kết thúc bằng _html: thay cả thẻ con)
//              data-i18n-attr="aria-label:khoa"   thay thuộc tính, nhiều cặp cách nhau bằng dấu ;
// Trong JS:    t("khoa", { ten: "giá trị" })      chuỗi theo ngôn ngữ đang chọn, {ten} được thay bằng giá trị
//              bind(el, () => t(...))             gán chữ và tự gán lại khi đổi ngôn ngữ
//              onLang(fn)                         chạy lại fn sau mỗi lần đổi ngôn ngữ (vẽ lại bảng, danh sách)
// Chỉ hoạt động trên trang có i18n-boot.js (trang quản trị không có: luôn tiếng Việt, không đụng tới DOM).
import vi from "./i18n/vi.js?v=30";
import en from "./i18n/en.js?v=30";

const DICTS = { vi, en };
const LOCALES = { vi: "vi-VN", en: "en-US" };
const OG_LOCALES = { vi: "vi_VN", en: "en_US" };
const KEY = "lumi.lang";
const root = document.documentElement;
const enabled = root.hasAttribute("data-lang");

let current = enabled && root.getAttribute("data-lang") === "en" ? "en" : "vi";
const listeners = new Set();
const bound = new Map();

export const lang = () => current;
export const locale = () => LOCALES[current];

/** Chuỗi theo khoá. Thiếu khoá thì trả bản tiếng Việt, rồi tới chính khoá (test build bảo đảm không xảy ra). */
export function t(key, vars, forced) {
  const dict = DICTS[forced || current] || vi;
  let text = dict[key] ?? vi[key] ?? key;
  if (vars) text = text.replace(/\{(\w+)\}/g, (all, name) => (name in vars ? String(vars[name]) : all));
  return text;
}

/** Lỗi có câu thông báo theo ngôn ngữ đang chọn ở thời điểm đọc error.message. */
export class TextError extends Error {
  constructor(key, vars) {
    super();
    this.key = key;
    this.vars = vars;
  }
  get message() { return t(this.key, this.vars); }
}

// ---------------------------------------------------------------- Định dạng số, tiền, ngày

export const fmt = {
  num: (value, options) => new Intl.NumberFormat(locale(), options).format(value),
  /** "20 Gem" / "20 Gems", "1 Gem" (số ít theo quy tắc của ngôn ngữ). */
  gems(value) {
    const one = new Intl.PluralRules(locale()).select(value) === "one";
    return t(one ? "common.gems_one" : "common.gems", { n: fmt.num(value) });
  },
  money: (vnd) => new Intl.NumberFormat(locale(), { style: "currency", currency: "VND", maximumFractionDigits: 0 }).format(vnd),
  /** Ngày giờ từ chuỗi ISO / Date; không hợp lệ thì "—". */
  date(value, options) {
    const date = value instanceof Date ? value : new Date(value);
    return Number.isNaN(date.getTime()) ? "—" : new Intl.DateTimeFormat(locale(), options).format(date);
  },
  /** "2026-12-20" → "20 tháng 12, 2026" / "December 20, 2026" (theo ngày, không lệch múi giờ). */
  day(iso) {
    const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(iso || "");
    if (!match) return "—";
    const date = new Date(Date.UTC(Number(match[1]), Number(match[2]) - 1, Number(match[3])));
    return new Intl.DateTimeFormat(locale(), { dateStyle: "long", timeZone: "UTC" }).format(date);
  }
};

// ---------------------------------------------------------------- Gắn chữ động

/** Gán chữ cho el bằng render() và gán lại mỗi khi đổi ngôn ngữ. render = null: bỏ theo dõi, xoá chữ. */
export function bind(el, render) {
  if (!el) return;
  const entry = bound.get(el) || {};
  entry.text = render || undefined;
  if (render) bound.set(el, entry);
  else if (!entry.attrs) bound.delete(el);
  el.textContent = render ? render() : "";
}

/** Như bind nhưng cho một thuộc tính (aria-label, title, alt...). */
export function bindAttr(el, attr, render) {
  if (!el) return;
  const entry = bound.get(el) || {};
  entry.attrs = { ...entry.attrs, [attr]: render };
  bound.set(el, entry);
  el.setAttribute(attr, render());
}

/** Gán câu thông báo theo khoá (rỗng: xoá). */
export const say = (el, key, vars) => bind(el, key ? () => t(key, vars) : null);
/** Chữ mặc định của trang: chỉ dịch khi phần tử còn đúng chữ tiếng Việt gốc của khoá.
 *  Bước đóng gói bản launcher có thể đã ghi giá trị thật (vd số phiên bản) vào đó: khi ấy giữ nguyên. */
export function sayDefault(el, key) {
  if (!el || el.textContent.trim() !== String(DICTS.vi[key] ?? "").trim()) return;
  say(el, key);
}


export function onLang(fn) {
  listeners.add(fn);
  return () => listeners.delete(fn);
}

// ---------------------------------------------------------------- Áp dụng lên trang

function applyStatic(scope) {
  for (const el of scope.querySelectorAll("[data-i18n]")) {
    const key = el.getAttribute("data-i18n");
    if (key.endsWith("_html")) el.innerHTML = t(key);
    else el.textContent = t(key);
  }
  for (const el of scope.querySelectorAll("[data-i18n-attr]")) {
    for (const pair of el.getAttribute("data-i18n-attr").split(";")) {
      const [attr, key] = pair.split(":").map((part) => part.trim());
      if (attr && key) el.setAttribute(attr, t(key));
    }
  }
}

function applyMeta() {
  const page = root.getAttribute("data-page");
  if (!page) return;
  const title = t("meta." + page + ".title");
  const desc = ("meta." + page + ".desc") in vi ? t("meta." + page + ".desc") : "";
  document.title = title;
  const set = (selector, value) => { const meta = document.head.querySelector(selector); if (meta && value) meta.setAttribute("content", value); };
  set('meta[name="description"]', desc);
  set('meta[property="og:title"]', title);
  set('meta[property="og:description"]', desc);
  set('meta[property="og:locale"]', OG_LOCALES[current]);
  set('meta[property="og:image:alt"]', t("meta.og_image_alt"));
}

function syncSwitches() {
  for (const button of document.querySelectorAll("[data-lang-set]")) {
    button.setAttribute("aria-pressed", String(button.getAttribute("data-lang-set") === current));
  }
}

function apply() {
  root.lang = current;
  root.setAttribute("data-lang", current);
  applyStatic(document);
  applyMeta();
  for (const [el, entry] of bound) {
    if (!el.isConnected) { bound.delete(el); continue; }
    if (entry.text) el.textContent = entry.text();
    for (const [attr, render] of Object.entries(entry.attrs || {})) el.setAttribute(attr, render());
  }
  syncSwitches();
  for (const fn of listeners) {
    try { fn(current); } catch (error) { console.error(error); }
  }
  root.classList.remove("i18n-pending");
}

/** Đổi ngôn ngữ cho trang này; persist = lưu lựa chọn để mọi tab và lần sau dùng chung. */
/** Giữ ?lang= trên địa chỉ khớp ngôn ngữ đang hiện để tải lại trang không bị đổi ngược (boot ưu tiên ?lang=);
 *  force: thêm khi chưa có (bộ nhớ bị chặn, địa chỉ là nơi duy nhất nhớ được). Giữ nguyên #mục và tham số khác. */
function syncUrl(next, force) {
  try {
    const url = new URL(location.href);
    if (!force && !url.searchParams.has("lang")) return;
    if (url.searchParams.get("lang") === next) return;
    url.searchParams.set("lang", next);
    history.replaceState(history.state, "", url);
  } catch { /* không đổi được địa chỉ: bỏ qua */ }
}

export function setLang(next, persist = true) {
  if (!enabled || !DICTS[next]) return;
  let saved = true;
  if (persist) { try { localStorage.setItem(KEY, next); } catch { saved = false; } }
  syncUrl(next, !saved);
  if (next === current) { syncSwitches(); return; }
  current = next;
  apply();
}

if (enabled) {
  document.addEventListener("click", (event) => {
    const button = event.target.closest?.("[data-lang-set]");
    if (button) setLang(button.getAttribute("data-lang-set"));
  });
  // Tab khác đổi ngôn ngữ: tab này đổi theo
  window.addEventListener("storage", (event) => {
    if (event.key === KEY && (event.newValue === "vi" || event.newValue === "en")) setLang(event.newValue, false);
  });
  // Tab khác đổi trong lúc trang này đang tải (trước khi có listener): theo lựa chọn mới nhất, trừ khi địa chỉ có ?lang=
  try {
    const saved = localStorage.getItem(KEY);
    if ((saved === "vi" || saved === "en") && saved !== current && !new URL(location.href).searchParams.has("lang")) current = saved;
  } catch { /* bộ nhớ bị chặn */ }
  // Module chạy sau khi HTML đã đọc xong: trang tiếng Việt chỉ cần đánh dấu nút, trang tiếng Anh dịch rồi mới hiện
  if (current === "vi" && root.lang === "vi") syncSwitches();
  else apply();
}
