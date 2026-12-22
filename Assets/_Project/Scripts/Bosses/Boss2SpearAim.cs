using System.Collections.Generic;
using UnityEngine;
using Woodcutter.Player;

namespace Woodcutter.Bosses
{
    [RequireComponent(typeof(Animator))]
    public sealed partial class Boss2SpearAim : MonoBehaviour
    {
        [SerializeField] Transform target;
        [SerializeField] Transform upper, forearm, hand;
        [SerializeField] SpriteRenderer spear;
        [SerializeField] AnimationClip attack, preview, showcase, rigLoop;

        const int Lock = 91, Release = 97;
        const float StrikeFrames = 2f;
        static readonly Vector3 Grip = new Vector3(-1, 24, 0) / 32f;
        readonly List<AnimatorClipInfo> clips = new List<AnimatorClipInfo>(2);
        Animator animator;
        SpriteRenderer glint;
        Texture2D pixels;
        Vector3 lockedPoint;
        public Vector3 LockedTarget => lockedPoint;
        public Vector3 CastOrigin { get; private set; }
        float lastFrame = -1;
        float tipReach;
        bool locked;
        public float? FloorY { get; set; }
        public Vector3 ImpactPoint { get; private set; }
        [SerializeField, Min(.1f)] float warningSeconds = .45f;
        float lockTime;
        float pauseLeft, savedSpeed, pinTime;
        SpriteRenderer pinned;
        Sprite castSprite;
        bool planted;

        void UpdatePin()
        {
            if (!pinned || !pinned.enabled) return;
            pinTime -= Time.deltaTime;
            pinned.color = new Color(1, 1, 1, Mathf.Clamp01(pinTime / .45f));
            if (pinTime <= 0) pinned.enabled = false;
        }

        void Plant(Vector3 point, Vector3 axis, float angle)
        {
            if (!pinned)
            {
                pinned = new GameObject("Embedded spear").AddComponent<SpriteRenderer>();
                pinned.transform.SetParent(transform, false);
                pinned.sortingLayerID = spear.sortingLayerID;
                pinned.sortingOrder = spear.sortingOrder;
                pinned.sharedMaterial = spear.sharedMaterial;
            }
            pinned.sprite = castSprite;
            pinned.flipX = spear.flipX;
            pinned.transform.localRotation = Turn(angle);
            pinned.transform.localPosition = point - axis * (tipReach - .12f);
            pinned.color = Color.white;
            pinned.enabled = planted = true;
            pinTime = 1.45f;
        }
        Collider2D body;
        SpriteRenderer targetSprite;
        float nextSearch;
        Transform cachedTarget;

        public Transform Target { get => target; set => target = value; }

        void Awake() => animator = GetComponent<Animator>();

        void LateUpdate()
        {
            UpdatePin();
            animator.GetCurrentAnimatorClipInfo(0, clips);
            var clip = clips.Count > 0 ? clips[0].clip : null;
            if (!clip || (clip != attack && clip != preview && clip != showcase && clip != rigLoop))
            {
                ResetAim();
                return;
            }
            var state = animator.GetCurrentAnimatorStateInfo(0);
            float time = state.loop ? Mathf.Repeat(state.normalizedTime, 1) : state.normalizedTime;
            float frame = (time * clip.length - (clip == preview ? 12 : clip == attack ? 0 : 8)) * 30;
            if (frame < 0 || frame >= 138) { ResetAim(); return; }

            if (!target && !locked && Time.time >= nextSearch)
            {
                nextSearch = Time.time + .5f;
                var player = FindAnyObjectByType<CharacterContext>();
                if (player) target = player.transform;
            }
            if (target != cachedTarget)
            {
                cachedTarget = target;
                targetSprite = target ? target.GetComponent<SpriteRenderer>() : null;
                body = target ? target.GetComponent<Collider2D>() : null;
            }
            if (!target && !locked) { ResetAim(); return; }
            var aimPoint = body && body.enabled ? body.bounds.center : targetSprite && targetSprite.sprite ? targetSprite.bounds.center : target ? target.position : lockedPoint;
            if (twin && UpdateTwin(frame, aimPoint)) return;
            ApplyPose(frame, aimPoint);
        }

        void OnDisable() => ResetAim();

        void ResetAim()
        {
            if (lastFrame >= 0) RestoreArms();
            EndTwin();
            if (pauseLeft > 0 && animator) animator.speed = savedSpeed;
            pauseLeft = 0;
            planted = false;
            started = -1;
            selected = initialLeft = false;
            locked = false;
            lastFrame = -1;
            if (glint) glint.enabled = false;
        }

        static Quaternion Turn(float degrees) => Quaternion.AngleAxis(degrees, Vector3.forward);
        static float Smooth(float t) => Mathf.SmoothStep(0, 1, t);

        // Called after Animator has sampled the rig. The clip still controls the fingers and VFX.
        void ApplyPose(float frame, Vector3 point)
        {
            if (frame < lastFrame) ResetAim();
            lastFrame = frame;
            if (!locked)
            {
                lockedPoint = point;
                locked = frame >= Lock;
                if (locked) lockTime = Time.time;
                if (locked && FloorY.HasValue && frame < Release)
                {
                    savedSpeed = animator.speed;
                    animator.speed = 0;
                    pauseLeft = warningSeconds;
                }
            }
            else if (pauseLeft > 0)
            {
                pauseLeft -= Time.deltaTime;
                if (pauseLeft <= 0) animator.speed = savedSpeed;
            }
            var local = transform.InverseTransformPoint(lockedPoint);
            local.z = 0;
            // Signed angle from the downward axis at shoulder height. Opposite thresholds
            // keep a player near the centre from repeatedly swapping the spear.
            float targetAngle = Mathf.Atan2(local.x, Mathf.Max(.5f, 5.8f - local.y)) * Mathf.Rad2Deg;
            if (!selected && frame >= 5)
            {
                selected = true;
                initialLeft = targetAngle > switchAngle;
            }
            if (started >= 0 && frame - started >= TransferDuration)
            {
                initialLeft = !initialLeft;
                started = -1;
            }
            if (selected && started < 0 && frame >= 23 && frame <= Lock - TransferDuration - 2 &&
                (twin ? !twinPassed : initialLeft ? targetAngle < -switchAngle : targetAngle > switchAngle))
            {
                started = frame;
                twinPassed = true;
            }
            float tick = started < 0 ? -1 : (frame - started) * TransferFrames / TransferDuration;
            bool receiver = tick >= 6.5f;
            bool left = initialLeft != receiver;
            float rise = tick < 0 ? 0 : Smooth(tick / 9);
            float rest = tick < 0 ? 1 : 1 - Smooth((tick - 4) / 10);
            float leftLift = initialLeft ? rest : rise;
            float rightLift = initialLeft ? rise : rest;
            bool senderGrip = tick < 4;
            bool receiverGrip = tick >= 9;
            float f = Mathf.Floor(frame + .001f);
            float drive = Smooth((f - Lock) / 6);
            float charge = Smooth((frame - 60) / 24) * (1 - drive);
            forearm.localRotation *= Turn(-10 * charge);
            float wrist = 39;
            var shoulder = Local(upper);
            var origin = shoulder + Turn(97) * forearm.localPosition
                + Turn(69) * hand.localPosition + Turn(wrist) * Grip;
            if (left) origin.x *= -1;
            CastOrigin = transform.TransformPoint(origin);
            var dir = (local - origin).normalized;
            var impact = local;
            if (FloorY.HasValue && dir.y < -.01f)
            {
                float floor = transform.InverseTransformPoint(new Vector3(CastOrigin.x, FloorY.Value, 0)).y;
                impact = origin + dir * ((floor - origin.y) / dir.y);
            }
            ImpactPoint = transform.TransformPoint(impact);
            float angle = Mathf.Atan2(-dir.y, -dir.x) * Mathf.Rad2Deg;
            float curl = Smooth((f - 15) / 12) * (1 - Smooth((f - Release - 1) / 12));
            var palm = Quaternion.Inverse(transform.rotation) * hand.rotation;
            hand.rotation = transform.rotation * Quaternion.Slerp(palm, Turn(wrist + (drive - 1) * 5), curl);
            PoseArms(leftLift, rightLift, initialLeft ? senderGrip : receiverGrip,
                initialLeft ? receiverGrip : senderGrip);
            if (transferLight) transferLight.enabled = false;
            if (glint) glint.enabled = false;
            if (spear.sprite)
            {
                var sprite = spear.sprite;
                castSprite = sprite;
                tipReach = (spear.flipX ? sprite.rect.width - sprite.pivot.x : sprite.pivot.x) / sprite.pixelsPerUnit;
                var tr = spear.transform;
                tr.localRotation = Turn(angle);
                var socket = transform.InverseTransformPoint((left ? mirrored[2].transform : hand).TransformPoint(Grip));
                float age = frame - Release;
                float travel = Mathf.Max(0, Vector3.Distance(impact, origin) - tipReach);
                tr.localPosition = age < 0 ? socket : origin + dir * travel * Mathf.Clamp01(age / StrikeFrames);
                if (age >= StrikeFrames) tr.localScale = Vector3.zero;
                else if (age >= 0) tr.localScale = Vector3.one;
                if (tick >= 0 && tick < TransferFrames)
                {
                    float length = 1 - Smooth(tick / 3) + Smooth((tick - 10) / 3);
                    tr.localScale = new Vector3(length, Mathf.Sqrt(length), 1);
                    DrawTransfer(tick, length, socket, angle);
                }
                else if (age >= 0 && age < StrikeFrames + 6)
                    StrikeTrail(origin, dir, travel, age);
                else if (locked && age < 0)
                    FlashTip(socket + dir * tipReach, Time.time - lockTime);
                else if (charge > 0)
                    Gather(socket, dir, charge, frame);
            }
            if (!planted && castSprite && FloorY.HasValue && dir.y < -.01f && frame >= Release + StrikeFrames)
                Plant(impact, dir, angle);
        }

        // A transfer occupies 13 frames. Leave three more frames to settle before aim locks.
        const int TransferFrames = 13;
        const float TransferDuration = 9;
        [SerializeField, Range(2,35)] float switchAngle = 10;
        [SerializeField] Sprite[] relaxedRight;
        [SerializeField] Transform leftUpper;
        bool selected, initialLeft;
        float started = -1;
        SpriteRenderer[] source, originalLeft, mirrored, relaxed;
        SpriteRenderer transferLight;
        Texture2D trail;
        const int Width = 704, Height = 384;
        Color32[] buffer;
        readonly Vector3[] path = new Vector3[9];

        void PrepareArms()
        {
            source = new[] {upper.GetComponent<SpriteRenderer>(), forearm.GetComponent<SpriteRenderer>(),
                hand.GetComponent<SpriteRenderer>(), hand.Find("Fingers").GetComponent<SpriteRenderer>()};
            var leftFore = leftUpper.Find("LForearm");
            originalLeft = new[] { leftUpper.GetComponent<SpriteRenderer>(), leftFore.GetComponent<SpriteRenderer>(),
                leftFore.Find("LHand").GetComponent<SpriteRenderer>() };
            mirrored = new SpriteRenderer[4];
            relaxed = new SpriteRenderer[3];
            var mirror = new GameObject("Left spear rig").transform;
            mirror.SetParent(upper.parent, false);
            mirror.localScale = new Vector3(-1, 1, 1);
            for (int i = 0; i < 4; i++)
            {
                var part = source[i];
                var copy = new GameObject(part.name + " mirrored").AddComponent<SpriteRenderer>();
                copy.transform.SetParent(i == 0 ? mirror : mirrored[i - 1].transform, false);
                copy.transform.localPosition = part.transform.localPosition;
                copy.sortingLayerID = part.sortingLayerID;
                copy.sortingOrder = part.sortingOrder;
                copy.sharedMaterial = part.sharedMaterial;
                mirrored[i] = copy;
                if (i == 3) continue;
                var rest = new GameObject("Relaxed").AddComponent<SpriteRenderer>();
                rest.transform.SetParent(part.transform, false);
                rest.sortingLayerID = part.sortingLayerID;
                // Keep the open hand separate from the mirrored grip and fingers (orders 41–43).
                rest.sortingOrder = i == 2 ? source[3].sortingOrder + 1 : part.sortingOrder;
                rest.sprite = relaxedRight[i];
                rest.sharedMaterial = part.sharedMaterial;
                relaxed[i] = rest;
            }
        }

        void RestoreArms()
        {
            if (source == null) return;
            foreach (var s in source) s.forceRenderingOff = false;
            foreach (var s in originalLeft) s.forceRenderingOff = false;
            foreach (var s in mirrored) s.enabled = false;
            foreach (var s in relaxed) s.enabled = false;
            if (transferLight) transferLight.enabled = false;
        }

        void PoseArms(float leftLift, float rightLift, bool leftGrip, bool rightGrip)
        {
            if (source == null) PrepareArms();
            for (int i = 0; i < 4; i++)
            {
                var rot = source[i].transform.localRotation;
                mirrored[i].enabled = leftLift > 0;
                mirrored[i].sprite = leftGrip ? source[i].sprite : i == 3 ? null : relaxedRight[i];
                mirrored[i].transform.localRotation = Quaternion.Slerp(Quaternion.identity, rot, leftLift);
                source[i].forceRenderingOff = !rightGrip;
                if (i == 3) continue;
                originalLeft[i].forceRenderingOff = leftLift > 0;
                relaxed[i].enabled = !rightGrip;
                source[i].transform.localRotation = Quaternion.Slerp(Quaternion.identity, rot, rightLift);
            }
        }

        Vector3 Local(Transform joint) => transform.InverseTransformPoint(joint.position);

        void BeginLight()
        {
            if (!transferLight)
            {
                transferLight = new GameObject("Spear transfer").AddComponent<SpriteRenderer>();
                transferLight.transform.SetParent(transform, false);
                transferLight.sortingLayerID = spear.sortingLayerID;
                transferLight.sortingOrder = 46;
                buffer = new Color32[Width * Height];
                trail = new Texture2D(Width, Height, TextureFormat.RGBA32, false) {filterMode = FilterMode.Point};
                trail.SetPixels32(buffer);
                trail.Apply();
                transferLight.sprite = Sprite.Create(trail, new Rect(0,0,Width,Height), new Vector2(.5f,0), 32, 0, SpriteMeshType.FullRect);
            }
            transferLight.enabled = true;
            System.Array.Clear(buffer, 0, buffer.Length);
        }

        void Gather(Vector3 socket, Vector3 axis, float power, float frame)
        {
            BeginLight();
            Vector3 normal = new Vector3(-axis.y, axis.x, 0);
            for (int i = 0; i < 18; i++)
            {
                float phase = 1 - Mathf.Repeat(frame / 13 + i * .38197f, 1);
                Vector3 ray = Turn(i * 137.5f) * Vector3.right;
                for (int j = 0; j < 6; j++)
                    Shine(socket + ray * (phase * 1.65f + j / 32f), power * (1 - j / 7f), 2);
            }
            for (int i = -152; i <= 78; i++)
            {
                var p = socket + axis * (i / 32f);
                Shine(p + normal * (.075f * Mathf.Sin(i * .16f + frame)), power * .8f, 3);
            }
            Shine(socket, power, 15);
            Shine(socket + axis * tipReach, power, 10);
            if (frame >= Lock) Flare(socket);
            trail.SetPixels32(buffer);
            trail.Apply(false);
        }

        void StrikeTrail(Vector3 origin, Vector3 axis, float travel, float age)
        {
            BeginLight();
            float end = tipReach + travel * Mathf.Clamp01(age / StrikeFrames);
            float fade = 1 - Smooth((age - StrikeFrames) / 6);
            Vector3 normal = new Vector3(-axis.y, axis.x, 0);
            for (int i = 0; i <= end * 40; i++)
            {
                float u = i / (end * 40);
                var p = origin + axis * (i / 40f);
                Shine(p, fade * (.55f + .45f * u), 6);
                Shine(p, fade, 2);
                if (u > .1f && u < .93f)
                    Shine(p + normal * (.18f * Mathf.Sin(u * Mathf.PI)), fade * .65f, 2);
            }
            Vector3 tip = origin + axis * end;
            Shine(tip, fade, 17);
            if (age <= StrikeFrames + 1) Flare(tip);
            if (age >= StrikeFrames)
                for (int i = 0; i < 15; i++)
                    Shine(tip + Turn(i * 137f) * Vector3.right * ((age - StrikeFrames) * (.07f + i % 4 * .035f)), fade, 3);
            trail.SetPixels32(buffer);
            trail.Apply(false);
        }

        void DrawTransfer(float tick, float length, Vector3 socket, float angle)
        {
            BeginLight();
            DrawTransferPath(tick, initialLeft);
            if (length > 0)
            {
                var axis = Turn(angle) * Vector3.right;
                Flare(socket - axis * (tipReach * length));
                Flare(socket + axis * ((spear.sprite.rect.width / spear.sprite.pixelsPerUnit - tipReach) * length));
            }
            trail.SetPixels32(buffer);
            trail.Apply(false);
        }

        // Luồng sáng chạy từ tay này qua vai sang tay kia.
        void DrawTransferPath(float tick, bool fromLeft)
        {
            path[0] = transform.InverseTransformPoint(hand.TransformPoint(Grip));
            path[1] = Local(hand);
            path[2] = Local(forearm);
            path[3] = Local(upper);
            path[4] = new Vector3(0, 2.18f, 0);
            path[5] = Local(mirrored[0].transform);
            path[6] = Local(mirrored[1].transform);
            path[7] = Local(mirrored[2].transform);
            path[8] = transform.InverseTransformPoint(mirrored[2].transform.TransformPoint(Grip));
            float cursor = Mathf.Clamp01((tick - 3) / 7) * 8;
            for (int i = 0; i < 8; i++)
            {
                int k = fromLeft ? 8 - i : i;
                var a = path[k];
                var b = path[k + (fromLeft ? -1 : 1)];
                int steps = Mathf.CeilToInt(Vector3.Distance(a, b) * 40);
                for (int j = 0; j <= steps; j++)
                {
                    float u = j / (float)Mathf.Max(1, steps);
                    float d = cursor - (i + u);
                    float power = Mathf.Clamp01(1 - Mathf.Abs(d) / (d > 0 ? 2.8f : .6f));
                    if (power <= 0) continue;
                    var pos = Vector3.Lerp(a,b,u);
                    pos.y += .08f * Mathf.Sin(j * .38f + i) * Mathf.Sin(u * Mathf.PI);
                    Shine(pos, power, 3);
                    if (j % 11 == 0) Shine(pos + new Vector3(.08f, .17f * Mathf.Sin(j + tick), 0), power, 2);
                }
            }
            int seg = Mathf.Min(7, (int)cursor);
            int index = fromLeft ? 8 - seg : seg;
            Flare(Vector3.Lerp(path[index], path[index + (fromLeft ? -1 : 1)], cursor - seg));
        }

        void Flare(Vector3 p)
        {
            Shine(p, 1, 12);
            for (int i = -14; i <= 14; i++)
            {
                float v = 1 - Mathf.Abs(i) / 15f;
                Shine(p + Vector3.right * (i / 32f), v, 2);
                Shine(p + Vector3.up * (i / 42f), v, 2);
            }
        }

        void Shine(Vector3 p, float intensity, int radius)
        {
            int px = Mathf.RoundToInt(p.x * 32) + Width / 2, py = Mathf.RoundToInt(p.y * 32);
            for (int j = -radius; j <= radius; j++)
            for (int i = -radius; i <= radius; i++)
            {
                if ((uint)(px + i) >= Width || (uint)(py + j) >= Height) continue;
                float v = intensity * (1 - Mathf.Sqrt(i*i+j*j) / radius);
                if (v <= 0) continue;
                int k = (py + j) * Width + px + i;
                if (buffer[k].a >= 255 * v) continue;
                buffer[k] = new Color32(255, (byte)(110 + 145*v), (byte)(235*v*v*v), (byte)(255*v));
            }
        }

        void FlashTip(Vector3 tip, float elapsed)
        {
            if (elapsed >= warningSeconds) return;
            if (!glint) CreateGlint();
            float t = elapsed / warningSeconds;
            float burst = Smooth(t / .16f) * (1 - Smooth((t - .16f) / .84f));
            glint.enabled = true;
            glint.transform.localPosition = tip;
            glint.transform.localScale = Vector3.one * (.35f + .65f * burst);
            glint.color = new Color(1, 1, 1, 1 - Smooth((t - .45f) / .55f));
        }

        void CreateGlint()
        {
            glint = new GameObject("Spear glint").AddComponent<SpriteRenderer>();
            glint.transform.SetParent(transform, false);
            glint.sortingLayerID = spear.sortingLayerID;
            glint.sortingOrder = 120;
            glint.sprite = BuildGlint();
            pixels = glint.sprite.texture;
        }

        /// <summary>Ánh lóe báo hiệu trước khi ném. Bên gọi tự hủy sprite và texture.</summary>
        internal static Sprite BuildGlint()
        {
            const int radius = 56, size = radius * 2 + 1;
            var pixels = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = -radius; y <= radius; y++)
            for (int x = -radius; x <= radius; x++)
            {
                // Four tapered rays with a white specular centre and a soft gold fringe.
                float u = Mathf.Abs(x), v = Mathf.Abs(y);
                float d = Mathf.Sqrt(x*x + y*y);
                float along = Mathf.Max(u / 44f, v / radius);
                float across = Mathf.Min(u, v);
                float edge = across - (1 - along) * (1.1f + 11f / (1 + along * 25));
                float halo = Mathf.Clamp01(1 - d / 26);
                float ray = Mathf.Clamp01(1 - edge / 3) * Mathf.Clamp01((1 - along) * 6);
                float white = Mathf.Max(Mathf.Clamp01(1 - d / 10), Mathf.Clamp01(1 - edge) * (1 - along * along));
                Color c = Color.Lerp(new Color(1, .63f, .09f), Color.white, white);
                c.a = Mathf.Max(ray, halo * halo * .8f);
                pixels.SetPixel(x + radius, y + radius, c);
            }
            pixels.Apply(false, true);
            return Sprite.Create(pixels, new Rect(0, 0, size, size), Vector2.one * .5f, 32, 0, SpriteMeshType.FullRect);
        }

        void OnDestroy()
        {
            if (glint && glint.sprite) Destroy(glint.sprite);
            if (pixels) Destroy(pixels);
            if (transferLight && transferLight.sprite) Destroy(transferLight.sprite);
            if (trail) Destroy(trail);
        }
    }
}
