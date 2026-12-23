// Trang nạp Gem /topup: HTML/JS tĩnh do LumiServer phục vụ. Đăng nhập bằng tài khoản game,
// chọn gói (giá do server quyết định), chọn kênh, tạo đơn rồi chuyển sang trang thanh toán của kênh.
import { api, assertSession, contextReady, getSession, logoutSession, setSignedOutHandler, webLogin } from "/assets/js/api.js?v=12";
import { packageName, orderStatus, num } from "./labels.js?v=1";
const $ = (id) => document.getElementById(id);

let packages = [];
let providers = [];
let chosen = null;
let busy = false;

let displayed = null;
function playerLabel(me) {
  return me.displayName && me.displayName !== me.username ? me.displayName + " (@" + me.username + ")" : me.username;
}
function signedIn() { return !!displayed && displayed === getSession(); }

function signOut(message) {
  displayed = null;
  busy = false;
  chosen = null;
  $("who").textContent = "";
  $("login-user").value = "";
  $("chosen").textContent = "";
  if (packages.length) renderPackages();
  $("login-pass").value = "";
  $("balance").textContent = "—";
  $("orders").replaceChildren();
  $("providers").replaceChildren();
  $("checkout-status").textContent = "";
  $("minor-note").hidden = true;
  $("account").hidden = true;
  $("history-section").hidden = true;
  $("login").hidden = false;
  $("login-button").disabled = false;
  $("login-error").textContent = message || "";
  renderCheckout();
}

async function signIn(event) {
  event.preventDefault();
  $("login-button").disabled = true;
  $("login-error").textContent = "";
  try {
    const auth = await webLogin("login", { username: $("login-user").value.trim(), password: $("login-pass").value });
    $("login-pass").value = "";
    $("who").textContent = playerLabel(auth);
    await showAccount();
  } catch (error) {
    if (!displayed) $("login-error").textContent = error.message + (getSession() ? " Hãy tải lại trang để thử lại." : "");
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
      const td = cell("Could not load balance and orders. Hãy tải lại trang để thử lại.", "muted");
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
    amount.textContent = num.format(pack.totalGems) + " Gem";
    const bonus = document.createElement("span");
    bonus.className = "bonus";
    bonus.textContent = num.format(pack.gems) + " cơ bản";
    if (pack.bonusGems > 0) {
      const extra = document.createElement("b");
      extra.textContent = " + " + num.format(pack.bonusGems) + " thưởng";
      bonus.append(extra);
    }
    details.append(name, amount, bonus);
    const price = document.createElement("span");
    price.className = "price";
    price.textContent = num.format(pack.priceVnd) + " ₫";
    const selected = document.createElement("span");
    selected.className = "selected";
    selected.textContent = "✓ Đã chọn";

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

function renderCheckout() {
  const section = $("checkout");
  section.hidden = !chosen;
  if (!chosen) return;
  $("chosen").textContent = `${packageName(chosen)} · ${num.format(chosen.totalGems)} Gem · ${num.format(chosen.priceVnd)} ₫`;
  $("payment-note").hidden = !signedIn() || busy;
  $("checkout-status").className = busy ? "processing" : "";

  const host = $("providers");
  host.replaceChildren();
  if (!signedIn()) {
    $("checkout-status").textContent = "Hãy đăng nhập ở trên để nạp gói này.";
    return;
  }
  for (const provider of providers) {
    const button = document.createElement("button");
    button.className = provider.available ? "btn btn-primary" : "btn unavailable";
    button.textContent = provider.available ? "Thanh toán qua " + provider.name : provider.name + " (chưa khả dụng)";
    button.disabled = !provider.available || busy;
    button.addEventListener("click", () => pay(provider.id));
    host.append(button);
  }
  $("checkout-status").textContent = busy ? "Đang tạo đơn…" : "";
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
    $("checkout-status").textContent = `Đã tạo đơn ${order.orderCode}. Đang mở trang thanh toán…`;
    window.location.assign(checkout.redirectUrl);
  } catch (error) {
    if (owner !== displayed) return;
    busy = false;
    renderCheckout();
    $("checkout-status").className = "error";
    const messages = {
      IDEMPOTENCY_KEY_MISSING: "Yêu cầu thiếu mã chống trùng. Hãy tải lại trang rồi thử lại.",
      OPERATION_IN_PROGRESS: "Đơn nạp này đang được xử lý. Vui lòng chờ.",
      PAYMENT_PROVIDER_UNKNOWN: "Phương thức thanh toán không hợp lệ.",
      PAYMENT_PROVIDER_UNAVAILABLE: "Phương thức thanh toán này tạm thời không khả dụng.",
      GEM_PACKAGE_NOT_FOUND: "Gói Gem này không còn khả dụng. Hãy tải lại trang.",
      PAYMENT_PENDING_LIMIT: "Bạn đã đạt giới hạn đơn chờ thanh toán. Hãy hoàn tất đơn cũ hoặc chờ đơn hết hạn.",
      PAYMENT_ORDER_NOT_FOUND: "Không tìm thấy đơn nạp.",
      PAYMENT_ORDER_CLOSED: "Đơn này không còn chờ thanh toán. Hãy kiểm tra lịch sử nạp."
    };
    $("checkout-status").textContent = messages[error.code] ?? error.message;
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
    const td = cell("Bạn chưa có đơn nạp Gem nào.", "muted");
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
      cell(num.format(order.gems)),
      cell(num.format(order.amountVnd) + " ₫"),
      cell(order.provider === "vnpay" ? "VNPay" : "SePay"),
      status,
      cell(new Date(order.createdAt).toLocaleString("vi-VN", { timeZone: "Asia/Ho_Chi_Minh", dateStyle: "short", timeStyle: "short" }))
    );
    headings.forEach((heading, i) => { tr.cells[i].dataset.label = heading.textContent; });
    rows.append(tr);
  }
}

// ---------------------------------------------------------------- Khởi động

document.addEventListener("DOMContentLoaded", async () => {
  $("login-form").addEventListener("submit", signIn);
  setSignedOutHandler(manual => signOut(manual ? "" : "Phiên đăng nhập đã kết thúc. Hãy đăng nhập lại."));
  $("logout").addEventListener("click", async () => {
    $("logout").disabled = true;
    try { await logoutSession(); }
    catch { if (displayed) window.alert("Chưa xác nhận được việc đăng xuất. Hãy thử lại."); }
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
    $("package-status").textContent = packages.length ? "" : "Hiện chưa có gói Gem nào.";
    renderPackages();
  } catch (error) {
    $("package-status").className = "error";
    $("package-status").textContent = "Không tải được các gói Gem. " + error.message;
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
    if (error.status === 401) signOut("Phiên đăng nhập đã hết hạn. Hãy đăng nhập lại.");
    else {
      $("login").hidden = false;
      $("login-button").disabled = !!getSession();
      $("login-error").textContent = error.message + " Reload to retry.";
    }
  }
});
