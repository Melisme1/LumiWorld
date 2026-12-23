// AnKhang_creature10 launches this page with a temporary loopback port and a one-use GUID.
// The released client uses a server ticket. Never forward either credential to the sponsor.
import { bind, say } from "./i18n.js?v=30";
(() => {
  const statusEl = document.getElementById("statusText");
  say(statusEl, "lab.open_from_game");
  say(document.getElementById("startBtn"), "ad.start");
  say(document.getElementById("sponsorLink"), "lab.sponsor");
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
    say(status, "lab.sending");
    try {
      const response = await fetch(callback, {
        method: "GET", mode: "cors", credentials: "omit", cache: "no-store",
        redirect: "error", referrerPolicy: "no-referrer", signal: AbortSignal.timeout(8000)
      });
      if (!response.ok || await response.text() !== "ok") throw Error("Missing game confirmation");
      say(countdown, "ad.done_badge");
      say(status, "lab.confirmed");
    } catch {
      say(status, "lab.no_game");
      say(button, "lab.resend");
      button.onclick = confirmGame;
      button.hidden = false;
    }
  }

  const waitButton = document.getElementById("waitBtn");
  const sponsor = document.getElementById("sponsorLink");
  sponsor.hidden = true;
  button.hidden = waitButton.hidden = false;
  say(status, "lab.ready");
  button.onclick = () => start(true);
  waitButton.onclick = () => start(false);
  function start(withSponsor) {
    button.hidden = waitButton.hidden = true;
    button.onclick = waitButton.onclick = null;
    if (withSponsor) {
      say(sponsor, "ad.reopen");
      sponsor.hidden = false;
      sponsor.click();
    }
    say(status, "lab.keep_open");
    document.getElementById("progressBox").hidden = false;
    const end = performance.now() + progress.max * 1000;
    function tick() {
      const left = Math.max(0, Math.ceil((end - performance.now()) / 1000));
      bind(countdown, () => left + "s");
      progress.value = progress.max - left;
      if (left > 0) setTimeout(tick, 250);
      else confirmGame();
    }
    tick();
  }
})();
