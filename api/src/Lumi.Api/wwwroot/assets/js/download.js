import "./session.js?v=11";
import { formatSize, formatDay, lines } from "./site-info.js?v=11";

const $ = (id) => document.getElementById(id);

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

import { releaseInfo } from "./release.js?v=11";
$("dlCopy").addEventListener("click", copySha);
releaseInfo().then(info=>{
  if (!info) return;
  $("dlVersion").textContent=info.version;
  $("dlDate").textContent=formatDay(info.date);
  $("dlSize").textContent=formatSize(info.installerBytes);
  $("gameSize").textContent=formatSize(info.downloadBytes);
  $("installedSize").textContent=formatSize(info.installBytes);
  $("diskSpace").textContent=formatSize(info.requiredBytes);
  renderChangelog(info.notes);
  $("dlSha").textContent=info.installerHash;
  $("dlHashBox").hidden=false;
  $("dlButton").href=info.url;
  $("dlButton").hidden=false;
  $("dlSoon").hidden=true;
  $("dlStatus").textContent=info.preview ? "Bản thử nội bộ trên máy này. Chưa phát hành công khai." :
    "Tải bộ cài bên dưới. Launcher sẽ tải dữ liệu game vào thư mục bạn chọn.";
}).catch(()=>{
  $("dlStatus").textContent="Không xác minh được bản phát hành. Vui lòng thử lại sau.";
});
