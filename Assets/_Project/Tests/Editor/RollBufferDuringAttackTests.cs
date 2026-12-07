using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Woodcutter.Core;
using Woodcutter.Data;
using Woodcutter.Player;

namespace Woodcutter.Tests
{
    /// <summary>
    /// Bấm lăn lúc còn hồi lăn trong đòn chém / rìu lửa dưới đất (review PR #33):
    /// - hồi lăn xong khi phím còn được nhớ → lăn ngay ở LogicUpdate kế tiếp;
    /// - hồi lăn dài hơn thời gian nhớ phím → phím hết hạn, không tự lăn muộn.
    /// Chạy ở Test Runner → EditMode. Time.time đứng yên trong EditMode nên test dời mốc lần lăn trước
    /// và bộ đếm nhớ phím bằng reflection thay vì chờ thời gian thật.
    /// </summary>
    public class RollBufferDuringAttackTests
    {
        private const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;

        private GameObject player;
        private GameObject ground;
        private CharacterContext ctx;
        private PlayerStatsSO stats;
        private PlayerCombatStatsSO combat;
        private AbilitiesStatsSO abilities;

        [SetUp]
        public void SetUp()
        {
            stats = ScriptableObject.CreateInstance<PlayerStatsSO>();
            stats.rollCooldown = 0.5f;
            stats.rollBufferTime = 0.1f;
            combat = ScriptableObject.CreateInstance<PlayerCombatStatsSO>();
            abilities = ScriptableObject.CreateInstance<AbilitiesStatsSO>();

            ground = new GameObject("Ground");
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.AddComponent<BoxCollider2D>().size = new Vector2(20f, 1f);

            player = new GameObject("Player_Test");
            player.transform.position = new Vector3(0f, 0.5f, 0f);
            var rb = player.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            player.AddComponent<BoxCollider2D>().size = new Vector2(0.8f, 1f);
            ctx = player.AddComponent<CharacterContext>();

            var feet = new GameObject("GroundCheck").transform;
            feet.SetParent(player.transform, false);
            feet.localPosition = new Vector3(0f, -0.5f, 0f);
            ctx.GroundCheckPoint = feet;

            SetField("stats", stats);
            SetField("combatStats", combat);
            SetField("abilitiesStats", abilities);
            // EditMode: AddComponent không gọi Awake
            typeof(CharacterContext).GetMethod("Awake", Priv).Invoke(ctx, null);
            Physics2D.SyncTransforms();
            Assume.That(ctx.CheckGrounded(), "Nhân vật test phải đứng trên đất");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(player);
            Object.DestroyImmediate(ground);
            Object.DestroyImmediate(stats);
            Object.DestroyImmediate(combat);
            Object.DestroyImmediate(abilities);
        }

        private void SetField(string name, object value) => typeof(CharacterContext).GetField(name, Priv).SetValue(ctx, value);

        /// <summary>Lần lăn trước cách đây bao lâu (giây). rollCooldown - x = còn x giây hồi.</summary>
        private void SetRollCooldownLeft(float secondsLeft) =>
            SetField("lastRollTime", Time.time - stats.rollCooldown + secondsLeft);

        private void ExpireRollBuffer() =>
            typeof(CharacterContext).GetProperty(nameof(CharacterContext.RollBufferTimer))
                .SetValue(ctx, 0f);

        private void StartAttack()
        {
            ctx.StateMachine.Initialize(ctx.AttackState);
            ctx.AttackState.HandleAttackReleased(); // nhả sớm: chém nhịp 1 dưới đất
        }

        private void StartFireAxe() => ctx.StateMachine.Initialize(ctx.FireAxeState);

        // ---------------- Đòn thường ----------------

        [Test]
        public void Attack_CooldownEndsWhileBuffered_RollsOnNextUpdate()
        {
            StartAttack();
            SetRollCooldownLeft(0.05f);
            ctx.AttackState.HandleDodgePressed();
            Assert.AreSame(ctx.AttackState, ctx.StateMachine.CurrentState, "Còn hồi lăn: chưa được lăn");
            Assert.IsTrue(ctx.HasBufferedRoll(), "Phím lăn phải được nhớ");

            SetRollCooldownLeft(0f); // hết hồi, phím vẫn còn nhớ
            ctx.AttackState.LogicUpdate();
            Assert.AreSame(ctx.RollState, ctx.StateMachine.CurrentState);
        }

        [Test]
        public void Attack_WhileChargingHeavy_CooldownEnds_Rolls()
        {
            ctx.StateMachine.Initialize(ctx.AttackState); // đang giữ phím, nạp đòn nặng
            SetRollCooldownLeft(0.05f);
            ctx.AttackState.HandleDodgePressed();

            SetRollCooldownLeft(0f);
            ctx.AttackState.LogicUpdate();
            Assert.AreSame(ctx.RollState, ctx.StateMachine.CurrentState);
        }

        [Test]
        public void Attack_CooldownLongerThanBuffer_NoLateRoll()
        {
            StartAttack();
            SetRollCooldownLeft(0.3f);
            ctx.AttackState.HandleDodgePressed();

            ExpireRollBuffer();       // 0,1 s trôi qua: phím hết hạn
            SetRollCooldownLeft(0f);  // hồi lăn mới xong sau đó
            ctx.AttackState.LogicUpdate();
            Assert.AreNotSame(ctx.RollState, ctx.StateMachine.CurrentState);
        }

        [Test]
        public void Attack_NoCooldown_RollsImmediately()
        {
            StartAttack();
            ctx.AttackState.HandleDodgePressed();
            Assert.AreSame(ctx.RollState, ctx.StateMachine.CurrentState);
        }

        // ---------------- Rìu lửa ----------------

        [Test]
        public void FireAxe_CooldownEndsWhileBuffered_RollsOnNextUpdate()
        {
            StartFireAxe();
            SetRollCooldownLeft(0.05f);
            ctx.FireAxeState.HandleDodgePressed();
            Assert.AreSame(ctx.FireAxeState, ctx.StateMachine.CurrentState);
            Assert.IsTrue(ctx.HasBufferedRoll());

            SetRollCooldownLeft(0f);
            ctx.FireAxeState.LogicUpdate();
            Assert.AreSame(ctx.RollState, ctx.StateMachine.CurrentState);
        }

        [Test]
        public void FireAxe_CooldownLongerThanBuffer_NoLateRoll()
        {
            StartFireAxe();
            SetRollCooldownLeft(0.3f);
            ctx.FireAxeState.HandleDodgePressed();

            ExpireRollBuffer();
            SetRollCooldownLeft(0f);
            ctx.FireAxeState.LogicUpdate();
            Assert.AreNotSame(ctx.RollState, ctx.StateMachine.CurrentState);
        }
    }
}
