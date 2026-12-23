// Trang chủ: thanh tài khoản, hướng dẫn tương tác, khối giới thiệu (ảnh poster; có kho video ngoài
// site.media.baseUrl thì bấm "Phát video" mới tải video), nút tải game.
import "./session.js?v=30";
import { initTutorial } from "./tutorial.js?v=30";
import { loadSiteInfo, formatSize } from "./site-info.js?v=30";
import { t, bind, bindAttr, say, sayDefault } from "./i18n.js?v=30";

initTutorial(document.getElementById("tutorialTabs"), document.getElementById("tutorialGrid"));

const badge = document.getElementById("reelBadge");
const poster = document.getElementById("showcasePoster");
const playButton = document.getElementById("showcasePlay");
const note = document.getElementById("showcaseNote");
// Link gốc kho video (https, đã kiểm tra ở server); null = chưa có, chỉ hiện ảnh
let mediaBase = null;
let currentReel = document.querySelector(".reel-btn.active");
bindAttr(poster, "alt", () => t("home.reel.poster_alt", { title: currentReel.dataset.title }));
say(note, "home.reel.soon");

/** Bỏ video đang phát, trở lại ảnh poster (khi đổi đoạn giới thiệu). */
function stopVideo() {
  const video = poster.parentElement.querySelector("video");
  if (video) {
    video.pause();
    video.remove();
  }
  poster.hidden = false;
  playButton.hidden = !mediaBase;
}

// Chỉ tạo thẻ video khi người xem bấm: trang không tải video nào lúc mở (preload="none")
playButton.addEventListener("click", () => {
  if (!mediaBase || !currentReel) return;
  const video = document.createElement("video");
  video.preload = "none";
  video.controls = true;
  video.playsInline = true;
  video.poster = currentReel.dataset.poster;
  video.src = mediaBase + "/" + encodeURIComponent(currentReel.dataset.video);
  const title = currentReel.dataset.title;
  bindAttr(video, "aria-label", () => t("home.reel.video_label", { title }));
  video.addEventListener("error", () => {
    stopVideo();
    say(note, "home.reel.failed");
    note.hidden = false;
  });
  poster.hidden = true;
  playButton.hidden = true;
  note.hidden = true;
  poster.after(video);
  video.play().catch(() => { /* trình duyệt chặn tự phát: người xem bấm nút phát của video */ });
  video.focus();
});

// Chọn đoạn giới thiệu: đổi nhãn, ảnh poster và video sẽ phát
for (const button of document.querySelectorAll(".reel-btn")) {
  button.addEventListener("click", () => {
    for (const other of document.querySelectorAll(".reel-btn")) {
      const active = other === button;
      other.classList.toggle("active", active);
      other.setAttribute("aria-pressed", String(active));
    }
    currentReel = button;
    badge.textContent = "● REEL · " + button.dataset.title;
    poster.src = button.dataset.poster;
    bindAttr(poster, "alt", () => t("home.reel.poster_alt", { title: button.dataset.title }));
    stopVideo();
  });
}

loadSiteInfo().then((info) => {
  if (info.mediaBaseUrl && /^https:\/\/[^\s"'<>]+$/i.test(info.mediaBaseUrl)) {
    mediaBase = info.mediaBaseUrl.replace(/\/+$/, "");
    playButton.hidden = false;
    note.hidden = true;
  }
}).catch(() => { /* giữ link /tai-game/ và ảnh poster */ });
import { releaseInfo } from "./release.js?v=30";
const $ = (id) => document.getElementById(id);
sayDefault($("homeVersion"), "dl.soon");
sayDefault($("homeDesc"), "home.dl.desc_soon");
sayDefault($("homeSpace"), "spec.disk_pending");
releaseInfo().then(info=>{
  if(!info) return;
  $("homeDownload").href = info.url;
  bind($("homeVersion"), () => info.version);
  bind($("homeDesc"), () => t("home.dl.desc", { installer: formatSize(info.installerBytes), game: formatSize(info.downloadBytes) }));
  bind($("homeSpace"), () => formatSize(info.requiredBytes));
}).catch(()=>{ /* giữ liên kết tới trang tải khi chữ ký sai */ });
