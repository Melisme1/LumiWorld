import { api, contextReady, getSession, setSignedOutHandler } from "/assets/js/api.js?v=9";
import { num, orderStatus } from "./labels.js?v=1";

// Signed callbacks are processed by the server. Only show details found in this tab's own orders.
const title = document.querySelector("h1");
const note = document.querySelector("main p");
function clear() {
  title.textContent = "Trạng thái thanh toán";
  note.textContent = "Hãy đăng nhập bằng tài khoản đã tạo đơn để kiểm tra trạng thái.";
}
setSignedOutHandler(clear);
await contextReady;
const code = new URL(location.href).searchParams.get("vnp_TxnRef");
if (getSession() && code) {
  try {
    const orders = await api("/api/v1/payments/orders");
    const own = orders.items.find(order => order.orderCode === code);
    if (own) {
      title.textContent = own.status === "Paid" ? "Thanh toán thành công" : "Trạng thái thanh toán";
      note.textContent = "Đơn " + own.orderCode + " · " + orderStatus(own.status) + " · " + num.format(own.gems) + "\u00a0Gem";
    }
  } catch { clear(); }
}
