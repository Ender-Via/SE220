using System;
using System.Collections.Generic;
using UnityEngine;
using Woodcutter.Core;

namespace Woodcutter.Bosses
{
    // Drive the existing joints after the Animator has evaluated the resting pose.
    [DefaultExecutionOrder(100), RequireComponent(typeof(Animator))]
    public sealed class Boss2Struggle : MonoBehaviour, IDamageable
    {
        [Serializable] sealed class Motion { public Pose[] frames = null; }
        [Serializable] sealed class Pose
        {
            public float[] angles = null;
            public int[] heads = null, light = null, shift = null;
            public int bob = 0, core = 0, spark = 0, cx = 0, cy = 0;
            public float slam = 0;
        }

        [SerializeField] TextAsset motion = null;
        [SerializeField] Sprite[] sprites = null;
        [SerializeField, Min(1)] int attacksPerStruggle = 3;
        [SerializeField, Min(1)] int phaseHealth = 20;
        [Tooltip("Thời gian lõi mở trong lúc giằng co. Animation gốc là 2 s; phần dư lặp lại đoạn hai tay giằng co.")]
        [SerializeField, Min(2)] float coreOpenSeconds = 4;
        public int Health { get; private set; }
        public bool IsStruggling { get; private set; }
        public bool CoreOpen => IsStruggling && hitbox.enabled && Health > 0;
        public event Action<int> HealthChanged;
        public event Action PhaseCleared;

        const float Ppu = 32f;
        const int Fps = 30, Open = 90, Close = Open + 2 * Fps;
        // Khung 114 và 144 gần như trùng tư thế, nên đoạn này lặp liền mạch để kéo dài lúc lõi mở.
        const int LoopStart = 114, LoopLength = 30, LoopEnd = LoopStart + LoopLength;

        int ExtraFrames => Mathf.Max(0, Mathf.RoundToInt((coreOpenSeconds - 2f) * Fps / LoopLength)) * LoopLength;

        int PoseFrame(int raw, int extra)
        {
            if (raw < LoopEnd) return raw;
            if (raw < LoopEnd + extra) return LoopStart + (raw - LoopEnd) % LoopLength;
            return raw - extra;
        }
        static readonly string[] Paths = {
            "Chest/Warrior", "Chest/Hunter", "Chest/Elder",
            "Chest/LUpper", "Chest/LUpper/LForearm", "Chest/LUpper/LForearm/LHand",
            "Chest/RUpper", "Chest/RUpper/RForearm", "Chest/RUpper/RForearm/RHand",
            "Chest/Slam", "Root"
        };
        readonly SpriteRenderer[] parts = new SpriteRenderer[Paths.Length];
        // Only the rig. The exposed core and clash sparks stay readable during the flash.
        internal SpriteRenderer[] BodyRenderers()
        {
            var body = new SpriteRenderer[parts.Length + 2];
            parts.CopyTo(body, 0);
            body[parts.Length] = chest.GetComponent<SpriteRenderer>();
            body[parts.Length + 1] = chest.parent.GetComponent<SpriteRenderer>();
            return body;
        }
        readonly Sprite[] idle = new Sprite[Paths.Length];
        readonly int[] orders = new int[Paths.Length];
        readonly Vector3[] positions = new Vector3[Paths.Length];
        readonly Quaternion[] rotations = new Quaternion[Paths.Length];
        readonly List<AnimatorClipInfo> clips = new List<AnimatorClipInfo>(2);
        Pose[] poses;
        Animator animator;
        Transform chest;
        Vector3 chestPosition;
        SpriteRenderer core, sparks;
        CircleCollider2D hitbox;
        float elapsed, speed, previousTime;
        int completed;
        bool attacking, queued;
        // Có Boss2Battle điều khiển: chỉ giằng co khi được gọi QueueStruggle, không tự đếm chiêu.
        bool drivenByBattle;

        void Awake()
        {
            animator = GetComponent<Animator>();
            Health = phaseHealth;
            var anchor = transform.Find("Base");
            chest = anchor.Find("Chest");
            chestPosition = chest.localPosition;
            poses = JsonUtility.FromJson<Motion>(motion.text).frames;
            for (int i = 0; i < parts.Length; i++)
            {
                var joint = anchor.Find(Paths[i]);
                parts[i] = joint.GetComponent<SpriteRenderer>();
                idle[i] = parts[i].sprite;
                orders[i] = parts[i].sortingOrder;
                positions[i] = joint.localPosition;
                rotations[i] = joint.localRotation;
            }
            core = Overlay("Exposed core", 26);
            core.transform.localPosition = new Vector3(1, 23, 0) / Ppu;
            sparks = Overlay("Clash sparks", 49);
            hitbox = core.gameObject.AddComponent<CircleCollider2D>();
            hitbox.radius = .72f;
            hitbox.isTrigger = true;
            hitbox.enabled = false;
        }

        SpriteRenderer Overlay(string label, int order)
        {
            var sr = new GameObject(label).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(chest, false);
            sr.sortingLayerID = parts[0].sortingLayerID;
            sr.sortingOrder = order;
            sr.sharedMaterial = parts[0].sharedMaterial;
            return sr;
        }

        /// <summary>Gọi trước Start từ Boss2Battle để lấy máu và thời gian lõi mở từ Boss2Stats.</summary>
        public void Configure(int health, float coreOpen)
        {
            phaseHealth = Mathf.Max(1, health);
            Health = phaseHealth;
            coreOpenSeconds = Mathf.Max(2f, coreOpen);
            drivenByBattle = true;
        }

        [ContextMenu("Queue struggle in Play Mode")]
        public void QueueStruggle()
        {
            if (Application.isPlaying && !IsStruggling && Health > 0) queued = true;
        }

        void LateUpdate()
        {
            if (!IsStruggling)
            {
                if (!animator.isActiveAndEnabled || Health <= 0) return;
                var state = animator.GetCurrentAnimatorStateInfo(0);
                animator.GetCurrentAnimatorClipInfo(0, clips);
                bool preview = clips.Count > 0 && clips[0].clip.name == "Boss2_RainShowcase";
                bool wrapped = preview && Mathf.Floor(state.normalizedTime) > Mathf.Floor(previousTime);
                previousTime = state.normalizedTime;
                if (!state.IsName("Idle") || animator.IsInTransition(0))
                {
                    if (state.IsName("Slam") || state.IsName("Throw") || state.IsName("FireRain")) attacking = true;
                    return;
                }
                if (attacking) { attacking = false; completed++; }
                if (preview ? !wrapped : !queued && (drivenByBattle || completed < attacksPerStruggle)) return;
                queued = false;
                completed = 0;
                IsStruggling = true;
                elapsed = 0;
                speed = animator.speed;
                animator.speed = 0;
            }
            int raw = Mathf.FloorToInt(elapsed * Fps + .0001f);
            int extra = ExtraFrames;
            int frame = PoseFrame(raw, extra);
            elapsed += Time.deltaTime;
            if (raw - extra >= poses.Length - 1) { Finish(); return; }
            // Animator can write Idle even at zero speed. Reapply the current pose
            // every render frame, including hit-stop and frames between 30 Hz samples.
            var pose = poses[frame];
            chest.localPosition = chestPosition - Vector3.up * (pose.bob / Ppu);
            for (int i = 0; i < parts.Length; i++)
            {
                var sr = parts[i];
                int level = pose.light[i];
                sr.sprite = level == 0 ? idle[i] : sprites[8 * i + level - 1];
                if (i < 3) sr.transform.localPosition = positions[i] - Vector3.up * (pose.heads[i] / Ppu);
                if (i >= 3 && i <= 8)
                {
                    // The attacking arm passes over the growing crack. Both hands cover the forearms.
                    sr.sortingOrder = i == 5 ? 34 : i == 8 ? 35 : 25 + i;
                    if (i == 3 || i == 6)
                        sr.transform.localPosition = positions[i] + Vector3.right * (pose.shift[i == 3 ? 0 : 1] / Ppu);
                    sr.transform.localRotation = Quaternion.Euler(0, 0, -pose.angles[i - 3]);
                }
            }
            parts[9].transform.localRotation = Quaternion.Euler(0, 0, -pose.slam);
            core.sprite = pose.core == 0 ? null : sprites[88 + pose.core - 1];
            sparks.sprite = pose.spark == 0 ? null : sprites[104 + pose.spark - 1];
            sparks.transform.localPosition = new Vector3(pose.cx - 224, 191 - pose.cy, 0) / Ppu;
            hitbox.enabled = raw >= Open && raw < Close + extra && Health > 0;
        }

        public bool TakeDamage(DamageData hit)
        {
            if (!CoreOpen || hit.Amount <= 0) return false;
            Health = Mathf.Max(0, Health - hit.Amount);
            HealthChanged?.Invoke(Health);
            if (Health == 0)
            {
                Finish();
                PhaseCleared?.Invoke();
            }
            return true;
        }

        /// <summary>Phòng tập: hạ luôn giai đoạn 1.</summary>
        public void SkipPhase()
        {
            if (Health <= 0) return;
            Finish();
            Health = 0;
            HealthChanged?.Invoke(0);
            PhaseCleared?.Invoke();
        }

        void OnDisable() => Finish();

        void Finish()
        {
            if (!IsStruggling) return;
            IsStruggling = false;
            hitbox.enabled = false;
            core.sprite = sparks.sprite = null;
            chest.localPosition = chestPosition;
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i].sprite = idle[i];
                parts[i].sortingOrder = orders[i];
                parts[i].transform.localPosition = positions[i];
                parts[i].transform.localRotation = rotations[i];
            }
            animator.speed = speed;
        }
    }
}


