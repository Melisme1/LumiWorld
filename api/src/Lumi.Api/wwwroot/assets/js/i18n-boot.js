// Chạy đồng bộ trong <head>, trước khi trang hiện: chọn ngôn ngữ (?lang= > lựa chọn đã lưu > tiếng Việt),
// đặt <html lang>, và tạm ẩn trang khi cần đổi sang tiếng Anh để không nháy chữ tiếng Việt.
// i18n.js bỏ lớp ẩn ngay khi dịch xong; lỡ i18n.js không chạy thì sau 2,5 giây trang vẫn hiện (tiếng Việt).
(function () {
  var KEY = "lumi.lang", root = document.documentElement, lang = "vi";
  try {
    var asked = new URLSearchParams(location.search).get("lang");
    if (asked === "vi" || asked === "en") {
      lang = asked;
      try { localStorage.setItem(KEY, asked); } catch (e) { /* bộ nhớ bị chặn: chỉ áp dụng cho trang này */ }
    } else {
      var saved = localStorage.getItem(KEY);
      if (saved === "vi" || saved === "en") lang = saved;
    }
  } catch (e) { /* bộ nhớ bị chặn: giữ tiếng Việt */ }
  root.lang = lang;
  root.setAttribute("data-lang", lang);
  if (lang !== "vi") {
    root.classList.add("i18n-pending");
    setTimeout(function () { root.classList.remove("i18n-pending"); }, 2500);
  }
})();
