using UnityEngine;

namespace Woodcutter.Data
{
    /// <summary>
    /// Thông số cảnh kết (SRS FR-NAR-04, UC-06 bước 4): đặt 3 viên đá vào phiến đá, trả cán rìu về gốc cây,
    /// hồi màu toàn cảnh, credits, về menu chính. Thời gian hồi màu toàn cảnh nằm ở ColorRestoreSettings.
    /// </summary>
    [CreateAssetMenu(fileName = "EndingSettings", menuName = "Woodcutter/World/EndingSettings")]
    public class EndingSettingsSO : ScriptableObject
    {
        [Header("Điều kiện")]
        [Tooltip("Mã boss cuối trong file lưu (bosses_defeated). Đã hạ thì phiến đá mở sẵn khi vào lại phòng.")]
        public string finalBossId = "boss_final";

        [Tooltip("Các viên đá phải có để đặt vào phiến đá, theo thứ tự đặt (\"red\", \"yellow\", \"green\").")]
        public string[] requiredStones = { "red", "yellow", "green" };

        [Header("Phiến đá")]
        [Tooltip("Khoảng cách giữa lúc đặt từng viên (giây).")]
        [Min(0f)] public float stonePlaceInterval = 0.7f;

        [Tooltip("Chờ sau khi đặt đủ đá, trước khi hiện chữ \"cây chưa hồi sinh\" (giây).")]
        [Min(0f)] public float pauseAfterStones = 1.2f;

        [Header("Gốc cây")]
        [Tooltip("Chờ sau khi đặt cán rìu, trước khi màu bắt đầu loang (giây).")]
        [Min(0f)] public float pauseBeforeRestore = 0.8f;

        [Tooltip("Chờ sau khi hồi màu xong, trước khi chạy credits (giây).")]
        [Min(0f)] public float pauseAfterRestore = 2f;

        [Header("Chữ dẫn truyện")]
        [Min(0.01f)] public float captionFadeDuration = 0.5f;

        [Tooltip("Thời gian giữ mỗi dòng chữ trên màn hình (giây).")]
        [Min(0.1f)] public float captionHoldDuration = 3f;

        [Header("Credits")]
        [Tooltip("Thời gian nền credits hiện dần (giây).")]
        [Min(0.01f)] public float creditsFadeInDuration = 1.5f;

        [Tooltip("Tốc độ cuộn chữ credits (đơn vị canvas/giây, canvas tham chiếu 1280×720).")]
        [Min(1f)] public float creditsScrollSpeed = 45f;

        [Tooltip("Giữ dòng cuối trên màn hình trước khi tối dần (giây).")]
        [Min(0f)] public float creditsHoldAtEnd = 3f;

        [Tooltip("Thời gian tối dần trước khi về menu chính (giây).")]
        [Min(0.01f)] public float finalFadeOutDuration = 1.5f;

        [Tooltip("Scene menu chính nạp sau credits.")]
        public string mainMenuSceneName = "MainMenu";
    }
}
