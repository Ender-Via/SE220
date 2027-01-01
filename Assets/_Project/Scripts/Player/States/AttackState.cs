using UnityEngine;
using Woodcutter.Audio;
using Woodcutter.Core;

namespace Woodcutter.Player.States
{
    /// <summary>
    /// Trạng thái tấn công (Attack).
    /// Hỗ trợ cả tấn công trên mặt đất và trên không:
    /// - Trên mặt đất: Phanh dừng di chuyển ngang, khóa hành động trong attackDuration.
    /// - Trên không: Khóa hoàn toàn trọng lực (gravityScale = 0), đứng im hoàn toàn tại chỗ (linearVelocity = 0, không recoil),
    ///   chỉ được tấn công MỘT lần duy nhất trong không trung. Tấn công xong mới cho rơi tiếp.
    /// </summary>
    public class AttackState : CharacterBaseState
    {
        private float attackTimer;
        private bool isAirAttack;
        private float comboWindowTimer;
        private float chargeTimer;

        // Trạng thái đòn đánh
        private int currentComboStep; // 1 hoặc 2
        private bool isCharging;
        private bool hasFiredHeavyAttack;
        private bool nextComboBuffered;

        public AttackState(CharacterContext context, StateMachine stateMachine) : base(context, stateMachine) { }

        public override void Enter()
        {
            // Khởi tạo mặc định là Combo 1
            currentComboStep = 1;
            nextComboBuffered = false;
            isCharging = true; // Bắt đầu sạc đòn nặng
            hasFiredHeavyAttack = false;
            chargeTimer = 0f;

            // Setup thời gian cho đòn thường (sẽ bị ghi đè nếu tung đòn nặng)
            attackTimer = context.CombatStats.attackDuration;
            comboWindowTimer = context.CombatStats.comboWindow;

            isAirAttack = !context.CheckGrounded();
            if (isAirAttack)
            {
                context.Rigidbody.gravityScale = 0f;
                context.Rigidbody.linearVelocity = Vector2.zero;
                isCharging = false;

                // Đánh trên không không sạc được -> Phát luôn dáng Combo 1
                context.SetVisualState("Attack1", Color.white);
                GameAudioManager.Instance?.PlayAxeSwing(0);
                context.PerformAttackHitbox(context.CombatStats.combo1Damage, DamageType.Normal, 5f);
            }
            else
            {
                context.Rigidbody.linearVelocity = new Vector2(0f, context.Rigidbody.linearVelocity.y);

                // Mặc định dưới đất luôn bắt đầu bằng frame lấy đà của đòn nặng
                context.SetVisualState("HeavyCharge", Color.white);
            }
        }

        public override void LogicUpdate()
        {
            float dt = Time.deltaTime;

            // 0. Bấm lăn lúc còn hồi lăn thì phím được nhớ: hết hồi giữa đòn (dưới đất) là lăn ngay, không để phím hết hạn
            if (!isAirAttack && context.TryConsumeBufferedRoll())
            {
                return;
            }

            // 1. Xử lý sạc đòn nặng
            if (isCharging)
            {
                chargeTimer += dt;
                if (chargeTimer >= context.CombatStats.heavyChargeTime && !hasFiredHeavyAttack)
                {
                    FireHeavyAttack();
                }
                return;
            }

            attackTimer -= dt;

            // 2. Khi hết thời gian thi triển đòn
            if (attackTimer <= 0f)
            {
                // Chỉ nhịp 1 dưới đất mới buffer sang nhịp 2
                if (!isAirAttack && !hasFiredHeavyAttack && currentComboStep == 1)
                {
                    if (nextComboBuffered)
                    {
                        FireComboStep2();
                        return;
                    }

                    // Đang chờ nhịp 2 mà người chơi bấm đi hoặc nhảy -> thoát đòn luôn, không đứng chờ hết cửa sổ
                    if (Mathf.Abs(context.CurrentInputVector.x) > 0.05f || context.HasBufferedJump())
                    {
                        FinishAttackSequence();
                        return;
                    }

                    // Chờ người chơi bấm bồi trong cửa sổ combo
                    comboWindowTimer -= dt;
                    if (comboWindowTimer <= 0f)
                    {
                        FinishAttackSequence();
                    }
                    return;
                }

                // Nhịp 2, Đòn nặng và Đòn trên không: thoát state ngay khi hết đòn
                FinishAttackSequence();
            }
        }

        public override void PhysicsUpdate()
        {
            if (isAirAttack)
            {
                // Giữ vị trí đóng băng tuyệt đối trong suốt thời gian tấn công trên không
                context.Rigidbody.linearVelocity = Vector2.zero;
            }
        }

        public override void HandleJumpPressed()
        {
            context.RegisterJumpBuffer();
        }

        /// <summary>
        /// Lăn huỷ đòn: dưới đất bấm lăn lúc nào cũng lăn ngay (đang nạp đòn nặng, sau nhát chém, lúc chờ nhịp 2).
        /// Đòn trên không không huỷ được: nhớ phím, chạm đất là lăn.
        /// </summary>
        public override void HandleDodgePressed()
        {
            if (isAirAttack) context.RegisterRollBuffer();
            else context.RequestRoll();
        }

        public override void HandleDashPressed()
        {
            if (!context.HasYellowStone()) return;
            if (isAirAttack) context.RegisterRollBuffer();
            else context.RequestDash();
        }

        public override void HandleAttackPressed()
        {
            // Cho phép buffer Combo 2 nếu đang chém nhịp 1
            if (!isCharging && !hasFiredHeavyAttack && currentComboStep == 1)
            {
                nextComboBuffered = true;
                Debug.Log("-> Đã nhận lệnh bấm bồi (Buffer) cho Combo 2!");
            }
        }

        private void FireComboStep2()
        {
            currentComboStep = 2;
            nextComboBuffered = false;

            // Cài đặt thời gian cho đòn 2
            attackTimer = context.CombatStats.attackDuration;

            context.SetVisualState("Attack2", new Color(1f, 0f, 0f)); // Đỏ đậm cho Combo 2
            GameAudioManager.Instance?.PlayAxeSwing(1);

            context.PerformAttackHitbox(context.CombatStats.combo2Damage, DamageType.Normal, 6f);
            Debug.Log("Tung đòn Combo 2!");
        }

        private void FireHeavyAttack()
        {
            isCharging = false;
            hasFiredHeavyAttack = true;

            // Tùy chỉnh thời gian thi triển đòn nặng (tạm dùng attackDuration gốc)
            attackTimer = context.CombatStats.attackDuration * 1.5f;

            context.SetVisualState("HeavyAttack", new Color(0.5f, 0f, 0.5f)); // Tím cho đòn nặng
            GameAudioManager.Instance?.PlayAxeHeavy();

            context.PerformAttackHitbox(context.CombatStats.heavyDamage, DamageType.Heavy, 9f);
            Debug.Log("Tung đòn Nặng (Phá khiên)!");
        }

        private void FinishAttackSequence()
        {
            if (context.CheckGrounded())
            {
                if (isAirAttack)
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

        // Người chơi thả nút chém
        public override void HandleAttackReleased()
        {
            if (isCharging && !hasFiredHeavyAttack)
            {
                isCharging = false;

                // Nếu nhả phím sớm trước khi sạc đủ -> Tung Combo 1 bình thường
                if (chargeTimer < context.CombatStats.heavyChargeTime)
                {
                    context.SetVisualState("Attack1", new Color(1f, 0.5f, 0.5f));
                    // Cấp lại thời gian đánh vì lúc nãy bị đóng băng bởi isCharging
                    attackTimer = context.CombatStats.attackDuration;
                    GameAudioManager.Instance?.PlayAxeSwing(0);

                    context.PerformAttackHitbox(context.CombatStats.combo1Damage, DamageType.Normal, 5f);
                    Debug.Log("Tung đòn Combo 1!");
                }
            }
        }

        public override void Exit()
        {
            // Trả lại trọng lực rơi chuẩn khi kết thúc đòn tấn công trên không
            if (isAirAttack)
            {
                context.Rigidbody.gravityScale = context.Stats.fallingGravity;
            }

            // Đảm bảo cờ sạc đòn được tắt khi thoát state
            isCharging = false;
        }
    }
}