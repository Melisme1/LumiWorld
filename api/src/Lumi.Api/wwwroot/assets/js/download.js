// Trang /tai-game/: đọc thông tin bản tải từ server. Chưa có link thì nút hiện "Sắp ra mắt".
import "./session.js?v=6";
import { loadSiteInfo, formatSize, formatDay, safeDownloadUrl, lines } from "./site-info.js?v=6";

const $ = (id) => document.getElementById(id);

function renderSpecs(text) {
  const items = lines(text);
  if (!items.length) return; // giữ cấu hình mặc định của nhóm trong HTML
  const list = $("dlSpecs");
  list.replaceChildren();
  for (const line of items) {
    const li = document.createElement("li");
    // "Bộ nhớ RAM: 8 GB" → nhãn bên trái, giá trị bên phải
    const at = line.indexOf(":");
    if (at > 0 && at < line.length - 1) {
      const label = document.createElement("span");
      label.textContent = line.slice(0, at).trim();
      const value = document.createElement("strong");
      value.textContent = line.slice(at + 1).trim();
      li.append(label, value);
    } else {
      const value = document.createElement("strong");
      value.textContent = line;
      li.append(value);
    }
    list.append(li);
  }
}

function renderChangelog(text) {
  const items = lines(text);
  $("changelogSection").hidden = items.length === 0;
  const list = $("dlChangelog");
  list.replaceChildren();
  for (const line of items) {
    const li = document.createElement("li");
    li.textContent = line.replace(/^[-*•]\s*/, "");
    list.append(li);
  }
}

async function copySha() {
  const sha = $("dlSha").textContent;
  const status = $("dlCopyStatus");
  try {
    await navigator.clipboard.writeText(sha);
    status.textContent = "Đã sao chép";
  } catch {
    // Trình duyệt không cho ghi clipboard: chọn sẵn đoạn mã để người dùng tự sao chép
    const range = document.createRange();
    range.selectNodeContents($("dlSha"));
    const selection = window.getSelection();
    selection.removeAllRanges();
    selection.addRange(range);
    status.textContent = "Nhấn Ctrl+C để sao chép";
  }
  setTimeout(() => { status.textContent = ""; }, 3000);
}

async function start() {
  $("dlCopy").addEventListener("click", copySha);
  let info;
  try {
    info = await loadSiteInfo();
  } catch (error) {
    $("dlStatus").textContent = error.message;
    return;
  }

  $("dlVersion").textContent = info.version || "—";
  $("dlDate").textContent = formatDay(info.releasedAt);
  $("dlSize").textContent = formatSize(info.sizeBytes);
  renderSpecs(info.minSpecs);
  renderChangelog(info.changelog);

  if (info.sha256) {
    $("dlSha").textContent = info.sha256;
    $("dlHashBox").hidden = false;
  }

  const url = info.available ? safeDownloadUrl(info.downloadUrl) : null;
  if (url) {
    $("dlButton").href = url;
    $("dlButton").hidden = false;
    $("dlSoon").hidden = true;
    $("dlStatus").textContent = "Bản cài mới nhất cho Windows 10/11 (64-bit). Mẹo: sau khi tải về, giải nén thư mục và chạy file LumiWorld.exe.";
  } else {
    $("dlStatus").textContent = "Bộ cài LumiWorld cho Windows đang được hoàn thiện và sẽ có tại đây. Trong lúc chờ, bạn có thể tạo tài khoản trước.";
  }
}

start();
