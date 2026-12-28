using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Woodcutter.World
{
    /// <summary>
    /// Một vùng hồi màu trong phòng (SRS FR-NAR-02): vòng tròn tâm ở transform, bán kính <see cref="radius"/>.
    /// Hai kiểu, chọn bằng <c>temporaryStoneColor</c> trong ColorRestoreSettings:
    /// - Tạm thời: nhận đá thì những thứ cùng màu viên đá hiện màu rồi phai về xám; vào lại phòng vẫn xám.
    /// - Giữ luôn: có đá của vùng thì vùng đủ màu, không lưu riêng, suy ra từ <c>stones</c> (SRS mục 9).
    /// Một khu có thể trải nhiều phòng: đặt một zone ở mỗi phòng thuộc khu đó.
    /// </summary>
    public class ColorRestoreZone : MonoBehaviour
    {
        [Tooltip("Viên đá hồi màu vùng này.")]
        [SerializeField] private StoneType stone = StoneType.Red;

        [Tooltip("Bán kính vùng đã hồi màu (ô). Nên phủ hết phòng.")]
        [Min(0f)] [SerializeField] private float radius = 25f;

        private static readonly List<ColorRestoreZone> activeZones = new List<ColorRestoreZone>();
        private Coroutine growRoutine;

        /// <summary>Các zone đang bật (trong mọi phòng đang nạp).</summary>
        public static IReadOnlyList<ColorRestoreZone> ActiveZones => activeZones;

        public StoneType Stone => stone;
        public string StoneId => stone.ToId();
        public float Radius => radius;
        public Vector2 Center => transform.position;

        /// <summary>Bán kính đang hiển thị (0 = chưa có màu).</summary>
        public float CurrentRadius { get; private set; }

        /// <summary>Độ đậm của màu 0–1 (giảm dần khi phai về xám).</summary>
        public float Strength { get; private set; } = 1f;

        /// <summary>Chỉ hiện những thứ cùng màu <see cref="PlayingStone"/>; false = hiện đủ màu.</summary>
        public bool OnlyStoneColor { get; private set; }

        /// <summary>Viên đá đang tô màu vùng này (kiểu tạm thời có thể khác <see cref="Stone"/>).</summary>
        public StoneType PlayingStone { get; private set; }

        public bool IsRestored => CurrentRadius >= radius;
        /// <summary>Đang loang ra (không tính lúc giữ và phai màu, để không khóa điều khiển lâu).</summary>
        public bool IsAnimating { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => activeZones.Clear();

        private void OnEnable()
        {
            if (!activeZones.Contains(this)) activeZones.Add(this);
        }

        private void OnDisable()
        {
            activeZones.Remove(this);
        }

        private void Start()
        {
            // Kiểu tạm thời: vào phòng luôn xám, màu chỉ hiện lúc nhận đá
            ColorRestoreController controller = ColorRestoreController.Instance;
            if (controller != null && controller.Settings != null && controller.Settings.temporaryStoneColor) return;

            // Vào phòng / tải game: đã có đá thì có màu ngay
            GameProgress progress = GameProgress.Instance;
            if (progress != null && progress.HasStone(StoneId) && !IsAnimating)
                SetRestored(true);
        }

        /// <summary>Đặt ngay trạng thái có màu / không màu.</summary>
        public void SetRestored(bool restored)
        {
            StopGrow();
            ShowFullColor();
            CurrentRadius = restored ? radius : 0f;
        }

        /// <summary>Loang đủ màu từ tâm ra bán kính tối đa rồi giữ luôn.</summary>
        public void PlayRestore(float duration, AnimationCurve curve)
        {
            StopGrow();
            ShowFullColor();
            if (duration <= 0f || !isActiveAndEnabled)
            {
                CurrentRadius = radius;
                return;
            }
            growRoutine = StartCoroutine(GrowRoutine(duration, curve));
        }

        /// <summary>Loang riêng màu của viên đá, giữ <paramref name="hold"/> giây rồi phai về xám trong <paramref name="fade"/> giây.</summary>
        public void PlayTemporary(StoneType playing, float duration, AnimationCurve curve, float hold, float fade)
        {
            StopGrow();
            CurrentRadius = 0f;
            if (!isActiveAndEnabled) return;
            PlayingStone = playing;
            OnlyStoneColor = true;
            Strength = 1f;
            growRoutine = StartCoroutine(TemporaryRoutine(duration, curve, hold, fade));
        }

        private IEnumerator TemporaryRoutine(float duration, AnimationCurve curve, float hold, float fade)
        {
            yield return Grow(duration, curve);

            // Giờ thực, vì lúc nhận đá game có thể đang dừng (timeScale = 0)
            for (float t = 0f; t < hold; t += Mathf.Min(Time.unscaledDeltaTime, 0.1f)) yield return null;
            for (float t = 0f; t < fade; t += Mathf.Min(Time.unscaledDeltaTime, 0.1f))
            {
                Strength = 1f - Mathf.SmoothStep(0f, 1f, t / fade);
                yield return null;
            }

            CurrentRadius = 0f;
            ShowFullColor();
            growRoutine = null;
        }

        private void ShowFullColor()
        {
            PlayingStone = stone;
            OnlyStoneColor = false;
            Strength = 1f;
        }

        private IEnumerator GrowRoutine(float duration, AnimationCurve curve)
        {
            yield return Grow(duration, curve);
            growRoutine = null;
        }

        private IEnumerator Grow(float duration, AnimationCurve curve)
        {
            IsAnimating = true;
            float t = 0f;
            while (t < duration)
            {
                float k = t / duration;
                CurrentRadius = radius * (curve != null ? curve.Evaluate(k) : k);
                t += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                yield return null;
            }
            CurrentRadius = radius;
            IsAnimating = false;
        }

        private void StopGrow()
        {
            if (growRoutine != null) StopCoroutine(growRoutine);
            growRoutine = null;
            IsAnimating = false;
        }

        private void OnDrawGizmos()
        {
            Color c;
            switch (stone)
            {
                case StoneType.Yellow: c = new Color(1f, 0.85f, 0.2f, 0.7f); break;
                case StoneType.Green: c = new Color(0.3f, 0.9f, 0.3f, 0.7f); break;
                default: c = new Color(1f, 0.3f, 0.2f, 0.7f); break;
            }
            Gizmos.color = c;
            const int segments = 48;
            Vector3 prev = transform.position + new Vector3(radius, 0f, 0f);
            for (int i = 1; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                Vector3 next = transform.position + new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f);
                Gizmos.DrawLine(prev, next);
                prev = next;
            }
            Gizmos.DrawWireSphere(transform.position, 0.3f);
        }
    }
}
