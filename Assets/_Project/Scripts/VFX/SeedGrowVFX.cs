using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Woodcutter.VFX
{
    /// <summary>
    /// Hiệu ứng gieo hạt (SRS FR-ABL-03): đất bung và nứt sáng xanh ở gốc, lá văng theo ngọn bệ đang mọc,
    /// rồi đốm sáng bay lên. Đặt trên prefab bệ cây; chỉ đọc kích thước bệ, không đổi cách bệ mọc.
    /// Gốc bệ bị kéo dãn theo trục Y trong lúc mọc nên hạt phát theo tọa độ thế giới.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class SeedGrowVFX : MonoBehaviour
    {
        [SerializeField] private ParticleSystem soil;
        [SerializeField, Min(0)] private int soilCount = 30;
        [SerializeField] private ParticleSystem sparks;
        [SerializeField, Min(0)] private int sparkCount = 45;
        [SerializeField] private ParticleSystem leaves;
        [SerializeField, Min(0f)] private float leavesPerSecond = 80f;
        [SerializeField] private ParticleSystem motes;
        [SerializeField, Min(0f)] private float motesPerSecond = 40f;

        [Tooltip("Thời gian bệ mọc, nên bằng Seed Grow Duration trong AbilitiesStats (giây)")]
        [SerializeField, Min(0.01f)] private float growDuration = 0.5f;
        [Tooltip("Đốm sáng còn bay thêm sau khi mọc xong (giây)")]
        [SerializeField, Min(0f)] private float lingerDuration = 0.5f;

        [SerializeField] private Light2D glow;
        [SerializeField, Min(0f)] private float glowIntensity = 1.3f;

        private BoxCollider2D box;

        private void Awake()
        {
            box = GetComponent<BoxCollider2D>();
            if (glow != null) glow.enabled = false;
        }

        private void Start() => StartCoroutine(Play());

        private IEnumerator Play()
        {
            Vector2 foot = transform.position;
            float half = box.size.x * 0.5f, height = box.size.y, leafDebt = 0f, moteDebt = 0f;

            for (int i = 0; i < soilCount; i++)
            {
                float x = Random.Range(-1f, 1f);
                Emit(soil, foot + new Vector2(x * half, 0.05f), new Vector2(x * 2.4f + Random.Range(-0.6f, 0.6f), Random.Range(1.5f, 4.5f)));
            }
            for (int i = 0; i < sparkCount; i++)
            {
                float x = Random.Range(-1.4f, 1.4f);
                Emit(sparks, foot + new Vector2(x * half, 0.05f), new Vector2(x * 1.6f, Random.Range(0.4f, 3.2f)));
            }
            if (glow != null) glow.enabled = true;

            float total = growDuration + lingerDuration;
            for (float t = 0f; t < total; t += Time.deltaTime)
            {
                float top = height * transform.localScale.y;
                if (t < growDuration) leafDebt += leavesPerSecond * Time.deltaTime;
                moteDebt += motesPerSecond * Time.deltaTime;
                for (; leafDebt >= 1f; leafDebt -= 1f)
                {
                    float side = Random.value < 0.5f ? -1f : 1f;
                    Emit(leaves, foot + new Vector2(side * half * Random.Range(0.7f, 1.05f), Mathf.Max(0.1f, top - Random.Range(0f, 0.5f))),
                        new Vector2(side * Random.Range(0.8f, 3f), Random.Range(0.8f, 3.2f)));
                }
                for (; moteDebt >= 1f; moteDebt -= 1f)
                    Emit(motes, foot + new Vector2(Random.Range(-1.2f, 1.2f) * half, Random.Range(0f, top + 0.3f)),
                        new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(0.6f, 1.6f)));

                if (glow != null)
                {
                    float y = Mathf.Max(0.001f, transform.localScale.y);
                    glow.transform.localScale = new Vector3(1f, 1f / y, 1f); // giữ đèn tròn khi gốc bị kéo dãn
                    glow.transform.position = foot + Vector2.up * (top * 0.5f);
                    float k = 1f - t / total;
                    glow.intensity = glowIntensity * k * k;
                }
                yield return null;
            }
            if (glow != null) glow.enabled = false;
        }

        private static void Emit(ParticleSystem system, Vector2 position, Vector2 velocity)
        {
            if (system != null)
                system.Emit(new ParticleSystem.EmitParams { position = position, velocity = velocity }, 1);
        }
    }
}
