using UnityEngine;
using Woodcutter.Audio;
using Woodcutter.Core;

namespace Woodcutter.Player.States
{
    /// <summary>
    /// Trạng thái tung kỹ năng Rìu Lửa - Đá Đỏ (FR-ABL-01).
    /// Gây sát thương hệ Lửa (DamageType.Fire): x2 lên quái băng, phá khiên, làm tan băng,
    /// đốt mạng nhện/dây leo và thắp đống lửa.
    /// </summary>
    public class FireAxeState : CharacterBaseState
    {
        private const string FireAxeAnimState = "FireAxe";
        private const string FallbackAnimState = "Attack1";
        private const float FireAxeKnockback = 7f;

        private float castTimer;
        private bool isAirCast;

        public FireAxeState(CharacterContext context, StateMachine stateMachine) : base(context, stateMachine) { }

        public override void Enter()
        {
            context.MarkFireAxeUsed();

            castTimer = context.CombatStats != null ? context.CombatStats.attackDuration : 0.45f;
            isAirCast = !context.CheckGrounded();

            if (isAirCast)
            {
                context.Rigidbody.gravityScale = 0f;
                context.Rigidbody.linearVelocity = Vector2.zero;
            }
            else
            {
                context.Rigidbody.linearVelocity = new Vector2(0f, context.Rigidbody.linearVelocity.y);
            }

            // Ưu tiên animation FireAxe nếu Art đã thêm vào AC_Woodcutter, nếu chưa thì dùng tạm Attack1
            string animState = context.HasAnimatorState(FireAxeAnimState) ? FireAxeAnimState : FallbackAnimState;
            context.SetVisualState(animState, Color.white);

            // Phát âm thanh Rìu Lửa (FR-AUD-02)
            GameAudioManager.Instance?.PlayFireAxe();

            int damage = context.AbilitiesStats != null ? context.AbilitiesStats.fireAxeDamage : 2;
            context.PerformAttackHitbox(damage, DamageType.Fire, FireAxeKnockback);

            if (isAirCast)
            {
                context.CanAirAttack = false;
                context.Rigidbody.gravityScale = 0f;
                context.Rigidbody.linearVelocity = Vector2.zero;
            }
        }

        public override void LogicUpdate()
        {
            // Phím lăn được nhớ lúc còn hồi lăn: hết hồi giữa đòn (dưới đất) là lăn ngay
            if (!isAirCast && context.TryConsumeBufferedRoll())
            {
                return;
            }

            castTimer -= Time.deltaTime;
            if (castTimer <= 0f)
            {
                FinishCast();
            }
        }

        public override void PhysicsUpdate()
        {
            if (isAirCast)
            {
                context.Rigidbody.linearVelocity = Vector2.zero;
            }
            else if (context.Rigidbody != null)
            {
                context.Rigidbody.linearVelocity = new Vector2(0f, context.Rigidbody.linearVelocity.y);
            }
        }

        public override void HandleJumpPressed()
        {
            context.RegisterJumpBuffer();
        }

        /// <summary>Lăn huỷ đòn rìu lửa (dưới đất). Sát thương đã gây lúc vào state nên không mất đòn.</summary>
        public override void HandleDodgePressed()
        {
            if (isAirCast) context.RegisterRollBuffer();
            else context.RequestRoll();
        }

        public override void HandleDashPressed()
        {
            if (!context.HasYellowStone()) return;
            if (isAirCast) context.RegisterRollBuffer();
            else context.RequestDash();
        }

        public override void Exit()
        {
            if (isAirCast && context.Rigidbody != null)
            {
                context.Rigidbody.gravityScale = context.Stats.fallingGravity;
            }
        }

        private void FinishCast()
        {
            if (context.CheckGrounded())
            {
                if (isAirCast)
                {
                    GameAudioManager.Instance?.PlayLandSnow();
                }
                context.HandleLandingTransition();
            }
            else
            {
                context.FallState.SetCoyoteTime(false);
                stateMachine.ChangeState(context.FallState);
            }
        }
    }
}