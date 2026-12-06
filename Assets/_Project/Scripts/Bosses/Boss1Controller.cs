using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using Woodcutter.Core;
using Woodcutter.Data;
using Woodcutter.Player;

namespace Woodcutter.Bosses
{
    /// <summary>
    /// Boss 1 – Người gác vách băng (SRS 6.2), bản khối.
    /// Tư thế do Animator (AC_Boss1_IceWarden) phát; script chỉ chọn chiêu, bật/tắt hitbox theo thời gian
    /// và tạo mưa băng. Boss mặc định quay mặt sang trái (scale X dương), quay phải bằng scale X âm.
    /// Chỉ nhận sát thương qua HandHurtbox khi tay kẹt trên sàn sau cú đập.
    /// </summary>
    public sealed class Boss1Controller : MonoBehaviour, IDamageable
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

        [Header("Hitbox (gắn ở cổ tay)")]
        [SerializeField] private BoxCollider2D[] attackHitboxes;
        [SerializeField] private BoxCollider2D[] handHurtboxes;

        [Header("Hình")]
        [Tooltip("Các mảnh nháy trắng khi bị chém")]
        [SerializeField] private SpriteRenderer[] flashRenderers;
        [Tooltip("Các mảnh giáp băng (thân, đầu, chân...), ẩn lúc đầu, hiện ở giai đoạn 2. Mảnh gắn vào xương nào thì chạy theo xương đó")]
        [SerializeField] private Transform[] armorPieces;
        [Tooltip("Viên đá vàng: khi chết rơi xuống sàn và giữ lại, không tan")]
        [SerializeField] private Transform goldStone;
        [Tooltip("Vùng bị chém ở thân, chỉ bật khi đang có giáp")]
        [SerializeField] private BoxCollider2D bodyHurtbox;
        [Tooltip("Hình dùng cho vầng lóe sáng khi khoác giáp")]
        [SerializeField] private Sprite flashSprite;

        [Header("Mưa băng")]
        [SerializeField] private SpriteRenderer iceShadowPrefab;
        [SerializeField] private SpriteRenderer fallingIcePrefab;

        [Header("Sự kiện")]
        public UnityEvent onPhase2;
        public UnityEvent onDefeated;

        private readonly Collider2D[] contacts = new Collider2D[8];
        private Color[] flashBaseColors;
        private PlayerHealth player;
        private int currentAttackDamage;
        private bool playerHitThisAttack;
        private bool busy;
        private bool nextIsSweep;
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

        private float Speed => phase2 && stats != null ? stats.phase2SpeedMultiplier : 1f;

        private void Awake()
        {
            if (animator == null) animator = GetComponent<Animator>();
            if (!cycleAttacksWithoutPlayer) player = FindAnyObjectByType<PlayerHealth>();
            CurrentHp = MaxHp;
            flashBaseColors = new Color[flashRenderers.Length];
            for (int i = 0; i < flashRenderers.Length; i++)
                if (flashRenderers[i] != null) flashBaseColors[i] = flashRenderers[i].color;
            armorRestScales = new Vector3[armorPieces != null ? armorPieces.Length : 0];
            for (int i = 0; i < armorRestScales.Length; i++)
                if (armorPieces[i] != null) armorRestScales[i] = armorPieces[i].localScale;
            SetArmorVisible(false);
            if (bodyHurtbox != null) bodyHurtbox.enabled = false;
            SetHitboxes(false);
            SetHurtboxes(false);
        }

        /// <summary>Dọn băng đang rơi dở (khi chuyển giai đoạn hoặc chết dừng hết coroutine).</summary>
        private void ClearIcefall()
        {
            foreach (var go in activeIcefall) if (go != null) Destroy(go);
            activeIcefall.Clear();
        }

        private void Update()
        {
            UpdateFlash();
            if (busy || IsDead || stats == null || Time.time < readyAt) return;
            if (cycleAttacksWithoutPlayer)
            {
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

            FacePlayer();
            if (Random.value < stats.roarChance) StartCoroutine(RoarRoutine());
            else if (nextIsSweep) StartCoroutine(SweepRoutine());
            else StartCoroutine(SlamRoutine());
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
            nextIsSweep = true;
            currentAttackDamage = stats.slamDamage;
            playerHitThisAttack = false;

            yield return PlayState(StSlamWindup, stats.slamWindup);
            SetHitboxes(true);
            yield return PlayState(StSlam, stats.slamImpact);
            SetHitboxes(false);
            SetHurtboxes(true);
            yield return PlayState(StSlamStuck, stats.slamStuck);
            SetHurtboxes(false);
            yield return PlayState(StSlamRecover, stats.slamRecover);
            EndAttack();
        }

        private IEnumerator SweepRoutine()
        {
            busy = true;
            nextIsSweep = false;
            currentAttackDamage = stats.sweepDamage;
            playerHitThisAttack = false;

            yield return PlayState(StSweepWindup, stats.sweepWindup);
            SetHitboxes(true, frontHandOnly: true);
            yield return PlayState(StSweep, stats.sweepActive);
            SetHitboxes(false);
            yield return PlayState(StSweepRecover, stats.sweepRecover);
            EndAttack();
        }

        private IEnumerator RoarRoutine()
        {
            busy = true;
            Play(StRoar);
            float delay = stats.icefallStartDelay / Speed;
            yield return new WaitForSeconds(delay);
            for (int i = 0; i < stats.icefallCount; i++)
            {
                if (IsDead) yield break;
                if (cycleAttacksWithoutPlayer)
                {
                    float previewX = transform.position.x - 2.5f * Mathf.Sign(transform.localScale.x);
                    StartCoroutine(IcefallRoutine(previewX));
                }
                else if (player != null) StartCoroutine(IcefallRoutine(player.transform.position.x));
                yield return new WaitForSeconds(stats.icefallInterval / Speed);
            }
            float rest = stats.roarDuration / Speed - delay - stats.icefallCount * stats.icefallInterval / Speed;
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
            activeIcefall.Remove(ice.gameObject);
            activeIcefall.Remove(shadow.gameObject);
            Destroy(ice.gameObject, 0.1f);
            Destroy(shadow.gameObject, 0.1f);
        }

        private IEnumerator ArmorUpRoutine()
        {
            busy = true;
            SetHitboxes(false);
            SetHurtboxes(false);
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
            if (bodyHurtbox != null) bodyHurtbox.enabled = true;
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
            if (bodyHurtbox != null) bodyHurtbox.enabled = false;
            flashUntil = Time.time + 0.2f;
            if (armorPieces == null) yield break;

            var shards = new List<SpriteRenderer>();
            foreach (var piece in armorPieces)
            {
                if (piece == null) continue;
                foreach (var r in piece.GetComponentsInChildren<SpriteRenderer>())
                {
                    var copy = Instantiate(r, r.transform.position, r.transform.rotation);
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

        private IEnumerator PlayState(string state, float duration)
        {
            Play(state);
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
        private void Play(string state)
        {
            if (animator == null) return;
            animator.speed = Speed;
            float fade = BlendTime(state);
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
            SetHurtboxes(false);
            busy = false;
            readyAt = Time.time + stats.restBetweenAttacks / Speed;
            if (!IsDead) Play(StIdle);
        }

        // ---------- Va chạm ----------

        private void FixedUpdate()
        {
            if (playerHitThisAttack || attackHitboxes == null) return;
            for (int i = 0; i < attackHitboxes.Length; i++)
            {
                var box = attackHitboxes[i];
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
                player.TakeDamage(new DamageData(damage, DamageType.Normal, point, dir, source: gameObject));
                return true;
            }
            return false;
        }

        public bool TakeDamage(DamageData damageData)
        {
            if (IsDead || damageData.Amount <= 0 || !HurtboxOpen()) return false;

            int amount = damageData.Amount;
            if (armored)
            {
                // Quyết định nhóm: giáp có số lần đỡ chung, đánh vào đâu cũng trừ, không trừ máu.
                // Rìu lửa trừ nhiều lần đỡ hơn. Hết lần đỡ thì vỡ hẳn, phần còn lại của giai đoạn 2 đánh bình thường.
                armorHitsLeft -= damageData.DamageType == DamageType.Fire ? stats.fireArmorHits : 1;
                Flash();
                if (armorHitsLeft <= 0) StartCoroutine(ArmorBreakRoutine());
                return true;
            }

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

        private bool HurtboxOpen()
        {
            if (armored) return true; // đang có giáp: đánh vào đâu cũng được
            for (int i = 0; i < handHurtboxes.Length; i++)
                if (handHurtboxes[i] != null && handHurtboxes[i].enabled) return true;
            return false;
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
            SetHitboxes(false);
            SetHurtboxes(false);
            busy = true;
            if (animator != null) { animator.speed = 1f; animator.Play(StDeath, 0, 0f); }
            StartCoroutine(CrumbleRoutine());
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
            onDefeated?.Invoke();
        }

        private void SetHitboxes(bool on, bool frontHandOnly = false)
        {
            if (attackHitboxes == null) return;
            // Boss1RigBuilder gán hitbox tay gần camera ở phần tử đầu tiên.
            for (int i = 0; i < attackHitboxes.Length; i++)
            {
                var box = attackHitboxes[i];
                if (box != null) box.enabled = on && (!frontHandOnly || i == 0);
            }
        }

        private void SetHurtboxes(bool on)
        {
            if (handHurtboxes == null) return;
            foreach (var b in handHurtboxes) if (b != null) b.enabled = on;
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
            StopAllCoroutines();
            ClearIcefall();
            busy = false;
            SetHitboxes(false);
            SetHurtboxes(false);
        }
    }
}
