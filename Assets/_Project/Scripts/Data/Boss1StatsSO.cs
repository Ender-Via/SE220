using UnityEngine;

namespace Woodcutter.Data
{
    /// <summary>
    /// Thông số Boss 1 – Người gác vách băng (SRS 6.2).
    /// Thời lượng từng đoạn phải khớp độ dài clip animation cùng tên trong AC_Boss1_IceWarden.
    /// </summary>
    [CreateAssetMenu(fileName = "Boss1Stats", menuName = "Woodcutter/Bosses/Boss1Stats")]
    public class Boss1StatsSO : ScriptableObject
    {
        [Header("Chung")]
        [Tooltip("Máu tối đa (SRS: 40)")]
        public int maxHealth = 40;
        [Tooltip("Chỉ ra đòn khi người chơi cách boss theo trục X không quá khoảng này (ô)")]
        public float engageRange = 9f;
        [Tooltip("Nghỉ giữa hai chiêu (giây)")]
        public float restBetweenAttacks = 1.1f;
        [Tooltip("Thời gian nháy trắng khi bị chém (giây)")]
        public float hitFlashDuration = 0.18f;

        [Header("Đập tay (SRS: giơ tay 0,6 s)")]
        public int slamDamage = 1;
        public float slamWindup = 0.6f;
        public float slamImpact = 0.15f;
        [Tooltip("Tay kẹt trên sàn: cửa sổ chém vào tay")]
        public float slamStuck = 0.8f;
        public float slamRecover = 0.45f;

        [Header("Quét ngang (SRS: lùi người ≥ 0,5 s)")]
        public int sweepDamage = 1;
        public float sweepWindup = 0.75f;
        public float sweepActive = 0.2f;
        public float sweepRecover = 0.95f;

        [Header("Gầm + mưa băng từ trần")]
        public int icefallDamage = 1;
        [Tooltip("Thời lượng clip gầm (giây)")]
        public float roarDuration = 1.6f;
        [Tooltip("Băng đầu tiên xuất hiện sau khi bắt đầu gầm bao lâu (giây)")]
        public float icefallStartDelay = 0.8f;
        [Tooltip("Số cột băng mỗi lần gầm")]
        public int icefallCount = 4;
        [Tooltip("Khoảng cách thời gian giữa hai cột băng (giây)")]
        public float icefallInterval = 0.45f;
        [Tooltip("Bóng đổ báo trước trên sàn bao lâu thì băng rơi (giây, ≥ 0,4)")]
        public float icefallWarning = 0.7f;
        [Tooltip("Thời gian băng rơi từ trần xuống sàn (giây)")]
        public float icefallFallTime = 0.3f;
        [Tooltip("Độ cao trần tính từ chân boss (ô)")]
        public float ceilingHeight = 10f;
        [Tooltip("Xác suất chọn chiêu gầm mỗi lượt (0–1)")]
        [Range(0f, 1f)] public float roarChance = 0.3f;

        [Header("Giai đoạn 2 (SRS: dưới 50%, nhanh hơn 20%)")]
        [Range(0f, 1f)] public float phase2Threshold = 0.5f;
        public float phase2SpeedMultiplier = 1.2f;
        [Tooltip("Thời lượng clip khoác giáp (giây)")]
        public float armorUpDuration = 1f;
        [Tooltip("Lóe sáng ở thời điểm nào của clip khoác giáp (giây)")]
        public float armorFlashTime = 0.5f;
        [Tooltip("Giáp hiện ra sau lóe sáng bao lâu (giây)")]
        public float armorAppearDelay = 0.08f;

        [Header("Giáp băng")]
        [Tooltip("Số lần đỡ của giáp. Đang có giáp thì đánh vào đâu trên boss cũng trừ lần đỡ, không trừ máu")]
        public int armorHits = 6;
        [Tooltip("Một đòn rìu lửa trừ bao nhiêu lần đỡ (lửa x2 với băng)")]
        public int fireArmorHits = 2;

        [Header("Chết – tan rã")]
        [Tooltip("Bắt đầu tan rã sau khi clip chết chạy bao lâu (giây)")]
        public float crumbleDelay = 1.4f;
        [Tooltip("Thời gian các mảnh văng ra rồi mờ hẳn (giây)")]
        public float crumbleDuration = 1.3f;
        [Tooltip("Tốc độ văng ngang tối đa của mảnh (ô/giây)")]
        public float crumbleSpread = 3f;
        [Tooltip("Tốc độ bật lên tối đa của mảnh (ô/giây)")]
        public float crumbleLift = 4f;
        [Tooltip("Trọng lực kéo mảnh xuống (ô/giây²)")]
        public float crumbleGravity = 14f;
    }
}
