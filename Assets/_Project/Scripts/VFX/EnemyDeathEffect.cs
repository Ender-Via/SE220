using System.Collections;
using UnityEngine;
using Woodcutter.Core;

namespace Woodcutter.VFX
{
    /// <summary>
    /// Hiệu ứng quái chết, hai nhịp: (1) trúng đòn cuối thì mảnh băng văng theo hướng chém, chết vì lửa có thêm tàn lửa;
    /// (2) animation chết xong thì xác vỡ thành bụi tuyết theo đúng dáng con quái. Tự hủy khi xong.
    /// </summary>
    public class EnemyDeathEffect : MonoBehaviour
    {
        [Header("Nhịp 1: đòn kết liễu")]
        [SerializeField] private ParticleSystem shards;
        [SerializeField, Min(0)] private int shardCount = 34;
        [SerializeField] private ParticleSystem embers;
        [Tooltip("Chỉ phát khi chết vì rìu lửa")]
        [SerializeField, Min(0)] private int emberCount = 26;

        [Header("Nhịp 2: xác tan thành bụi tuyết")]
        [Tooltip("Shape của hệ này được gán vào hình con quái lúc chạy")]
        [SerializeField] private ParticleSystem dust;
        [Tooltip("Số hạt mỗi ô vuông diện tích con quái")]
        [SerializeField, Min(0f)] private float dustPerTile = 34f;
        [Tooltip("Số hạt ít nhất, cho quái nhỏ như nhện")]
        [SerializeField, Min(0)] private int dustMin = 70;
        [SerializeField, Min(0)] private int dustMax = 220;
        [Tooltip("Bắt đầu tan sau khi chết bao lâu. Quái mờ đi ở 1,0–1,3 giây (Death Deactivate Delay của EnemyHealth)")]
        [SerializeField, Min(0f)] private float dissolveDelay = 0.8f;
        [SerializeField, Min(0.01f)] private float dissolveDuration = 0.5f;

        [SerializeField, Min(0.1f)] private float destroyAfter = 3.5f;

        public void Play(SpriteRenderer body, DamageData hit)
        {
            Bounds b = body.bounds;
            Vector2 dir = hit.KnockbackDirection.sqrMagnitude > 0.01f ? hit.KnockbackDirection.normalized : Vector2.up;
            Burst(shards, shardCount, b, dir, 1.5f, 6.5f);
            if (hit.DamageType == DamageType.Fire) Burst(embers, emberCount, b, Vector2.up, 1f, 4f);
            StartCoroutine(Dissolve(body));
            Destroy(gameObject, destroyAfter);
        }

        private static void Burst(ParticleSystem system, int count, Bounds area, Vector2 dir, float slow, float fast)
        {
            if (system == null) return;
            for (int i = 0; i < count; i++)
            {
                Vector2 spread = Quaternion.Euler(0f, 0f, Random.Range(-65f, 65f)) * dir;
                system.Emit(new ParticleSystem.EmitParams
                {
                    position = (Vector2)area.center + Vector2.Scale(Random.insideUnitCircle * 0.3f, area.size),
                    velocity = spread * Random.Range(slow, fast) + Vector2.up * Random.Range(0.5f, 2.5f)
                }, 1);
            }
        }

        private IEnumerator Dissolve(SpriteRenderer body)
        {
            yield return new WaitForSeconds(dissolveDelay);
            if (dust == null || body == null || !body.gameObject.activeInHierarchy) yield break;

            ParticleSystem.ShapeModule shape = dust.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.SpriteRenderer;
            shape.meshShapeType = ParticleSystemMeshShapeType.Triangle;
            shape.spriteRenderer = body;

            Vector2 size = body.bounds.size;
            float total = Mathf.Clamp(dustPerTile * size.x * size.y, dustMin, Mathf.Max(dustMin, dustMax)), sent = 0f;
            for (float t = 0f; t < dissolveDuration; t += Time.deltaTime)
            {
                if (body == null || !body.gameObject.activeInHierarchy) yield break;
                float due = total * Mathf.Clamp01(t / dissolveDuration);
                int n = Mathf.FloorToInt(due - sent);
                if (n > 0) dust.Emit(n);
                sent += n;
                yield return null;
            }
        }
    }
}
