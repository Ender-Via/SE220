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
        [Tooltip("Chém vào tay lúc tay kẹt trên sàn sau cú đập (điểm yếu) thì sát thương nhân hệ số này")]
        public float stuckHandDamageMultiplier = 2f;
        [Tooltip("Sát thương khi người chơi chạm vào thân boss (BodyTouchbox). Lặp lại sau i-frame của người chơi")]
        public int contactDamage = 1;

        [Header("Chọn chiêu theo điểm (Utility AI + chọn ngẫu nhiên có trọng số)")]
        [Tooltip("Mỗi lượt chấm điểm từng chiêu, rồi bốc ngẫu nhiên theo tỉ lệ điểm / tổng điểm")]
        public Boss1AttackScore slamScore = new Boss1AttackScore { baseScore = 10f, minRange = 0f, maxRange = 4.5f };
        public Boss1AttackScore sweepScore = new Boss1AttackScore { baseScore = 10f, minRange = 2f, maxRange = 7f };
        public Boss1AttackScore roarScore = new Boss1AttackScore { baseScore = 5f, minRange = 0f, maxRange = 9f };
        [Tooltip("Điểm nhân thêm hệ số này cho mỗi lần chiêu vừa được dùng liên tiếp (0–1, nhỏ = ít lặp)")]
        [Range(0f, 1f)] public float repeatPenalty = 0.35f;
        [Tooltip("Một chiêu dùng liên tiếp tới số lần này thì lượt sau điểm = 0 (không lặp nữa)")]
        [Min(1)] public int maxRepeat = 2;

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
        public float sweepRecover = 2.2f;

        [Header("Rung màn hình (Cinemachine Impulse; người chơi chém trúng = 1, đòn nặng = 1,5)")]
        [Tooltip("Lực rung khi tay nện xuống sàn")]
        public float slamShakeForce = 1.4f;
        public float slamShakeDuration = 0.3f;
        [Tooltip("Lực rung khi gầm (lúc băng bắt đầu rơi)")]
        public float roarShakeForce = 0.8f;
        public float roarShakeDuration = 0.6f;
        [Tooltip("Lực rung mỗi cột băng đập xuống sàn")]
        public float icefallShakeForce = 0.5f;
        public float icefallShakeDuration = 0.15f;
        [Tooltip("Scene không có Cinemachine (Sandbox): rung thẳng Main Camera, biên độ (ô) = lực × hệ số này")]
        public float fallbackShakeAmplitude = 0.15f;

        [Header("Gầm + mưa băng từ trần")]
        public int icefallDamage = 1;
        [Tooltip("Thời lượng clip gầm (giây)")]
        public float roarDuration = 2f;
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
        [Tooltip("Cột băng đầu rơi đúng chỗ người chơi, các cột sau lệch ngẫu nhiên trong ± khoảng này (ô). 0 = cột nào cũng nhắm người chơi")]
        public float icefallSpread = 2.5f;

        [Header("Giai đoạn 2 (SRS: dưới 50%, nhanh hơn 20%)")]
        [Range(0f, 1f)] public float phase2Threshold = 0.5f;
        public float phase2SpeedMultiplier = 1.2f;
        [Header("Giai đoạn 2: đổi chiêu")]
        [Tooltip("Đập tay thành nện 2 lần liên tiếp")]
        public bool phase2DoubleSlam = true;
        [Tooltip("Tay kẹt sàn sau cú nện thứ nhất bao lâu rồi lấy đà nện tiếp (giây)")]
        public float phase2FirstSlamStuck = 0.35f;
        [Tooltip("Cú nện thứ hai lấy đà lâu gấp bao nhiêu lần cú thường")]
        public float phase2SecondWindupMultiplier = 1.6f;
        public int phase2SecondSlamDamage = 2;
        [Tooltip("Hitbox cú nện thứ hai to gấp bao nhiêu lần")]
        public float phase2SecondSlamHitboxScale = 1.3f;
        [Tooltip("Rung màn hình cú nện thứ hai mạnh gấp bao nhiêu lần")]
        public float phase2SecondSlamShakeMultiplier = 1.8f;
        [Tooltip("Đấm ngang tạo hàng gai băng trồi lên chạy dọc sàn (phải nhảy qua)")]
        public bool phase2IceWave = true;
        [Tooltip("Số cụm gai trong hàng (dừng sớm nếu gặp tường)")]
        public int iceWaveSegments = 10;
        [Tooltip("Khoảng cách giữa hai cụm (ô). 0 = theo bề rộng hình")]
        public float iceWaveSpacing = 0f;
        [Tooltip("Tốc độ hàng gai lan đi (ô/giây)")]
        public float iceWaveSpeed = 14f;
        [Tooltip("Cụm đầu tiên cách boss bao xa (ô)")]
        public float iceWaveStartOffset = 2f;
        [Tooltip("Thời gian một cụm trồi lên / đứng / thụt xuống (giây)")]
        public float iceWaveRise = 0.08f;
        public float iceWaveHold = 0.25f;
        public float iceWaveSink = 0.15f;
        [Tooltip("Chiều cao vùng gây sát thương (ô). Nhảy thấp của người chơi là 1,5 ô")]
        public float iceWaveHitHeight = 0.8f;
        public int iceWaveDamage = 1;
        public float iceWaveShakeForce = 0.6f;
        [Tooltip("Số cột băng mỗi lần gầm ở giai đoạn 2")]
        public int phase2IcefallCount = 6;
        [Tooltip("Khoảng cách thời gian giữa hai cột băng ở giai đoạn 2 (giây)")]
        public float phase2IcefallInterval = 0.32f;

        [Tooltip("Thời lượng clip khoác giáp (giây)")]
        public float armorUpDuration = 1f;
        [Tooltip("Lóe sáng ở thời điểm nào của clip khoác giáp (giây)")]
        public float armorFlashTime = 0.5f;
        [Tooltip("Giáp hiện ra sau lóe sáng bao lâu (giây)")]
        public float armorAppearDelay = 0.08f;

        [Header("Giáp băng (SRS 6.2: chỉ rìu lửa phá được, đòn khác 0 sát thương)")]
        [Tooltip("Số lần đỡ của giáp. Đang có giáp thì chỉ rìu lửa trừ lần đỡ (đánh vào đâu trên boss cũng được), không trừ máu")]
        public int armorHits = 6;
        [Tooltip("Một đòn rìu lửa trừ bao nhiêu lần đỡ (lửa x2 với băng)")]
        public int fireArmorHits = 2;
        [Tooltip("Hệ số sát thương rìu lửa vào máu boss khi không có giáp (boss băng: x2)")]
        public float fireDamageMultiplier = 2f;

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

    /// <summary>Điểm của một chiêu Boss 1 cho bộ chọn chiêu.</summary>
    [System.Serializable]
    public class Boss1AttackScore
    {
        [Tooltip("Điểm gốc. 0 = không bao giờ dùng")]
        [Min(0f)] public float baseScore = 10f;
        [Tooltip("Khoảng cách tới người chơi theo trục X (ô) mà chiêu này hợp: từ")]
        [Min(0f)] public float minRange;
        [Tooltip("... đến")]
        [Min(0f)] public float maxRange = 9f;
        [Tooltip("Ngoài khoảng trên thì điểm nhân hệ số này (0–1)")]
        [Range(0f, 1f)] public float outOfRangeFactor = 0.15f;
        [Tooltip("Cộng thêm vào điểm gốc ở giai đoạn 2")]
        public float phase2Bonus;
    }
}
