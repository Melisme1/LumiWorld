using UnityEngine;

namespace LumiWorld.Acs
{
    /// <summary>
    /// Đánh dấu hiệu ứng thiên tai gắn dưới một ô (khói, lửa, lốc, mưa, sét, khối vật cản).
    /// Các hệ thống ẩn mặt ô (vd. WetBiomePresentation khi thay ô bằng model biome) phải bỏ qua chúng,
    /// nếu không thiên tai vẫn chạy mà người chơi không thấy.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DisasterVisualMarker : MonoBehaviour
    {
        public static void Mark(GameObject visual)
        {
            if (visual != null && visual.GetComponent<DisasterVisualMarker>() == null)
                visual.AddComponent<DisasterVisualMarker>();
        }

        public static bool IsDisasterVisual(Component component) =>
            component != null && component.GetComponentInParent<DisasterVisualMarker>(true) != null;
    }
}
