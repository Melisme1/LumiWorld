// Hướng dẫn tương tác: 4 chương, ảnh trong /assets/img. Bấm ảnh để phóng to (Esc hoặc bấm nền để đóng).
const IMG = "/assets/img/";
// Kích thước thật của ảnh WebP (tránh trang nhảy khi ảnh tải xong)
const SIZES = {
  "1.webp": [920, 658],
  "2.webp": [613, 535],
  "3.webp": [780, 662],
  "CreatureKhaithac.webp": [1515, 767],
  "CreatureTame.webp": [602, 487],
  "Creture.webp": [727, 642],
  "CretureCollection.webp": [916, 661],
  "DragCreature.webp": [840, 737],
  "HamonyCreate.webp": [1213, 650],
  "HarmornyAchivement.webp": [1168, 730],
  "HarmornyScore.webp": [280, 287],
  "Nature.webp": [847, 737],
  "natureBeauty.webp": [687, 485],
  "ruleNature.webp": [810, 660]
};

export const tutorialSteps = {
  "Thẻ bài": [
    { image: "1.webp", text: "Chọn và kéo lá bài vào ô đất lục giác trên đảo." },
    { image: "3.webp", text: "Mỗi ô đất khô cần dùng thẻ Mưa để tưới nước trước khi trồng môi trường." },
    { image: "2.webp", text: "Hoàn tất thao tác và quan sát sự hồi sinh của khối đất." }
  ],
  "Thẻ môi trường": [
    { image: "Nature.webp", text: "Chọn thẻ môi trường (Leafwood, Bloomfield, Windheath...) sau khi đã tưới nước." },
    { image: "ruleNature.webp", text: "Mỗi thẻ môi trường có nguyên tắc đặt dựa trên độ cao của ô Hex." },
    { image: "natureBeauty.webp", text: "Ghép nhóm từ 3 Hex phù hợp trở lên sẽ tạo cụm môi trường tốt và mở rộng sản xuất." }
  ],
  "Thẻ Thú": [
    { image: "DragCreature.webp", text: "Kéo thẻ thú vào địa hình đã có cụm Môi trường từ 3 Hex trở lên." },
    { image: "Creture.webp", text: "Click vào môi trường để xem sản lượng; click vào thú để xem trạng thái & độ no." },
    { image: "CretureCollection.webp", text: "Những loài thú bạn sở hữu sẽ tự động mở khóa trong bộ sưu tập Collection." },
    { image: "CreatureKhaithac.webp", text: "Phân công (Assign) các loài thú phù hợp để khai thác tài nguyên hiệu quả." },
    { image: "CreatureTame.webp", text: "Thỉnh thoảng thú hoang sẽ xuất hiện trên đảo — click vào để thu phục nhé!" }
  ],
  "Harmony": [
    { image: "HarmornyScore.webp", text: "Harmony là điểm tiến trình tích lũy khi bạn xây dựng đảo và sử dụng thẻ bài." },
    { image: "HamonyCreate.webp", text: "Đạt các mốc Harmony sẽ mở khóa thêm ô đất mới và vùng đảo mở rộng." },
    { image: "HarmornyAchivement.webp", text: "Nhấn vào biểu tượng viên lục giác Harmony để mở bảng Thành tựu nhận Coins & Gem." }
  ]
};

// ---------------------------------------------------------------- Lightbox

let lastFocus = null;

function lightboxParts() {
  return { box: document.getElementById("lightbox"), img: document.getElementById("lightboxImg") };
}

export function openLightbox(src, alt) {
  const { box, img } = lightboxParts();
  if (!box || !img) return;
  lastFocus = document.activeElement;
  img.src = src;
  img.alt = alt || "Ảnh hướng dẫn phóng to";
  box.classList.add("open");
  const close = document.getElementById("lightboxClose");
  if (close) close.focus();
}

export function closeLightbox() {
  const { box } = lightboxParts();
  if (!box || !box.classList.contains("open")) return;
  box.classList.remove("open");
  if (lastFocus && lastFocus.focus) lastFocus.focus();
}

function wireLightbox() {
  const { box, img } = lightboxParts();
  if (!box) return;
  box.addEventListener("click", (event) => { if (event.target !== img) closeLightbox(); });
  document.addEventListener("keydown", (event) => { if (event.key === "Escape") closeLightbox(); });
}

// ---------------------------------------------------------------- Chương hướng dẫn

function stepCard(step, index) {
  const card = document.createElement("article");
  card.className = "step-card";

  const thumb = document.createElement("button");
  thumb.type = "button";
  thumb.className = "step-thumb";
  thumb.setAttribute("aria-label", `Phóng to ảnh bước ${index + 1}`);

  const num = document.createElement("span");
  num.className = "step-num";
  num.textContent = `Bước ${index + 1}`;

  const img = document.createElement("img");
  img.src = IMG + step.image;
  const size = SIZES[step.image];
  if (size) { img.width = size[0]; img.height = size[1]; }
  img.alt = step.text;
  img.loading = "lazy";
  img.decoding = "async";

  thumb.append(num, img);
  thumb.addEventListener("click", () => openLightbox(img.src, step.text));

  const body = document.createElement("div");
  body.className = "step-body";
  const p = document.createElement("p");
  p.textContent = step.text;
  body.append(p);

  card.append(thumb, body);
  return card;
}

export function initTutorial(tabsHost, gridHost) {
  if (!tabsHost || !gridHost) return;
  const categories = Object.keys(tutorialSteps);
  const tabs = [];

  function show(cat) {
    for (const tab of tabs) {
      const active = tab.dataset.cat === cat;
      tab.classList.toggle("active", active);
      tab.setAttribute("aria-selected", String(active));
      tab.tabIndex = active ? 0 : -1;
    }
    gridHost.replaceChildren(...tutorialSteps[cat].map(stepCard));
  }

  categories.forEach((cat, i) => {
    const tab = document.createElement("button");
    tab.type = "button";
    tab.className = "tut-tab";
    tab.dataset.cat = cat;
    tab.setAttribute("role", "tab");
    tab.setAttribute("aria-controls", gridHost.id);
    tab.textContent = `${i + 1}. ${cat}`;
    tab.addEventListener("click", () => show(cat));
    // Mũi tên trái/phải chuyển chương (mẫu tablist)
    tab.addEventListener("keydown", (event) => {
      if (event.key !== "ArrowRight" && event.key !== "ArrowLeft") return;
      const next = (i + (event.key === "ArrowRight" ? 1 : categories.length - 1)) % categories.length;
      show(categories[next]);
      tabs[next].focus();
    });
    tabs.push(tab);
    tabsHost.append(tab);
  });

  show(categories[0]);
  wireLightbox();
}
