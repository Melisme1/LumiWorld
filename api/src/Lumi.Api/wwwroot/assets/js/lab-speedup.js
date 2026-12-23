// AnKhang_creature10 launches this page with a temporary loopback port and a one-use GUID.
// The released client uses a server ticket. Never forward either credential to the sponsor.
(() => {
  const params = new URLSearchParams(location.search);
  const port = params.get("cb");
  const token = params.get("token");
  const ticket = new URLSearchParams(location.hash.slice(1)).get("t");
  if (location.search || location.hash) history.replaceState(null, "", location.pathname);
  if (ticket && /^[A-Za-z0-9_-]{20,100}$/.test(ticket)) {
    location.replace("/xem-quang-cao/#t=" + ticket);
    return;
  }
  if (!/^\d{4,5}$/.test(port || "") || Number(port) < 1024 || Number(port) > 65535 ||
      !/^[a-f0-9]{32}$/.test(token || "")) return;

  const status = document.getElementById("statusText");
  const button = document.getElementById("startBtn");
  const countdown = document.getElementById("countdownLabel");
  const progress = document.getElementById("barFill");
  const callback = "http://127.0.0.1:" + port + "/ad-done?token=" + token;

  async function confirmGame() {
    button.hidden = true;
    status.textContent = "Đang gửi xác nhận đến game trên máy này…";
    try {
      const response = await fetch(callback, {
        method: "GET", mode: "cors", credentials: "omit", cache: "no-store",
        redirect: "error", referrerPolicy: "no-referrer", signal: AbortSignal.timeout(8000)
      });
      if (!response.ok || await response.text() !== "ok") throw Error("Missing game confirmation");
      countdown.textContent = "Hoàn tất ✓";
      status.textContent = "Game đã xác nhận. Hãy quay lại Creation Lab để nhận tăng tốc.";
    } catch {
      status.textContent = "Chưa kết nối được với game. Giữ game mở trên máy này và cho phép trình duyệt kết nối mạng cục bộ nếu được hỏi. Nếu đã đóng lượt này, hãy mở lại từ game.";
      button.textContent = "Gửi lại xác nhận";
      button.onclick = confirmGame;
      button.hidden = false;
    }
  }

  const waitButton = document.getElementById("waitBtn");
  const sponsor = document.getElementById("sponsorLink");
  sponsor.hidden = true;
  button.hidden = waitButton.hidden = false;
  status.textContent = "Bấm Xem quảng cáo để mở tab mới và bắt đầu đếm 20 giây. Giữ game và trang này mở.";
  button.onclick = () => start(true);
  waitButton.onclick = () => start(false);
  function start(withSponsor) {
    button.hidden = waitButton.hidden = true;
    button.onclick = waitButton.onclick = null;
    if (withSponsor) {
      sponsor.textContent = "Mở lại quảng cáo ↗";
      sponsor.hidden = false;
      sponsor.click();
    }
    status.textContent = "Giữ game và trang này mở đến khi hết giờ. Trình duyệt có thể hỏi quyền kết nối với game trên máy này.";
    document.getElementById("progressBox").hidden = false;
    const end = performance.now() + progress.max * 1000;
    function tick() {
      const left = Math.max(0, Math.ceil((end - performance.now()) / 1000));
      countdown.textContent = left + "s";
      progress.value = progress.max - left;
      if (left > 0) setTimeout(tick, 250);
      else confirmGame();
    }
    tick();
  }
})();
