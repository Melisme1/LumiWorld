// Trang /tai-khoan/: hồ sơ (auth/me), số Gem, lịch sử đơn nạp. Chưa đăng nhập thì sang /dang-nhap/.
import { api, getSession, assertSession, notifyRevoked, endAll, logoutSession } from "./api.js?v=12";
import { ready, loginUrl } from "./session.js?v=12";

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
  location.replace(loginUrl(location.search === "?admin=1" ? "/tai-khoan/?admin=1" : "/tai-khoan/"));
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
    if (getSession()) {
      $("accountLoading").textContent = "Chưa kiểm tra được tài khoản. Hãy tải lại trang khi có mạng.";
      return;
    }
    goToLogin();
    return;
  }
  $("profileName").textContent = me.displayName;
  $("profileUsername").textContent = me.username;
  $("profileCreated").textContent = formatDate(me.createdAt, dateOnly);
  $("accountLoading").hidden = true;
  $("accountContent").hidden = false;
  await Promise.all([loadGemsAndOrders(), loadDevices()]);
}

// Tự bấm đăng xuất (ở trang hay trên menu) thì về trang chủ; phiên hết hạn giữa chừng thì sang trang đăng nhập
document.addEventListener("lumi:signed-out", (event) => {
  $("accountContent").hidden = true;
  $("deviceDialog").close();
  if (event.detail && event.detail.manual) location.replace("/");
  else goToLogin();
});
$("accountLogout").addEventListener("click", async (event) => {
  confirmEnd({ current: true }, event.currentTarget);
});
document.addEventListener("visibilitychange", () => {
  if (!document.hidden && !$("accountContent").hidden) { loadGemsAndOrders(); loadDevices(); }
});

const dialog = $("deviceDialog");
const labels = { web: "Website", launcher: "Launcher", game: "Game", admin: "Quản trị" };
let selection, sending = false, sequence = 0, devices = [];

function element(tag, text, css) {
  const node = document.createElement(tag);
  node.textContent = text;
  if (css) node.className = css;
  return node;
}

function deviceName(item) {
  const label = labels[item.channel] || item.channel;
  const name = item.deviceLabel && item.deviceLabel !== item.channel ? label + " · " + item.deviceLabel : label;
  // Distinguish tabs opened on the same browser within the same minute.
  return item.channel === "web" ? name + " · #" + item.id.slice(0, 6).toUpperCase() : name;
}

function renderDevice(item) {
  const row = element("li", "", "device-row");
  const icon = element("span", "", "device-icon");
  icon.setAttribute("aria-hidden", "true");
  icon.dataset.type = item.channel;
  const info = element("div", "", "device-info");
  const heading = element("strong", deviceName(item));
  if (item.current) heading.append(element("span", "Phiên hiện tại", "device-badge"));
  const state = item.channel !== "game" ? "" : !item.activeGame ? "Đang chờ vào game" :
      item.stale ? "Mất kết nối" : "Đang chơi";
  const seen = "Hoạt động gần nhất " + formatDate(item.lastSeenAt, dateTime);
  info.append(heading, element("p", state ? state + " · " + seen : seen));
  info.append(element("p", "Đăng nhập " + formatDate(item.createdAt, dateTime)));
  const button = element("button", item.current ? "Đăng xuất phiên này" : "Đăng xuất", "btn btn-ghost btn-sm");
  button.type = "button";
  button.setAttribute("aria-label", button.textContent + " · " + deviceName(item));
  button.addEventListener("click", () => confirmEnd(item, button));
  row.append(icon, info, button);
  return row;
}

async function loadDevices() {
  const request = ++sequence;
  $("deviceRefresh").disabled = true;
  try {
    const { items } = await api("/api/v1/auth/sessions");
    if (request !== sequence) return;
    const session = getSession();
    if (!items.some(x => x.current && x.id === session?.sessionId)) throw new Error("Vui lòng tải lại để xác minh phiên hiện tại.");
    devices = items.sort((a,b) => Number(b.current) - Number(a.current));
    $("deviceRows").replaceChildren(...devices.map(renderDevice));
    $("deviceCount").textContent = devices.length + " phiên";
    $("deviceStatus").textContent = "";
  } catch (error) {
    if (request === sequence) $("deviceStatus").textContent = error.message;
  } finally {
    if (request === sequence) $("deviceRefresh").disabled = false;
  }
}

function confirmEnd(item, trigger) {
  if (sending || dialog.open || !getSession()) return;
  const session = getSession();
  selection = { item, session, trigger };
  const current = item?.current, all = !item;
  $("deviceTitle").textContent = all ? "Đăng xuất tất cả?" : current ? "Đăng xuất phiên này?" : "Đăng xuất từ xa?";
  $("deviceTarget").textContent = all ? "Tất cả thiết bị của " + $("profileUsername").textContent :
      current ? "Website · Tab hiện tại" : deviceName(item) + " · " + formatDate(item.createdAt, dateTime);
  $("deviceImpact").textContent = all
    ? "Tất cả phiên web, launcher, game và quản trị sẽ kết thúc. Tiến độ game chưa đồng bộ có thể không có trên máy khác."
    : current ? "Chỉ tab này và quyền phụ thuộc sẽ kết thúc. Những phiên đăng nhập độc lập vẫn hoạt động."
    : item.channel === "game" ? "Game trên máy đó sẽ dừng đồng bộ. Bản lưu chưa gửi vẫn nằm trên thiết bị cũ."
    : item.channel === "launcher" ? "Vé chưa dùng sẽ hết hiệu lực. Game đã mở vẫn tiếp tục."
    : "Phiên đã chọn và quyền phụ thuộc sẽ kết thúc. Các phiên độc lập khác vẫn hoạt động.";
  $("devicePasswordField").hidden = !!current;
  $("devicePassword").required = !current;
  $("devicePassword").value = "";
  $("deviceError").textContent = "";
  $("deviceConfirm").textContent = all ? "Đăng xuất tất cả" : "Đăng xuất";
  dialog.showModal();
  $("deviceCancel").focus();
}

dialog.addEventListener("cancel", e => { if (sending) e.preventDefault(); });
dialog.addEventListener("close", () => {
  $("devicePassword").value = "";
  selection?.trigger.focus();
  selection = null;
});
$("deviceCancel").addEventListener("click", () => dialog.close());
$("deviceAll").addEventListener("click", e => confirmEnd(null, e.currentTarget));
$("deviceRefresh").addEventListener("click", loadDevices);
$("deviceForm").addEventListener("submit", async event => {
  event.preventDefault();
  if (sending || !selection) return;
  const { session, item } = selection;
  sending = true;
  $("deviceCancel").disabled = $("deviceConfirm").disabled = true;
  $("deviceError").textContent = "";
  try {
    assertSession(session);
    if (item?.current) {
      await logoutSession();
      return;
    }
    if (item && !devices.some(x => x.id === item.id && !x.current)) throw new Error("Phiên này đã kết thúc.");
    const path = item ? "/api/v1/auth/sessions/" + item.id + "/revoke" : "/api/v1/auth/logout-all";
    await api(path, { method: "POST", body: { password: $("devicePassword").value } });
    if (!item) {
      endAll(session, devices.map(x => x.id));
      return;
    }
    notifyRevoked(item.id);
    dialog.close();
    await loadDevices();
    if (!$("deviceStatus").textContent) $("deviceStatus").textContent = "Đã đăng xuất " + deviceName(item) + ".";
  } catch (error) {
    if (selection?.session === session) {
      $("deviceError").textContent = error.status === 404 ? "Phiên này đã kết thúc. Hãy làm mới danh sách." : error.message;
      if (error.status === 404) await loadDevices();
      $("devicePassword").focus();
    }
  } finally {
    sending = false;
    $("devicePassword").value = "";
    $("deviceCancel").disabled = $("deviceConfirm").disabled = false;
  }
});
start();
