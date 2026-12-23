// Multi-tab check of the shared player web session. Run only against a local test server (lumi_test):
//   node check.mjs http://127.0.0.1:18130   (server with Sessions__Enabled=true; needs Microsoft Edge)
import { first, newTab, sleep, done } from "./cdp.mjs";
const B = process.argv[2] || "http://127.0.0.1:18130";
if (!/^http:\/\/(127\.0\.0\.1|localhost)(:\d+)?$/.test(B)) throw new Error("Local test servers only");
let failed = 0;
// Prints each step and counts it as failed when it differs from the expected value.
const out = (k, v, want) => { const ok = want === undefined || JSON.stringify(v) === JSON.stringify(want); if (!ok) failed++; console.log((ok ? "PASS " : "FAIL ") + k.padEnd(44), JSON.stringify(v)); };
const post = (path, body, token) => fetch(B + path, { method: "POST", headers: { "Content-Type": "application/json", ...(token ? { Authorization: "Bearer " + token } : {}) }, body: JSON.stringify(body) }).then(async (r) => ({ status: r.status, body: await r.json().catch(() => null) }));
const mk = () => ({ user: "mt" + Math.floor(Math.random() * 1e6), pass: "T" + crypto.randomUUID().replaceAll("-", "").slice(0, 14) });
const u1 = mk(), u2 = mk();
const signed = `({path:location.pathname, signedIn: !!document.getElementById('userChip') && !document.getElementById('userChip').hidden, name: document.getElementById('userNameLabel')?.textContent || ''})`;
const login = async (tab, u) => {
  await tab.go(B + "/dang-nhap/");
  await tab.evaluate(`(()=>{const set=(el,v)=>{el.value=v;el.dispatchEvent(new Event('input',{bubbles:true}));};set(document.getElementById('authUsername'),${JSON.stringify(u.user)});set(document.getElementById('authPassword'),${JSON.stringify(u.pass)});document.getElementById('authUsername').form.requestSubmit();return 1})()`);
  await sleep(2500);
};
try {
  for (const u of [u1, u2]) await post("/api/v1/auth/register", { username: u.user, password: u.pass, confirmPassword: u.pass, birthYear: 2000, acceptTerms: true });
  const game = (await post("/api/v1/auth/game/start", {}, (await post("/api/v1/auth/game/login", { username: u1.user, password: u1.pass, deviceLabel: "Test - Windows" })).body.accessToken)).body.accessToken;
  const a = await first();
  await login(a, u1);
  out("tab A after login", (await a.evaluate(signed)).signedIn, true);
  const b = await newTab(B + "/huong-dan/"); await sleep(800);
  out("tab B /huong-dan/ (new tab)", (await b.evaluate(signed)).name, u1.user);
  const ticket = await post("/api/v1/ads/tickets", { purpose: "lab_speedup", contextId: "chamber-0" }, game);
  const c = await newTab(B + ticket.body.watchUrl); await sleep(800);
  out("tab C /xem-quang-cao/ shows no account", (await c.evaluate(signed)).signedIn, false);
  out("tab C ad status", await c.evaluate("document.getElementById('adStatus').textContent"));
  const t = await newTab(B + "/topup/"); await sleep(1500);
  out("tab D /topup/ signed in", await t.evaluate("!document.getElementById('account')?.hidden && (document.getElementById('who')?.textContent||'')"), u1.user);
  const acc = await newTab(B + "/tai-khoan/"); await sleep(1500);
  out("tab E /tai-khoan/", (await acc.evaluate(signed)).name, u1.user);
  // logout in tab B -> others update without reload
  await b.evaluate("document.querySelector('[data-logout], #logoutBtn, #userLogout, button[id*=ogout]')?.click(); true");
  await sleep(2500);
  out("tab B after its logout", (await b.evaluate(signed)).signedIn, false);
  out("tab A after logout in B (no reload)", (await a.evaluate(signed)).signedIn, false);
  out("tab D /topup/ after logout in B", await t.evaluate("document.getElementById('account')?.hidden"), true);
  const hb = await post("/api/v1/auth/game/heartbeat", {}, game);
  out("game heartbeat after web logout", [hb.status, hb.body?.state || hb.body?.code], [200, "active"]);
  // sign in as another account in tab A -> tab B follows
  await login(a, u2);
  await sleep(1500);
  out("tab A signed in as user 2", (await a.evaluate(signed)).name, u2.user);
  await b.send("Page.bringToFront"); await sleep(2000);
  out("tab B follows user 2", (await b.evaluate(signed)).name, u2.user);
} catch (e) { failed++; console.log("ERROR", e.message); }
finally { done(); console.log(failed ? failed + " step(s) failed" : "all steps passed"); process.exitCode = failed ? 1 : 0; }
