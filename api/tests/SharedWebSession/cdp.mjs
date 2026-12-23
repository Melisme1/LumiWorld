// Minimal CDP driver for a throwaway headless Edge profile (local test only).
import { spawn } from "node:child_process";
import { mkdtempSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";

const EDGE = "C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe";
const port = 9333 + Math.floor(Math.random() * 500);
const profile = mkdtempSync(join(tmpdir(), "lumi-cdp-"));
export const browser = spawn(EDGE, [`--remote-debugging-port=${port}`, `--user-data-dir=${profile}`,
  "--headless=new", "--no-first-run", "--disable-extensions", "--no-default-browser-check", "--disable-popup-blocking", "about:blank"], { stdio: "ignore" });

export const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
async function json(path, method = "GET") {
  for (let i = 0; i < 50; i++) {
    try { const r = await fetch(`http://127.0.0.1:${port}${path}`, { method }); return await r.json(); }
    catch { await sleep(200); }
  }
  throw new Error("CDP not reachable");
}

export async function targets() { return (await json("/json/list")).filter((t) => t.type === "page"); }

export async function attach(target) {
  const ws = new WebSocket(target.webSocketDebuggerUrl);
  await new Promise((r, j) => { ws.onopen = r; ws.onerror = j; });
  let id = 0; const pending = new Map();
  ws.onmessage = (m) => { const d = JSON.parse(m.data); if (d.id && pending.has(d.id)) { pending.get(d.id)(d); pending.delete(d.id); } };
  const send = (method, params = {}) => new Promise((r) => { const n = ++id; pending.set(n, r); ws.send(JSON.stringify({ id: n, method, params })); });
  const evaluate = async (expr) => {
    const r = await send("Runtime.evaluate", { expression: expr, awaitPromise: true, returnByValue: true, userGesture: true });
    if (r.result?.exceptionDetails) return { error: r.result.exceptionDetails.exception?.description || r.result.exceptionDetails.text };
    return r.result?.result?.value;
  };
  const go = async (url) => { await send("Page.enable"); await send("Page.navigate", { url }); await sleep(1500); };
  const click = async (selector) => {
    const box = await evaluate(`(()=>{const r=document.querySelector(${JSON.stringify(selector)}).getBoundingClientRect();return {x:r.x+r.width/2,y:r.y+r.height/2}})()`);
    for (const type of ["mousePressed", "mouseReleased"])
      await send("Input.dispatchMouseEvent", { type, x: box.x, y: box.y, button: "left", clickCount: 1 });
  };
  return { send, evaluate, go, click, close: () => ws.close() };
}

export async function newTab(url) {
  const t = await json(`/json/new?${encodeURIComponent(url)}`, "PUT");
  await sleep(1500);
  return attach(t);
}

export async function first() { const t = await targets(); return attach(t.find((x) => x.url === "about:blank") || t[0]); }
export function done() { try { browser.kill(); } catch {} }
