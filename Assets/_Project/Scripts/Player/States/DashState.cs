using UnityEngine;
using Woodcutter.Audio;
using Woodcutter.Core;

namespace Woodcutter.Player.States
{
    /// <summary>
    /// Trạng thái Dash của Đá Vàng (SRS FR-ABL-02):
    /// - Lướt ngang đúng quãng đường AbilitiesStatsSO.dashDistance trong dashDuration.
    /// - Khóa trọng lực trong lúc lướt, có I-frame và vết bóng mờ.
    /// - Trên không chỉ dùng 1 lần mỗi lần rời đất, tự nạp lại khi chạm đất.
    /// </summary>
    public class DashState : CharacterBaseState
    {
        private float dashTimer;
        private float dashSpeed;
        private float dashDir;
        private bool isAirDash;

        public void Prepare(bool airDash)
        {
            isAirDash = airDash;
        }

        public DashState(CharacterContext context, StateMachine stateMachine) : base(context, stateMachine) { }

        public override void Enter()
        {
            base.Enter();

            float distance = context.AbilitiesStats.dashDistance;
            float duration = Mathf.Max(0.01f, context.AbilitiesStats.dashDuration);

            dashTimer = duration;
            dashSpeed = distance / duration;

            // Dùng đúng kết quả phân loại lúc cấp quyền, không gọi lại CheckGrounded()
            if (isAirDash)
            {
                context.CanAirDash = false;
            }
            else
            {
                context.MarkRollUsed();
            }

            // Hướng dash: theo phím di chuyển ngang nếu đang giữ, ngược lại theo hướng nhân vật đang nhìn
            float inputX = context.CurrentInputVector.x;
            if (Mathf.Abs(inputX) > 0.05f)
            {
                dashDir = Mathf.Sign(inputX);
                context.SetFacingDirection(dashDir > 0f);
            }
            else
            {
                dashDir = context.IsFacingRight ? 1f : -1f;
            }

            // Bật I-frame trong suốt thời gian lướt
            context.EnableIFrames();

            // Fallback sang animation "Dodge" cho đến khi AC_WoodcutterV2 có state "Dash"
            string visualState = context.HasAnimatorState("Dash") ? "Dash" : "Dodge";
            context.SetVisualState(visualState, new Color(1f, 0.9f, 0.35f));

            // Phát âm thanh Dash (FR-AUD-02)
            GameAudioManager.Instance?.PlayDash();

            // Khóa trọng lực và áp vận tốc ngang tức thì
            context.Rigidbody.gravityScale = 0f;
            context.Rigidbody.linearVelocity = new Vector2(dashDir * dashSpeed, 0f);
        }

        public override void LogicUpdate()
        {
            base.LogicUpdate();

            dashTimer -= Time.deltaTime;
            if (dashTimer <= 0f)
            {
                FinishDash();
            }
        }

        public override void PhysicsUpdate()
        {
            base.PhysicsUpdate();

            // Giữ ổn định vận tốc ngang và không rơi trong suốt thời gian dash
            context.Rigidbody.linearVelocity = new Vector2(dashDir * dashSpeed, 0f);
        }

        public override void HandleJumpPressed()
        {
            // Hỗ trợ Jump Buffer nếu người chơi bấm nhảy ngay trước khi kết thúc dash trên đất
            context.RegisterJumpBuffer();
        }

        private void FinishDash()
        {
            bool grounded = context.CheckGrounded();

            if (grounded)
            {
                context.CanAirAttack = true;
                context.CanAirDash = true;
                context.Rigidbody.linearVelocity = new Vector2(0f, 0f);
                context.HandleLandingTransition();
            }
            else
            {
                // Ngăn lợi dụng dash từ mép bệ ra không trung rồi air-dash thêm lần nữa
                context.CanAirDash = false;

                // Giữ đà di chuyển tối đa bằng maxRunSpeed nếu đang giữ hướng để đáp qua khe mượt mà
                float inputX = context.CurrentInputVector.x;
                float exitVelX = Mathf.Abs(inputX) > 0.05f
                    ? Mathf.Sign(inputX) * context.Stats.maxRunSpeed
                    : 0f;

                context.Rigidbody.linearVelocity = new Vector2(exitVelX, 0f);
                context.FallState.SetCoyoteTime(false);
                stateMachine.ChangeState(context.FallState);
            }
        }

        public override void Exit()
        {
            base.Exit();

            // Fail-safe: luôn tắt I-frame và khôi phục trọng lực dù bị ngắt đột ngột (chết, chuyển phòng...)
            context.DisableIFrames();
            context.Rigidbody.gravityScale = context.Stats.fallingGravity;

            // Đồng bộ lại hướng nhìn nếu người chơi đã đảo phím hướng trong lúc lướt
            context.SyncFacingWithInput();
        }
    }
}