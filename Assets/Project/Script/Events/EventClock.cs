using System;
using System.Globalization;

namespace LumiWorld.Events
{
    /// <summary>
    /// Ngày sự kiện (UTC+7 cố định, đổi ngày lúc 0h Việt Nam) và khóa lưu theo tài khoản, dùng chung cho mọi sự kiện.
    /// Ngày lưu dạng yyyy-MM-dd nên so chuỗi Ordinal đúng thứ tự thời gian.
    /// </summary>
    public static class EventClock
    {
        public static DateTime VietnamNow => DateTime.UtcNow.AddHours(7);
        public static string Today => DayOf(DateTime.UtcNow);
        public static string Month => Today.Substring(0, 7);

        public static string DayOf(DateTime utc) => utc.AddHours(7).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        /// <summary>Chỉ đúng khi hiện tại ở SAU mốc đã lưu: vặn đồng hồ lùi lại không nhận thêm được.</summary>
        public static bool IsAfter(string current, string saved) => string.CompareOrdinal(current, saved ?? "") > 0;
        public static bool IsNewDay(string savedDay) => IsAfter(Today, savedDay);

        /// <summary>Tài khoản đang chơi (id tài khoản, hoặc "guest").</summary>
        public static string Owner => SaveSlot.PlayerId;
        public static string AccountKey(string prefix, string owner) => prefix + "." + owner;
    }
}
