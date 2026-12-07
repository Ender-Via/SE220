using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Woodcutter.Bosses;
using Woodcutter.Core;
using Woodcutter.Data;

namespace Woodcutter.Tests
{
    /// <summary>
    /// Một nhát rìu trúng nhiều vùng của Boss 1 (thân + tay cắm đất) chỉ trừ máu một lần, theo vùng ưu tiên nhất,
    /// không phụ thuộc thứ tự collider (review PR #34). Chạy ở Test Runner → EditMode.
    /// Trong EditMode, AddComponent không gọi Awake nên test tự đặt stats, máu, trạng thái tay.
    /// </summary>
    public class Boss1HitZoneTests
    {
        private const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;

        private GameObject bossGo;
        private GameObject axe;
        private Boss1StatsSO stats;
        private Boss1Controller boss;

        [SetUp]
        public void SetUp()
        {
            stats = ScriptableObject.CreateInstance<Boss1StatsSO>();
            stats.maxHealth = 40;
            stats.stuckHandDamageMultiplier = 2f;
            stats.fireDamageMultiplier = 2f;
            stats.phase2Threshold = 0.5f;

            bossGo = new GameObject("Boss1_Test");
            boss = bossGo.AddComponent<Boss1Controller>();
            Set("stats", stats);
            typeof(Boss1Controller).GetProperty(nameof(Boss1Controller.CurrentHp))
                .SetValue(boss, stats.maxHealth);

            axe = new GameObject("Player_Axe");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(bossGo);
            Object.DestroyImmediate(axe);
            Object.DestroyImmediate(stats);
        }

        private void Set(string field, object value) => typeof(Boss1Controller).GetField(field, Priv).SetValue(boss, value);

        private DamageData Hit(DamageType type = DamageType.Normal, GameObject source = null) =>
            new DamageData(1, type, Vector2.zero, Vector2.left, 0f, source != null ? source : axe);

        [Test]
        public void StuckHand_BodyThenHand_DoubleDamageOnce()
        {
            Set("handsStuck", true);
            Assert.IsTrue(boss.TakeZoneDamage(Boss1HitZone.Kind.Body, Hit()));
            Assert.IsTrue(boss.TakeZoneDamage(Boss1HitZone.Kind.Hand, Hit()));
            boss.ResolvePendingHit();
            Assert.AreEqual(38, boss.CurrentHp);
        }

        [Test]
        public void StuckHand_HandThenBody_DoubleDamageOnce()
        {
            Set("handsStuck", true);
            Assert.IsTrue(boss.TakeZoneDamage(Boss1HitZone.Kind.Hand, Hit()));
            Assert.IsTrue(boss.TakeZoneDamage(Boss1HitZone.Kind.Body, Hit()));
            boss.ResolvePendingHit();
            Assert.AreEqual(38, boss.CurrentHp);
        }

        [Test]
        public void StuckHand_BothHandsAndBody_StillOnce()
        {
            Set("handsStuck", true);
            boss.TakeZoneDamage(Boss1HitZone.Kind.Body, Hit());
            boss.TakeZoneDamage(Boss1HitZone.Kind.Hand, Hit());
            boss.TakeZoneDamage(Boss1HitZone.Kind.Hand, Hit());
            boss.TakeZoneDamage(Boss1HitZone.Kind.Body, Hit());
            boss.ResolvePendingHit();
            Assert.AreEqual(38, boss.CurrentHp);
        }

        [Test]
        public void HandsFree_BodyAndHand_NormalDamageOnce()
        {
            boss.TakeZoneDamage(Boss1HitZone.Kind.Hand, Hit());
            boss.TakeZoneDamage(Boss1HitZone.Kind.Body, Hit());
            boss.ResolvePendingHit();
            Assert.AreEqual(39, boss.CurrentHp);
        }

        [Test]
        public void FireAxe_StuckHandAndBody_BothMultipliersOnce()
        {
            Set("handsStuck", true);
            boss.TakeZoneDamage(Boss1HitZone.Kind.Body, Hit(DamageType.Fire));
            boss.TakeZoneDamage(Boss1HitZone.Kind.Hand, Hit(DamageType.Fire));
            boss.ResolvePendingHit();
            Assert.AreEqual(36, boss.CurrentHp); // 1 x2 lửa x2 tay cắm đất
        }

        [Test]
        public void DifferentSources_SameFrame_EachCounts()
        {
            var other = new GameObject("Other_Source");
            try
            {
                boss.TakeZoneDamage(Boss1HitZone.Kind.Body, Hit());
                boss.TakeZoneDamage(Boss1HitZone.Kind.Body, Hit(source: other));
                boss.ResolvePendingHit();
                Assert.AreEqual(38, boss.CurrentHp);
            }
            finally { Object.DestroyImmediate(other); }
        }

        [Test]
        public void Armored_NormalHitOnTwoZones_NoDamage_OneDeflect()
        {
            Set("armored", true);
            Set("armorHitsLeft", 3);
            int deflects = 0;
            boss.onArmorDeflect = new UnityEngine.Events.UnityEvent();
            boss.onArmorDeflect.AddListener(() => deflects++);

            Assert.IsFalse(boss.TakeZoneDamage(Boss1HitZone.Kind.Body, Hit()));
            Assert.IsFalse(boss.TakeZoneDamage(Boss1HitZone.Kind.Hand, Hit()));
            boss.ResolvePendingHit();

            Assert.AreEqual(40, boss.CurrentHp);
            Assert.AreEqual(1, deflects);
        }

        [Test]
        public void ResolveTwice_DoesNotDoubleApply()
        {
            boss.TakeZoneDamage(Boss1HitZone.Kind.Body, Hit());
            boss.ResolvePendingHit();
            boss.ResolvePendingHit();
            Assert.AreEqual(39, boss.CurrentHp);
        }
    }
}
