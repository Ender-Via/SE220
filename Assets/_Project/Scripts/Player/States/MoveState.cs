using UnityEngine;
using Woodcutter.Audio;
using Woodcutter.Core;

namespace Woodcutter.Player.States
{
    /// <summary>
    /// Trạng thái di chuyển trên mặt đất (Move).
    /// Áp dụng thời gian tăng tốc 0.08s và giảm tốc 0.06s theo SRS Mục 5.1.
    /// </summary>
    public class MoveState : CharacterBaseState
    {
        private float footstepTimer;
        private const float FootstepInterval = 0.32f; // Chỉnh nhanh/chậm cho khớp nhịp animation Run

        public MoveState(CharacterContext context, StateMachine stateMachine) : base(context, stateMachine) { }

        public override void Enter()
        {
            footstepTimer = 0f;
            context.SetVisualState("Run", new Color(0.35f, 0.75f, 1f)); // Xanh dương nhạt
        }

        public override void LogicUpdate()
        {
            // Nếu bước ra khỏi mép bệ -> rơi xuống kèm Coyote time
            if (!context.CheckGrounded())
            {
                context.FallState.SetCoyoteTime(true);
                stateMachine.ChangeState(context.FallState);
                return;
            }

            // Phím lăn bấm lúc đang hồi lăn -> lăn ngay khi hết hồi
            if (context.TryConsumeBufferedRoll()) return;

            // Nếu người chơi nhả phím di chuyển -> quay về Idle
            if (Mathf.Abs(context.CurrentInputVector.x) <= 0.05f)
            {
                stateMachine.ChangeState(context.IdleState);
                return;
            }

            // Phát tiếng bước chân trên tuyết định kỳ khi đang chạy trên mặt đất
            footstepTimer -= Time.deltaTime;
            if (footstepTimer <= 0f)
            {
                GameAudioManager.Instance?.PlayFootstepSnow(true);
                footstepTimer = FootstepInterval;
            }
        }

        public override void PhysicsUpdate()
        {
            // Tăng tốc mượt mà theo accelerationTime (SRS 5.1)
            float newX = context.ComputeHorizontalVelocity(context.CurrentInputVector.x);
            context.Rigidbody.linearVelocity = new Vector2(newX, context.Rigidbody.linearVelocityY);
        }

        public override void HandleJumpPressed()
        {
            // CHỈ CHO PHÉP NHẢY KHI THẬT SỰ CHẠM ĐẤT
            if (context.CheckGrounded())
            {
                stateMachine.ChangeState(context.JumpState);
            }
        }

        public override void HandleAttackPressed()
        {
            stateMachine.ChangeState(context.AttackState);
        }

        public override void HandleDodgePressed()
        {
            context.RequestRoll();
        }

        public override void HandleDashPressed()
        {
            context.RequestDash();
        }

        public override void HandleFireAxePressed()
        {
            if (context.CanUseFireAxe())
            {
                stateMachine.ChangeState(context.FireAxeState);
            }
        }

        public override void HandlePlantSeedPressed()
        {
            context.TryPlantSeed();
        }
    }
}