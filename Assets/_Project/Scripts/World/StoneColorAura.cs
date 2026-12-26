using System.Collections.Generic;
using UnityEngine;

namespace Woodcutter.World
{
    /// <summary>
    /// Vòng nhỏ luôn giữ màu của một viên đá khi đối tượng này đang bật, ví dụ quanh đống lửa đã thắp
    /// (GDD: sau khi có đá đỏ thì lửa cháy có màu). Chỉ những thứ cùng màu viên đá hiện màu.
    /// <see cref="ColorRestoreController"/> đọc danh sách này mỗi khung hình.
    /// </summary>
    public class StoneColorAura : MonoBehaviour
    {
        [Tooltip("Hiện những thứ cùng màu viên đá này.")]
        [SerializeField] private StoneType stone = StoneType.Red;

        [Tooltip("Bán kính (ô). Khoảng 2–3 ô ngoài cùng là mép loang lổ nên màu rõ nhất ở gần tâm.")]
        [SerializeField, Min(0f)] private float radius = 4.5f;

        [Tooltip("Thời gian vòng nở ra khi vừa bật (giây).")]
        [SerializeField, Min(0.01f)] private float growDuration = 0.5f;

        private static readonly List<StoneColorAura> active = new List<StoneColorAura>();
        private float age;

        public static IReadOnlyList<StoneColorAura> Active => active;
        public StoneType Stone => stone;
        public Vector2 Center => transform.position;
        public float CurrentRadius => radius * Mathf.SmoothStep(0f, 1f, age / growDuration);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => active.Clear();

        private void OnEnable()
        {
            age = 0f;
            active.Add(this);
        }

        private void OnDisable() => active.Remove(this);

        private void Update()
        {
            if (age < growDuration) age += Time.deltaTime;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.5f, 0.2f, 0.7f);
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
