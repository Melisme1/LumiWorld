// Trang /tai-khoan/: hồ sơ (auth/me), số Gem, lịch sử đơn nạp. Chưa đăng nhập thì sang /dang-nhap/.
import { api } from "./api.js?v=6";
import { ready, loginUrl, signOut } from "./session.js?v=6";

const $ = (id) => document.getElementById(id);
const number = new Intl.NumberFormat("vi-VN");
const dateTime = new Intl.DateTimeFormat("vi-VN", { dateStyle: "medium", timeStyle: "short" });
const dateOnly = new Intl.DateTimeFormat("vi-VN", { dateStyle: "long" });

const STATUS_TEXT = {
  Pending: "Chờ thanh toán",
  Paid: "Đã thanh toán",
  Failed: "Thất bại",
  Cancelled: "Đã huỷ",
  Expired: "Hết hạn"
};
const PROVIDER_TEXT = { vnpay: "VNPay", sepay: "SePay" };

function goToLogin() {
  location.replace(loginUrl("/tai-khoan/"));
}

function formatDate(value, format) {
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? "—" : format.format(date);
}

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
  for (const order of orders) {
    const tr = document.createElement("tr");
    const statusCell = document.createElement("td");
    const chip = document.createElement("span");
    chip.className = "status-chip status-" + (STATUS_TEXT[order.status] ? order.status : "Other");
    chip.textContent = STATUS_TEXT[order.status] || order.status;
    statusCell.append(chip);
    tr.append(
      cell(order.orderCode),
      cell(number.format(order.gems), "num"),
      cell(number.format(order.amountVnd) + " ₫", "num"),
      cell(PROVIDER_TEXT[order.provider] || order.provider),
      statusCell,
      cell(formatDate(order.createdAt, dateTime))
    );
    rows.append(tr);
  }
}

async function loadGemsAndOrders() {
  try {
    const [gems, orders] = await Promise.all([api("/api/v1/gems/me"), api("/api/v1/payments/orders")]);
    $("gemBalance").textContent = number.format(gems.balance);
    renderOrders(orders.items || []);
    $("ordersError").hidden = true;
  } catch (error) {
    if (error.status === 401) return; // lumi:signed-out sẽ chuyển trang
    $("ordersError").textContent = error.message;
    $("ordersError").hidden = false;
  }
}

async function start() {
  const me = await ready;
  if (!me) {
    goToLogin();
    return;
  }
  $("profileName").textContent = me.displayName;
  $("profileUsername").textContent = me.username;
  $("profileCreated").textContent = formatDate(me.createdAt, dateOnly);
  $("accountLoading").hidden = true;
  $("accountContent").hidden = false;
  await loadGemsAndOrders();
}

// Tự bấm đăng xuất (ở trang hay trên menu) thì về trang chủ; phiên hết hạn giữa chừng thì sang trang đăng nhập
document.addEventListener("lumi:signed-out", (event) => {
  if (event.detail && event.detail.manual) location.replace("/");
  else goToLogin();
});
$("accountLogout").addEventListener("click", async (event) => {
  event.currentTarget.disabled = true;
  await signOut();
});
document.addEventListener("visibilitychange", () => {
  if (document.visibilityState === "visible" && !$("accountContent").hidden) loadGemsAndOrders();
});
start();
