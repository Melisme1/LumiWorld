// Trang nạp Gem /topup: HTML/JS tĩnh do LumiServer phục vụ. Đăng nhập bằng tài khoản game,
// chọn gói (giá do server quyết định), chọn kênh, tạo đơn rồi chuyển sang trang thanh toán của kênh.
import { api, assertSession, contextReady, getSession, logoutSession, setSignedOutHandler, webLogin } from "/assets/js/api.js?v=30";
import { packageName, orderStatus, num } from "./labels.js?v=30";
import { t, bind, say, fmt, onLang } from "/assets/js/i18n.js?v=30";
const $ = (id) => document.getElementById(id);

let packages = [];
let providers = [];
let chosen = null;
let busy = false;

let displayed = null;
let lastOrders = null;
say($("package-status"), "topup.loading_packages");
function playerLabel(me) {
  return me.displayName && me.displayName !== me.username ? me.displayName + " (@" + me.username + ")" : me.username;
}
function signedIn() { return !!displayed && displayed === getSession(); }

/** render: () => chuỗi theo ngôn ngữ hiện tại, hoặc null để xoá. */
function loginError(render) { bind($("login-error"), render); }

function signOut(messageKey) {
  displayed = null;
  busy = false;
  chosen = null;
  $("who").textContent = "";
  $("login-user").value = "";
  bind($("chosen"), null);
  if (packages.length) renderPackages();
  $("login-pass").value = "";
  bind($("balance"), () => "—");
  lastOrders = null;
  $("orders").replaceChildren();
  $("providers").replaceChildren();
  bind($("checkout-status"), null);
  $("minor-note").hidden = true;
  $("account").hidden = true;
  $("history-section").hidden = true;
  $("login").hidden = false;
  $("login-button").disabled = false;
  loginError(messageKey ? () => t(messageKey) : null);
  renderCheckout();
}

async function signIn(event) {
  event.preventDefault();
  $("login-button").disabled = true;
  loginError(null);
  try {
    const auth = await webLogin("login", { username: $("login-user").value.trim(), password: $("login-pass").value });
    $("login-pass").value = "";
    $("who").textContent = playerLabel(auth);
    await showAccount();
  } catch (error) {
    if (!displayed) loginError(() => error.message + (getSession() ? " " + t("topup.reload_retry") : ""));
  } finally {
    $("login-button").disabled = !!getSession() && !displayed;
  }
}

async function showAccount() {
  displayed = getSession();
  assertSession(displayed);
  // Dưới 18 tuổi (isMinor từ /auth/me): hiện lời nhắc cần phụ huynh đồng ý trước khi nạp, không chặn
  api("/api/v1/auth/me").then((me) => { $("minor-note").hidden = me.isMinor !== true; }).catch(() => {});
  $("login").hidden = true;
  $("account").hidden = false;
  $("history-section").hidden = false;
  renderCheckout();
  const owner = displayed;
  try { await refreshAccount(); }
  catch {
    if (owner === displayed) {
      const row = document.createElement("tr");
      const td = cell("", "muted");
      say(td, "topup.account_failed");
      td.colSpan = 6;
      row.append(td);
      $("orders").replaceChildren(row);
    }
  }
}

async function refreshAccount() {
  const owner = displayed;
  assertSession(owner);
  const [gems, orders] = await Promise.all([api("/api/v1/gems/me"), api("/api/v1/payments/orders")]);
  assertSession(owner);
  bind($("balance"), () => fmt.gems(gems.balance));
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
    card.setAttribute("aria-pressed", String(chosen === pack));

    const icon = document.createElement("span");
    icon.className = "crystals";
    icon.setAttribute("aria-hidden", "true");
    const details = document.createElement("span");
    details.className = "details";
    const name = document.createElement("span");
    name.className = "name";
    name.textContent = packageName(pack);
    const amount = document.createElement("strong");
    amount.className = "amount";
    amount.textContent = fmt.gems(pack.totalGems);
    const bonus = document.createElement("span");
    bonus.className = "bonus";
    bonus.textContent = t("topup.base", { gems: fmt.num(pack.gems) });
    if (pack.bonusGems > 0) {
      const extra = document.createElement("b");
      extra.textContent = " + " + t("topup.bonus", { gems: fmt.num(pack.bonusGems) });
      bonus.append(extra);
    }
    details.append(name, amount, bonus);
    const price = document.createElement("span");
    price.className = "price";
    price.textContent = fmt.money(pack.priceVnd);
    const selected = document.createElement("span");
    selected.className = "selected";
    selected.textContent = t("topup.selected");

    card.append(icon, details, price, selected);
    card.addEventListener("click", () => {
      chosen = pack;
      // Giữ nguyên phần tử đang có focus khi chọn bằng bàn phím.
      for (const item of host.children) item.setAttribute("aria-pressed", String(item === card));
      renderCheckout();
    });
    host.append(card);
  }
}

/** relabel = chỉ vẽ lại nút theo ngôn ngữ mới, giữ nguyên dòng trạng thái (ví dụ lỗi vừa báo). */
function renderCheckout(relabel = false) {
  const section = $("checkout");
  section.hidden = !chosen;
  if (!chosen) return;
  const pack = chosen;
  bind($("chosen"), () => `${packageName(pack)} · ${fmt.gems(pack.totalGems)} · ${fmt.money(pack.priceVnd)}`);
  $("payment-note").hidden = !signedIn() || busy;
  if (!relabel) $("checkout-status").className = busy ? "processing" : "";

  const host = $("providers");
  host.replaceChildren();
  if (!signedIn()) {
    if (!relabel) say($("checkout-status"), "topup.login_first");
    return;
  }
  for (const provider of providers) {
    const button = document.createElement("button");
    button.className = provider.available ? "btn btn-primary" : "btn unavailable";
    button.textContent = t(provider.available ? "topup.pay_with" : "topup.unavailable", { name: provider.name });
    button.disabled = !provider.available || busy;
    button.addEventListener("click", () => pay(provider.id));
    host.append(button);
  }
  if (!relabel) say($("checkout-status"), busy ? "topup.creating" : null);
}

async function pay(providerId) {
  if (busy || !chosen || !signedIn()) return;
  const owner = displayed;
  busy = true;
  renderCheckout();
  try {
    assertSession(owner);
    const order = await api("/api/v1/payments/orders", {
      method: "POST",
      body: { packageId: chosen.id, provider: providerId },
      key: crypto.randomUUID ? crypto.randomUUID() : String(Date.now()) + Math.random()
    });
    assertSession(owner);
    const checkout = await api(`/api/v1/payments/orders/${order.id}/checkout`);
    assertSession(owner);
    say($("checkout-status"), "topup.redirecting", { code: order.orderCode });
    window.location.assign(checkout.redirectUrl);
  } catch (error) {
    if (owner !== displayed) return;
    busy = false;
    renderCheckout();
    $("checkout-status").className = "error";
    // Mã lỗi thanh toán có câu riêng trong từ điển (err.<MÃ>), api.js đã chọn sẵn
    bind($("checkout-status"), () => error.message);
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
  lastOrders = orders;
  const rows = $("orders");
  rows.replaceChildren();
  if (!orders.length) {
    const tr = document.createElement("tr");
    const td = cell(t("orders.empty"), "muted");
    td.colSpan = 6;
    tr.append(td);
    rows.append(tr);
    return;
  }
  const headings = rows.closest("table").querySelectorAll("th");
  for (const order of orders) {
    const tr = document.createElement("tr");
    const status = cell("");
    const chip = document.createElement("span");
    chip.className = "status-chip status-" + order.status;
    chip.textContent = orderStatus(order.status);
    status.append(chip);
    tr.append(
      cell(order.orderCode),
      cell(fmt.num(order.gems)),
      cell(fmt.money(order.amountVnd)),
      cell(order.provider === "vnpay" ? "VNPay" : "SePay"),
      status,
      cell(fmt.date(order.createdAt, { timeZone: "Asia/Ho_Chi_Minh", dateStyle: "short", timeStyle: "short" }))
    );
    headings.forEach((heading, i) => { tr.cells[i].dataset.label = heading.textContent; });
    rows.append(tr);
  }
}

// ---------------------------------------------------------------- Khởi động

document.addEventListener("DOMContentLoaded", async () => {
  $("login-form").addEventListener("submit", signIn);
  setSignedOutHandler(manual => signOut(manual ? "" : "topup.session_ended"));
  // Đổi ngôn ngữ: vẽ lại gói, nút thanh toán và bảng đơn (chữ đang gõ trong ô đăng nhập giữ nguyên)
  onLang(() => {
    if (packages.length) renderPackages();
    renderCheckout(true);
    if (lastOrders) renderOrders(lastOrders);
  });
  $("logout").addEventListener("click", async () => {
    $("logout").disabled = true;
    try { await logoutSession(); }
    catch { if (displayed) window.alert(t("topup.logout_failed")); }
    finally { $("logout").disabled = false; }
  });
  await contextReady;
  // Quay lại tab (sau khi thanh toán ở tab khác): cập nhật số Gem và trạng thái đơn
  document.addEventListener("visibilitychange", () => {
    if (document.visibilityState === "visible" && signedIn()) refreshAccount().catch(() => {});
  });

  try {
    const [packageList, providerList] = await Promise.all([
      api("/api/v1/gems/packages", { auth: false }),
      api("/api/v1/payments/providers", { auth: false })
    ]);
    packages = packageList.items;
    providers = providerList.items;
    say($("package-status"), packages.length ? null : "topup.no_packages");
    renderPackages();
  } catch (error) {
    $("package-status").className = "error";
    bind($("package-status"), () => t("topup.packages_failed") + " " + error.message);
  }

  if (!getSession()) {
    signOut("");
    return;
  }
  try {
    const me = await api("/api/v1/auth/me");
    $("who").textContent = playerLabel(me);
    await showAccount();
  } catch (error) {
    if (error.status === 401) signOut("topup.session_expired");
    else {
      $("login").hidden = false;
      $("login-button").disabled = !!getSession();
      loginError(() => error.message + " " + t("topup.reload_retry"));
    }
  }
});
