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

        [Tooltip("Nháy sáng cả thân mỗi khi trúng đòn, cả hai giai đoạn: thời gian (giây) và độ sáng")]
        [Min(.05f)] public float hitFlashSeconds = .16f;
        [Range(0, .99f)] public float hitFlashStrength = .95f;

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

        [Header("Giai đoạn 1 – Nửa sau (≤ 50% máu)")]
        [Tooltip("Tỉ lệ mỗi đầu ra đòn nâng cấp (mưa lửa, hai giáo, rễ mẹ); còn lại ra đòn gốc")]
        [Range(0, 1)] public float upgradedArtChance = .6f;
        [Tooltip("Bật = sóng rễ gốc chạy 2 đợt khi dưới nửa máu; tắt = 1 đợt như nửa đầu")]
        public bool enragedDoubleWave = false;

        [Header("Giai đoạn 1 – Nửa sau: mưa lửa")]
        [Tooltip("Lửa con rơi trong bao lâu, tính từ lúc quả lửa trên tay bùng sáng (giây)")]
        [Min(.5f)] public float skyFireSeconds = 4f;
        [Tooltip("Khoảng cách giữa hai ngọn lửa con (giây)")]
        [Min(.05f)] public float skyFireInterval = .26f;
        [Tooltip("Vệt sáng dưới sàn hiện trước khi lửa chạm đất bao lâu (giây)")]
        [Min(.55f)] public float skyFireWarn = .85f;
        [Tooltip("Cứ mấy ngọn thì có 1 ngọn nhắm vào người chơi, còn lại rơi ngẫu nhiên")]
        [Min(1)] public int skyFireAimEvery = 3;

        [Header("Giai đoạn 1 – Nửa sau: hai giáo")]
        [Tooltip("Số lần đổi giáo qua lại giữa hai tay trước khi ném, ngẫu nhiên trong khoảng")]
        [Min(0)] public int minSpearSwaps = 1;
        [Min(0)] public int maxSpearSwaps = 3;
        [Tooltip("Tỉ lệ cây giáo còn lại được truyền sang tay kia trước khi ném nốt")]
        [Range(0, 1)] public float secondSpearPassChance = .5f;

        [Header("Giai đoạn 1 – Nửa sau: rễ mẹ")]
        [Tooltip("Rễ mẹ mọc cách boss bao xa, ở phía xa người chơi (ô)")]
        [Min(2)] public float motherRootOffset = 5.5f;
        [Tooltip("Báo hiệu trước khi rễ mẹ trồi lên (giây)")]
        [Min(.4f)] public float motherRootWarn = .6f;
        [Tooltip("Khoảng cách giữa hai loạt chồi (giây)")]
        [Min(.8f)] public float shootInterval = 2.2f;
        [Tooltip("Số chồi mỗi loạt, và khoảng cách giữa hai chồi (ô)")]
        [Min(1)] public int shootCount = 3;
        [Min(.5f)] public float shootSpacing = 1.1f;
        [Tooltip("Báo hiệu trước khi chồi đâm lên, và thời gian chồi đứng (giây)")]
        [Min(.4f)] public float shootWarn = .5f;
        [Min(0)] public float shootHold = .3f;

        [Header("Giai đoạn 1 – Đòn đặc biệt: ba đầu cùng đánh")]
        [Tooltip("Lõi mở bao lâu sau đòn (giây). Tăng lên nếu quá khó. Làm tròn theo 1 s")]
        [Min(2)] public float trioRewardSeconds = 3f;
        [Tooltip("Ba đầu sáng rực bao lâu trước khi đánh (giây)")]
        [Min(.6f)] public float trioCharge = 1.1f;
        [Tooltip("Sau lần đầu (lúc xuống nửa máu), cứ mấy lần giằng co thì ra lại")]
        [Min(1)] public int trioEveryStruggles = 3;
        [Tooltip("Tường gai chiếm bao nhiêu ô ở mỗi mép sân")]
        [Min(0)] public float trioWallWidth = 3f;
        [Tooltip("Số đợt lửa so le, và khoảng cách giữa hai đợt (giây)")]
        [Min(1)] public int trioFireWaves = 4;
        [Min(.4f)] public float trioFireInterval = .85f;
        [Tooltip("Lóe sáng trước mỗi giáo, và giáo sau trễ hơn giáo trước (giây)")]
        [Min(.4f)] public float trioSpearWarn = .5f;
        [Min(.2f)] public float trioSpearGap = .8f;

        [Header("Giai đoạn 2 – Bóng người tiều phu")]
        [Tooltip("Máu giai đoạn 2 (SRS: 20)")]
        [Min(1)] public int phase2Health = 20;
        [Tooltip("Nghỉ giữa hai chiêu (giây)")]
        [Min(0)] public float phase2Rest = .68f;
        [Tooltip("Trọng số ra lại đúng màu vừa dùng (1 = như màu khác, 0 = không bao giờ). Không ra ba lần liền")]
        [Range(0, 1)] public float repeatWeight = .35f;
        [Tooltip("Giữ thêm tư thế giơ rìu trước cú lướt vàng (giây), cộng vào 0,4 s có sẵn")]
        [Min(0)] public float yellowChargeHold = .5f;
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
        [Tooltip("Tỉ lệ đòn đỏ thành gọi hai ngọn lửa, đòn xanh thành nện hàng dây leo; còn lại ra đòn gốc")]
        [Range(0, 1)] public float phase2UpgradedChance = .6f;
        [Tooltip("Người chơi đứng xa hơn mức này (ô) thì bóng luôn dùng hàng dây leo")]
        [Min(3)] public float vineDistance = 6f;
        [Tooltip("Dây leo: báo hiệu dưới sàn (giây), thời gian đứng (giây), khoảng cách (ô), tốc độ chạy dọc sàn (ô/giây)")]
        [Min(.4f)] public float vineWarn = .45f;
        [Min(0)] public float vineHold = .06f;
        [Min(.5f)] public float vineSpacing = 1f;
        [Min(4)] public float vineSpeed = 14f;
        [Tooltip("Hai ngọn lửa: độ cao treo (ô), lóe sáng trước khi bổ (giây), ngọn sau trễ hơn ngọn trước (giây)")]
        [Min(3)] public float flameHeight = 5.2f;
        [Min(.4f)] public float flameWarn = .45f;
        [Min(.1f)] public float flameGap = .8f;
        [Range(0, 1)] public float enragedCounterChance = .45f;
        [Min(0)] public float enragedCounterCooldown = 3f;
        [Tooltip("Nghỉ trước chiêu đỏ nối sau lướt vàng (giây)")]
        [Min(0)] public float chainRedRest = .1f;
        [Tooltip("Tỉ lệ nối ngay một đòn đỏ sau cú lướt vàng không bị đỡ")]
        [Range(0, 1)] public float chainRedChance = .5f;
    }
}
