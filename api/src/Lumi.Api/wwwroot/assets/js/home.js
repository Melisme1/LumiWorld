// Trang chủ: thanh tài khoản, hướng dẫn tương tác, khối giới thiệu (ảnh poster; có kho video ngoài
// site.media.baseUrl thì bấm "Phát video" mới tải video), nút tải game.
import "./session.js?v=6";
import { initTutorial } from "./tutorial.js?v=6";
import { loadSiteInfo, safeDownloadUrl } from "./site-info.js?v=6";

initTutorial(document.getElementById("tutorialTabs"), document.getElementById("tutorialGrid"));

const badge = document.getElementById("reelBadge");
const poster = document.getElementById("showcasePoster");
const playButton = document.getElementById("showcasePlay");
const note = document.getElementById("showcaseNote");
// Link gốc kho video (https, đã kiểm tra ở server); null = chưa có, chỉ hiện ảnh
let mediaBase = null;
let currentReel = document.querySelector(".reel-btn.active");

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
  video.setAttribute("aria-label", "Video giới thiệu: " + currentReel.dataset.title);
  video.addEventListener("error", () => {
    stopVideo();
    note.textContent = "Không tải được video, thử lại sau.";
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
    poster.alt = "Ảnh minh hoạ: " + button.dataset.title;
    stopVideo();
  });
}

loadSiteInfo().then((info) => {
  // Nút tải ở trang chủ trỏ thẳng file cài khi admin đã đặt link; chưa có thì vẫn sang /tai-game/
  const url = info.available ? safeDownloadUrl(info.downloadUrl) : null;
  if (url) document.getElementById("homeDownload").href = url;
  if (info.version) document.getElementById("homeVersion").textContent = info.version;

  if (info.mediaBaseUrl && /^https:\/\/[^\s"'<>]+$/i.test(info.mediaBaseUrl)) {
    mediaBase = info.mediaBaseUrl.replace(/\/+$/, "");
    playButton.hidden = false;
    note.hidden = true;
  }
}).catch(() => { /* giữ link /tai-game/ và ảnh poster */ });