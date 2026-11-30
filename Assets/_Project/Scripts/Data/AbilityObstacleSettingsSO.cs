using UnityEngine;

namespace Woodcutter.Data
{
    /// <summary>
    /// Thông số chung cho vật cản khóa theo năng lực (SRS FR-LVL-02, UC-04).
    /// Chỉnh trong Inspector, không hardcode.
    /// </summary>
    [CreateAssetMenu(fileName = "AbilityObstacleSettings", menuName = "Woodcutter/World/AbilityObstacleSettings")]
    public class AbilityObstacleSettingsSO : ScriptableObject
    {
        [Header("Mở vật cản (FR-ABL-01: tan/cháy trong ≤ 1 giây)")]
        [Tooltip("Thời gian vật cản mờ dần rồi biến mất sau khi trúng đúng năng lực (giây).")]
        [Range(0f, 1f)] public float openDuration = 0.6f;

        [Tooltip("Tắt va chạm ngay khi trúng đòn đúng (true) hay đợi mờ xong (false).")]
        public bool disableCollidersImmediately = true;

        [Tooltip("Ghi file lưu ngay khi phá vật cản. Tắt = chỉ ghi vào tiến trình, file được ghi ở lần tự lưu kế tiếp " +
                 "(checkpoint / nhận đá / hạ boss, SRS mục 9).")]
        public bool saveImmediately = false;

        [Header("Đánh sai năng lực (UC-04 luồng phụ: \"coong\", rung nhẹ)")]
        [Tooltip("Biên độ rung của hình vật cản (ô).")]
        [Min(0f)] public float wrongHitShakeAmplitude = 0.08f;

        [Tooltip("Thời gian rung (giây).")]
        [Min(0f)] public float wrongHitShakeDuration = 0.15f;

        [Tooltip("Bỏ qua các lần đánh sai liên tiếp trong khoảng này để âm thanh không dồn (giây).")]
        [Min(0f)] public float wrongHitCooldown = 0.2f;
    }
}
