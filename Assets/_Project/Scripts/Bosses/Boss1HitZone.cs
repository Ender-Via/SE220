using UnityEngine;
using Woodcutter.Core;

namespace Woodcutter.Bosses
{
    /// <summary>
    /// Vùng bị chém của Boss 1 (HandHurtbox ở tay, BodyHurtbox ở thân). Boss1Controller tự gắn lúc Awake.
    /// Mỗi vùng là một IDamageable riêng nên rìu của người chơi luôn tìm thấy vùng chém trước khi
    /// gặp các collider khác của boss (touchbox, hitbox nắm đấm), những collider này không nhận sát thương.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public sealed class Boss1HitZone : MonoBehaviour, IDamageable
    {
        public enum Kind { Hand, Body }

        [SerializeField] private Kind kind;
        private Boss1Controller boss;

        public Kind ZoneKind => kind;

        public void Init(Boss1Controller owner, Kind zoneKind)
        {
            boss = owner;
            kind = zoneKind;
        }

        private void Awake()
        {
            if (boss == null) boss = GetComponentInParent<Boss1Controller>();
        }

        public bool TakeDamage(DamageData damageData) => boss != null && boss.TakeZoneDamage(kind, damageData);
    }
}
