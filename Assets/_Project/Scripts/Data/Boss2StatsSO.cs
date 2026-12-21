using UnityEngine;

namespace Woodcutter.Data
{
    /// <summary>
    /// Thông số Boss cuối – Bóng của nhóm phiêu lưu (SRS 6.3).
    /// Mốc khung hình của từng chiêu nằm trong animation, không chỉnh ở đây.
    /// </summary>
    [CreateAssetMenu(fileName = "Boss2Stats", menuName = "Woodcutter/Bosses/Boss2Stats")]
    public class Boss2StatsSO : ScriptableObject
    {
        [Header("Chung")]
        [Tooltip("Sát thương mỗi đòn trúng người chơi")]
        [Min(1)] public int damage = 1;
        [Tooltip("Thời gian nháy trắng khi xuống dưới nửa máu (giây)")]
        [Min(.05f)] public float enrageFlashSeconds = .32f;

        [Header("Giai đoạn 1 – Những người cầm đá")]
        [Tooltip("Máu giai đoạn 1 (SRS: 20)")]
        [Min(1)] public int phase1Health = 20;
        [Tooltip("Thời gian lõi mở khi hai tay giằng co (SRS: 4 s). Làm tròn theo bội 1 s tính từ 2 s")]
        [Min(2)] public float coreOpenSeconds = 4f;
        [Tooltip("Số chiêu trước mỗi lần giằng co: ngẫu nhiên trong khoảng này")]
        [Min(1)] public int minMovesBeforeStruggle = 2;
        [Min(1)] public int maxMovesBeforeStruggle = 4;
        [Tooltip("Nghỉ giữa hai chiêu (giây), ngẫu nhiên trong khoảng")]
        public Vector2 restRange = new Vector2(.3f, .8f);
        [Tooltip("Nghỉ giữa hai chiêu khi dưới nửa máu (giây)")]
        public Vector2 enragedRestRange = new Vector2(.12f, .4f);
        [Tooltip("Nghỉ trước chiêu nối (ném giáo → mưa lửa) (giây)")]
        [Min(0)] public float chainRest = .12f;
        [Tooltip("Nghỉ sau khi giằng co xong (giây): thường / dưới nửa máu")]
        public Vector2 afterStruggleRest = new Vector2(.65f, .32f);
        [Tooltip("Tốc độ animation mưa lửa và ném giáo khi dưới nửa máu (sóng rễ luôn tốc độ thường)")]
        [Min(1)] public float enragedAnimSpeed = 1.32f;

        [Header("Giai đoạn 1 – Sóng rễ")]
        [Tooltip("Khoảng cách giữa hai cây rễ (ô)")]
        [Min(.3f)] public float rootSpacing = 1.82f;
        [Tooltip("Đợt rễ 2 bắt đầu sau bao nhiêu đợt (1 đợt = 1,8 s). Lớn hơn = hai đợt cách xa hơn")]
        [Min(.8f)] public float rootWavePeriod = 1.15f;

        [Header("Giai đoạn 2 – Bóng người tiều phu")]
        [Tooltip("Máu giai đoạn 2 (SRS: 20)")]
        [Min(1)] public int phase2Health = 20;
        [Tooltip("Nghỉ giữa hai chiêu (giây)")]
        [Min(0)] public float phase2Rest = .68f;
        [Tooltip("Nghỉ sau khi bị đỡ cú lướt vàng, tính từ lúc hết choáng (giây)")]
        [Min(0)] public float afterParryRest = .65f;
        [Tooltip("Tỉ lệ lùi né khi bị chém (SRS: 30%) và thời gian chờ giữa hai lần (giây)")]
        [Range(0, 1)] public float counterChance = .3f;
        [Min(0)] public float counterCooldown = 4f;
        [Tooltip("Thời gian choáng sau khi người chơi đỡ được cú lướt vàng (giây)")]
        [Min(.3f)] public float stunSeconds = 1.5f;
        [Tooltip("Khoảng cách từ hông boss tới người chơi sau khi bị đỡ, để rìu (tầm 1,5 ô) chém tới")]
        [Min(.5f)] public float counterGap = 1.1f;

        [Header("Giai đoạn 2 – Nửa sau (≤ 50% máu)")]
        [Min(0)] public float enragedPhase2Rest = .45f;
        [Range(0, 1)] public float enragedCounterChance = .45f;
        [Min(0)] public float enragedCounterCooldown = 3f;
        [Tooltip("Nghỉ trước chiêu đỏ nối sau lướt vàng (giây)")]
        [Min(0)] public float chainRedRest = .1f;
    }
}
