using UnityEngine;

namespace Woodcutter.Bosses
{
    // Chiêu hai giáo (nửa sau giai đoạn 1, SRS 6.3). Phần đầu dùng animation Throw như thường: cầm giáo rồi truyền tay.
    // Tới khung Hold thì dừng animation, tay trống mọc thêm cây thứ hai, hai tay đổi giáo qua lại vài lần,
    // rồi phát lại đoạn ném (khung Draw trở đi) hai lần, mỗi lần một tay.
    public sealed partial class Boss2SpearAim
    {
        enum Step { Grow, Swap, Throw, Lower, Pass }

        sealed class ArmPose
        {
            public readonly Quaternion[] rotations = new Quaternion[4];
            public readonly Sprite[] sprites = new Sprite[4];
        }

        const float Hold = 62, Draw = 84, Followed = 108;
        const float GrowSeconds = .6f, LowerSeconds = .22f, SwapSeconds = TransferFrames / 30f;

        /// <summary>0 = cây thứ nhất, 1 = cây thứ hai của chiêu hai giáo.</summary>
        public int ThrowIndex { get; private set; }

        readonly ArmPose clipPose = new ArmPose(), holdPose = new ArmPose();
        SpriteRenderer offSpear;
        bool twin, twinPassed, twinRunning, twinPaused, seeking, throwLeft, nextLeft, holderLeft;
        int swapsLeft;
        float passChance, stepTime, twinSpeed;
        Step step;

        /// <summary>Gọi trước khi phát animation Throw.</summary>
        public void BeginThrow(bool twoSpears, int swaps, float chanceToPassSecond)
        {
            ResetAim();
            twin = twoSpears;
            twinPassed = false;
            swapsLeft = swaps;
            passChance = chanceToPassSecond;
            ThrowIndex = 0;
        }

        void EndTwin()
        {
            if (!twinRunning) return;
            Pause(false);
            twin = twinRunning = seeking = false;
            if (offSpear) offSpear.enabled = false;
            spear.enabled = true;
        }

        void Pause(bool on)
        {
            if (on == twinPaused) return;
            twinPaused = on;
            if (on) twinSpeed = animator.speed;
            animator.speed = on ? 0 : twinSpeed;
        }

        void Go(Step next)
        {
            step = next;
            stepTime = 0;
        }

        // Tua animation tới đầu đoạn ném. Animator chỉ nhảy khung ở lượt cập nhật kế tiếp,
        // nên tới lúc đó mới đổi tay ném (nextLeft), không thì hình bước trước bị đảo tay một khung.
        void SeekThrow(bool left)
        {
            nextLeft = left;
            seeking = true;
            locked = false;
            Pause(false);
            animator.Play("Throw", 0, Draw / 30f / attack.length);
        }

        bool UpdateTwin(float frame, Vector3 point)
        {
            if (!twinRunning)
            {
                if (!twinPassed || started >= 0 || frame < Hold || !castSprite) return false;
                twinRunning = true;
                holderLeft = initialLeft;
                CreateOffSpear();
                Pause(true);
                Go(Step.Grow);
            }
            lastFrame = frame;
            stepTime += Time.deltaTime;
            Advance(frame);
            DrawTwin(frame, point);
            return true;
        }

        void Advance(float frame)
        {
            if (seeking)
            {
                if (frame < Draw - 1 || frame > Lock) return;
                seeking = false;
                throwLeft = nextLeft;
                Go(Step.Throw);
            }
            switch (step)
            {
                case Step.Grow:
                    if (stepTime >= GrowSeconds + .12f) NextSwapOrThrow();
                    break;
                case Step.Swap:
                    if (stepTime >= SwapSeconds + .1f) { swapsLeft--; NextSwapOrThrow(); }
                    break;
                case Step.Throw:
                    if (ThrowIndex > 0 || frame < Followed) break;
                    Pause(true);
                    Go(Step.Lower);
                    break;
                case Step.Lower:
                    if (stepTime < LowerSeconds) break;
                    ThrowIndex = 1;
                    planted = false;
                    holderLeft = !throwLeft;
                    if (Random.value < passChance) Go(Step.Pass);
                    else SeekThrow(holderLeft);
                    break;
                case Step.Pass:
                    if (stepTime >= SwapSeconds + .06f) SeekThrow(!holderLeft);
                    break;
            }
        }

        void NextSwapOrThrow()
        {
            if (swapsLeft > 0) Go(Step.Swap);
            else SeekThrow(Random.value < .5f);
        }

        void DrawTwin(float frame, Vector3 point)
        {
            bool throwing = step == Step.Throw;
            bool second = ThrowIndex > 0;
            if (throwing) UpdateLock(frame, point);
            else lockedPoint = point;
            float f = Mathf.Floor(frame + .001f);
            float drive = throwing || step == Step.Lower ? Smooth((f - Lock) / 6) : 0;
            float charge = step == Step.Grow ? Smooth(stepTime / GrowSeconds) : 1 - drive;
            float curl = throwing || step == Step.Lower ? 1 - Smooth((f - Release - 1) / 12) : 1;

            // Tư thế từ animation; lúc giữ giáo thì ghi lại để tay kia dùng trong khi tay này ném.
            forearm.localRotation *= Turn(-10 * charge);
            const float wrist = 39;
            var palm = Quaternion.Inverse(transform.rotation) * hand.rotation;
            hand.rotation = transform.rotation * Quaternion.Slerp(palm, Turn(wrist + (drive - 1) * 5), curl);
            ReadPose(clipPose);
            if (step == Step.Grow || step == Step.Swap) ReadPose(holdPose);

            var origin = Local(upper) + Turn(97) * forearm.localPosition + Turn(69) * hand.localPosition + Turn(wrist) * Grip;
            float tick = stepTime * 30;
            float shrink = 1 - Smooth(tick / 3) + Smooth((tick - 10) / 3);
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 1;
                bool thrower = left == throwLeft, holder = left == holderLeft;
                var pose = holdPose;
                float lift = 1, length = 1;
                bool grip = true;
                switch (step)
                {
                    case Step.Grow:
                        if (holder) break;
                        lift = Smooth(stepTime / (GrowSeconds * .6f));
                        grip = stepTime > GrowSeconds * .4f;
                        length = Smooth((stepTime / GrowSeconds - .4f) / .6f);
                        break;
                    case Step.Swap:
                        length = shrink;
                        break;
                    case Step.Throw:
                        if (thrower) { pose = clipPose; length = frame < Release + StrikeFrames ? 1 : 0; }
                        else if (second) { lift = length = 0; grip = false; }
                        break;
                    case Step.Lower:
                        if (!thrower) break;
                        pose = clipPose;
                        lift = 1 - Smooth(stepTime / LowerSeconds);
                        length = 0;
                        grip = false;
                        break;
                    case Step.Pass:
                        lift = holder ? 1 - Smooth((tick - 4) / 10) : Smooth(tick / 9);
                        grip = holder ? tick < 4 : tick >= 9;
                        length = holder ? 1 - Smooth(tick / 3) : Smooth((tick - 10) / 3);
                        break;
                }
                WriteArm(left, pose, lift, grip);
                var from = origin;
                if (left) from.x *= -1;
                PlaceSpear(left, from, length, throwing && thrower, frame, charge);
            }
            DrawTwinLight(tick, frame, charge, drive);
        }

        void UpdateLock(float frame, Vector3 point)
        {
            if (!locked)
            {
                lockedPoint = point;
                locked = frame >= Lock;
                if (!locked) return;
                lockTime = Time.time;
                if (frame < Release)
                {
                    Pause(true);
                    pinWait = warningSeconds;
                }
            }
            else if (twinPaused && (pinWait -= Time.deltaTime) <= 0) Pause(false);
        }

        float pinWait;
        readonly Vector3[] sockets = new Vector3[2];
        Vector3 castFrom, castAxis;

        void PlaceSpear(bool left, Vector3 from, float length, bool casting, float frame, float charge)
        {
            // Mỗi cây giữ một SpriteRenderer: tay phải dùng cây gốc, tay trái dùng cây thứ hai.
            var sr = left ? offSpear : spear;
            var aimAt = transform.InverseTransformPoint(lockedPoint);
            aimAt.z = 0;
            var dir = (aimAt - from).normalized;
            float angle = Mathf.Atan2(-dir.y, -dir.x) * Mathf.Rad2Deg;
            var socket = transform.InverseTransformPoint((left ? mirrored[2].transform : hand).TransformPoint(Grip));
            sockets[left ? 1 : 0] = socket;
            sr.sprite = castSprite;
            sr.enabled = length > .02f;
            sr.transform.localRotation = Turn(angle);
            sr.transform.localPosition = socket;
            sr.transform.localScale = new Vector3(length, Mathf.Sqrt(Mathf.Max(0, length)), 1);
            if (!casting) return;

            CastOrigin = transform.TransformPoint(from);
            var impact = aimAt;
            if (FloorY.HasValue && dir.y < -.01f)
            {
                float floor = transform.InverseTransformPoint(new Vector3(CastOrigin.x, FloorY.Value, 0)).y;
                impact = from + dir * ((floor - from.y) / dir.y);
            }
            ImpactPoint = transform.TransformPoint(impact);
            castFrom = from;
            castAxis = dir;
            float age = frame - Release;
            if (age >= 0)
                sr.transform.localPosition = from + dir * (Travel(impact, from) * Mathf.Clamp01(age / StrikeFrames));
            if (!planted && FloorY.HasValue && dir.y < -.01f && age >= StrikeFrames) Plant(impact, dir, angle);
        }

        float Travel(Vector3 impact, Vector3 from) => Mathf.Max(0, Vector3.Distance(impact, from) - tipReach);

        void DrawTwinLight(float tick, float frame, float charge, float drive)
        {
            if (transferLight) transferLight.enabled = false;
            if (glint) glint.enabled = false;
            if (step == Step.Swap || step == Step.Pass)
            {
                if (tick >= TransferFrames) return;
                BeginLight();
                if (step == Step.Swap) { DrawTransferPath(tick, true); DrawTransferPath(tick, false); }
                else DrawTransferPath(tick, holderLeft);
                trail.SetPixels32(buffer);
                trail.Apply(false);
                return;
            }
            if (step == Step.Grow)
            {
                // Hạt sáng tụ về tay trống trong lúc cây thứ hai mọc ra.
                int other = holderLeft ? 0 : 1;
                var axis = (transform.InverseTransformPoint(lockedPoint) - sockets[other]).normalized;
                if (stepTime < GrowSeconds) Gather(sockets[other], axis, 1 - .4f * stepTime / GrowSeconds, stepTime * 30);
                return;
            }
            if (step != Step.Throw) return;
            float age = frame - Release;
            var socket = sockets[throwLeft ? 1 : 0];
            if (age >= 0)
            {
                if (age < StrikeFrames + 6)
                    StrikeTrail(castFrom, castAxis, Travel(transform.InverseTransformPoint(ImpactPoint), castFrom), age);
            }
            else if (locked) FlashTip(socket + castAxis * tipReach, Time.time - lockTime);
            else Gather(socket, castAxis, charge, frame);
        }

        void ReadPose(ArmPose pose)
        {
            for (int i = 0; i < 4; i++)
            {
                pose.rotations[i] = source[i].transform.localRotation;
                if (source[i].sprite) pose.sprites[i] = source[i].sprite;
                else if (pose == clipPose) pose.sprites[i] = null;
            }
        }

        void WriteArm(bool left, ArmPose pose, float lift, bool grip)
        {
            for (int i = 0; i < 4; i++)
            {
                var rotation = Quaternion.Slerp(Quaternion.identity, pose.rotations[i], lift);
                if (left)
                {
                    mirrored[i].enabled = lift > 0;
                    mirrored[i].sprite = grip ? pose.sprites[i] : i == 3 ? null : relaxedRight[i];
                    mirrored[i].transform.localRotation = rotation;
                    if (i < 3) originalLeft[i].forceRenderingOff = lift > 0;
                    continue;
                }
                source[i].transform.localRotation = rotation;
                source[i].sprite = pose.sprites[i];
                source[i].forceRenderingOff = !grip;
                if (i < 3) relaxed[i].enabled = !grip;
            }
        }

        void CreateOffSpear()
        {
            if (offSpear) return;
            offSpear = new GameObject("Second spear").AddComponent<SpriteRenderer>();
            offSpear.transform.SetParent(transform, false);
            offSpear.sortingLayerID = spear.sortingLayerID;
            offSpear.sortingOrder = spear.sortingOrder;
            offSpear.sharedMaterial = spear.sharedMaterial;
            offSpear.flipX = spear.flipX;
        }
    }
}
