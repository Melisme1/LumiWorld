// Nền động Bio-Tech: lưới lục giác trôi + đom đóm sinh học (canvas). Tắt hẳn khi người dùng
// chọn giảm chuyển động (prefers-reduced-motion), bật lại nếu họ đổi cài đặt.
const canvas = document.getElementById("bio-canvas");
const motion = window.matchMedia("(prefers-reduced-motion: reduce)");

if (canvas && canvas.getContext) {
  const ctx = canvas.getContext("2d");
  let w = 0, h = 0, frameId = 0;
  const spores = [];

  function resize() {
    w = canvas.width = window.innerWidth;
    h = canvas.height = window.innerHeight;
  }

  for (let i = 0; i < 48; i++) {
    spores.push({
      x: Math.random() * window.innerWidth,
      y: Math.random() * window.innerHeight,
      r: 1.2 + Math.random() * 2.6,
      vx: (Math.random() - 0.5) * 0.35,
      vy: -0.18 - Math.random() * 0.42,
      phase: Math.random() * Math.PI * 2,
      hue: i % 3 === 0 ? "rgba(246,200,95," : (i % 2 === 0 ? "rgba(27,228,181," : "rgba(56,216,255,")
    });
  }

  function drawHexGrid(t) {
    const size = 46;
    const dx = size * 1.5;
    const dy = size * Math.sqrt(3);
    ctx.strokeStyle = "rgba(42, 212, 178, 0.055)";
    ctx.lineWidth = 1;
    const cols = Math.ceil(w / dx) + 2;
    const rows = Math.ceil(h / dy) + 2;
    const driftY = (t * 0.012) % dy;

    ctx.beginPath();
    for (let c = -1; c < cols; c++) {
      for (let r = -1; r < rows; r++) {
        const cx = c * dx;
        const cy = r * dy + (c % 2 ? dy * 0.5 : 0) - driftY;
        for (let k = 0; k < 6; k++) {
          const a = (Math.PI / 3) * k;
          const px = cx + size * 0.92 * Math.cos(a);
          const py = cy + size * 0.92 * Math.sin(a);
          if (k === 0) ctx.moveTo(px, py);
          else ctx.lineTo(px, py);
        }
        ctx.closePath();
      }
    }
    ctx.stroke();
  }

  function frame(t) {
    ctx.clearRect(0, 0, w, h);
    drawHexGrid(t);
    for (const s of spores) {
      s.x += s.vx + Math.sin(t * 0.0008 + s.phase) * 0.16;
      s.y += s.vy;
      if (s.y < -12) { s.y = h + 12; s.x = Math.random() * w; }
      if (s.x < -12) s.x = w + 12;
      if (s.x > w + 12) s.x = -12;
      const alpha = 0.25 + 0.55 * (0.5 + 0.5 * Math.sin(t * 0.002 + s.phase));
      ctx.beginPath();
      ctx.fillStyle = s.hue + alpha.toFixed(2) + ")";
      ctx.arc(s.x, s.y, s.r, 0, Math.PI * 2);
      ctx.fill();
    }
    frameId = requestAnimationFrame(frame);
  }

  function apply() {
    cancelAnimationFrame(frameId);
    frameId = 0;
    if (motion.matches) {
      ctx.clearRect(0, 0, w, h);
      return;
    }
    frameId = requestAnimationFrame(frame);
  }

  window.addEventListener("resize", resize);
  resize();
  if (motion.addEventListener) motion.addEventListener("change", apply);
  apply();
}
