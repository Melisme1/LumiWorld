// Song ngữ cho bản website chỉ phát hành launcher. Chạy sau Prepare-LauncherOnlySite.ps1 trên thư mục public của gói:
//   node api/tools/site/i18n-launcher.mjs <portal>/public
// Prepare-LauncherOnlySite thay một số câu tiếng Việt và ghi số phiên bản, ngày, dung lượng vào HTML.
// Script này đưa cùng nội dung đó vào từ điển vi/en (i18n/launcher.json) để khi đổi ngôn ngữ không hiện lại
// câu của bản thường, đổi ngày/dung lượng sang định dạng tiếng Anh, và kiểm tra lại kết quả. Lỗi thì dừng (exit 1).
import { readFileSync, writeFileSync, readdirSync, existsSync } from "node:fs";
import { join } from "node:path";
import { pathToFileURL, fileURLToPath } from "node:url";

const pub = process.argv[2];
if (!pub || !existsSync(join(pub, "assets/js/i18n/vi.js"))) throw new Error("Usage: node i18n-launcher.mjs <portal>/public");
const overrides = JSON.parse(readFileSync(fileURLToPath(new URL("./i18n/launcher.json", import.meta.url)), "utf8"));
delete overrides._note;

const html = (s) => s.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;").replace(/"/g, "&quot;");
const read = (rel) => readFileSync(join(pub, rel), "utf8");
const write = (rel, text) => writeFileSync(join(pub, rel), text);

// Giá trị Prepare-LauncherOnlySite đã ghi vào trang tải: ngày dd/MM/yyyy và dung lượng kiểu vi-VN ("3,6 MB")
const dlPage = read("tai-game/index.html");
const dateVi = /id="dlDate">([^<]*)</.exec(dlPage)?.[1].trim();
const sizeVi = /id="dlSize">([^<]*)</.exec(dlPage)?.[1].trim();
// dd/MM/yyyy của .NET dùng dấu ngăn ngày của máy build (vi-VN "/", có máy ra "." hoặc "-")
const dm = /^(\d{2})[./-](\d{2})[./-](\d{4})$/.exec(dateVi || "");
const sm = /^(\d+(?:,\d+)?) MB$/.exec(sizeVi || "");
if (!dm || !sm) throw new Error(`Download page does not have the launcher date/size (${dateVi} / ${sizeVi}). Run Prepare-LauncherOnlySite first.`);
const dateEn = new Intl.DateTimeFormat("en-US", { dateStyle: "long", timeZone: "UTC" }).format(new Date(Date.UTC(+dm[3], +dm[2] - 1, +dm[1])));
const sizeEn = sm[1].replace(",", ".") + " MB";

const extra = {
  "launcher.date": { vi: dateVi, en: dateEn },
  "launcher.size": { vi: sizeVi, en: sizeEn }
};
const all = { ...overrides, ...extra };
for (const [key, value] of Object.entries(all)) for (const lang of ["vi", "en"]) {
  value[lang] = value[lang].replaceAll("{size}", lang === "vi" ? sizeVi : sizeEn);
}

// 1) Từ điển
for (const lang of ["vi", "en"]) {
  const rel = `assets/js/i18n/${lang}.js`;
  const dict = { ...(await import(pathToFileURL(join(pub, rel)).href)).default };
  for (const [key, value] of Object.entries(all)) {
    if (!(key in dict) && !key.startsWith("launcher.")) throw new Error(`Unknown key ${key} in launcher.json`);
    dict[key] = value[lang];
  }
  write(rel, "// Tạo bởi tools/site/build-site-pages.ps1, ghi đè chữ bản launcher bởi tools/site/i18n-launcher.mjs.\nexport default " + JSON.stringify(dict, null, 2) + ";\n");
}

// 2) HTML: chữ tĩnh (đọc được khi tắt JS) khớp từ điển tiếng Việt; ngày và dung lượng thành khoá
function pages(dir, out = []) {
  for (const entry of readdirSync(dir, { withFileTypes: true })) {
    const path = join(dir, entry.name);
    if (entry.isDirectory()) { if (!["assets", "launcher", "channels", "admin"].includes(entry.name)) pages(path, out); }
    else if (entry.name.endsWith(".html")) out.push(path.slice(pub.length + 1).replaceAll("\\", "/"));
  }
  return out;
}
const problems = [];
for (const rel of pages(pub)) {
  let text = read(rel);
  const before = text;
  const page = /<html[^>]*\sdata-page="([^"]+)"/.exec(text)?.[1];
  for (const [key, value] of Object.entries(overrides)) {
    if (key.startsWith("meta.")) {
      const [, metaPage, part] = key.split(".");
      if (metaPage !== page) continue;
      if (part === "title") {
        text = text.replace(/<title>[^<]*<\/title>/, `<title>${html(value.vi)}</title>`);
        text = text.replace(/(<meta property="og:title" content=")[^"]*"/, `$1${html(value.vi)}"`);
      } else {
        text = text.replace(/(<meta name="description" content=")[^"]*"/, `$1${html(value.vi)}"`);
        text = text.replace(/(<meta property="og:description" content=")[^"]*"/, `$1${html(value.vi)}"`);
      }
      continue;
    }
    const re = new RegExp(`(<(\\w+)\\b[^>]*\\sdata-i18n="${key.replaceAll(".", "\\.")}"[^>]*>)([^<]*)(</\\2>)`, "g");
    text = text.replace(re, (all, open, tag, inner, close) => open + html(value.vi) + close);
  }
  // Mô tả bản launcher và trạng thái trang tải: JS (sayDefault) chỉ dịch khi chữ còn đúng câu tiếng Việt của khoá
  text = text.replace(/(<p id="homeDesc"[^>]*>)[^<]*(<\/p>)/, `$1${html(all["home.dl.desc_soon"].vi)}$2`);
  text = text.replace(/(<p id="dlStatus"[^>]*>)[^<]*(<\/p>)/, `$1${html(all["dl.status_soon"].vi)}$2`);
  text = text.replace(/<strong id="dlDate">/, '<strong id="dlDate" data-i18n="launcher.date">');
  text = text.replace(/<strong id="dlSize">/, '<strong id="dlSize" data-i18n="launcher.size">');
  if (text !== before) write(rel, text);
  // Kiểm tra: mọi phần tử mang khoá bị ghi đè có đúng chữ tiếng Việt mới
  for (const m of text.matchAll(/<(\w+)\b[^>]*\sdata-i18n="([^"]+)"[^>]*>([^<]*)<\/\1>/g)) {
    const want = all[m[2]];
    if (want && m[3].trim() !== html(want.vi)) problems.push(`${rel}: ${m[2]} = "${m[3].trim()}"`);
  }
}
if (!/data-i18n="launcher\.date"/.test(read("tai-game/index.html")) || !/data-i18n="launcher\.size"/.test(read("tai-game/index.html")))
  problems.push("tai-game/index.html: date/size keys not added");

// 3) game-channel.js dùng chung bản i18n.js/site-info.js với trang (cùng ?v=), để đổi ngôn ngữ là đổi cả chữ của nó
const home = read("assets/js/home.js");
const v = /\.\/i18n\.js\?v=(\d+)/.exec(home)?.[1];
if (existsSync(join(pub, "assets/js/game-channel.js"))) {
  let gc = read("assets/js/game-channel.js");
  if (!/\.\/i18n\.js/.test(gc)) problems.push("assets/js/game-channel.js does not use i18n.js (update Tools/LumiLauncher/game-channel.js)");
  gc = gc.replace(/\.\/(i18n|site-info)\.js(\?v=\d+)?"/g, `./$1.js?v=${v}"`);
  write("assets/js/game-channel.js", gc);
}

if (problems.length) { console.error("i18n-launcher: " + problems.join("\n - ")); process.exit(1); }
console.log(`i18n-launcher: ${Object.keys(all).length} keys for the launcher-only site (date ${dateVi} / ${dateEn}, size ${sizeVi} / ${sizeEn}).`);
