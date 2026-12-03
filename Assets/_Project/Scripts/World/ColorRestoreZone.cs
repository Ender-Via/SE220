using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Woodcutter.World
{
    /// <summary>
    /// Một vùng hồi màu trong phòng (SRS FR-NAR-02): vòng tròn tâm ở transform, bán kính <see cref="radius"/>.
    /// Gắn với một viên đá: khi có đá thì vùng có màu. Không lưu riêng, suy ra từ <c>stones</c> (SRS mục 9).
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

        public bool IsRestored => CurrentRadius >= radius;
        public bool IsAnimating => growRoutine != null;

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
            // Vào phòng / tải game: đã có đá thì có màu ngay
            GameProgress progress = GameProgress.Instance;
            if (progress != null && progress.HasStone(StoneId) && !IsAnimating)
                CurrentRadius = radius;
        }

        /// <summary>Đặt ngay trạng thái có màu / không màu.</summary>
        public void SetRestored(bool restored)
        {
            StopGrow();
            CurrentRadius = restored ? radius : 0f;
        }

        /// <summary>Loang màu từ tâm ra bán kính tối đa.</summary>
        public void PlayRestore(float duration, AnimationCurve curve)
        {
            StopGrow();
            if (duration <= 0f || !isActiveAndEnabled)
            {
                CurrentRadius = radius;
                return;
            }
            growRoutine = StartCoroutine(GrowRoutine(duration, curve));
        }

        private IEnumerator GrowRoutine(float duration, AnimationCurve curve)
        {
            float t = 0f;
            while (t < duration)
            {
                float k = t / duration;
                CurrentRadius = radius * (curve != null ? curve.Evaluate(k) : k);
                t += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                yield return null;
            }
            CurrentRadius = radius;
            growRoutine = null;
        }

        private void StopGrow()
        {
            if (growRoutine != null) StopCoroutine(growRoutine);
            growRoutine = null;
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
