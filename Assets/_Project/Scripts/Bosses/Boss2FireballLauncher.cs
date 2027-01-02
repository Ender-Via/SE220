using UnityEngine;

namespace Woodcutter.Bosses
{
    public sealed class Boss2FireballLauncher : MonoBehaviour
    {
        [SerializeField] Rigidbody2D fireball;
        [SerializeField] Transform fireOrb;
        [SerializeField, Min(0.5f)] float spread = 2.5f;

        public event System.Action<Rigidbody2D> Launched;

        readonly Transform[] warnings = new Transform[3];
        readonly System.Collections.Generic.List<AnimatorClipInfo> clips = new System.Collections.Generic.List<AnimatorClipInfo>(2);
        Animator animator;
        Transform player;
        float reach, apexX, ground;
        bool released, tracking;

        // Mưa lửa (nửa sau giai đoạn 1): giữ quả lửa cháy sáng trên tay, không ném. Boss2Battle thả lửa con.
        const float RaisedFrame = 40;
        bool sky, held;
        float holdLeft, savedSpeed;
        /// <summary>Quả lửa đang cháy sáng trên tay.</summary>
        public bool Glowing => sky && held && holdLeft > 0;

        public void BeginSkyCast(float seconds, float floorY)
        {
            BeginCast(null, spread, floorY);
            sky = true;
            held = false;
            holdLeft = seconds;
        }

        void UpdateSky(float frame)
        {
            for (int i = 0; i < 3; i++) warnings[i].position = Vector3.down * 1000;
            if (!held && frame >= RaisedFrame)
            {
                held = true;
                savedSpeed = animator.speed;
                animator.speed = 0;
            }
            if (!held) return;
            if (holdLeft > 0)
            {
                holdLeft -= Time.deltaTime;
                fireOrb.localScale = Vector3.one * (1.25f + .14f * Mathf.Sin(Time.time * 9) + .05f * Mathf.Sin(Time.time * 31));
                if (holdLeft <= 0) animator.speed = savedSpeed;
                return;
            }
            // Tay hạ xuống theo animation gốc, quả lửa tắt tại chỗ.
            fireOrb.localPosition = orbHeld;
            fireOrb.localScale = Vector3.one * Mathf.Clamp01(1.25f - (frame - RaisedFrame) / 6);
        }

        Vector3 orbHeld;

        void OnDisable()
        {
            if (Glowing && animator) animator.speed = savedSpeed;
            sky = false;
        }

        public void BeginCast(Transform target, float halfWidth, float floorY)
        {
            if (!animator) animator = GetComponent<Animator>();
            player = target;
            reach = Mathf.Max(0, halfWidth - spread);
            ground = floorY;
            released = sky = false;
            tracking = true;
            for (int i = 0; i < 3; i++) warnings[i] = transform.Find("Warn" + i);
            Aim();
        }

        void Aim()
        {
            if (player) apexX = transform.position.x + Mathf.Clamp(player.position.x - transform.position.x, -reach, reach);
        }

        void LateUpdate()
        {
            if (!tracking) return;
            var state = animator.GetCurrentAnimatorStateInfo(0);
            if (!state.IsName("FireRain")) { tracking = sky = false; return; }
            // Khung của clip, không phải thời gian thật: state.length đã chia cho animator.speed,
            // nên khi boss đánh nhanh (x1,32) phải nhân theo độ dài clip, nếu không mốc 40/59 bị lệch.
            animator.GetCurrentAnimatorClipInfo(0, clips);
            float clipLength = clips.Count > 0 ? clips[0].clip.length : state.length;
            float frame = state.normalizedTime * clipLength * 30;
            if (sky)
            {
                if (!held || holdLeft > 0) orbHeld = fireOrb.localPosition;
                UpdateSky(frame);
                return;
            }
            if (!released)
            {
                Aim();
                released = frame >= 40;
            }
            var pos = fireOrb.position;
            // Trượt êm từ khung 24 tới 59 thay vì vụt ngang trong 19 khung, để khi người chơi
            // đứng xa quả cầu không trông như bị dịch chuyển.
            pos.x = Mathf.Lerp(pos.x, apexX, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(24, 59, frame)));
            fireOrb.position = pos;
            for (int i = 0; i < 3; i++)
                warnings[i].position = new Vector3(apexX + (i - 1) * spread, ground + .04f, pos.z);
        }

        // The animation event fires at the apex, when the large orb disappears.
        public void BurstFireOrb()
        {
            if (sky) return;
            Vector2 origin = fireOrb.position;
            if (tracking) origin.x = apexX;
            float floor = tracking ? ground : transform.position.y;
            float speed = tracking ? animator.speed : 1;
            for (int lane = -1; lane <= 1; lane++)
            {
                Vector2 target = new Vector2(origin.x + lane * spread, floor + 0.25f);
                float duration = (1.1f + lane * 0.1f) / speed;
                Vector2 velocity = (target - origin) / duration;
                velocity.y += 0.5f * Boss2FallingFireball.Gravity * duration;
                var shot = Instantiate(fireball, origin, Quaternion.FromToRotation(Vector3.right, velocity));
                shot.gameObject.AddComponent<Boss2FallingFireball>().Launch(shot, velocity, duration);
                Launched?.Invoke(shot);
            }
        }

    }
}
