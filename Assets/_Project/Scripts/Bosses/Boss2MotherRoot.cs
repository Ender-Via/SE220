using UnityEngine;
using Woodcutter.Core;

namespace Woodcutter.Bosses
{
    /// <summary>Rễ mẹ của tay xanh: đứng yên gọi chồi tấn công, trúng một nhát rìu bất kỳ là héo (SRS 6.3).</summary>
    public sealed class Boss2MotherRoot : MonoBehaviour, IDamageable
    {
        public Collider2D Box { get; set; }
        public SpriteRenderer Body { get; private set; }
        public bool Cut { get; private set; }

        void Awake() => Body = GetComponent<SpriteRenderer>();

        public bool TakeDamage(DamageData hit)
        {
            if (Cut || hit.Amount <= 0) return false;
            Wither();
            return true;
        }

        public void Wither()
        {
            Cut = true;
            Box.enabled = false;
        }
    }
}
