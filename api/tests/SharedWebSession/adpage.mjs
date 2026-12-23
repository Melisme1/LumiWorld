// Trang /xem-quang-cao/ mở từ game: chỉ phần xem quảng cáo, tách khỏi phiên đăng nhập web.
// Chỉ chạy với server thử cục bộ (lumi_test) mà ads.directLinkUrl trỏ tới địa chỉ giả (vd https://ad.invalid/x):
//   node adpage.mjs http://127.0.0.1:18130 [thư-mục-ảnh]
// Bước vé hết hạn cần psql: đặt PGPASSWORD (và PGHOST/PGUSER/PGDATABASE nếu khác localhost/lumi_app/lumi_test).
import { spawnSync } from "node:child_process";
import { createHash } from "node:crypto";
import { writeFileSync } from "node:fs";
import { first, newTab, targets, sleep, done } from "./cdp.mjs";
const B = process.argv[2] || "http://127.0.0.1:18130";
const shots = process.argv[3];
if (!/^http:\/\/(127\.0\.0\.1|localhost)(:\d+)?$/.test(B)) throw new Error("Local test servers only");
let failed = 0;
const out = (k, v, want) => { const ok = want === undefined || JSON.stringify(v) === JSON.stringify(want); if (!ok) failed++; console.log((ok ? "PASS " : "FAIL ") + k.padEnd(52), JSON.stringify(v)); };
const call = (method, path, body, token) => fetch(B + path, { method, headers: { "Content-Type": "application/json", ...(token ? { Authorization: "Bearer " + token } : {}) }, body: body === undefined ? undefined : JSON.stringify(body) }).then(async (r) => ({ status: r.status, body: await r.json().catch(() => null) }));
const post = (path, body, token) => call("POST", path, body, token);
const mk = () => ({ user: "ap" + Math.floor(Math.random() * 1e6), pass: "T" + crypto.randomUUID().replaceAll("-", "").slice(0, 14) });
const gameToken = async (u) => (await post("/api/v1/auth/game/start", {}, (await post("/api/v1/auth/game/login", { username: u.user, password: u.pass, deviceLabel: "Test - Windows" })).body.accessToken)).body.accessToken;
const issue = async (token) => { const r = await post("/api/v1/ads/tickets", { purpose: "lab_speedup", contextId: "chamber-0" }, token); if (!r.body?.watchUrl) throw new Error("issue failed: " + r.status + " " + JSON.stringify(r.body)); return { id: r.body.ticketId, url: r.body.watchUrl, raw: r.body.watchUrl.split("#t=")[1] }; };
const ticketState = async (t, token) => (await call("GET", "/api/v1/ads/tickets/" + t.id, undefined, token)).body?.status;
const state = `(()=>{const q=(s)=>document.querySelector(s);const vis=(id)=>{const e=document.getElementById(id);return !!e&&!e.hidden&&e.getClientRects().length>0};return {
  status:q('#adStatus')?.textContent||'', countdown:q('#adCountdown')?.textContent||'', start:vis('adStart'), skip:vis('adSkip'), sponsor:vis('adSponsor'),
  sponsorHref:q('#adSponsor')?.getAttribute('href')||'', mark:window.__mark||0}})()`;
const chrome = `(()=>({topbar:!!document.querySelector('.topbar,header,nav#mainNav'), userChip:!!document.getElementById('userChip'), footer:!!document.querySelector('main footer,body>footer'),
  scripts:[...document.scripts].map(s=>s.src.replace(location.origin,'')), loaded:performance.getEntriesByType('resource').map(e=>e.name.replace(location.origin,'')).filter(n=>/\\.js|\\/api\\//.test(n))}))()`;
const webSession = (tab) => tab.evaluate(`fetch('/api/v1/auth/web/session',{headers:{'X-Lumi-Tab':'web','X-Lumi-Web':'1',Accept:'application/json'},credentials:'same-origin'}).then(async r=>({status:r.status,body:await r.json().catch(()=>null)}))`);
const cookieHash = async (tab) => { const r = await tab.send("Network.getCookies", { urls: [B + "/"] }); const c = (r.result?.cookies || []).find((x) => /Lumi-Web/.test(x.name)); return c ? createHash("sha256").update(c.value).digest("hex").slice(0, 12) : null; };
const waitFor = async (tab, expr, ms = 30000) => { const end = Date.now() + ms; while (Date.now() < end) { if (await tab.evaluate(expr)) return true; await sleep(500); } return false; };
const shoot = async (tab, name, w, h) => {
  if (!shots) return;
  await tab.send("Emulation.setDeviceMetricsOverride", { width: w, height: h, deviceScaleFactor: 1, mobile: w < 600 });
  await sleep(600);
  const fit = await tab.evaluate("({scroll:document.documentElement.scrollHeight>innerHeight+1, wide:document.documentElement.scrollWidth>innerWidth+1})");
  out(`layout ${name} ${w}x${h} no scrollbars`, fit, { scroll: false, wide: false });
  const r = await tab.send("Page.captureScreenshot", { format: "png" });
  writeFileSync(`${shots}/${name}-${w}x${h}.png`, Buffer.from(r.result.data, "base64"));
};
const psql = (sql) => spawnSync("psql", ["-h", process.env.PGHOST || "localhost", "-U", process.env.PGUSER || "lumi_app", "-d", process.env.PGDATABASE || "lumi_test", "-At", "-c", sql], { encoding: "utf8" });

try {
  const u1 = mk(), u2 = mk();
  for (const u of [u1, u2]) await post("/api/v1/auth/register", { username: u.user, password: u.pass, confirmPassword: u.pass, birthYear: 2000, acceptTerms: true });
  const g1 = await gameToken(u1), g2 = await gameToken(u2);

  // Web tab A signed in as u2; the game plays as u1.
  const a = await first();
  await a.go(B + "/dang-nhap/");
  await a.evaluate(`(()=>{const set=(el,v)=>{el.value=v;el.dispatchEvent(new Event('input',{bubbles:true}));};set(document.getElementById('authUsername'),${JSON.stringify(u2.user)});set(document.getElementById('authPassword'),${JSON.stringify(u2.pass)});document.getElementById('authUsername').form.requestSubmit();return 1})()`);
  await sleep(2500);
  const before = await webSession(a), cookieBefore = await cookieHash(a);
  out("web tab A signed in (other account than the game)", [before.status, !!before.body?.playerId, !!cookieBefore], [200, true, true]);

  // 1. Normal flow: page shows only the ad part, opens the (fake) ad tab, counts, completes; game claims.
  const t1 = await issue(g1);
  const c = await newTab(B + t1.url);
  const ui = await c.evaluate(chrome);
  out("ad page has no menu, account chip or footer", [ui.topbar, ui.userChip, ui.footer], [false, false, false]);
  out("ad page loads no session/api script", ui.loaded.filter((n) => /session\.js|api\.js/.test(n)), []);
  out("ad page makes no auth call", ui.loaded.filter((n) => /\/api\/v1\/auth/.test(n)), []);
  out("ticket removed from address bar", await c.evaluate("location.hash"), "");
  out("buttons shown", (await c.evaluate(state)).start && (await c.evaluate(state)).skip, true);
  await shoot(c, "ready", 1280, 720);
  await shoot(c, "ready", 360, 640);
  await c.send("Emulation.clearDeviceMetricsOverride");
  const tabsBefore = (await targets()).length;
  await c.click("#adStart");
  await sleep(2500);
  const s1 = await c.evaluate(state);
  out("ad tab opened to the fake ad address", (await targets()).some((t) => t.url.includes("ad.invalid")) && (await targets()).length > tabsBefore, true);
  out("status while counting", s1.status, "Giữ trang này mở trong khi xem quảng cáo ở tab mới.");
  out("reopen-ad link shown", [s1.sponsor, s1.sponsorHref.startsWith("https://ad.invalid")], [true, true]);
  await shoot(c, "counting", 1280, 720);
  await shoot(c, "counting", 360, 640);
  await c.send("Emulation.clearDeviceMetricsOverride");
  out("page completes after the countdown", await waitFor(c, "document.getElementById('adCountdown').textContent.includes('Hoàn tất')", 35000), true);
  out("done message", (await c.evaluate(state)).status, "Đã đủ thời gian! Quay lại LumiWorld và bấm Claim Reward để tăng tốc ấp trứng.");
  await shoot(c, "done", 1280, 720);
  await shoot(c, "done", 360, 640);
  await c.send("Emulation.clearDeviceMetricsOverride");
  out("game sees Completed", await ticketState(t1, g1), "Completed");
  out("game claims the reward", (await post(`/api/v1/ads/tickets/${t1.id}/claim`, {}, g1)).status, 200);
  const after = await webSession(a), cookieAfter = await cookieHash(a);
  out("web session unchanged (same session, same cookie)", [after.status, after.body?.sessionId === before.body?.sessionId, cookieAfter === cookieBefore], [200, true, true]);

  // 2. Used, invalid, missing ticket.
  const used = await newTab(B + t1.url);
  await used.click("#adSkip"); await sleep(1500);
  out("used ticket", (await used.evaluate(state)).status, "Lượt quảng cáo này đã được nhận thưởng rồi.");
  const bad = await newTab(B + "/xem-quang-cao/#t=" + "A".repeat(32));
  await bad.click("#adSkip"); await sleep(1500);
  out("unknown ticket", (await bad.evaluate(state)).status, "Liên kết xem quảng cáo không hợp lệ. Hãy mở lại từ trong game (Creation Lab → Speed Up → Watch Ad).");
  const none = await newTab(B + "/xem-quang-cao/"); await sleep(500);
  const n = await none.evaluate(state);
  out("opened directly without a ticket", [n.status, n.start, n.skip], ["Hãy mở trang này từ trong game: Creation Lab → Speed Up → Watch Ad.", false, false]);
  await shoot(none, "no-ticket", 360, 640);

  // 3. Reload while counting resumes the same ticket; logout in another tab does not touch the page.
  const t2 = await issue(g1);
  const r = await newTab(B + t2.url);
  await r.click("#adSkip"); await sleep(5000);
  await r.go(B + "/xem-quang-cao/"); await sleep(500);
  out("after reload the ticket is kept", (await r.evaluate(state)).skip, true);
  await r.click("#adSkip"); await sleep(1500);
  const left = parseInt((await r.evaluate(state)).countdown, 10);
  out("countdown resumes, not restarted", left > 0 && left <= 16, true);
  await r.evaluate("window.__mark=1");
  await a.evaluate("document.getElementById('logoutBtn')?.click(); true"); await sleep(2500);
  out("web tab A logged out", (await webSession(a)).status, 401);
  const rs = await r.evaluate(state);
  out("ad page not reloaded by logout elsewhere", [rs.mark, /\d+s|Hoàn tất/.test(rs.countdown)], [1, true]);
  out("reloaded ticket still completes", await waitFor(r, "document.getElementById('adCountdown').textContent.includes('Hoàn tất')", 30000), true);

  // 4. Browser blocks the ad tab: counting still runs, link to reopen shown.
  const t3 = await issue(g1);
  const p = await newTab(B + t3.url);
  await p.evaluate("window.open=()=>null; true");
  await p.click("#adStart"); await sleep(2000);
  const ps = await p.evaluate(state);
  out("blocked ad tab: message and reopen link", [ps.status, ps.sponsor], ["Tab quảng cáo chưa mở. Bấm liên kết bên dưới để mở lại. Bộ đếm vẫn chạy.", true]);
  out("blocked ad tab: still counting", /\d+s/.test(ps.countdown), true);

  // 5. Same tab receives a new ticket (only the # changes).
  const t4 = await issue(g2), t5 = await issue(g2);
  const h = await newTab(B + t4.url);
  await h.evaluate(`location.hash='#t=${t5.raw}'; true`); await sleep(2000);
  await h.click("#adSkip"); await sleep(1500);
  out("new ticket in the same tab is used", [await ticketState(t5, g2), (await ticketState(t4, g2)) !== "Started"], ["Started", true]);

  // 5b. Same ticket again in the hash is cleared from the address bar; game session replaced shows its message.
  await h.evaluate(`location.hash='#t=${t5.raw}'; true`); await sleep(800);
  out("same ticket hash cleared", await h.evaluate("location.hash"), "");
  const t7 = await issue(g1);
  { // a second device takes over u1's game session
    const tok = (await post("/api/v1/auth/game/login", { username: u1.user, password: u1.pass, deviceLabel: "Test 2 - Windows" })).body.accessToken;
    const s = await post("/api/v1/auth/game/start", {}, tok);
    const c2 = await post("/api/v1/auth/game/confirm", { challengeId: s.body?.challengeId }, tok);
    out("second device took over", [s.status, c2.status], [409, 200]);
  }
  const sr = await newTab(B + t7.url);
  await sr.click("#adSkip"); await sleep(1500);
  const srs = await sr.evaluate(state);
  out("game session replaced", [srs.status, srs.start, srs.skip], ["Phiên chơi trong game đã thay đổi. Hãy quay lại game và bấm xem quảng cáo lần nữa.", false, false]);

  // 6. Expired ticket (needs psql access to lumi_test).
  if (process.env.PGPASSWORD) {
    const t6 = await issue(g2);
    const e = psql(`update ad_tickets set expires_at = now() - interval '1 minute' where id = '${t6.id}'`);
    const x = await newTab(B + t6.url);
    await x.click("#adSkip"); await sleep(1500);
    out("expired ticket", [e.status, (await x.evaluate(state)).status], [0, "Liên kết đã hết hạn. Hãy quay lại game và bấm xem quảng cáo lần nữa."]);
  } else console.log("SKIP expired ticket (no PGPASSWORD)");
} catch (e) { failed++; console.log("ERROR", e.stack || e.message); }
finally { done(); console.log(failed ? failed + " step(s) failed" : "all steps passed"); process.exitCode = failed ? 1 : 0; }
