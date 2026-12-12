// Chỉ dịch nhãn hiển thị. Giữ nguyên mã, tên và trạng thái nhận từ API.
const names = new Map([
  ["Handful of Gems", "Nắm Gem"],
  ["Pouch of Gems", "Túi Gem nhỏ"],
  ["Bag of Gems", "Túi Gem lớn"],
  ["Box of Gems", "Hộp Gem"],
  ["Chest of Gems", "Rương Gem"],
  ["Vault of Gems", "Kho Gem"]
]);
const states = new Map([
  ["Pending", "Chờ thanh toán"],
  ["Paid", "Đã thanh toán"],
  ["Failed", "Thất bại"],
  ["Expired", "Hết hạn"],
  ["Cancelled", "Đã hủy"]
]);

export const packageName = pack => names.get(pack.name) ?? pack.name;
export const orderStatus = status => states.get(status) ?? status;
export const num = new Intl.NumberFormat("vi-VN");
