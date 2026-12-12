// Trang nạp Gem /topup: HTML/JS tĩnh do LumiServer phục vụ. Đăng nhập bằng tài khoản game,
// chọn gói (giá do server quyết định), chọn kênh, tạo đơn rồi chuyển sang trang thanh toán của kênh.
// Token giữ trong sessionStorage (đóng tab là mất). Chữ từ server đưa vào bằng textContent.
"use strict";

const TOKEN_KEY = "lumiTopupToken";
const $ = (id) => document.getElementById(id);
const vnd = new Intl.NumberFormat("vi-VN");
const num = new Intl.NumberFormat("en-US");

let packages = [];
let providers = [];
let chosen = null;
let busy = false;

class ApiError extends Error {
  constructor(status, code, message) { super(message); this.status = status; this.code = code; }
}

async function api(path, { method = "GET", body, key } = {}) {
  const headers = { Accept: "application/json" };
  const token = sessionStorage.getItem(TOKEN_KEY);
  if (token) headers.Authorization = "Bearer " + token;
  if (body !== undefined) headers["Content-Type"] = "application/json";
  if (key) headers["Idempotency-Key"] = key;

  let response;
  try {
    response = await fetch(path, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) });
  } catch {
    throw new ApiError(0, "NETWORK", "No connection to the server.");
  }
  const data = await response.json().catch(() => null);
  if (!response.ok) {
    const code = data && data.code ? data.code : "HTTP_" + response.status;
    const message = (data && (data.detail || data.title)) || "The server refused the request.";
    if (token && (response.status === 401 || code === "ACCOUNT_SUSPENDED")) signOut(message);
    throw new ApiError(response.status, code, message);
  }
  return data;
}

// ---------------------------------------------------------------- Đăng nhập

function signedIn() { return !!sessionStorage.getItem(TOKEN_KEY); }

function signOut(message) {
  sessionStorage.removeItem(TOKEN_KEY);
  $("minor-note").hidden = true;
  $("account").hidden = true;
  $("history-section").hidden = true;
  $("login").hidden = false;
  $("login-error").textContent = message || "";
  renderCheckout();
}

async function signIn(event) {
  event.preventDefault();
  $("login-button").disabled = true;
  $("login-error").textContent = "";
  try {
    const auth = await api("/api/v1/auth/login", {
      method: "POST",
      body: { username: $("login-user").value.trim(), password: $("login-pass").value }
    });
    sessionStorage.setItem(TOKEN_KEY, auth.accessToken);
    $("login-pass").value = "";
    $("who").textContent = auth.displayName;
    await showAccount();
  } catch (error) {
    $("login-error").textContent = error.message;
  } finally {
    $("login-button").disabled = false;
  }
}

async function showAccount() {
  // Dưới 18 tuổi (isMinor từ /auth/me): hiện lời nhắc cần phụ huynh đồng ý trước khi nạp, không chặn
  api("/api/v1/auth/me").then((me) => { $("minor-note").hidden = me.isMinor !== true; }).catch(() => {});
  $("login").hidden = true;
  $("account").hidden = false;
  $("history-section").hidden = false;
  renderCheckout();
  await refreshAccount();
}

async function refreshAccount() {
  const [gems, orders] = await Promise.all([api("/api/v1/gems/me"), api("/api/v1/payments/orders")]);
  $("balance").textContent = num.format(gems.balance);
  renderOrders(orders.items);
}

// ---------------------------------------------------------------- Gói và kênh

function renderPackages() {
  const host = $("packages");
  host.replaceChildren();
  for (const pack of packages) {
    const card = document.createElement("button");
    card.type = "button";
    card.className = "package";
    card.setAttribute("role", "listitem");
    card.setAttribute("aria-pressed", String(chosen === pack));

    const icon = document.createElement("span");
    icon.className = "gem big";
    const name = document.createElement("span");
    name.className = "name";
    name.textContent = pack.name;
    const amount = document.createElement("span");
    amount.className = "amount";
    amount.textContent = num.format(pack.totalGems) + " Gems";
    const bonus = document.createElement("span");
    bonus.className = "bonus";
    bonus.textContent = pack.bonusGems > 0 ? `${num.format(pack.gems)} + ${num.format(pack.bonusGems)} bonus` : "";
    const price = document.createElement("span");
    price.className = "price";
    price.textContent = vnd.format(pack.priceVnd) + " ₫";

    card.append(icon, name, amount, bonus, price);
    card.addEventListener("click", () => { chosen = pack; renderPackages(); renderCheckout(); });
    host.append(card);
  }
}

function renderCheckout() {
  const section = $("checkout");
  section.hidden = !chosen;
  if (!chosen) return;
  $("chosen").textContent = `${num.format(chosen.totalGems)} Gems (${vnd.format(chosen.priceVnd)} ₫)`;

  const host = $("providers");
  host.replaceChildren();
  if (!signedIn()) {
    $("checkout-status").textContent = "Sign in above to buy this package.";
    return;
  }
  for (const provider of providers) {
    const button = document.createElement("button");
    button.className = "primary";
    button.textContent = provider.available ? "Pay with " + provider.name : provider.name + " (coming soon)";
    button.disabled = !provider.available || busy;
    button.addEventListener("click", () => pay(provider.id));
    host.append(button);
  }
  $("checkout-status").textContent = "";
}

async function pay(providerId) {
  if (busy || !chosen) return;
  busy = true;
  renderCheckout();
  $("checkout-status").textContent = "Creating your order…";
  try {
    const order = await api("/api/v1/payments/orders", {
      method: "POST",
      body: { packageId: chosen.id, provider: providerId },
      key: crypto.randomUUID ? crypto.randomUUID() : String(Date.now()) + Math.random()
    });
    const checkout = await api(`/api/v1/payments/orders/${order.id}/checkout`);
    $("checkout-status").textContent = `Order ${order.orderCode} created. Opening the payment page…`;
    window.location.assign(checkout.redirectUrl);
  } catch (error) {
    $("checkout-status").textContent = error.message;
    busy = false;
    renderCheckout();
    $("checkout-status").textContent = error.message;
  }
}

// ---------------------------------------------------------------- Lịch sử đơn

function cell(text, className) {
  const td = document.createElement("td");
  td.textContent = text;
  if (className) td.className = className;
  return td;
}

function renderOrders(orders) {
  const rows = $("orders");
  rows.replaceChildren();
  if (!orders.length) {
    const tr = document.createElement("tr");
    const td = cell("No orders yet.", "muted");
    td.colSpan = 6;
    tr.append(td);
    rows.append(tr);
    return;
  }
  for (const order of orders) {
    const tr = document.createElement("tr");
    tr.append(
      cell(order.orderCode),
      cell(num.format(order.gems)),
      cell(vnd.format(order.amountVnd) + " ₫"),
      cell(order.provider === "vnpay" ? "VNPay" : "SePay"),
      cell(order.status, "status-" + order.status),
      cell(new Date(order.createdAt).toLocaleString("en-GB", { dateStyle: "medium", timeStyle: "short" }))
    );
    rows.append(tr);
  }
}

// ---------------------------------------------------------------- Khởi động

document.addEventListener("DOMContentLoaded", async () => {
  $("login-form").addEventListener("submit", signIn);
  $("logout").addEventListener("click", () => signOut(""));
  // Quay lại tab (sau khi thanh toán ở tab khác): cập nhật số Gem và trạng thái đơn
  document.addEventListener("visibilitychange", () => {
    if (document.visibilityState === "visible" && signedIn()) refreshAccount().catch(() => {});
  });

  try {
    const [packageList, providerList] = await Promise.all([
      api("/api/v1/gems/packages"),
      api("/api/v1/payments/providers")
    ]);
    packages = packageList.items;
    providers = providerList.items;
    renderPackages();
  } catch (error) {
    $("packages").textContent = error.message;
  }

  if (!signedIn()) {
    signOut("");
    return;
  }
  try {
    const me = await api("/api/v1/auth/me");
    $("who").textContent = me.displayName;
    await showAccount();
  } catch (error) {
    signOut(error.status === 401 ? "Your session expired. Sign in again." : error.message);
  }
});
