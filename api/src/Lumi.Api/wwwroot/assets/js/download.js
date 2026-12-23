import "./session.js?v=12";
import { formatSize, formatDay, lines } from "./site-info.js?v=12";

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

import { releaseInfo } from "./release.js?v=12";
releaseInfo().then(info=>{
  if (!info) return;
  $("dlVersion").textContent=info.version;
  $("dlDate").textContent=formatDay(info.date);
  $("dlSize").textContent=formatSize(info.installerBytes);
  $("gameSize").textContent=formatSize(info.downloadBytes);
  $("installedSize").textContent=formatSize(info.installBytes);
  $("diskSpace").textContent=formatSize(info.requiredBytes);
  renderChangelog(info.notes);
  $("dlButton").href=info.url;
  $("dlButton").hidden=false;
  $("dlSoon").hidden=true;
  $("dlStatus").textContent=info.preview ? "Bản thử nội bộ trên máy này. Chưa phát hành công khai." :
    "Tải bộ cài bên dưới. Launcher sẽ tải dữ liệu game vào thư mục bạn chọn.";
}).catch(()=>{
  $("dlStatus").textContent="Không xác minh được bản phát hành. Vui lòng thử lại sau.";
});
