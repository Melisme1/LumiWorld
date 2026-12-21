using System;
using UnityEngine;

namespace LumiWorld.Acs
{
    /// <summary>
    /// Loại thiên tai/vật cản. Thứ tự số là thứ tự ưu tiên hiển thị cảnh báo trên UI
    /// (số nhỏ = ưu tiên cao hơn), nên KHÔNG được đổi giá trị đã ship.
    /// </summary>
    public enum DisasterKind
    {
        Obstacle = 0,    // Vật cản tĩnh: chặn 1 ô, không phá hủy
        BarrenLand = 1,  // Khô cằn: ô chưa từng nhận nước, mưa nhỏ không thấm
        Drought = 2,     // Hạn hán: dừng khai thác 1 vùng môi trường
        Cyclone = 3,     // Lốc xoáy/bão: lan theo bán kính, dừng khai thác nhiều ô
        ForestFire = 4,   // Cháy rừng: lan theo môi trường, PHÁ HỦY ô (trả thẻ Thú)
        Sandstorm = 5,    // Bão cát đảo 3: kích hoạt khi lạm dụng Wind Sweep, giảm 50% sản lượng
        Heatwave = 6,     // Sóng địa nhiệt đảo 3: vòm nhiệt phủ cụm biome, dừng sản xuất tới khi hạ nhiệt bằng Mưa
        VolcanicEruption = 7, // Núi lửa phun trào đảo 3: cột khói + mưa đá dung nham xuống các ô xung quanh
        FrostGale = 8,    // Gió rét đảo 4 (Cấp 1 — Nhẹ): sàn HP 25%, không phá ô, tăng phơi lạnh
        Blizzard = 9,     // Bão tuyết đảo 4 (Cấp 2 — Vừa): vòng gió tuyết ôm cụm biome, giảm mạnh sản xuất & rút HP
        Hailstorm = 10    // Mưa đá đảo 4 (Cấp 3 — Mạnh): mây giông + mưa đá tinh thể, phá ô về 0% thành Frozen Ruins
    }

    /// <summary>
    /// Cường độ thẻ mưa. Khô cằn phân biệt rõ: mưa nhỏ đặt xuống không thấm (bị từ chối),
    /// phải dùng mưa lớn mới cải tạo được ô.
    /// </summary>
    public enum DisasterRainStrength
    {
        Light = 0,
        Heavy = 1
    }

    /// <summary>
    /// Đồng hồ dùng cho vòng đời thiên tai. Tách riêng khỏi IProductionClock để sau này
    /// ghép vào time system của game (day/season) mà không phải sửa logic thiên tai.
    /// Mặc định: wall-clock thực (UTC).
    /// </summary>
    public interface IDisasterClock
    {
        double NowSeconds { get; }
    }

    public sealed class SystemDisasterClock : IDisasterClock
    {
        public double NowSeconds => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000d;
    }

    // Một tai họa đang diễn ra trên bản đồ. Mọi hệ thống (ô, môi trường, UI) đọc chung dữ liệu này.
    [Serializable]
    public sealed class DisasterInstance
    {
        [Tooltip("ID phiên của lần xuất hiện, không đổi trong suốt thời gian tồn tại.")]
        public string instanceId;
        public DisasterKind kind;
        [Tooltip("Ô bắt nguồn. Cháy rừng lan theo môi trường; bão lan theo bán kính.")]
        public HexCoordinates origin;
        [Tooltip("Môi trường CHỐT tại thời điểm sinh (chỉ dùng cho cháy rừng). Lấy một lần ở " +
                 "SpawnDisaster rồi giữ nguyên: nếu đọc lại từ ô gốc mỗi nhịp lan, ô gốc đã cháy sẽ " +
                 "mất dấu vết biome (props bị ẩn) khiến mọi ô kề bị chặn -> lửa không lan được.")]
        public BiomeAffinity originAffinity;
        [Tooltip("Số giây còn lại trước khi tự tắt. Lấy mẫu MỘT LẦN lúc tạo, không đọc lại balance.")]
        public double remainingSeconds;
        [Tooltip("Tổng thời lượng ban đầu, dùng để vẽ vòng tiến độ.")]
        public double totalSeconds;
        [Tooltip("Số lần thẻ mưa đã được dùng lên thiên tai này.")]
        public int rainApplied;
        [Tooltip("Số ô đã bị phá hủy (chỉ cháy rừng phá ô).")]
        public int destroyedCount;
        [Tooltip("True nếu obstacle/thiên tai do người chơi khác gửi qua World Visiting (không gây phơi nhiễm bệnh).")]
        public bool isFromVisitor;
        [Tooltip("Mốc thời gian thực để UI tính thời lượng highlight, không phải nguồn gameplay.")]
        public float startedAtUnscaledTime;

        public double Progress => totalSeconds <= 0 ? 1 : 1 - Math.Max(0, remainingSeconds) / totalSeconds;
        public bool IsExpired => remainingSeconds <= 0;
    }

    /// <summary>
    /// Bảng tra cứu nhanh theo loại thiên tai: tên hiển thị, màu, quy tắc chặn khai thác
    /// và cường độ mưa tối thiểu. Đây là balance, gom một chỗ.
    /// </summary>
    public static class DisasterCatalog
    {
        public static string DisplayName(DisasterKind kind)
        {
            switch (kind)
            {
                case DisasterKind.Obstacle: return "Obstacle";
                case DisasterKind.ForestFire: return "Forest Fire";
                case DisasterKind.Sandstorm: return "Sandstorm";
                case DisasterKind.Heatwave: return "Heatwave";
                case DisasterKind.VolcanicEruption: return "Volcanic Eruption";
                case DisasterKind.FrostGale: return "Frost Gale";
                case DisasterKind.Blizzard: return "Blizzard";
                case DisasterKind.Hailstorm: return "Hailstorm";
                case DisasterKind.Cyclone: return "Cyclone";
                case DisasterKind.Drought: return "Drought";
                case DisasterKind.BarrenLand: return "Barren Land";
                default: return "Disaster";
            }
        }

        public static string ShortLabel(DisasterKind kind)
        {
            switch (kind)
            {
                case DisasterKind.Obstacle: return "OBSTACLE";
                case DisasterKind.ForestFire: return "FIRE";
                case DisasterKind.Sandstorm: return "SANDSTORM";
                case DisasterKind.Heatwave: return "HEATWAVE";
                case DisasterKind.VolcanicEruption: return "ERUPTION";
                case DisasterKind.FrostGale: return "FROST GALE";
                case DisasterKind.Blizzard: return "BLIZZARD";
                case DisasterKind.Hailstorm: return "HAILSTORM";
                case DisasterKind.Cyclone: return "CYCLONE";
                case DisasterKind.Drought: return "DROUGHT";
                case DisasterKind.BarrenLand: return "BARREN";
                default: return "!";
            }
        }

        /// <summary>Màu accent dùng cho vòng highlight và màu tô ô.</summary>
        public static Color AccentColor(DisasterKind kind)
        {
            switch (kind)
            {
                case DisasterKind.Obstacle: return new Color(0.42f, 0.45f, 0.52f, 1f);
                case DisasterKind.ForestFire: return new Color(1f, 0.42f, 0.12f, 1f);
                case DisasterKind.Sandstorm: return new Color(1f, .67f, .22f, 1f);
                case DisasterKind.Heatwave: return new Color(1f, 0.56f, 0.18f, 1f);
                case DisasterKind.VolcanicEruption: return new Color(0.98f, 0.30f, 0.14f, 1f);
                case DisasterKind.FrostGale: return new Color(0.72f, 0.90f, 1f, 1f);
                case DisasterKind.Blizzard: return new Color(0.54f, 0.82f, 0.98f, 1f);
                case DisasterKind.Hailstorm: return new Color(0.32f, 0.78f, 1f, 1f);
                case DisasterKind.Cyclone: return new Color(0.38f, 0.72f, 1f, 1f);
                case DisasterKind.Drought: return new Color(0.95f, 0.72f, 0.26f, 1f);
                case DisasterKind.BarrenLand: return new Color(0.74f, 0.56f, 0.34f, 1f);
                default: return Color.white;
            }
        }

        /// <summary>Màu chữ/nền banner cảnh báo.</summary>
        public static Color AlertColor(DisasterKind kind)
        {
            switch (kind)
            {
                case DisasterKind.ForestFire: return new Color(0.98f, 0.32f, 0.18f, 1f);
                case DisasterKind.Sandstorm: return new Color(.91f, .49f, .14f, 1f);
                case DisasterKind.Heatwave: return new Color(0.95f, 0.48f, 0.14f, 1f);
                case DisasterKind.VolcanicEruption: return new Color(0.92f, 0.24f, 0.14f, 1f);
                case DisasterKind.FrostGale: return new Color(0.52f, 0.82f, 0.96f, 1f);
                case DisasterKind.Blizzard: return new Color(0.34f, 0.72f, 0.96f, 1f);
                case DisasterKind.Hailstorm: return new Color(0.20f, 0.66f, 0.98f, 1f);
                case DisasterKind.Cyclone: return new Color(0.30f, 0.62f, 0.96f, 1f);
                case DisasterKind.Drought: return new Color(0.96f, 0.72f, 0.22f, 1f);
                case DisasterKind.BarrenLand: return new Color(0.72f, 0.54f, 0.32f, 1f);
                default: return new Color(0.70f, 0.72f, 0.78f, 1f);
            }
        }

        /// <summary>
        /// Hệ số nhân màu dùng để TÔ ô (không phải màu phẳng).
        /// Nhân vào màu gốc nên giữ được texture và độ tương phản của từng loại đất.
        /// </summary>
        public static Color TintMultiplier(DisasterKind kind)
        {
            switch (kind)
            {
                case DisasterKind.ForestFire: return new Color(0.28f, 0.22f, 0.18f, 1f); // ô cháy: xỉn, ngả than
                case DisasterKind.BarrenLand: return new Color(1.00f, 0.80f, 0.52f, 1f); // khô cằn: ngả vàng nâu
                case DisasterKind.Drought: return new Color(1.00f, 0.88f, 0.62f, 1f);    // hạn hán: vàng nhạt
                case DisasterKind.Sandstorm: return new Color(1f, .65f, .31f, 1f);
                case DisasterKind.Heatwave: return new Color(1.00f, 0.84f, 0.60f, 1f);     // sóng nhiệt: ánh nắng hổ phách ấm
                case DisasterKind.VolcanicEruption: return new Color(0.78f, 0.54f, 0.44f, 1f); // phun trào: sậm bazan ám tro ấm
                case DisasterKind.FrostGale: return new Color(0.84f, 0.93f, 1.00f, 1f);        // gió rét: ánh sương lạnh dịu
                case DisasterKind.Blizzard: return new Color(0.74f, 0.87f, 0.98f, 1f);         // bão tuyết: băng xanh lam mát
                case DisasterKind.Hailstorm: return new Color(0.64f, 0.78f, 0.94f, 1f);        // mưa đá: xanh chàm băng lạnh
                case DisasterKind.Cyclone: return new Color(0.78f, 0.86f, 1.00f, 1f);    // bão: ngả xanh lạnh
                default: return Color.white;
            }
        }

        public static bool IsFrostDisaster(DisasterKind kind) =>
            kind == DisasterKind.FrostGale ||
            kind == DisasterKind.Blizzard ||
            kind == DisasterKind.Hailstorm;

        /// <summary>Thiên tai nào ảnh hưởng đến tốc độ khai thác trên ô.</summary>
        public static bool BlocksHarvest(DisasterKind kind)
        {
            return kind == DisasterKind.Sandstorm || kind == DisasterKind.Heatwave ||
                kind == DisasterKind.VolcanicEruption || kind == DisasterKind.ForestFire ||
                kind == DisasterKind.FrostGale || kind == DisasterKind.Blizzard || kind == DisasterKind.Hailstorm ||
                kind == DisasterKind.Cyclone || kind == DisasterKind.Drought || kind == DisasterKind.BarrenLand;
        }

        /// <summary>
        /// Thiên tai mạnh có khả năng phá hủy ô khi sinh lực về 0% (trả thẻ Thú, ẩn môi trường chờ hồi phục).
        /// Các thiên tai nhẹ (Cyclone, Heatwave, FrostGale) chỉ giảm HP xuống sàn và không phá hủy ô.
        /// </summary>
        public static bool DestroysTiles(DisasterKind kind) =>
            kind == DisasterKind.ForestFire ||
            kind == DisasterKind.VolcanicEruption ||
            kind == DisasterKind.Sandstorm ||
            kind == DisasterKind.Blizzard ||
            kind == DisasterKind.Hailstorm ||
            kind == DisasterKind.Drought;

        /// <summary>
        /// Cường độ mưa tối thiểu để dập.
        /// Đất khô cằn (BarrenLand) và cả 3 thiên tai Đảo 3 (Sandstorm, Heatwave, VolcanicEruption)
        /// BẮT BUỘC dùng Mưa Lớn (Pouring Rain từ Wet Island); các loại nhẹ hơn dùng Mưa thường là đủ.
        /// </summary>
        public static int RequiredRainStrength(DisasterKind kind)
        {
            switch (kind)
            {
                case DisasterKind.BarrenLand:
                case DisasterKind.Sandstorm:
                case DisasterKind.Heatwave:
                case DisasterKind.VolcanicEruption:
                    return (int)DisasterRainStrength.Heavy;
                default:
                    return (int)DisasterRainStrength.Light;
            }
        }
    }
}
