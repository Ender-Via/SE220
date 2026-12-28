using UnityEngine;
using UnityEngine.SceneManagement;
using Woodcutter.Core;
using Woodcutter.Enemies;

namespace Woodcutter.VFX
{
    /// <summary>
    /// Gắn lên quái (cùng chỗ với EnemyHealth): khi quái chết thì sinh hiệu ứng vỡ vụn dùng chung.
    /// Hiệu ứng là đối tượng riêng vì quái bị tắt ngay sau animation chết.
    /// Quái mới chỉ cần thêm component này và kéo prefab PF_VFX_EnemyDeath vào.
    /// </summary>
    [RequireComponent(typeof(EnemyHealth))]
    public class EnemyDeathVFX : MonoBehaviour
    {
        [SerializeField] private EnemyDeathEffect effectPrefab;

        private EnemyHealth health;
        private DamageData lastHit;

        private void Awake() => health = GetComponent<EnemyHealth>();

        private void OnEnable()
        {
            health.OnDamaged += RememberHit;
            health.OnDied += Spawn;
        }

        private void OnDisable()
        {
            health.OnDamaged -= RememberHit;
            health.OnDied -= Spawn;
        }

        private void RememberHit(DamageData hit, int _) => lastHit = hit;

        private void Spawn()
        {
            SpriteRenderer body = GetComponentInChildren<SpriteRenderer>();
            if (effectPrefab == null || body == null) return;
            EnemyDeathEffect effect = Instantiate(effectPrefab, body.bounds.center, Quaternion.identity);
            SceneManager.MoveGameObjectToScene(effect.gameObject, gameObject.scene); // mất theo phòng khi chuyển phòng
            effect.Play(body, lastHit);
        }
    }
}
