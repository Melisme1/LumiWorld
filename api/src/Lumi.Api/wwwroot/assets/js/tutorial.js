// Hướng dẫn tương tác: 4 chương, ảnh trong /assets/img. Bấm ảnh để phóng to (Esc hoặc bấm nền để đóng).
// Chữ của chương và từng bước nằm trong từ điển: guide.cat.<chương>, guide.step.<ảnh không đuôi>.
import { t, onLang, bindAttr } from "./i18n.js?v=30";
const IMG = "/assets/img/tutorial/";
// Kích thước thật của ảnh WebP (tránh trang nhảy khi ảnh tải xong)
const SIZES = {
  "1-1.webp": [738, 585],
  "1-2.webp": [800, 575],
  "1-3.webp": [818, 673],
  "2-1.webp": [803, 696],
  "2-2.webp": [760, 668],
  "2-3.webp": [872, 713],
  "3-1.webp": [800, 655],
  "3-2.webp": [1303, 797],
  "3-3.webp": [1027, 737],
  "3-4.webp": [1495, 772],
  "3-5.webp": [743, 625],
  "4-1.webp": [323, 317],
  "4-2.webp": [1080, 687],
  "4-3.webp": [1290, 772]
};

export const tutorialSteps = {
  cards: ["1-1.webp", "1-2.webp", "1-3.webp"],
  nature: ["2-1.webp", "2-2.webp", "2-3.webp"],
  creatures: ["3-1.webp", "3-2.webp", "3-3.webp", "3-4.webp", "3-5.webp"],
  harmony: ["4-1.webp", "4-2.webp", "4-3.webp"]
};
const stepText = (image) => t("guide.step." + image.replace(/\.webp$/, ""));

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
  // alt có thể là hàm để đổi theo ngôn ngữ khi ảnh đang phóng to
  bindAttr(img, "alt", typeof alt === "function" ? alt : () => alt || t("guide.lightbox"));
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

function stepCard(image, index) {
  const step = { image, text: stepText(image) };
  const card = document.createElement("article");
  card.className = "step-card";

  const thumb = document.createElement("button");
  thumb.type = "button";
  thumb.className = "step-thumb";
  thumb.setAttribute("aria-label", t("guide.zoom_step", { n: index + 1 }));

  const num = document.createElement("span");
  num.className = "step-num";
  num.textContent = t("guide.step_n", { n: index + 1 });

  const img = document.createElement("img");
  img.src = IMG + step.image;
  const size = SIZES[step.image];
  if (size) { img.width = size[0]; img.height = size[1]; }
  img.alt = step.text;
  img.loading = "lazy";
  img.decoding = "async";

  thumb.append(num, img);
  thumb.addEventListener("click", () => openLightbox(img.src, () => stepText(step.image)));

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
  let shown = categories[0];

  function show(cat) {
    shown = cat;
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
    tab.textContent = `${i + 1}. ${t("guide.cat." + cat)}`;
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
  onLang(() => {
    tabs.forEach((tab, i) => { tab.textContent = `${i + 1}. ${t("guide.cat." + tab.dataset.cat)}`; });
    show(shown);
  });
}
