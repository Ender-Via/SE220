using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using Woodcutter.Audio;
using Woodcutter.Core;
using Woodcutter.Data;
using Woodcutter.Player;
using Woodcutter.UI;
using Woodcutter.World;

namespace Woodcutter.Bosses
{
    /// <summary>
    /// Boss 1 – Người gác vách băng (SRS 6.2), bản khối.
    /// Tư thế do Animator (AC_Boss1_IceWarden) phát; script chỉ chọn chiêu, bật/tắt hitbox theo thời gian
    /// và tạo mưa băng. Boss mặc định quay mặt sang trái (scale X dương), quay phải bằng scale X âm.
    /// Chém được thân, chân và cánh tay bất cứ lúc nào (qua Boss1HitZone); chém tay lúc kẹt sàn sau cú đập
    /// ăn thêm sát thương (điểm yếu). Khi có giáp (giai đoạn 2) chỉ rìu lửa trừ được lần đỡ của giáp, đòn khác 0 sát thương.
    /// Chọn chiêu bằng cách chấm điểm từng chiêu rồi bốc ngẫu nhiên theo trọng số (xem Boss1StatsSO).
    /// </summary>
    public sealed class Boss1Controller : MonoBehaviour, IDamageable, IBossHealthSource
    {
        // Tên state trong Animator, trùng tên clip AN_Boss1_<tên>
        public const string StIdle = "Idle", StSlamWindup = "SlamWindup", StSlam = "Slam", StSlamStuck = "SlamStuck",
            StSlamRecover = "SlamRecover", StSweepWindup = "SweepWindup", StSweep = "Sweep", StSweepRecover = "SweepRecover",
            StRoar = "Roar", StArmorUp = "ArmorUp", StDeath = "Death";

        [SerializeField] private Boss1StatsSO stats;
        [SerializeField] private Animator animator;

        [Header("Xem thử chiêu")]
        [Tooltip("Tự lặp Đập tay, Đấm ngang và Gầm theo thứ tự trong Sandbox.")]
        [SerializeField] private bool cycleAttacksWithoutPlayer;
        [Tooltip("In điểm từng chiêu ra Console mỗi lần chọn chiêu (để cân bằng)")]
        [SerializeField] private bool logAttackScores;
        [Tooltip("Vẽ hitbox lên màn (bật nút Gizmos ở Game view) và hiện máu boss/người chơi góc trên trái")]
        [SerializeField] private bool showDebug;

        [Header("Hitbox (gắn ở cổ tay)")]
        [SerializeField] private BoxCollider2D[] attackHitboxes;
        [SerializeField] private BoxCollider2D[] handHurtboxes;
        [Tooltip("Tự tạo thêm hitbox + vùng chém theo hình cẳng tay và bắp tay (lúc Play), để cả cánh tay gây sát thương và chém được, không chỉ nắm đấm")]
        [SerializeField] private bool coverWholeArm = true;
        [Tooltip("Hitbox cánh tay nhỏ hơn hình bao nhiêu (0–1)")]
        [Range(0.5f, 1f)] [SerializeField] private float armBoxScale = 0.9f;
        [Tooltip("Vùng thân gây sát thương khi người chơi chạm vào (luôn bật khi boss còn sống)")]
        [SerializeField] private BoxCollider2D bodyTouchbox;

        [Header("Hình")]
        [Tooltip("Các mảnh nháy trắng khi bị chém")]
        [SerializeField] private SpriteRenderer[] flashRenderers;
        [Tooltip("Các mảnh giáp băng (thân, đầu, chân...), ẩn lúc đầu, hiện ở giai đoạn 2. Mảnh gắn vào xương nào thì chạy theo xương đó")]
        [SerializeField] private Transform[] armorPieces;
        [Tooltip("Viên đá vàng: khi chết rơi xuống sàn và giữ lại, không tan")]
        [SerializeField] private Transform goldStone;
        [Tooltip("Vùng bị chém ở thân. Chân và hông được tự tạo thêm lúc Play theo hình")]
        [SerializeField] private BoxCollider2D bodyHurtbox;
        [Tooltip("Hình dùng cho vầng lóe sáng khi khoác giáp")]
        [SerializeField] private Sprite flashSprite;

        [Header("Rung màn hình")]
        [Tooltip("Nguồn rung (Cinemachine Impulse). Để trống thì tự tạo lúc Play. Camera cần CinemachineImpulseListener mới rung")]
        [SerializeField] private CinemachineImpulseSource impulseSource;

        [Header("Mưa băng")]
        [SerializeField] private SpriteRenderer iceShadowPrefab;
        [SerializeField] private SpriteRenderer fallingIcePrefab;

        [Header("Sóng gai băng (giai đoạn 2, sau cú đấm ngang)")]
        [Tooltip("Hình một cụm gai băng, pivot ở đáy, vẽ hướng sang phải")]
        [SerializeField] private Sprite iceWaveSprite;

        [Header("Thanh máu boss")]
        [Tooltip("Tự hiện thanh máu ở đáy màn hình khi người chơi vào trận")]
        [SerializeField] private bool showHealthBar = true;
        [SerializeField] private BossHealthBarUI.Style healthBar = new BossHealthBarUI.Style();

        [Header("Sự kiện")]
        [SerializeField] private string bossId = "boss_1";
        public UnityEvent onPhase2;
        public UnityEvent onDefeated;
        [Tooltip("Đòn không phải rìu lửa chém vào giáp: 0 sát thương (gắn SFX/VFX \"keng\" ở đây)")]
        public UnityEvent onArmorDeflect;

        private enum Attack { None, Slam, Sweep, Roar }

        private readonly Collider2D[] contacts = new Collider2D[8];
        private Color[] flashBaseColors;
        private PlayerHealth player;
        private int currentAttackDamage;
        private bool playerHitThisAttack;
        private bool busy;
        private Attack lastAttack = Attack.None;
        private int repeatCount;
        // Nhát rìu đang chờ tính: gom mọi vùng nó trúng trong cùng frame, giữ vùng ưu tiên nhất, trừ máu một lần ở LateUpdate
        private bool pendingHit;
        private GameObject pendingHitSource;
        private int pendingHitFrame = -1;
        private Boss1HitZone.Kind pendingHitZone;
        private DamageData pendingHitData;
        private bool pendingHitLanded;
        private readonly float[] attackScores = new float[3];
        // Toàn bộ hitbox đòn (nắm đấm + cánh tay) và tay nào (0 = tay gần camera, dùng cho đấm ngang)
        private readonly List<BoxCollider2D> attackBoxes = new List<BoxCollider2D>();
        private readonly List<int> attackBoxArm = new List<int>();
        private readonly List<BoxCollider2D> hurtBoxes = new List<BoxCollider2D>();      // cánh tay (Kind.Hand)
        private readonly List<BoxCollider2D> bodyHurtBoxes = new List<BoxCollider2D>();  // thân + chân + hông (Kind.Body)
        private readonly List<BoxCollider2D> touchBoxes = new List<BoxCollider2D>();     // chạm vào là mất máu
        private bool handsStuck;
        private SortingGroup sortingGroup;
        private int nextPreviewAttack;
        private bool phase2;
        private bool armored;
        private float flashUntil;
        private float readyAt;
        private int armorHitsLeft;
        private Vector3[] armorRestScales;
        private readonly List<GameObject> activeIcefall = new List<GameObject>();

        public int CurrentHp { get; private set; }
        /// <summary>Số lần đỡ còn lại của giáp (0 khi không có giáp), dùng cho HUD.</summary>
        public int ArmorHitsLeft => armored ? armorHitsLeft : 0;
        public int MaxHp => stats != null ? stats.maxHealth : 40;
        public bool IsDead => CurrentHp <= 0;
        public bool IsPhase2 => phase2;

        // IBossHealthSource (thanh máu boss)
        public string DisplayNameKey => "boss.boss1.name";
        public float ArmorRatio => armored && stats != null && stats.armorHits > 0 ? Mathf.Clamp01(armorHitsLeft / (float)stats.armorHits) : 0f;
        public bool IsEngaged { get; private set; }
        public float PhaseMarker => phase2 || stats == null ? 0f : stats.phase2Threshold;

        private float Speed => phase2 && stats != null ? stats.phase2SpeedMultiplier : 1f;

        bool bossMusicStarted;

        private void Awake()
        {
            if (animator == null) animator = GetComponent<Animator>();
            // Cả chế độ xem thử cũng tìm người chơi, để đòn đánh trúng vẫn trừ máu
            player = FindAnyObjectByType<PlayerHealth>();
            CurrentHp = MaxHp;
            flashBaseColors = new Color[flashRenderers.Length];
            for (int i = 0; i < flashRenderers.Length; i++)
                if (flashRenderers[i] != null) flashBaseColors[i] = flashRenderers[i].color;
            armorRestScales = new Vector3[armorPieces != null ? armorPieces.Length : 0];
            for (int i = 0; i < armorRestScales.Length; i++)
                if (armorPieces[i] != null) armorRestScales[i] = armorPieces[i].localScale;
            SetArmorVisible(false);
            sortingGroup = GetComponent<SortingGroup>();
            EnsureImpulseSource();
            CollectArmBoxes();
            CollectBodyBoxes();
            SetHitboxes(false);
            SetHurtAndTouch(true);
            AddHitZones();
        }

        /// <summary>
        /// Thân (BodyHurtbox/BodyTouchbox) nằm cao hơn tầm rìu khi đứng dưới đất, nên tạo thêm box theo hình
        /// chân, bàn chân và hông (mảnh có chữ "leg", "foot", "pelvis", bỏ qua mảnh giáp) để chém được và chạm vào là mất máu.
        /// </summary>
        private void CollectBodyBoxes()
        {
            if (bodyHurtbox != null) bodyHurtBoxes.Add(bodyHurtbox);
            if (bodyTouchbox != null) touchBoxes.Add(bodyTouchbox);
            foreach (var sr in GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (sr.sprite == null) continue;
                string n = sr.name.ToLowerInvariant();
                if (n.Contains("armor")) continue;
                if (!n.Contains("leg") && !n.Contains("foot") && !n.Contains("pelvis")) continue;
                bodyHurtBoxes.Add(MakeArmBox(sr, "BodyPartHurtbox"));
                var touch = MakeArmBox(sr, "BodyPartTouchbox");
                touch.size *= 0.85f; // nhỏ hơn hình một chút: sượt mép không mất máu
                touchBoxes.Add(touch);
            }
        }

        /// <summary>
        /// Gom hitbox ở cổ tay; nếu coverWholeArm thì tạo thêm box theo hình cẳng tay và bắp tay
        /// (mảnh có chữ "arm" nằm ngay dưới xương khuỷu/vai), gắn vào chính mảnh đó nên chạy theo animation.
        /// </summary>
        private void CollectArmBoxes()
        {
            int arms = Mathf.Max(attackHitboxes != null ? attackHitboxes.Length : 0, handHurtboxes != null ? handHurtboxes.Length : 0);
            for (int arm = 0; arm < arms; arm++)
            {
                var fistAttack = attackHitboxes != null && arm < attackHitboxes.Length ? attackHitboxes[arm] : null;
                var fistHurt = handHurtboxes != null && arm < handHurtboxes.Length ? handHurtboxes[arm] : null;
                if (fistAttack != null) { attackBoxes.Add(fistAttack); attackBoxArm.Add(arm); }
                if (fistHurt != null) hurtBoxes.Add(fistHurt);
                if (!coverWholeArm) continue;

                var wrist = fistAttack != null ? fistAttack.transform.parent : fistHurt != null ? fistHurt.transform.parent : null;
                var elbow = wrist != null ? wrist.parent : null;
                var shoulder = elbow != null ? elbow.parent : null;
                foreach (var bone in new[] { elbow, shoulder })
                {
                    if (bone == null) continue;
                    foreach (Transform child in bone)
                    {
                        if (child.name.IndexOf("arm", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                        var sr = child.GetComponent<SpriteRenderer>();
                        if (sr == null || sr.sprite == null) continue;
                        attackBoxes.Add(MakeArmBox(sr, "ArmHitbox")); attackBoxArm.Add(arm);
                        hurtBoxes.Add(MakeArmBox(sr, "ArmHurtbox"));
                    }
                }
            }
        }

        private BoxCollider2D MakeArmBox(SpriteRenderer sr, string name)
        {
            var go = new GameObject(name);
            go.layer = sr.gameObject.layer;
            go.transform.SetParent(sr.transform, false);
            var box = go.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            var b = sr.localBounds;
            box.offset = b.center;
            box.size = (Vector2)b.size * armBoxScale;
            return box;
        }

        /// <summary>Gắn Boss1HitZone vào các vùng chém (prefab không cần sửa tay).</summary>
        private void AddHitZones()
        {
            foreach (var box in hurtBoxes) AddHitZone(box, Boss1HitZone.Kind.Hand);
            foreach (var box in bodyHurtBoxes) AddHitZone(box, Boss1HitZone.Kind.Body);
        }

        private void AddHitZone(BoxCollider2D box, Boss1HitZone.Kind kind)
        {
            if (box == null) return;
            var zone = box.GetComponent<Boss1HitZone>();
            if (zone == null) zone = box.gameObject.AddComponent<Boss1HitZone>();
            zone.Init(this, kind);
        }

        /// <summary>Dọn băng đang rơi dở (khi chuyển giai đoạn hoặc chết dừng hết coroutine).</summary>
        private void ClearIcefall()
        {
            foreach (var go in activeIcefall) if (go != null) Destroy(go);
            activeIcefall.Clear();
        }

        private void Start()
        {
            if (showHealthBar) BossHealthBarUI.Create(this, healthBar);
        }

        private void Update()
        {
            UpdateFlash();
            if (busy || IsDead || stats == null || Time.time < readyAt) return;
            if (cycleAttacksWithoutPlayer)
            {
                IsEngaged = true;
                var attack = nextPreviewAttack switch
                {
                    0 => SlamRoutine(),
                    1 => SweepRoutine(),
                    _ => RoarRoutine(),
                };
                nextPreviewAttack = (nextPreviewAttack + 1) % 3;
                StartCoroutine(attack);
                return;
            }
            if (player == null) player = FindAnyObjectByType<PlayerHealth>();
            if (player == null || player.IsDead) return;
            if (Mathf.Abs(player.transform.position.x - transform.position.x) > stats.engageRange) return;

            IsEngaged = true;
            FacePlayer();
            switch (ChooseAttack())
            {
                case Attack.Sweep: StartCoroutine(SweepRoutine()); break;
                case Attack.Roar: StartCoroutine(RoarRoutine()); break;
                default: StartCoroutine(SlamRoutine()); break;
            }
            if (IsEngaged && !bossMusicStarted)
            {
                bossMusicStarted = true;
                GameAudioManager.Instance?.PlayBossMusic(BossTrack.IceGolem);
            }
        }

        // ---------- Chọn chiêu (Utility AI + chọn ngẫu nhiên có trọng số) ----------

        /// <summary>
        /// Chấm điểm từng chiêu theo khoảng cách, giai đoạn và số lần vừa lặp, rồi bốc ngẫu nhiên:
        /// xác suất mỗi chiêu = điểm / tổng điểm.
        /// </summary>
        private Attack ChooseAttack()
        {
            float dx = Mathf.Abs(player.transform.position.x - transform.position.x);
            attackScores[0] = Score(Attack.Slam, stats.slamScore, dx);
            attackScores[1] = Score(Attack.Sweep, stats.sweepScore, dx);
            attackScores[2] = Score(Attack.Roar, stats.roarScore, dx);

            float total = attackScores[0] + attackScores[1] + attackScores[2];
            Attack picked = Attack.Slam;
            if (total > 0f)
            {
                float r = Random.value * total;
                if (r < attackScores[0]) picked = Attack.Slam;
                else if (r < attackScores[0] + attackScores[1]) picked = Attack.Sweep;
                else picked = Attack.Roar;
            }

            if (logAttackScores)
                Debug.Log($"[Boss1] dx={dx:0.0} | Slam {attackScores[0]:0.0} · Sweep {attackScores[1]:0.0} · Roar {attackScores[2]:0.0} " +
                          $"(tổng {total:0.0}) → {picked}", this);

            repeatCount = picked == lastAttack ? repeatCount + 1 : 1;
            lastAttack = picked;
            return picked;
        }

        private float Score(Attack attack, Boss1AttackScore s, float dx)
        {
            if (s == null) return 0f;
            float score = s.baseScore + (phase2 ? s.phase2Bonus : 0f);
            if (dx < s.minRange || dx > s.maxRange) score *= s.outOfRangeFactor;
            if (attack == lastAttack)
            {
                if (repeatCount >= stats.maxRepeat) return 0f;
                score *= Mathf.Pow(stats.repeatPenalty, repeatCount);
            }
            return Mathf.Max(0f, score);
        }

        private void FacePlayer()
        {
            float dx = player.transform.position.x - transform.position.x;
            var s = transform.localScale;
            s.x = Mathf.Abs(s.x) * (dx > 0f ? -1f : 1f);
            transform.localScale = s;
        }

        // ---------- Chiêu ----------

        private IEnumerator SlamRoutine()
        {
            busy = true;
            currentAttackDamage = stats.slamDamage;
            playerHitThisAttack = false;

            yield return PlayState(StSlamWindup, stats.slamWindup);
            SetHitboxes(true);
            yield return PlayState(StSlam, stats.slamImpact);
            SetHitboxes(false);
            handsStuck = true;
            Shake(stats.slamShakeForce, stats.slamShakeDuration); // tay nện xuống sàn
            GameAudioManager.Instance?.PlayBoss1IceSlam(); //phát SFX đập đất băng

            if (phase2 && stats.phase2DoubleSlam)
            {
                // Giai đoạn 2: nện 2 lần. Lần 1 kẹt sàn ngắn, lần 2 lấy đà lâu hơn, đánh mạnh hơn, vùng đánh to hơn
                yield return PlayState(StSlamStuck, stats.phase2FirstSlamStuck);
                handsStuck = false;
                currentAttackDamage = stats.phase2SecondSlamDamage;
                playerHitThisAttack = false;
                float windupMul = Mathf.Max(1f, stats.phase2SecondWindupMultiplier);
                // Clip lấy đà phát chậm lại cho khớp thời gian dài hơn; hòa trộn dài hơn vì bắt đầu từ tư thế tay kẹt
                yield return PlayState(StSlamWindup, stats.slamWindup * windupMul, 1f / windupMul, 0.25f);
                ScaleAttackBoxes(stats.phase2SecondSlamHitboxScale);
                SetHitboxes(true);
                yield return PlayState(StSlam, stats.slamImpact);
                SetHitboxes(false);
                ScaleAttackBoxes(1f);
                handsStuck = true;
                Shake(stats.slamShakeForce * stats.phase2SecondSlamShakeMultiplier, stats.slamShakeDuration * 1.5f);
                GameAudioManager.Instance?.PlayBoss1IceSlam();
            }

            yield return PlayState(StSlamStuck, stats.slamStuck);
            handsStuck = false;
            yield return PlayState(StSlamRecover, stats.slamRecover);
            EndAttack();
        }

        private Vector2[] attackBoxBaseSizes;

        /// <summary>Phóng to/thu về các hitbox đòn (1 = cỡ gốc).</summary>
        private void ScaleAttackBoxes(float scale)
        {
            if (attackBoxBaseSizes == null || attackBoxBaseSizes.Length != attackBoxes.Count)
            {
                attackBoxBaseSizes = new Vector2[attackBoxes.Count];
                for (int i = 0; i < attackBoxes.Count; i++)
                    if (attackBoxes[i] != null) attackBoxBaseSizes[i] = attackBoxes[i].size;
            }
            for (int i = 0; i < attackBoxes.Count; i++)
                if (attackBoxes[i] != null) attackBoxes[i].size = attackBoxBaseSizes[i] * Mathf.Max(0.1f, scale);
        }

        private IEnumerator SweepRoutine()
        {
            busy = true;
            currentAttackDamage = stats.sweepDamage;
            playerHitThisAttack = false;

            yield return PlayState(StSweepWindup, stats.sweepWindup);
            SetHitboxes(true, frontHandOnly: true);
            // Giai đoạn 2: nắm đấm quét sát sàn làm gai băng trồi lên thành hàng chạy tới tường → phải nhảy qua
            if (phase2 && stats.phase2IceWave && iceWaveSprite != null) StartCoroutine(IceWaveRoutine());
            yield return PlayState(StSweep, stats.sweepActive);
            SetHitboxes(false);
            yield return PlayState(StSweepRecover, stats.sweepRecover);
            EndAttack();
        }

        /// <summary>
        /// Hàng gai băng: từng cụm trồi lên rồi thụt xuống nối nhau theo hướng boss nhìn, gặp tường thì dừng.
        /// Cả hàng chỉ gây sát thương một lần. Hitbox thấp hơn hình để nhảy thấp vẫn qua.
        /// </summary>
        private IEnumerator IceWaveRoutine()
        {
            float dir = -Mathf.Sign(transform.localScale.x); // boss mặc định nhìn sang trái (scale X dương)
            float floorY = transform.position.y;
            float spacing = stats.iceWaveSpacing > 0f ? stats.iceWaveSpacing : iceWaveSprite.bounds.size.x * 0.85f;
            float step = spacing / Mathf.Max(0.1f, stats.iceWaveSpeed);
            float x = transform.position.x + dir * stats.iceWaveStartOffset;
            var waveHit = new bool[1];
            var wallFilter = new ContactFilter2D { useTriggers = false };
            wallFilter.SetLayerMask(LayerMask.GetMask("Ground", "Default"));
            var wallHits = new Collider2D[1];
            Shake(stats.iceWaveShakeForce, 0.2f);

            for (int i = 0; i < stats.iceWaveSegments; i++)
            {
                if (IsDead) yield break;
                // Gặp tường (collider đặc ở giữa chiều cao gai) thì dừng hàng
                if (Physics2D.OverlapPoint(new Vector2(x, floorY + 0.5f), wallFilter, wallHits) > 0) yield break;
                StartCoroutine(IceWaveSegment(x, floorY, dir, waveHit));
                x += dir * spacing;
                yield return new WaitForSeconds(step / Speed);
            }
        }

        private IEnumerator IceWaveSegment(float x, float floorY, float dir, bool[] waveHit)
        {
            var go = new GameObject("Boss1_IceWave");
            go.transform.position = new Vector3(x, floorY, 0f);
            activeIcefall.Add(go);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = iceWaveSprite;
            sr.flipX = dir < 0f;
            sr.sortingOrder = 30;
            var box = go.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            float w = iceWaveSprite.bounds.size.x * 0.8f;
            box.size = new Vector2(w, stats.iceWaveHitHeight);
            box.offset = new Vector2(0f, stats.iceWaveHitHeight * 0.5f);
            box.enabled = false;

            float rise = Mathf.Max(0.01f, stats.iceWaveRise), hold = stats.iceWaveHold, sink = Mathf.Max(0.01f, stats.iceWaveSink);
            float total = rise + hold + sink;
            for (float t = 0f; t < total; t += Time.deltaTime)
            {
                if (IsDead) break;
                float k = t < rise ? t / rise : t < rise + hold ? 1f : 1f - (t - rise - hold) / sink;
                // Trồi lên hơi vọt quá rồi về, thụt xuống thì co lại
                float h = t < rise ? Mathf.Lerp(0f, 1.15f, k) : t < rise + 0.06f ? Mathf.Lerp(1.15f, 1f, (t - rise) / 0.06f) : k;
                go.transform.localScale = new Vector3(1f, Mathf.Max(0.001f, h), 1f);
                box.enabled = h > 0.5f;
                if (box.enabled && !waveHit[0] && TryHitPlayer(box, stats.iceWaveDamage)) waveHit[0] = true;
                yield return null;
            }
            activeIcefall.Remove(go);
            Destroy(go);
        }

        private IEnumerator RoarRoutine()
        {
            busy = true;
            Play(StRoar);
            float delay = stats.icefallStartDelay / Speed;
            yield return new WaitForSeconds(delay);
            Shake(stats.roarShakeForce, stats.roarShakeDuration); // gầm làm rung trần, băng bắt đầu rơi
            int count = phase2 ? stats.phase2IcefallCount : stats.icefallCount;
            float interval = phase2 ? stats.phase2IcefallInterval : stats.icefallInterval;
            for (int i = 0; i < count; i++)
            {
                if (IsDead) yield break;
                // Cột đầu rơi đúng chỗ người chơi, các cột sau lệch ngẫu nhiên quanh đó để phải chạy chứ không đứng yên né
                float spread = i == 0 ? 0f : Random.Range(-stats.icefallSpread, stats.icefallSpread);
                if (cycleAttacksWithoutPlayer)
                {
                    float previewX = transform.position.x - 2.5f * Mathf.Sign(transform.localScale.x);
                    StartCoroutine(IcefallRoutine(previewX + spread));
                }
                else if (player != null) StartCoroutine(IcefallRoutine(player.transform.position.x + spread));
                yield return new WaitForSeconds(interval / Speed);
            }
            float rest = stats.roarDuration / Speed - delay - count * interval / Speed;
            if (rest > 0f) yield return new WaitForSeconds(rest);
            EndAttack();
        }

        private IEnumerator IcefallRoutine(float x)
        {
            float floorY = transform.position.y;
            float topY = floorY + stats.ceilingHeight;
            var shadow = Instantiate(iceShadowPrefab, new Vector3(x, floorY + 0.03f, 0f), Quaternion.identity);
            var ice = Instantiate(fallingIcePrefab, new Vector3(x, topY, 0f), Quaternion.identity);
            activeIcefall.Add(shadow.gameObject);
            activeIcefall.Add(ice.gameObject);
            var iceBox = ice.GetComponent<BoxCollider2D>();
            Vector3 shadowScale = shadow.transform.localScale;
            float iceHalf = ice.bounds.extents.y;

            // Báo hiệu: bóng to dần trên sàn, băng rung ở trần
            float warn = Mathf.Max(0.4f, stats.icefallWarning);
            for (float t = 0f; t < warn; t += Time.deltaTime)
            {
                float k = t / warn;
                shadow.transform.localScale = new Vector3(shadowScale.x * Mathf.Lerp(0.4f, 1f, k), shadowScale.y, 1f);
                ice.transform.position = new Vector3(x + Mathf.Sin(Time.time * 50f) * 0.04f, topY, 0f);
                yield return null;
            }

            // Rơi
            bool hit = false;
            for (float t = 0f; t < stats.icefallFallTime; t += Time.deltaTime)
            {
                float k = t / stats.icefallFallTime;
                ice.transform.position = new Vector3(x, Mathf.Lerp(topY, floorY + iceHalf, k * k), 0f);
                if (!hit && iceBox != null) hit = TryHitPlayer(iceBox, stats.icefallDamage);
                yield return null;
            }
            if (!hit && iceBox != null) TryHitPlayer(iceBox, stats.icefallDamage);
            Shake(stats.icefallShakeForce, stats.icefallShakeDuration); // băng đập xuống sàn
            activeIcefall.Remove(ice.gameObject);
            activeIcefall.Remove(shadow.gameObject);
            Destroy(ice.gameObject, 0.1f);
            Destroy(shadow.gameObject, 0.1f);
        }

        private IEnumerator ArmorUpRoutine()
        {
            busy = true;
            SetHitboxes(false);
            handsStuck = false;
            Play(StArmorUp);
            // Khoác giáp luôn chạy tốc độ gốc (chưa áp nhanh hơn 20%), và chờ hết clip:
            // chỉnh độ dài clip AN_Boss1_ArmorUp là đủ, không phải sửa thêm Boss1Stats.
            if (animator != null) animator.speed = 1f;
            float total = Mathf.Max(stats.armorUpDuration, ClipLength(StArmorUp));
            float flashAt = stats.armorFlashTime;
            float appearAt = flashAt + stats.armorAppearDelay;

            yield return new WaitForSeconds(flashAt);
            ArmorFlash();
            yield return new WaitForSeconds(Mathf.Max(0f, appearAt - flashAt));
            armored = true;
            armorHitsLeft = Mathf.Max(1, stats.armorHits);
            StartCoroutine(ArmorAppearRoutine());
            yield return new WaitForSeconds(Mathf.Max(0f, total - appearAt));
            onPhase2?.Invoke();
            EndAttack();
        }

        private float ClipLength(string state)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return 0f;
            foreach (var c in animator.runtimeAnimatorController.animationClips)
                if (c != null && c.name == "AN_Boss1_" + state) return c.length;
            return 0f;
        }

        /// <summary>Lóe sáng: cả người trắng xóa + vầng sáng xanh băng to dần rồi tắt.</summary>
        private void ArmorFlash()
        {
            flashUntil = Time.time + 0.2f;
            if (flashSprite == null) return;
            var go = new GameObject("Boss1_ArmorFlash");
            go.transform.position = transform.position + Vector3.up * 3.5f;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = flashSprite;
            sr.sortingOrder = 20;
            StartCoroutine(FlashGlowRoutine(sr));
        }

        private IEnumerator FlashGlowRoutine(SpriteRenderer sr)
        {
            const float life = 0.35f;
            for (float t = 0f; t < life; t += Time.deltaTime)
            {
                float k = t / life;
                sr.transform.localScale = Vector3.one * Mathf.Lerp(2f, 7f, k);
                sr.transform.rotation = Quaternion.Euler(0f, 0f, 45f);
                sr.color = new Color(0.8f, 0.95f, 1f, 0.85f * (1f - k));
                yield return null;
            }
            Destroy(sr.gameObject);
        }

        private void SetArmorVisible(bool on)
        {
            if (armorPieces == null) return;
            foreach (var p in armorPieces) if (p != null) p.gameObject.SetActive(on);
        }

        /// <summary>Giáp xuất hiện: từng mảnh phồng từ nhỏ ra đủ cỡ, hơi quá cỡ rồi về.</summary>
        private IEnumerator ArmorAppearRoutine()
        {
            SetArmorVisible(true);
            int n = armorRestScales.Length;
            const float pop = 0.18f;
            for (float t = 0f; t < pop; t += Time.deltaTime)
            {
                float k = t / pop;
                float s = k < 0.7f ? Mathf.Lerp(0f, 1.15f, k / 0.7f) : Mathf.Lerp(1.15f, 1f, (k - 0.7f) / 0.3f);
                for (int i = 0; i < n; i++) if (armorPieces[i] != null) armorPieces[i].localScale = armorRestScales[i] * s;
                yield return null;
            }
            for (int i = 0; i < n; i++) if (armorPieces[i] != null) armorPieces[i].localScale = armorRestScales[i];
        }

        /// <summary>Giáp vỡ: các mảnh giáp tách ra, văng, xoay, mờ dần; boss nháy trắng.</summary>
        private IEnumerator ArmorBreakRoutine()
        {
            armored = false;
            flashUntil = Time.time + 0.2f;
            if (armorPieces == null) yield break;

            var shards = new List<SpriteRenderer>();
            foreach (var piece in armorPieces)
            {
                if (piece == null) continue;
                foreach (var r in piece.GetComponentsInChildren<SpriteRenderer>())
                {
                    var copy = Instantiate(r, r.transform.position, r.transform.rotation);
                    KeepBossSorting(copy);
                    copy.transform.localScale = r.transform.lossyScale;
                    foreach (Transform child in copy.transform) Destroy(child.gameObject);
                    shards.Add(copy);
                }
            }
            SetArmorVisible(false);

            var vel = new Vector2[shards.Count];
            for (int i = 0; i < shards.Count; i++)
            {
                float side = shards[i].transform.position.x < transform.position.x ? -1f : 1f;
                vel[i] = new Vector2(side * Random.Range(2f, 4f), Random.Range(3f, 6f));
            }
            const float life = 0.6f;
            for (float t = 0f; t < life; t += Time.deltaTime)
            {
                for (int i = 0; i < shards.Count; i++)
                {
                    vel[i].y -= 18f * Time.deltaTime;
                    shards[i].transform.position += (Vector3)(vel[i] * Time.deltaTime);
                    shards[i].transform.Rotate(0f, 0f, 400f * Time.deltaTime * Mathf.Sign(vel[i].x));
                    var c = shards[i].color; c.a = 1f - t / life; shards[i].color = c;
                }
                yield return null;
            }
            foreach (var s in shards) Destroy(s.gameObject);
        }

        private IEnumerator PlayState(string state, float duration, float animSpeedMul = 1f, float fadeOverride = -1f)
        {
            Play(state, fadeOverride);
            if (animator != null) animator.speed = Speed * animSpeedMul;
            float d = duration / Speed;
            for (float t = 0f; t < d; t += Time.deltaTime)
            {
                if (IsDead) yield break;
                yield return null;
            }
        }

        /// <summary>
        /// Phát state. Các đoạn nối tiếp trong một chiêu (clip sau bắt đầu đúng tư thế clip trước kết thúc) chuyển thẳng;
        /// còn lại hòa trộn ngắn để không giật: về Idle, vào chiêu mới, hoặc bị ngắt giữa chừng để khoác giáp.
        /// </summary>
        private void Play(string state, float fadeOverride = -1f)
        {
            if (animator == null) return;
            animator.speed = Speed;
            float fade = fadeOverride >= 0f ? fadeOverride : BlendTime(state);
            if (fade > 0f) animator.CrossFadeInFixedTime(state, fade, 0, 0f);
            else animator.Play(state, 0, 0f);
        }

        private static float BlendTime(string state)
        {
            switch (state)
            {
                case StIdle: return 0.2f;
                case StArmorUp: return 0.15f;
                case StSlamWindup:
                case StSweepWindup:
                case StRoar: return 0.08f;
                default: return 0f; // Slam, SlamStuck, SlamRecover, Sweep, SweepRecover: nối tiếp
            }
        }

        private void EndAttack()
        {
            SetHitboxes(false);
            handsStuck = false;
            busy = false;
            readyAt = Time.time + stats.restBetweenAttacks / Speed;
            if (!IsDead) Play(StIdle);
        }

        // ---------- Va chạm ----------

        private void FixedUpdate()
        {
            // Chạm thân: PlayerHealth tự chặn bằng i-frame nên không cần đếm lần trúng
            if (!IsDead && stats != null)
                foreach (var t in touchBoxes)
                    if (t != null && t.enabled && TryHitPlayer(t, stats.contactDamage)) break;

            if (playerHitThisAttack) return;
            for (int i = 0; i < attackBoxes.Count; i++)
            {
                var box = attackBoxes[i];
                if (box == null || !box.enabled) continue;
                if (TryHitPlayer(box, currentAttackDamage)) { playerHitThisAttack = true; return; }
            }
        }

        private bool TryHitPlayer(BoxCollider2D box, int damage)
        {
            if (player == null || player.IsDead) return false;
            var filter = new ContactFilter2D();
            filter.SetLayerMask(1 << player.gameObject.layer);
            filter.useTriggers = true;
            int count = box.Overlap(filter, contacts);
            for (int i = 0; i < count; i++)
            {
                if (contacts[i].GetComponentInParent<PlayerHealth>() != player) continue;
                Vector2 point = box.bounds.center;
                Vector2 dir = ((Vector2)player.transform.position - point).normalized;
                bool landed = player.TakeDamage(new DamageData(damage, DamageType.Normal, point, dir, source: gameObject));
                if (showDebug && landed) Debug.Log($"[Boss1] {box.name} trúng người chơi: -{damage} → còn {player.CurrentHp}/{player.MaxHp}", this);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Chém trúng collider không phải vùng chém (touchbox, nắm đấm): không gây sát thương.
        /// Sát thương thật đi qua Boss1HitZone → TakeZoneDamage.
        /// </summary>
        public bool TakeDamage(DamageData damageData) => false;

        public bool TakeZoneDamage(Boss1HitZone.Kind zone, DamageData damageData)
        {
            if (IsDead || damageData.Amount <= 0) return false;

            // Một nhát rìu trúng nhiều vùng cùng lúc (hai tay, tay + thân) chỉ tính một lần, theo vùng ưu tiên nhất
            // (tay cắm đất x2 thắng thân), không phụ thuộc thứ tự collider trả về.
            bool sameSwing = pendingHit && damageData.Source != null
                && damageData.Source == pendingHitSource && Time.frameCount == pendingHitFrame;
            if (sameSwing)
            {
                if (ZoneMultiplier(zone) > ZoneMultiplier(pendingHitZone))
                {
                    pendingHitZone = zone;
                    pendingHitData = damageData;
                }
                return pendingHitLanded;
            }

            ResolvePendingHit(); // nhát trước (nguồn/frame khác) chưa tính thì tính luôn
            pendingHit = true;
            pendingHitSource = damageData.Source;
            pendingHitFrame = Time.frameCount;
            pendingHitZone = zone;
            pendingHitData = damageData;
            // Có giáp thì chỉ rìu lửa trúng (ApplyZoneDamage), vùng nào cũng vậy nên biết trước được kết quả
            pendingHitLanded = !armored || damageData.DamageType == DamageType.Fire;

            // Không có nguồn thì không gộp được với vùng khác: tính ngay
            if (damageData.Source == null) ResolvePendingHit();
            return pendingHitLanded;
        }

        /// <summary>
        /// Trừ máu cho nhát rìu đang chờ (một lần, theo vùng ưu tiên nhất). Tự gọi ở LateUpdate cùng frame trúng đòn;
        /// test gọi thẳng để không phải chờ frame.
        /// </summary>
        public void ResolvePendingHit()
        {
            if (!pendingHit) return;
            pendingHit = false;
            pendingHitSource = null;
            if (!IsDead) ApplyZoneDamage(pendingHitZone, pendingHitData);
        }

        /// <summary>Hệ số sát thương theo vùng (chưa tính lửa): tay cắm đất là điểm yếu.</summary>
        private float ZoneMultiplier(Boss1HitZone.Kind zone) =>
            zone == Boss1HitZone.Kind.Hand && handsStuck && stats != null ? stats.stuckHandDamageMultiplier : 1f;

        private bool ApplyZoneDamage(Boss1HitZone.Kind zone, DamageData damageData)
        {
            bool fire = damageData.DamageType == DamageType.Fire;
            if (armored)
            {
                // SRS 6.2: có giáp thì chỉ rìu lửa phá được, đòn khác 0 sát thương.
                // Giáp có số lần đỡ chung, rìu lửa chém vào đâu cũng trừ. Hết lần đỡ thì vỡ hẳn,
                // phần còn lại của giai đoạn 2 đánh như giai đoạn 1.
                if (!fire)
                {
                    onArmorDeflect?.Invoke();
                    return false;
                }
                armorHitsLeft -= Mathf.Max(1, stats.fireArmorHits);
                Flash();
                if (armorHitsLeft <= 0) StartCoroutine(ArmorBreakRoutine());
                return true;
            }

            float mult = (fire ? stats.fireDamageMultiplier : 1f) * ZoneMultiplier(zone); // tay cắm đất: điểm yếu
            int amount = Mathf.Max(1, Mathf.RoundToInt(damageData.Amount * mult));
            CurrentHp = Mathf.Max(0, CurrentHp - amount);
            Flash();

            if (CurrentHp == 0) { Die(); return true; }
            if (!phase2 && CurrentHp <= MaxHp * stats.phase2Threshold)
            {
                phase2 = true;
                StopAllCoroutines();
                ClearIcefall();
                StartCoroutine(ArmorUpRoutine());
            }
            return true;
        }

        [ContextMenu("Test: Sang giai đoạn 2 (chỉ khi đang Play)")]
        private void DebugPhase2()
        {
            if (!Application.isPlaying || IsDead || phase2) return;
            CurrentHp = Mathf.FloorToInt(MaxHp * stats.phase2Threshold);
            phase2 = true;
            StopAllCoroutines();
            ClearIcefall();
            StartCoroutine(ArmorUpRoutine());
        }

        [ContextMenu("Test: Hạ boss ngay (chỉ khi đang Play)")]
        private void DebugKill()
        {
            if (!Application.isPlaying || IsDead) return;
            CurrentHp = 0;
            Die();
        }

        private void Die()
        {
            StopAllCoroutines();
            ClearIcefall();
            SetHurtAndTouch(false);
            SetHitboxes(false);
            handsStuck = false;
            busy = true;
            if (animator != null) { animator.speed = 1f; animator.Play(StDeath, 0, 0f); }
            StartCoroutine(CrumbleRoutine());
            bossMusicStarted = false;
            GameAudioManager.Instance?.StopBossMusic();
        }

        /// <summary>
        /// Sau khi sụp xuống: từng mảnh tách khỏi xương, văng ra, rơi và mờ dần.
        /// Viên đá vàng rơi xuống sàn và giữ lại (phần thưởng), rồi mới gọi onDefeated.
        /// </summary>
        private IEnumerator CrumbleRoutine()
        {
            yield return new WaitForSeconds(stats.crumbleDelay);
            if (animator != null) animator.enabled = false;

            float floorY = transform.position.y;
            var pieces = new System.Collections.Generic.List<SpriteRenderer>();
            foreach (var r in GetComponentsInChildren<SpriteRenderer>(false))
                if (goldStone == null || r.transform != goldStone) pieces.Add(r);

            int n = pieces.Count;
            var vel = new Vector2[n];
            var spin = new float[n];
            var startColor = new Color[n];
            Vector3 center = transform.position + Vector3.up * 2.5f;
            for (int i = 0; i < n; i++)
            {
                var t = pieces[i].transform;
                KeepBossSorting(pieces[i]);
                t.SetParent(null, true);
                Vector2 away = (Vector2)(t.position - center);
                float side = Mathf.Abs(away.x) > 0.05f ? Mathf.Sign(away.x) : (Random.value < 0.5f ? -1f : 1f);
                vel[i] = new Vector2(side * Random.Range(0.3f, 1f) * stats.crumbleSpread,
                                     Random.Range(0.2f, 1f) * stats.crumbleLift);
                spin[i] = Random.Range(-360f, 360f);
                startColor[i] = pieces[i].color;
            }

            Transform stone = null;
            float stoneVel = 0f;
            if (goldStone != null)
            {
                stone = goldStone;
                foreach (var sr in stone.GetComponentsInChildren<SpriteRenderer>()) KeepBossSorting(sr);
                stone.SetParent(null, true);
            }

            for (float time = 0f; time < stats.crumbleDuration; time += Time.deltaTime)
            {
                float dt = Time.deltaTime;
                float fade = 1f - Mathf.Clamp01((time - stats.crumbleDuration * 0.4f) / (stats.crumbleDuration * 0.6f));
                for (int i = 0; i < n; i++)
                {
                    if (pieces[i] == null) continue;
                    var t = pieces[i].transform;
                    vel[i].y -= stats.crumbleGravity * dt;
                    Vector3 p = t.position + (Vector3)(vel[i] * dt);
                    float rest = floorY + pieces[i].bounds.extents.y * 0.7f; // nằm trên sàn, không lún
                    if (p.y < rest) { p.y = rest; vel[i].y *= -0.25f; vel[i].x *= 0.6f; }
                    t.position = p;
                    t.Rotate(0f, 0f, spin[i] * dt);
                    var c = startColor[i];
                    c.a *= fade;
                    pieces[i].color = c;
                }
                if (stone != null && stone.position.y > floorY + 0.4f)
                {
                    stoneVel -= stats.crumbleGravity * dt;
                    stone.position += Vector3.up * (stoneVel * dt);
                    if (stone.position.y < floorY + 0.4f) stone.position = new Vector3(stone.position.x, floorY + 0.4f, 0f);
                }
                yield return null;
            }

            foreach (var r in pieces) if (r != null) Destroy(r.gameObject);
            GameProgress progress = GameProgress.Instance;
            if (progress != null && !string.IsNullOrWhiteSpace(bossId))
                progress.MarkBossDefeated(bossId);
            onDefeated?.Invoke();
        }

        private void SetHitboxes(bool on, bool frontHandOnly = false)
        {
            // Boss1RigBuilder gán hitbox tay gần camera ở phần tử đầu tiên (tay 0).
            for (int i = 0; i < attackBoxes.Count; i++)
            {
                var box = attackBoxes[i];
                if (box != null) box.enabled = on && (!frontHandOnly || attackBoxArm[i] == 0);
            }
        }

        private void SetHurtAndTouch(bool on)
        {
            foreach (var b in hurtBoxes) if (b != null) b.enabled = on;
            foreach (var b in bodyHurtBoxes) if (b != null) b.enabled = on;
            foreach (var b in touchBoxes) if (b != null) b.enabled = on;
        }

        // ---------- Debug ----------

        private static readonly Color GizmoAttack = new Color(1f, 0.2f, 0.2f, 0.35f);
        private static readonly Color GizmoTouch = new Color(1f, 0.6f, 0.1f, 0.25f);
        private static readonly Color GizmoHurt = new Color(0.2f, 1f, 0.3f, 0.35f);
        private static readonly Color GizmoWeak = new Color(1f, 1f, 0.1f, 0.5f);

        /// <summary>Đỏ = đòn đang gây sát thương, cam = chạm vào mất máu, xanh lá = chém được, vàng = tay kẹt (ăn thêm sát thương).</summary>
        private void OnDrawGizmos()
        {
            if (!showDebug) return;
            if (Application.isPlaying)
            {
                foreach (var b in bodyHurtBoxes) DrawBox(b, GizmoHurt);
                foreach (var b in touchBoxes) DrawBox(b, GizmoTouch);
                foreach (var b in hurtBoxes) DrawBox(b, handsStuck ? GizmoWeak : GizmoHurt);
                foreach (var b in attackBoxes) DrawBox(b, GizmoAttack);
            }
            else
            {
                DrawBox(bodyHurtbox, GizmoHurt);
                DrawBox(bodyTouchbox, GizmoTouch);
                if (handHurtboxes != null) foreach (var b in handHurtboxes) DrawBox(b, GizmoHurt);
                if (attackHitboxes != null) foreach (var b in attackHitboxes) DrawBox(b, GizmoAttack);
            }
        }

        private static void DrawBox(BoxCollider2D box, Color color)
        {
            if (box == null || !box.enabled || !box.gameObject.activeInHierarchy) return;
            Gizmos.matrix = box.transform.localToWorldMatrix;
            Gizmos.color = color;
            Gizmos.DrawCube(box.offset, box.size);
            Gizmos.color = new Color(color.r, color.g, color.b, 1f);
            Gizmos.DrawWireCube(box.offset, box.size);
            Gizmos.matrix = Matrix4x4.identity;
        }

        private void OnGUI()
        {
            if (!showDebug) return;
            string p = player != null ? $"{player.CurrentHp}/{player.MaxHp}" : "không thấy";
            string armor = armored ? $" | Giáp {armorHitsLeft}/{stats.armorHits} (chỉ rìu lửa)" : "";
            GUI.Label(new Rect(10, 10, 600, 22), $"Boss {CurrentHp}/{MaxHp}{(phase2 ? " · GĐ2" : "")}{armor}");
            GUI.Label(new Rect(10, 30, 600, 22), $"Người chơi {p} | Chiêu trước: {lastAttack}");
        }

        // ---------- Rung màn hình & thứ tự vẽ ----------

        private void EnsureImpulseSource()
        {
            if (impulseSource == null) impulseSource = GetComponent<CinemachineImpulseSource>();
            if (impulseSource != null) return;
            impulseSource = gameObject.AddComponent<CinemachineImpulseSource>();
            // AddComponent lúc chạy không gọi Reset(), nên đặt tay giống mặc định của Cinemachine
            impulseSource.ImpulseDefinition = new CinemachineImpulseDefinition
            {
                ImpulseChannel = 1,
                ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump,
                CustomImpulseShape = new AnimationCurve(),
                ImpulseDuration = 0.2f,
                ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform,
                DissipationDistance = 100f,
                DissipationRate = 0.25f,
                PropagationSpeed = 343f
            };
            impulseSource.DefaultVelocity = Vector3.down;
        }

        private void Shake(float force, float duration)
        {
            if (force <= 0f) return;
            if (HasCinemachineCamera())
            {
                if (impulseSource == null) return;
                impulseSource.ImpulseDefinition.ImpulseDuration = Mathf.Max(0.05f, duration);
                impulseSource.GenerateImpulseWithForce(force);
                return;
            }
            // Scene không có Cinemachine (vd. Sandbox chỉ có Main Camera thường): tự rung Main Camera
            float amp = force * stats.fallbackShakeAmplitude;
            if (Time.time >= fallbackShakeEnd || amp >= fallbackShakeAmp)
            {
                fallbackShakeAmp = amp;
                fallbackShakeDuration = Mathf.Max(0.05f, duration);
                fallbackShakeEnd = Time.time + fallbackShakeDuration;
            }
        }

        private int cinemachineCheckedFrame = -1;
        private bool cinemachineFound;
        private float fallbackShakeAmp, fallbackShakeDuration, fallbackShakeEnd;
        private Vector3 fallbackShakeOffset;
        private Transform fallbackShakeCamera;

        private bool HasCinemachineCamera()
        {
            if (cinemachineCheckedFrame < 0 || Time.frameCount - cinemachineCheckedFrame > 120)
            {
                cinemachineFound = FindAnyObjectByType<CinemachineBrain>() != null;
                cinemachineCheckedFrame = Time.frameCount;
            }
            return cinemachineFound;
        }

        /// <summary>Rung dự phòng: dời Main Camera lệch ngẫu nhiên, giảm dần về 0, mỗi khung trả lại vị trí cũ trước.</summary>
        private void LateUpdate()
        {
            ResolvePendingHit(); // sau khi mọi vùng của nhát rìu trong frame này đã báo trúng

            if (fallbackShakeCamera != null) fallbackShakeCamera.localPosition -= fallbackShakeOffset;
            fallbackShakeOffset = Vector3.zero;
            if (Time.time >= fallbackShakeEnd) return;
            if (fallbackShakeCamera == null) fallbackShakeCamera = Camera.main != null ? Camera.main.transform : null;
            if (fallbackShakeCamera == null) return;
            float k = (fallbackShakeEnd - Time.time) / fallbackShakeDuration; // 1 → 0
            fallbackShakeOffset = (Vector3)(Random.insideUnitCircle * fallbackShakeAmp * k);
            fallbackShakeCamera.localPosition += fallbackShakeOffset;
        }

        /// <summary>
        /// Boss vẽ theo SortingGroup ở gốc (sau người chơi). Mảnh tách khỏi boss (tan rã, giáp vỡ, đá vàng)
        /// thì ra khỏi nhóm, nên gán thẳng thứ tự của nhóm để không nhảy lên đè người chơi.
        /// </summary>
        private void KeepBossSorting(SpriteRenderer sr)
        {
            if (sr == null || sortingGroup == null) return;
            sr.sortingLayerID = sortingGroup.sortingLayerID;
            sr.sortingOrder = sortingGroup.sortingOrder;
        }

        private void Flash() => flashUntil = Time.time + (stats != null ? stats.hitFlashDuration : 0.18f);

        private void UpdateFlash()
        {
            bool on = Time.time < flashUntil;
            for (int i = 0; i < flashRenderers.Length; i++)
                if (flashRenderers[i] != null) flashRenderers[i].color = on ? Color.white : flashBaseColors[i];
        }

        private void OnDisable()
        {
            pendingHit = false; // tắt boss giữa frame: bỏ nhát đang chờ
            StopAllCoroutines();
            ClearIcefall();
            busy = false;
            SetHitboxes(false);
            handsStuck = false;
        }

        private void OnDestroy()
        {
            if (bossMusicStarted)
            {
                GameAudioManager.Instance?.StopBossMusic();
            }
        }
    }
}
