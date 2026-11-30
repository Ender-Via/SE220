using UnityEngine;

namespace Woodcutter.Data
{
    /// <summary>
    /// Thông số hiệu ứng hồi màu (SRS FR-NAR-02, FR-NAR-04, CLAUDE.md mục 10).
    /// Thế giới hiển thị trắng/đen/xanh băng; vùng đã hồi màu là các vòng tròn trong không gian thế giới.
    /// </summary>
    [CreateAssetMenu(fileName = "ColorRestoreSettings", menuName = "Woodcutter/World/ColorRestoreSettings")]
    public class ColorRestoreSettingsSO : ScriptableObject
    {
        [Header("Thời gian (FR-NAR-02: 2–3 giây)")]
        [Tooltip("Thời gian vòng màu loang từ tâm tới bán kính tối đa khi nhận đá (giây).")]
        [Range(0.5f, 5f)] public float restoreDuration = 2.5f;

        [Tooltip("Đường cong loang: trục X = thời gian (0–1), trục Y = tỉ lệ bán kính (0–1).")]
        public AnimationCurve restoreCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Tooltip("Thời gian hồi màu toàn cảnh ở ending (giây, FR-NAR-04).")]
        [Min(0.1f)] public float endingRestoreDuration = 4f;

        [Header("Mép vòng màu (\"mực thấm giấy\")")]
        [Tooltip("Độ mềm của mép vòng màu (ô).")]
        [Min(0.01f)] public float edgeSoftness = 1.5f;

        [Tooltip("Độ nhòe nhiễu ở mép, càng lớn mép càng loang lổ (ô).")]
        [Min(0f)] public float edgeNoiseAmount = 1.5f;

        [Tooltip("Tần số nhiễu ở mép (càng lớn vệt càng nhỏ).")]
        [Min(0.01f)] public float edgeNoiseScale = 0.6f;

        [Header("Vùng chưa hồi màu (trắng đen + xanh băng)")]
        [Tooltip("Màu nhuộm cho phần xám. Trắng = xám trung tính.")]
        public Color grayTint = new Color(0.92f, 0.97f, 1f, 1f);

        [Tooltip("Mức giữ lại các màu xanh băng gốc trong vùng xám (0 = xám hết, 1 = giữ nguyên xanh băng).")]
        [Range(0f, 1f)] public float keepIceBlue = 0.6f;

        [Tooltip("Tâm sắc độ (hue 0–1) được giữ. 0,5–0,58 là xanh băng.")]
        [Range(0f, 1f)] public float iceHueCenter = 0.54f;

        [Tooltip("Bề rộng khoảng sắc độ được giữ quanh tâm (hue 0–1).")]
        [Range(0.01f, 0.5f)] public float iceHueRange = 0.08f;

        [Header("Kỹ thuật")]
        [Tooltip("Lật trục Y khi đổi tọa độ màn hình sang thế giới. Bật nếu vòng màu bị lệch ngược chiều dọc.")]
        public bool flipScreenY = false;
    }
}
