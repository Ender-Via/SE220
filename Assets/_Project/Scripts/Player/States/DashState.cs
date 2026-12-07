using UnityEngine;
using Woodcutter.Core;

namespace Woodcutter.Player.States
{
    /// <summary>
    /// Tr?ng thái Dash c?a ?á Vàng (SRS FR-ABL-02):
    /// - L??t ngang ?úng quãng ???ng AbilitiesStatsSO.dashDistance trong dashDuration.
    /// - Khóa tr?ng l?c trong lúc l??t, có I-frame và v?t bóng m?.
    /// - Trên không ch? dùng 1 l?n m?i l?n r?i ??t, t? n?p l?i khi ch?m ??t.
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

            // H??ng dash: theo phím di chuy?n ngang n?u ?ang gi?, ng??c l?i theo h??ng nhân v?t ?ang nhìn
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

            // B?t I-frame trong su?t th?i gian l??t
            context.EnableIFrames();

            // Fallback sang animation "Dodge" cho ??n khi AC_WoodcutterV2 có state "Dash"
            string visualState = context.HasAnimatorState("Dash") ? "Dash" : "Dodge";
            context.SetVisualState(visualState, new Color(1f, 0.9f, 0.35f));

            // Khóa tr?ng l?c và áp v?n t?c ngang t?c thì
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

            // Gi? ?n ??nh v?n t?c ngang và không r?i trong su?t th?i gian dash
            context.Rigidbody.linearVelocity = new Vector2(dashDir * dashSpeed, 0f);
        }

        public override void HandleJumpPressed()
        {
            // H? tr? Jump Buffer n?u ng??i ch?i b?m nh?y ngay tr??c khi k?t thúc dash trên ??t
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
                // Ng?n l?i d?ng dash t? mép b? ra không trung r?i air-dash thêm l?n n?a
                context.CanAirDash = false;

                // Gi? ?à di chuy?n t?i ?a b?ng maxRunSpeed n?u ?ang gi? h??ng ?? ?áp qua khe m??t mà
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

            // Fail-safe: luôn t?t I-frame và khôi ph?c tr?ng l?c dù b? ng?t ??t ng?t (ch?t, chuy?n phòng...)
            context.DisableIFrames();
            context.Rigidbody.gravityScale = context.Stats.fallingGravity;

            // ??ng b? l?i h??ng nhìn n?u ng??i ch?i ?ã ??o phím h??ng trong lúc l??t
            context.SyncFacingWithInput();
        }
    }
}