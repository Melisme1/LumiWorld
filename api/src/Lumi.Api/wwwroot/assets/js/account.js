// Trang /tai-khoan/: hồ sơ (auth/me), số Gem, lịch sử đơn nạp. Chưa đăng nhập thì sang /dang-nhap/.
import { api, getSession, assertSession, notifyRevoked, endAll, logoutSession } from "./api.js?v=30";
import { ready, loginUrl } from "./session.js?v=30";
import { t, say, bind, fmt, onLang, TextError } from "./i18n.js?v=30";

const $ = (id) => document.getElementById(id);
const dateTime = { dateStyle: "medium", timeStyle: "short" };
const dateOnly = { dateStyle: "long" };

const STATUSES = ["Pending", "Paid", "Failed", "Cancelled", "Expired"];
const statusText = (status) => STATUSES.includes(status) ? t("orders.state." + status) : status;
const PROVIDER_TEXT = { vnpay: "VNPay", sepay: "SePay" };
let lastOrders = null, profile = null;

say($("accountLoading"), "acc.loading");
say($("deviceStatus"), "acc.devices_checking");

function goToLogin() {
  location.replace(loginUrl(location.search === "?admin=1" ? "/tai-khoan/?admin=1" : "/tai-khoan/"));
}

const formatDate = (value, options) => fmt.date(value, options);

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
  for (const order of orders) {
    const tr = document.createElement("tr");
    const statusCell = document.createElement("td");
    const chip = document.createElement("span");
    chip.className = "status-chip status-" + (STATUSES.includes(order.status) ? order.status : "Other");
    chip.textContent = statusText(order.status);
    statusCell.append(chip);
    tr.append(
      cell(order.orderCode),
      cell(fmt.num(order.gems), "num"),
      cell(fmt.money(order.amountVnd), "num"),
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
    bind($("gemBalance"), () => fmt.num(gems.balance));
    renderOrders(orders.items || []);
    $("ordersError").hidden = true;
  } catch (error) {
    if (error.status === 401) return; // lumi:signed-out sẽ chuyển trang
    bind($("ordersError"), () => error.message);
    $("ordersError").hidden = false;
  }
}

async function start() {
  const me = await ready;
  if (!me) {
    if (getSession()) {
      say($("accountLoading"), "acc.check_failed");
      return;
    }
    goToLogin();
    return;
  }
  profile = me;
  $("profileName").textContent = me.displayName;
  $("profileUsername").textContent = me.username;
  bind($("profileCreated"), () => formatDate(me.createdAt, dateOnly));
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
const CHANNELS = ["web", "launcher", "game", "admin"];
const channelName = (channel) => CHANNELS.includes(channel) ? t("acc.channel." + channel) : channel;
let selection, sending = false, sequence = 0, devices = [];

function element(tag, text, css) {
  const node = document.createElement(tag);
  node.textContent = text;
  if (css) node.className = css;
  return node;
}

function deviceName(item) {
  const label = channelName(item.channel);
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
  if (item.current) heading.append(element("span", t("acc.current_session"), "device-badge"));
  const state = item.channel !== "game" ? "" : t(!item.activeGame ? "acc.game_waiting" : item.stale ? "acc.game_lost" : "acc.game_playing");
  const seen = t("acc.last_seen", { time: formatDate(item.lastSeenAt, dateTime) });
  info.append(heading, element("p", state ? state + " · " + seen : seen));
  info.append(element("p", t("acc.signed_in_at", { time: formatDate(item.createdAt, dateTime) })));
  const button = element("button", t(item.current ? "acc.logout_this" : "nav.logout"), "btn btn-ghost btn-sm");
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
    if (!items.some(x => x.current && x.id === session?.sessionId)) throw new TextError("acc.reload_verify");
    devices = items.sort((a,b) => Number(b.current) - Number(a.current));
    renderDevices();
    say($("deviceStatus"), null);
  } catch (error) {
    if (request === sequence) bind($("deviceStatus"), () => error.message);
  } finally {
    if (request === sequence) $("deviceRefresh").disabled = false;
  }
}

function renderDevices() {
  $("deviceRows").replaceChildren(...devices.map(renderDevice));
  $("deviceCount").textContent = t("acc.session_count", { count: fmt.num(devices.length) });
}

function renderDialog() {
  if (!selection) return;
  const { item } = selection;
  const current = item?.current, all = !item;
  $("deviceTitle").textContent = t(all ? "acc.dlg.all_title" : current ? "acc.dlg.this_title" : "acc.dlg.remote_title");
  $("deviceTarget").textContent = all ? t("acc.dlg.all_target", { user: $("profileUsername").textContent }) :
      current ? t("acc.dlg.this_target") : deviceName(item) + " · " + formatDate(item.createdAt, dateTime);
  $("deviceImpact").textContent = t(all ? "acc.dlg.all_impact" : current ? "acc.dlg.this_impact"
    : item.channel === "game" ? "acc.dlg.game_impact"
    : item.channel === "launcher" ? "acc.dlg.launcher_impact" : "acc.dlg.other_impact");
  $("deviceConfirm").textContent = t(all ? "acc.logout_all" : "nav.logout");
}

function confirmEnd(item, trigger) {
  if (sending || dialog.open || !getSession()) return;
  const session = getSession();
  selection = { item, session, trigger };
  const current = item?.current;
  renderDialog();
  $("devicePasswordField").hidden = !!current;
  $("devicePassword").required = !current;
  $("devicePassword").value = "";
  say($("deviceError"), null);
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
  say($("deviceError"), null);
  try {
    assertSession(session);
    if (item?.current) {
      await logoutSession();
      return;
    }
    if (item && !devices.some(x => x.id === item.id && !x.current)) throw new TextError("acc.session_ended");
    const path = item ? "/api/v1/auth/sessions/" + item.id + "/revoke" : "/api/v1/auth/logout-all";
    await api(path, { method: "POST", body: { password: $("devicePassword").value } });
    if (!item) {
      endAll(session, devices.map(x => x.id));
      return;
    }
    notifyRevoked(item.id);
    dialog.close();
    await loadDevices();
    if (!$("deviceStatus").textContent) bind($("deviceStatus"), () => t("acc.logged_out_device", { device: deviceName(item) }));
  } catch (error) {
    if (selection?.session === session) {
      bind($("deviceError"), () => error.status === 404 ? t("acc.session_ended_refresh") : error.message);
      if (error.status === 404) await loadDevices();
      $("devicePassword").focus();
    }
  } finally {
    sending = false;
    $("devicePassword").value = "";
    $("deviceCancel").disabled = $("deviceConfirm").disabled = false;
  }
});
// Đổi ngôn ngữ: vẽ lại bảng đơn, danh sách phiên và hộp thoại đang mở
onLang(() => {
  if (lastOrders) renderOrders(lastOrders);
  if (devices.length) renderDevices();
  renderDialog();
});
start();
