// Kiểm tra song ngữ website sau khi chạy build-site-pages.ps1:
//   node api/tools/site/check-i18n.mjs [thư mục wwwroot]
// - vi.js và en.js có đúng cùng bộ khoá; không chuỗi nào rỗng ở bản Anh (trừ khoá chỉ dùng cho tiếng Anh)
// - bản Anh không còn chữ tiếng Việt có dấu (tên riêng có dấu thì thêm vào ALLOW_VI)
// - biến {ten} giống nhau ở hai bản; khoá _html giữ cùng thẻ và cùng link
// - mọi khoá trong HTML (data-i18n, data-i18n-attr) và trong JS (t("..."), say(x, "...")...) đều có trong từ điển
import { readFileSync, readdirSync } from "node:fs";
import { join, relative } from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";

const root = process.argv[2] || fileURLToPath(new URL("../../src/Lumi.Api/wwwroot/", import.meta.url));
const load = async (name) => (await import(pathToFileURL(join(root, "assets/js/i18n", name)).href)).default;
const vi = await load("vi.js");
const en = await load("en.js");
const problems = [];
const fail = (msg) => problems.push(msg);

// Khoá chỉ có nội dung ở bản tiếng Anh (bản tiếng Việt để trống có chủ ý)
const EN_ONLY = new Set(["legal.lang_note"]);
// Chuỗi tiếng Anh được phép chứa chữ có dấu (tên riêng, email)
const ALLOW_VI = new Set([]);
const VI_LETTERS = /[àáạảãâầấậẩẫăằắặẳẵèéẹẻẽêềếệểễìíịỉĩòóọỏõôồốộổỗơờớợởỡùúụủũưừứựửữỳýỵỷỹđ]/i;

const viKeys = Object.keys(vi), enKeys = Object.keys(en);
for (const k of viKeys) if (!(k in en)) fail(`en thiếu khoá ${k}`);
for (const k of enKeys) if (!(k in vi)) fail(`en thừa khoá ${k}`);

const vars = (s) => [...s.matchAll(/\{(\w+)\}/g)].map((m) => m[1]).sort().join(",");
const tags = (s) => [...s.matchAll(/<\/?([a-z0-9]+)/gi)].map((m) => m[0].toLowerCase()).sort().join(",");
const hrefs = (s) => [...s.matchAll(/href="([^"]*)"/g)].map((m) => m[1]).sort().join(",");

for (const k of viKeys) {
  if (!(k in en)) continue;
  const a = vi[k], b = en[k];
  if (!b.trim() && !EN_ONLY.has(k)) fail(`en rỗng: ${k}`);
  if (EN_ONLY.has(k) && a.trim()) fail(`${k} chỉ dành cho tiếng Anh nhưng bản Việt có chữ`);
  if (VI_LETTERS.test(b) && !ALLOW_VI.has(k)) fail(`en còn chữ tiếng Việt: ${k} = ${b}`);
  if (vars(a) !== vars(b)) fail(`biến khác nhau ở ${k}: vi {${vars(a)}} / en {${vars(b)}}`);
  if (k.endsWith("_html")) {
    if (a && tags(a) !== tags(b)) fail(`thẻ HTML khác nhau ở ${k}`);
    if (a && hrefs(a) !== hrefs(b)) fail(`link khác nhau ở ${k}`);
  } else if (/[<>]/.test(b)) fail(`${k} không phải _html nhưng bản Anh có thẻ`);
}

// Khoá dùng trong trang và trong JS
function files(dir, out = []) {
  for (const entry of readdirSync(dir, { withFileTypes: true })) {
    const path = join(dir, entry.name);
    if (entry.isDirectory()) { if (!["admin", "i18n", "img", "fonts"].includes(entry.name)) files(path, out); }
    else if (/\.(html|js)$/.test(entry.name)) out.push(path);
  }
  return out;
}
const known = (key) => key in vi;
// Khoá ghép động: tiền tố được phép, phần đuôi kiểm bằng danh sách ở dưới
const PREFIX_FAMILIES = {
  "acc.channel.": ["web", "launcher", "game", "admin"],
  "orders.state.": ["Pending", "Paid", "Failed", "Cancelled", "Expired"],
  "guide.cat.": ["cards", "nature", "creatures", "harmony"],
  "topup.pack.": ["handful", "pouch", "bag", "box", "chest", "vault"],
  "ad.err.": ["AD_TICKET_NOT_FOUND", "AD_TICKET_EXPIRED", "AD_TICKET_USED", "ADS_DISABLED", "GAME_SESSION_REPLACED"]
};
for (const [prefix, list] of Object.entries(PREFIX_FAMILIES)) for (const tail of list) if (!known(prefix + tail)) fail(`thiếu khoá ${prefix + tail}`);
for (const board of ["harmony", "achievements"]) for (const part of ["title", "score", "unit"]) if (!known(`rank.${board}.${part}`)) fail(`thiếu khoá rank.${board}.${part}`);

// Câu lỗi tiếng Việt của trang quản trị nằm ngay trong api.js (cổng quản trị không tải i18n.js): phải khớp từ điển vi
{
  const api = readFileSync(join(root, "assets/js/api.js"), "utf8");
  const block = /const ADMIN_VI = (\{[\s\S]*?\});\n\/\/ <\/admin-vi>/.exec(api.replace(/\r\n/g, "\n"));
  if (!block) fail("api.js: thiếu khối ADMIN_VI");
  else {
    const adminVi = JSON.parse(block[1]);
    const errKeys = viKeys.filter((k) => k.startsWith("err."));
    for (const k of errKeys) if (adminVi[k] !== vi[k]) fail(`api.js ADMIN_VI lệch từ điển vi ở ${k}`);
    for (const k of Object.keys(adminVi)) if (!(k in vi)) fail(`api.js ADMIN_VI thừa khoá ${k}`);
  }
}

let usedCount = 0;
for (const file of files(root)) {
  const text = readFileSync(file, "utf8");
  const where = relative(root, file);
  if (file.endsWith(".html")) {
    for (const m of text.matchAll(/\sdata-i18n="([^"]+)"/g)) { usedCount++; if (!known(m[1])) fail(`${where}: khoá ${m[1]} không có trong từ điển`); }
    for (const m of text.matchAll(/\sdata-i18n-attr="([^"]+)"/g)) {
      for (const pair of m[1].split(";")) { const key = pair.split(":")[1]?.trim(); usedCount++; if (!key || !known(key)) fail(`${where}: khoá thuộc tính ${pair} không có trong từ điển`); }
    }
    if (/data-page="/.test(text)) {
      const page = /data-page="([^"{]+)"/.exec(text)?.[1];
      if (page && !known(`meta.${page}.title`)) fail(`${where}: thiếu meta.${page}.title`);
    }
  } else {
    // t("khoa"...), say(el, "khoa"), setStatus("khoa"), msg("khoa"), adminNotice("khoa"), signOut("khoa"), TextError("khoa")
    const calls = /\b(?:t|say|setStatus|msg|adminNotice|signOut|TextError)\(\s*(?:[^,"()]+,\s*)?"([a-z0-9_]+\.[A-Za-z0-9_.-]+)"/g;
    for (const m of text.matchAll(calls)) {
      const key = m[1];
      if (key.endsWith(".")) continue;
      usedCount++;
      if (!known(key)) fail(`${where}: khoá ${key} không có trong từ điển`);
    }
    // Biểu thức ba ngôi: t(cond ? "a.b" : "c.d")
    for (const m of text.matchAll(/\b(?:t|say|setStatus|msg|adminNotice)\([^;]*?\?\s*"([a-z0-9_]+\.[a-z0-9_.]+)"\s*:\s*"([a-z0-9_]+\.[a-z0-9_.]+)"/g)) {
      for (const key of [m[1], m[2]]) { usedCount++; if (!known(key)) fail(`${where}: khoá ${key} không có trong từ điển`); }
    }
  }
}

if (problems.length) {
  console.error(`i18n: ${problems.length} lỗi`);
  for (const p of problems) console.error(" - " + p);
  process.exit(1);
}
console.log(`i18n OK: ${viKeys.length} khoá, ${usedCount} chỗ dùng đã kiểm, bản Anh không còn chữ tiếng Việt.`);
