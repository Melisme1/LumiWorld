import { api, contextReady, getSession, setSignedOutHandler } from "/assets/js/api.js?v=30";
import { num, orderStatus } from "./labels.js?v=30";

// The signed server response already has a safe outcome, even in a new game tab.
// Only enrich it for the tab that owns the order. Never replace it with a sign-in prompt.
const details = document.getElementById("order-details");
function clear() {
  details.hidden = true;
  details.textContent = "";
}
if (details) {
  setSignedOutHandler(clear);
  const code = new URL(location.href).searchParams.get("vnp_TxnRef");
  await contextReady;
  const owner = getSession();
  if (owner && code) {
    try {
      const orders = await api("/api/v1/payments/orders");
      const own = orders.items.find(order => order.orderCode === code);
      if (own && getSession() === owner) {
        details.textContent = "Đơn " + own.orderCode + " · " + orderStatus(own.status) + " · " + num.format(own.gems) + "\u00a0Gem";
        details.hidden = false;
      }
    } catch { clear(); }
  }
}
