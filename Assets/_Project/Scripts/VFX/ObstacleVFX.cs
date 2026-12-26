using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Woodcutter.Player;
using Woodcutter.World;
using Random = UnityEngine.Random;

namespace Woodcutter.VFX
{
    /// <summary>
    /// Hiệu ứng khi vật cản trúng đúng năng lực: băng tan, mạng nhện cháy, đống lửa bùng lên (SRS FR-ABL-01, FR-LVL-02).
    /// Nghe <see cref="AbilityObstacle.onOpened"/>, không đổi gì trong cách vật cản hoạt động.
    /// Vào lại phòng có vật cản đã mở thì sự kiện không phát nên hiệu ứng cũng không chạy lại.
    /// Số hạt tính theo diện tích, nên LVL kéo vật cản to nhỏ thế nào cũng được.
    /// </summary>
    [RequireComponent(typeof(AbilityObstacle))]
    public class ObstacleVFX : MonoBehaviour
    {
        [Serializable]
        public class Layer
        {
            [Tooltip("Hệ hạt để phát (Emission và Shape tắt, Simulation Space = World)")]
            public ParticleSystem system;
            [Tooltip("Số hạt mỗi ô vuông diện tích")]
            [Min(0f)] public float perTile = 8f;
            [Tooltip("Số hạt tối đa, để vật cản lớn không quá tải")]
            [Min(0)] public int maxCount = 200;
            [Tooltip("Chờ bao lâu sau khi trúng đòn (giây)")]
            [Min(0f)] public float delay;
            [Tooltip("Rải việc phát hạt ra trong bao lâu (giây)")]
            [Min(0f)] public float duration = 0.3f;
            public Vector2 velocityMin = new Vector2(-1f, 0f);
            public Vector2 velocityMax = new Vector2(1f, 2f);
        }

        private struct Shot
        {
            public float time;
            public Vector2 position;
            public Layer layer;
        }

        [SerializeField] private Layer[] layers;

        [Tooltip("Tốc độ hiệu ứng lan từ chỗ nhân vật chém ra hết vật cản (ô/giây)")]
        [SerializeField, Min(0.1f)] private float spreadSpeed = 14f;

        [Header("Biến đổi hình (trống = không dùng)")]
        [Tooltip("Hình bị lún dần xuống như đang tan")]
        [SerializeField] private Transform meltVisual;
        [Tooltip("Độ cao còn lại khi tan xong (0–1)")]
        [SerializeField, Range(0f, 1f)] private float meltTo = 0.4f;
        [Tooltip("Thời gian tan, nên bằng Open Duration trong AbilityObstacleSettings (giây)")]
        [SerializeField, Min(0.01f)] private float meltDuration = 0.6f;
        [Tooltip("Hình đổi sang màu cháy ngay khi trúng lửa")]
        [SerializeField] private Transform burnVisual;
        [SerializeField] private Color burnColor = new Color32(255, 104, 32, 255);

        [Header("Đèn lóe (trống = không dùng)")]
        [SerializeField] private Light2D flash;
        [SerializeField, Min(0f)] private float flashIntensity = 1.5f;
        [SerializeField, Min(0.01f)] private float flashDuration = 0.6f;

        [Header("Kỹ thuật")]
        [Tooltip("Các đối tượng giữ đúng tỉ lệ 1:1 dù vật cản bị kéo giãn (ngọn lửa, đèn)")]
        [SerializeField] private Transform[] keepUnitScale;

        private AbilityObstacle obstacle;

        private void Awake()
        {
            obstacle = GetComponent<AbilityObstacle>();
            if (flash != null) flash.enabled = false;
        }

        private void Start()
        {
            if (keepUnitScale == null) return;
            foreach (Transform t in keepUnitScale)
            {
                if (t == null || t.parent == null) continue;
                Vector3 s = t.parent.lossyScale;
                t.localScale = new Vector3(Inverse(s.x), Inverse(s.y), 1f);
            }
        }

        private void OnEnable() => obstacle.onOpened.AddListener(Play);
        private void OnDisable() => obstacle.onOpened.RemoveListener(Play);

        private void Play()
        {
            // AbilityObstacle đọc màu gốc ngay sau sự kiện này rồi làm mờ, nên phải đổi màu trước
            if (burnVisual != null)
                foreach (SpriteRenderer r in burnVisual.GetComponentsInChildren<SpriteRenderer>())
                    r.color = new Color(burnColor.r, burnColor.g, burnColor.b, r.color.a);

            StartCoroutine(EmitRoutine(BuildShots()));
            if (meltVisual != null) StartCoroutine(MeltRoutine());
            if (flash != null) StartCoroutine(FlashRoutine());
        }

        // Collider đã bị tắt lúc này nên lấy kích thước từ scale (prefab dựng theo ô 1×1)
        private Rect Area()
        {
            Vector2 size = new Vector2(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));
            return new Rect((Vector2)transform.position - size * 0.5f, size);
        }

        private List<Shot> BuildShots()
        {
            Rect area = Area();
            CharacterContext player = FindAnyObjectByType<CharacterContext>();
            Vector2 origin = player != null ? (Vector2)player.transform.position + Vector2.up * 0.8f : area.center;
            origin = new Vector2(Mathf.Clamp(origin.x, area.xMin, area.xMax), Mathf.Clamp(origin.y, area.yMin, area.yMax));

            var shots = new List<Shot>();
            if (layers == null) return shots;
            foreach (Layer layer in layers)
            {
                if (layer == null || layer.system == null) continue;
                int count = Mathf.Min(layer.maxCount, Mathf.CeilToInt(layer.perTile * area.width * area.height));
                for (int i = 0; i < count; i++)
                {
                    var p = new Vector2(Random.Range(area.xMin, area.xMax), Random.Range(area.yMin, area.yMax));
                    float time = layer.delay + Vector2.Distance(p, origin) / spreadSpeed + Random.value * layer.duration;
                    shots.Add(new Shot { time = time, position = p, layer = layer });
                }
            }
            shots.Sort((a, b) => a.time.CompareTo(b.time));
            return shots;
        }

        private static IEnumerator EmitRoutine(List<Shot> shots)
        {
            float t = 0f;
            for (int i = 0; i < shots.Count;)
            {
                for (; i < shots.Count && shots[i].time <= t; i++)
                {
                    Layer l = shots[i].layer;
                    l.system.Emit(new ParticleSystem.EmitParams
                    {
                        position = shots[i].position,
                        velocity = new Vector2(Random.Range(l.velocityMin.x, l.velocityMax.x), Random.Range(l.velocityMin.y, l.velocityMax.y))
                    }, 1);
                }
                yield return null;
                t += Time.deltaTime;
            }
        }

        private IEnumerator MeltRoutine()
        {
            Vector3 scale = meltVisual.localScale, position = meltVisual.localPosition;
            for (float t = 0f; t < meltDuration; t += Time.deltaTime)
            {
                float k = t / meltDuration;
                float height = Mathf.Lerp(1f, meltTo, k * k);
                meltVisual.localScale = new Vector3(scale.x, scale.y * height, scale.z);
                meltVisual.localPosition = position + Vector3.down * ((1f - height) * 0.5f * scale.y); // giữ đáy đứng yên
                yield return null;
            }
            // Hình đã ẩn; trả về như cũ phòng khi được bật lại
            yield return null;
            meltVisual.localScale = scale;
            meltVisual.localPosition = position;
        }

        private IEnumerator FlashRoutine()
        {
            flash.enabled = true;
            for (float t = 0f; t < flashDuration; t += Time.deltaTime)
            {
                float k = 1f - t / flashDuration;
                flash.intensity = flashIntensity * k * k;
                yield return null;
            }
            flash.enabled = false;
        }

        private static float Inverse(float v) => Mathf.Abs(v) > 1e-4f ? 1f / v : 1f;
    }
}
