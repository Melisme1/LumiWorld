using System;
using UnityEngine;

/// <summary>
/// Cấu hình các Prefab mô hình 3D, tỉ lệ scale, độ lệch góc và bảng điểm của Hệ thống Sông Suối
/// </summary>
[CreateAssetMenu(fileName = "RiverConfig", menuName = "LumiWorld/River Config", order = 15)]
public class RiverConfig : ScriptableObject
{
    [Header("3D Model Prefabs (Preserve Style)")]
    [Tooltip("Dải suối thẳng 180° (Variant A / C)")]
    public GameObject straightPrefab;

    [Tooltip("Đầu nguồn suối / Hang đá rỗng cạn (Variant D)")]
    public GameObject springHeadPrefab;

    [Tooltip("Lòng hồ ao nước tròn tĩnh lặng (Variant F)")]
    public GameObject pondBasinPrefab;

    [Tooltip("Thác nước bậc thang 70° (Variant G)")]
    public GameObject waterfallPrefab;


    [Header("Transform & Scale Settings")]
    [Tooltip("Tỉ lệ scale chung cho các mô hình suối (mặc định 1, 1, 1)")]
    public Vector3 modelScale = Vector3.one;

    [Header("Per-Piece Scale Settings (Tỉ lệ co giãn vừa vặn thẩm mỹ với ô lục giác)")]
    [Tooltip("Scale suối thẳng Straight (chiều rộng 0.85, chiều cao 0.85, chiều dài 1.25 vừa vặn kết nối mép ô)")]
    public Vector3 straightScale = new Vector3(0.85f, 0.85f, 1.25f);

    [Tooltip("Scale riêng cho khúc cua 60 độ (Curve60) thanh mảnh, gọn gàng, tránh vón cục bờ đá ở góc cua gắt")]
    public Vector3 curve60Scale = Vector3.zero;

    [Tooltip("Scale Thượng Nguồn Spring Head Grotto (mặc định 1.0, 1.0, 1.0 vừa vặn ô)")]
    public Vector3 springHeadScale = new Vector3(1.0f, 1.0f, 1.0f);

    [Tooltip("Scale Hồ Đọng Pond Basin (mặc định ~1.2, 1.0, 1.2)")]
    public Vector3 pondBasinScale = new Vector3(1.2f, 1.0f, 1.2f);

    [Tooltip("Scale Thác Nước Waterfall Ramp (mặc định ~1.0)")]
    public Vector3 waterfallScale = Vector3.one;

    [Tooltip("Độ nâng trục Y chung (mặc định 0.02m)")]
    public float yElevationOffset = 0.02f;

    /// <summary>
    /// Lấy Scale phù hợp cho từng loại prefab để các khúc sông vừa vặn thẩm mỹ với ô lục giác
    /// </summary>
    public Vector3 GetScaleForPiece(RiverPieceType pieceType)
    {
        switch (pieceType)
        {
            case RiverPieceType.Curve60:
                if (curve60Scale.sqrMagnitude > 0.01f) return curve60Scale;
                return (straightScale.sqrMagnitude > 0.01f) 
                    ? new Vector3(straightScale.x * 0.95f, straightScale.y * 0.90f, straightScale.z * 0.90f) 
                    : new Vector3(0.26f, 0.18f, 0.16f);

            case RiverPieceType.Straight:
            case RiverPieceType.Curve120:
                return (straightScale.sqrMagnitude > 0.01f) ? straightScale : new Vector3(0.27f, 0.20f, 0.18f);

            case RiverPieceType.SpringHead:
                return (springHeadScale.sqrMagnitude > 0.01f) ? springHeadScale : new Vector3(0.55f, 0.55f, 0.55f);
            case RiverPieceType.PondBasin:
                return (pondBasinScale.sqrMagnitude > 0.01f) ? pondBasinScale : new Vector3(0.80f, 0.78f, 0.80f);
            case RiverPieceType.Waterfall:
                return waterfallScale;
            default:
                return modelScale.sqrMagnitude > 0.01f ? modelScale : Vector3.one;
        }
    }

    [Header("Per-Piece Rotation Offsets (Bù góc xoay mô hình chuẩn hình học)")]
    [Tooltip("Độ bù góc xoay cho Suối thẳng Straight (0°: trục Local Z trùng khớp với hướng dòng chảy giữa 2 ô)")]
    public float straightRotationOffset = 0f;

    [Tooltip("Độ bù góc xoay cho Thượng Nguồn Grotto (180° để xoay đầu miệng tràn quay chuẩn xác hướng thẳng vào lòng suối nối)")]
    public float springHeadRotationOffset = 180f;

    [Tooltip("Độ bù góc xoay cho Hồ đọng Pond Basin")]
    public float pondBasinRotationOffset = 0f;

    [Tooltip("Độ bù góc xoay cho Thác nước Waterfall Ramp")]
    public float waterfallRotationOffset = 0f;

    public float GetRotationOffsetForPiece(RiverPieceType pieceType)
    {
        switch (pieceType)
        {
            case RiverPieceType.Straight:
            case RiverPieceType.Curve120:
            case RiverPieceType.Curve60:
                return straightRotationOffset;
            case RiverPieceType.SpringHead:
                return springHeadRotationOffset;
            case RiverPieceType.PondBasin:
                return pondBasinRotationOffset;
            case RiverPieceType.Waterfall:
                return waterfallRotationOffset;
            default:
                return 0f;
        }
    }

    // =========================================================================
    // TRUNG TÂM CẤU HÌNH BÙ TRỪ TỌA ĐỘ VÀ GÓC XOAY (ALL OFFSET SETTINGS)
    // Toàn bộ các thông số bù trừ vị trí của hệ thống sông suối được tập trung tại đây.
    // =========================================================================

    [Header("1. Waterfall Offsets (Thác Nước Tầng Dưới & Tầng Trên)")]
    [Tooltip("Độ bù vị trí (X, Y, Z) cho Thác nước chân vách (Máng 1):\n" +
             "• X: Dịch ngang trái/phải vuông góc dòng chảy\n" +
             "• Y: Cao độ đặt máng thác so với nền tầng dưới (mặc định ~0.427m)\n" +
             "• Z: Đẩy tiến/lùi theo hướng dòng chảy (Z > 0: đẩy ra xa vách núi). Mặc định 0.15m.")]
    public Vector3 waterfallOffset = new Vector3(0f, 0.427f, 0.15f);

    [Tooltip("Vị trí thế giới bù trừ (X, Y, Z) của máng thác thứ 2 (tầng trên) so với máng thác thứ 1:\n" +
             "• X = 0 (giữa lòng thác)\n" +
             "• Y = 0.8m (nâng đúng 1 tầng địa hình)\n" +
             "• Z = -0.16m (lùi áp sát vách đá tầng trên)")]
    public Vector3 upperWaterfallPosition = new Vector3(0f, 0.8f, -0.16f);

    [Tooltip("Góc xoay bù trừ Euler (X, Y, Z) của máng thác thứ 2 (tầng trên):\n" +
             "Mặc định: (-36.5, 0, 0) ngả ngang thoải theo độ dốc vách đá.")]
    public Vector3 upperWaterfallRotation = new Vector3(-36.5f, 0f, 0f);

    [Tooltip("Tỉ lệ co giãn cục bộ Local Scale của máng thác thứ 2 (tầng trên). Mặc định (1, 1, 1).")]
    public Vector3 upperWaterfallScale = Vector3.one;

    [Tooltip("Ngưỡng chênh lệch cao độ (m) để kích hoạt thác 2 tầng (mặc định 1.2m: chênh 1 tầng ~0.8m, chênh 2 tầng Cao -> Thấp ~1.6m).")]
    public float doubleWaterfallHeightThreshold = 1.2f;

    [Header("2. Trench Connection Insets (Thụt Lùi Mép Mương Khe Vách)")]
    [Tooltip("Độ thụt lùi vào trong của mương tại đỉnh thác thường (~0.04m).")]
    public float waterfallInwardOffset = 0.04f;

    [Tooltip("Độ thụt lùi của mương suối tại chân thác nước ở tầng dưới (~0.38m) để mương xuất phát ngay chân máng.")]
    public float waterfallBottomOffset = 0.38f;

    [Tooltip("Độ thụt lùi vào trong của mương tại đỉnh thác 2 tầng (~0.04m).")]
    public float doubleWaterfallInwardOffset = 0.04f;

    [Header("3. Ground Pieces Offsets (Hồ Đọng, Đầu Nguồn, Mương Nông)")]
    [Tooltip("Vị trí bù (X, Y, Z) cho Thượng Nguồn Grotto. (Y là độ nâng tránh chìm đất, mặc định ~0.194m).")]
    public Vector3 springHeadOffset = new Vector3(0f, 0.194f, 0f);

    [Tooltip("Vị trí bù (X, Y, Z) cho Hồ đọng cuối nguồn Pond Basin (Mặc định X=0, Y=0.07, Z=0.17).")]
    public Vector3 pondOffset = new Vector3(0f, 0.07f, 0.17f);

    [Tooltip("Độ bù UV Texture (X, Y) cho mặt nước hồ Pond Basin.")]
    public Vector2 pondTextureOffset = Vector2.zero;

    [Tooltip("Độ nâng trục Y cho mương suối thẳng / cua (mặc định ~0.056m)")]
    public float straightYOffset = 0.056f;

    /// <summary>
    /// Lấy toàn bộ bộ thông số bù trừ vị trí và góc xoay thác nước tại 1 hàm duy nhất
    /// </summary>
    public void GetWaterfallTransformOffsets(
        out Vector3 lowerOffset, out float lowerRotOffset,
        out Vector3 upperOffset, out Vector3 upperRotEuler)
    {
        lowerOffset = waterfallOffset;
        lowerRotOffset = waterfallRotationOffset + globalRotationOffset;
        upperOffset = upperWaterfallPosition;
        upperRotEuler = upperWaterfallRotation;
    }

    /// <summary>
    /// Kiểm tra xem độ chênh cao giữa 2 ô có phải là vượt tầng (Cao -> Thấp) hay không
    /// </summary>
    public bool IsDoubleTierWaterfall(float heightDifference)
    {
        float threshold = doubleWaterfallHeightThreshold > 0.1f ? doubleWaterfallHeightThreshold : 1.2f;
        return heightDifference >= threshold;
    }

    [Header("Connecting Trench Offsets (Tinh chỉnh mương nối để khít hang nguồn và đỉnh thác)")]
    [Tooltip("Khoảng cách từ tâm hang tới điểm bắt đầu của mương nối. Giá trị nhỏ hơn (~0.18m - 0.22m) sẽ đẩy mương cắm sâu vào trong lòng hang, bù kín khe đất tím giữa nguồn và mương. Mặc định 0.20m.")]
    public float springHeadMouthDistance = 0.20f;

    [Tooltip("Khoảng cách từ tâm hồ tới điểm kết thúc của mương nối (~0.45m - 0.52m) để mương nối dừng đúng tại đầu ngoài của cổ máng hồ, không đè lên mặt nước hồ. Mặc định 0.48m.")]
    public float pondInletDistance = 0.48f;

    [Tooltip("Độ bù góc xoay Y mặc định nếu mô hình FBX xuất khẩu lệch hướng trong Blender")]
    public float globalRotationOffset = 0f;

    /// <summary>
    /// Lấy độ nâng Y phù hợp cho từng loại prefab để không bị chìm dưới mặt đất
    /// </summary>
    public float GetYOffsetForPiece(RiverPieceType pieceType)
    {
        switch (pieceType)
        {
            case RiverPieceType.SpringHead:
                return springHeadOffset.y;
            case RiverPieceType.PondBasin:
                return pondOffset.y;
            case RiverPieceType.Straight:
            case RiverPieceType.Curve120:
            case RiverPieceType.Curve60:
                return straightYOffset;
            case RiverPieceType.Waterfall:
                return waterfallOffset.y;
            default:
                return yElevationOffset;
        }
    }

    [Header("Scoring Rules (Cơ chế tính điểm phản ứng hai chiều)")]
    [Tooltip("Điểm cơ bản cho mỗi ô lục giác có suối chảy qua")]
    public int pointsPerRiverTile = 3;

    [Tooltip("Điểm cộng hưởng khi suối chảy xuyên qua một ô ĐÃ CÓ Biome (mặc định 0 — chỉ tính các ô Biome xung quanh)")]
    public int pointsPerCoLocatedBiome = 0;

    [Tooltip("Điểm thưởng cho mỗi ô Biome kề sát bờ suối (Sinh thái ven sông)")]
    public int pointsPerAdjacentBiome = 2;

    [Tooltip("Điểm bến nước muôn loài (Watering Hole) cho mỗi con thú sinh sống ở ô trên/kề sát suối")]
    public int pointsPerAdjacentCreature = 5;

    [Tooltip("Không còn dùng thưởng bán đảo (giữ 0 để tương thích serialize)")]
    public int pointsPeninsulaBonus = 0;

    /// <summary>
    /// Lấy Prefab phù hợp tương ứng với loại miếng suối
    /// </summary>
    public GameObject GetPrefabForPiece(RiverPieceType pieceType)
    {
        switch (pieceType)
        {
            case RiverPieceType.Straight:
            case RiverPieceType.Curve120:
            case RiverPieceType.Curve60:
                return straightPrefab;
            case RiverPieceType.SpringHead:
                return springHeadPrefab;
            case RiverPieceType.PondBasin:
                return pondBasinPrefab != null ? pondBasinPrefab : springHeadPrefab;
            case RiverPieceType.Waterfall:
                return waterfallPrefab;
            default:
                return straightPrefab != null ? straightPrefab : springHeadPrefab;
        }
    }
}
