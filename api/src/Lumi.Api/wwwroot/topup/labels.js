// Chỉ dịch nhãn hiển thị. Giữ nguyên mã, tên và trạng thái nhận từ API.
// Chữ nằm trong từ điển chung (/assets/js/i18n): topup.pack.<tên gói>, orders.state.<trạng thái>.
import { t, fmt } from "/assets/js/i18n.js?v=30";

const PACKS = new Map([
  ["Handful of Gems", "handful"],
  ["Pouch of Gems", "pouch"],
  ["Bag of Gems", "bag"],
  ["Box of Gems", "box"],
  ["Chest of Gems", "chest"],
  ["Vault of Gems", "vault"]
]);
const STATES = new Set(["Pending", "Paid", "Failed", "Expired", "Cancelled"]);

export const packageName = pack => PACKS.has(pack.name) ? t("topup.pack." + PACKS.get(pack.name)) : pack.name;
export const orderStatus = status => STATES.has(status) ? t("orders.state." + status) : status;
/** Giữ dạng { format } như Intl.NumberFormat để chỗ gọi cũ không đổi; định dạng theo ngôn ngữ lúc gọi. */
export const num = { format: value => fmt.num(value) };
