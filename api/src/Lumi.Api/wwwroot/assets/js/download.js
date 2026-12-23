import "./session.js?v=30";
import { formatSize, formatDay, lines } from "./site-info.js?v=30";
import { bind, say, sayDefault } from "./i18n.js?v=30";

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

import { releaseInfo } from "./release.js?v=30";
sayDefault($("dlStatus"), "dl.status_soon");
sayDefault($("diskSpace"), "spec.disk_pending");
releaseInfo().then(info=>{
  if (!info) return;
  $("dlVersion").textContent=info.version;
  bind($("dlDate"), () => formatDay(info.date));
  bind($("dlSize"), () => formatSize(info.installerBytes));
  bind($("gameSize"), () => formatSize(info.downloadBytes));
  bind($("installedSize"), () => formatSize(info.installBytes));
  bind($("diskSpace"), () => formatSize(info.requiredBytes));
  // Ghi chú phát hành do người phát hành viết (đã ký), hiện nguyên văn ở mọi ngôn ngữ
  renderChangelog(info.notes);
  $("dlButton").href=info.url;
  $("dlButton").hidden=false;
  $("dlSoon").hidden=true;
  say($("dlStatus"), info.preview ? "dl.status_preview" : "dl.status_ready");
}).catch(()=>{
  say($("dlStatus"), "dl.status_invalid");
});
