using System;
using System.Collections; 
using Unity.Cinemachine;
using UnityEngine;
using Woodcutter.Abilities.GreenStone;
using Woodcutter.Core;
using Woodcutter.Data;
using Woodcutter.Player.States;
using Woodcutter.World;
using Woodcutter.Audio;

namespace Woodcutter.Player
{
    /// <summary>
    /// Thực thể Context: Đóng vai trò là Trọng tài điều phối nhân vật.
    /// Nắm giữ các Component vật lý, nạp ScriptableObject thông số, khởi tạo FSM, và nối dây Event từ Broker sang State.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(PlayerHealth))]
    public class CharacterContext : MonoBehaviour
    {
        [Header("Components & References")]
        public Rigidbody2D Rigidbody;
        public SpriteRenderer SpriteRenderer;
        public Animator Animator;
        private HitFlash hitFlashComponent;
        private PlayerHealth playerHealth;
        [SerializeField] private PlayerInputBroker inputBroker;
        [SerializeField] private PlayerStatsSO stats;
        [SerializeField] private PlayerCombatStatsSO combatStats;
        [SerializeField] private AbilitiesStatsSO abilitiesStats;

        [Header("Ground Detection")]
        public Transform GroundCheckPoint;
        public Vector2 GroundCheckDimensions = new Vector2(0.8f, 0.15f);
        public LayerMask GroundLayerMask;

        [Header("Game Feel (FR-CMB-04)")]
        [Tooltip("Component tạo lực rung cho Cinemachine")]
        public CinemachineImpulseSource ImpulseSource;

        [Header("Seed Plant Feedback")]
        [SerializeField] private Color plantSeedFlashColor = new Color(0.25f, 0.9f, 0.5f);
        [SerializeField] private float plantSeedFlashDuration = 0.15f;

        // Dữ liệu thời gian thực
        public PlayerStatsSO Stats => stats;
        public PlayerCombatStatsSO CombatStats => combatStats;
        public AbilitiesStatsSO AbilitiesStats => abilitiesStats;
        public Vector2 CurrentInputVector { get; private set; }
        public bool IsFacingRight { get; private set; } = true;

        // Quản lý tấn công trên không: Trong không trung chỉ được tấn công 1 lần duy nhất
        public bool CanAirAttack { get; set; } = true;
        // Quản lý Dash trên không (SRS FR-ABL-02): 1 lần mỗi lần rời đất, nạp lại khi chạm đất
        public bool CanAirDash { get; set; } = true;

        // Quản lý Jump Buffer (SRS FR-MOV-03: Bộ đệm lệnh nhảy 0.1s)
        public float JumpBufferTimer { get; private set; }
        public float RollBufferTimer { get; private set; }

        // Khóa can thiệp vận tốc ngang tạm thời (dùng khi qua cửa có Arrival Velocity)
        private float horizontalControlOverrideTimer;

        // Cỗ máy FSM
        public StateMachine StateMachine { get; private set; }

        // BỘ NHỚ ĐỆM TRẠNG THÁI (State Caching - Zero GC Spikes trong suốt vòng lặp game)
        public IdleState IdleState { get; private set; }
        public MoveState MoveState { get; private set; }
        public JumpState JumpState { get; private set; }
        public FallState FallState { get; private set; }
        public AttackState AttackState { get; private set; }
        public RollState RollState { get; private set; }
        public DeathState DeathState { get; private set; }
        public FireAxeState FireAxeState { get; private set; }
        public DashState DashState { get; private set; }

        // Buffer kiểm tra va chạm mặt đất (Không sinh rác bộ nhớ)
        private readonly Collider2D[] groundHitBuffer = new Collider2D[8];

        private void Awake()
        {
            hitFlashComponent = GetComponent<HitFlash>();
            playerHealth = GetComponent<PlayerHealth>();

            if (Rigidbody == null) Rigidbody = GetComponent<Rigidbody2D>();
            if (SpriteRenderer == null) SpriteRenderer = GetComponent<SpriteRenderer>();
            if (inputBroker == null) inputBroker = GetComponent<PlayerInputBroker>();

            if (ImpulseSource == null)
                ImpulseSource = GetComponent<CinemachineImpulseSource>();
            if (Animator == null)
                Animator = GetComponentInChildren<Animator>();
            afterimageTrail = GetComponentInChildren<Woodcutter.VFX.AfterimageTrail>();

            // Chốt chặn an toàn: Dừng component nếu thiếu SO
            if (stats == null || combatStats == null || abilitiesStats == null)
            {
                Debug.LogError($"[CharacterContext] Chưa gán đủ Stats SO trên {gameObject.name}!", this);
                enabled = false;
                return;
            }

            // 1. Khởi tạo State Machine
            StateMachine = new StateMachine();

            // 2. Cấp phát bộ nhớ cho các State ĐÚNG 1 LẦN DUY NHẤT trong Awake
            IdleState = new IdleState(this, StateMachine);
            MoveState = new MoveState(this, StateMachine);
            JumpState = new JumpState(this, StateMachine);
            FallState = new FallState(this, StateMachine);
            AttackState = new AttackState(this, StateMachine);
            RollState = new RollState(this, StateMachine);
            DeathState = new DeathState(this, StateMachine);
            FireAxeState = new FireAxeState(this, StateMachine);
            DashState = new DashState(this, StateMachine);
        }

        private void Start()
        {
            // Bắt đầu vòng đời nhân vật ở trạng thái phù hợp với vị trí lúc xuất hiện
            if (CheckGrounded())
                StateMachine.Initialize(IdleState);
            else
                StateMachine.Initialize(FallState);
        }

        private void OnEnable()
        {
            // 3. ĐĂNG KÝ SỰ KIỆN: Chuyển tiếp Event từ Broker vào State hiện tại
            if (inputBroker != null)
            {
                inputBroker.OnMoveInput += HandleMoveInputReceived;
                inputBroker.OnJumpPressed += ForwardJumpPressedToCurrentState;
                inputBroker.OnJumpReleased += ForwardJumpReleasedToCurrentState;
                inputBroker.OnAttackPressed += ForwardAttackPressedToCurrentState;
                inputBroker.OnAttackReleased += ForwardAttackReleasedToCurrentState;
                inputBroker.OnDodgePressed += ForwardRollPressedToCurrentState;
                inputBroker.OnFireAxePressed += ForwardFireAxePressedToCurrentState;
                inputBroker.OnDashPressed += ForwardDashPressedToCurrentState;
                inputBroker.OnPlantSeedPressed += ForwardPlantSeedPressedToCurrentState;
            }

            if (playerHealth != null)
            {
                playerHealth.OnDied += EnterDeathState;
                playerHealth.OnRevived += Revive;
                playerHealth.OnDamaged += HandleDamagedVisual;
            }
        }

        private void OnDisable()
        {
            // 4. HỦY ĐĂNG KÝ: Bảo vệ bộ nhớ, chống rò rỉ (Zero dangling references)
            if (inputBroker != null)
            {
                inputBroker.OnMoveInput -= HandleMoveInputReceived;
                inputBroker.OnJumpPressed -= ForwardJumpPressedToCurrentState;
                inputBroker.OnJumpReleased -= ForwardJumpReleasedToCurrentState;
                inputBroker.OnAttackPressed -= ForwardAttackPressedToCurrentState;
                inputBroker.OnAttackReleased -= ForwardAttackReleasedToCurrentState;
                inputBroker.OnDodgePressed -= ForwardRollPressedToCurrentState;
                inputBroker.OnFireAxePressed -= ForwardFireAxePressedToCurrentState;
                inputBroker.OnDashPressed -= ForwardDashPressedToCurrentState;
                inputBroker.OnPlantSeedPressed -= ForwardPlantSeedPressedToCurrentState;
            }

            if (playerHealth != null)
            {
                playerHealth.OnDied -= EnterDeathState;
                playerHealth.OnRevived -= Revive;
                playerHealth.OnDamaged -= HandleDamagedVisual;
            }
        }

        private void Update()
        {
            HitStop.Tick();

            // Đếm ngược Jump Buffer (SRS FR-MOV-03)
            if (JumpBufferTimer > 0f)
            {
                JumpBufferTimer -= Time.deltaTime;
            }

            // Đếm ngược Roll Buffer
            if (RollBufferTimer > 0f)
            {
                RollBufferTimer -= Time.deltaTime;
            }

            // Đếm ngược thời gian bỏ qua điều khiển ngang (sau khi chuyển phòng có Arrival Velocity)
            if (horizontalControlOverrideTimer > 0f)
            {
                horizontalControlOverrideTimer -= Time.deltaTime;
            }

            // Hồi lại lượt tấn công trên không khi chạm đất
            if (CheckGrounded())
            {
                CanAirAttack = true;
                if (StateMachine.CurrentState != DashState)
                    CanAirDash = true;
            }

            // Ủy thác toàn bộ logic cho State hiện tại
            StateMachine.LogicUpdate();

            ResumeVisualAfterHit();
        }

        private void FixedUpdate()
        {
            // Ủy thác toàn bộ tương tác vật lý cho State hiện tại
            StateMachine.PhysicsUpdate();
        }

        // ================================================================
        // QUẢN LÝ JUMP BUFFER
        // ================================================================
        public void RegisterJumpBuffer()
        {
            JumpBufferTimer = stats.jumpBufferTime;
        }

        public bool HasBufferedJump()
        {
            return JumpBufferTimer > 0f;
        }

        public void ConsumeJumpBuffer()
        {
            JumpBufferTimer = 0f;
        }

        // ================================================================
        // QUẢN LÝ ROLL BUFFER
        // ================================================================
        public void RegisterRollBuffer()
        {
            RollBufferTimer = stats.rollBufferTime;
        }

        public bool HasBufferedRoll()
        {
            return RollBufferTimer > 0f;
        }

        /// <summary>
        /// Lăn (hoặc Dash khi có Đá Vàng) ngay nếu đủ điều kiện; nếu chưa thì nhớ phím vào buffer.
        /// Dùng cho các state dưới đất (Idle, Move, hủy đòn dưới đất trong AttackState).
        /// </summary>
        public void RequestRoll()
        {
            if (TryStartDodgeOrDash())
            {
                RollBufferTimer = 0f;
            }
            else
            {
                RegisterRollBuffer();
            }
        }

        /// <summary>
        /// Dùng riêng cho phím Dash (Shift) ở các state dưới đất / hủy đòn dưới đất:
        /// chỉ kích hoạt và buffer khi đã có Đá Vàng (không tự biến thành lăn khi chưa có đá).
        /// </summary>
        public void RequestDash()
        {
            if (!HasYellowStone()) return;

            if (TryStartDash())
            {
                RollBufferTimer = 0f;
            }
            else
            {
                RegisterRollBuffer();
            }
        }

        /// <summary>
        /// Dùng cho phím Dodge (K) trên không (JumpState, FallState):
        /// - Có Đá Vàng: thử Dash (dùng chung CheckGrounded() để tránh bỏ qua cooldown đất), nếu chưa Dash được thì nhớ phím để Dash khi chạm đất.
        /// - Chưa có Đá Vàng: nhớ phím để Lăn ngay khi chạm đất.
        /// </summary>
        public void RequestAirDodgeOrDash()
        {
            if (HasYellowStone())
            {
                if (TryStartDash())
                    RollBufferTimer = 0f;
                else
                    RegisterRollBuffer();
                return;
            }

            RegisterRollBuffer();
        }

        /// <summary>
        /// Dùng riêng cho phím Dash (Shift) trên không (JumpState, FallState):
        /// chỉ xử lý khi đã có Đá Vàng.
        /// </summary>
        public void RequestAirDash()
        {
            if (!HasYellowStone()) return;

            if (TryStartDash())
                RollBufferTimer = 0f;
            else
                RegisterRollBuffer();
        }

        /// <summary>
        /// Xả buffer Lăn / Dash khi đang đứng trên đất và hết hồi chiêu.
        /// Trả về true nếu đã chuyển sang RollState hoặc DashState.
        /// </summary>
        public bool TryConsumeBufferedRoll()
        {
            if (!HasBufferedRoll() || !CanRoll() || !CheckGrounded()) return false;
            if (TryStartDodgeOrDash())
            {
                RollBufferTimer = 0f;
                return true;
            }
            return false;
        }

        // ================================================================
        // TÍNH TOÁN VẬN TỐC THEO GIA TỐC & GIẢM TỐC (SRS 5.1)
        // ================================================================
        /// <summary>
        /// Tạm khóa can thiệp điều khiển ngang trong <paramref name="lockDuration"/> giây (ví dụ: khi vừa qua cửa có vận tốc đẩy ngang).
        /// Vận tốc ngang hiện tại được giữ nguyên cho đến khi hết thời gian, ngăn FSM xóa mất vận tốc trong 0.06s.
        /// </summary>
        public void OverrideHorizontalVelocity(Vector2 velocity, float lockDuration)
        {
            if (Rigidbody != null)
            {
                Rigidbody.linearVelocity = velocity;
            }
            horizontalControlOverrideTimer = lockDuration;
        }

        public float ComputeHorizontalVelocity(float inputX)
        {
            if (horizontalControlOverrideTimer > 0f)
            {
                return Rigidbody != null ? Rigidbody.linearVelocityX : 0f;
            }

            float targetSpeed = inputX * stats.maxRunSpeed;
            float currentSpeed = Rigidbody != null ? Rigidbody.linearVelocityX : 0f;

            // Xác định xem đang tăng tốc theo hướng muốn đi hay đang giảm tốc / quay đầu
            bool isAccelerating = Mathf.Abs(targetSpeed) > 0.01f && 
                (Mathf.Abs(currentSpeed) < 0.01f || Mathf.Sign(targetSpeed) == Mathf.Sign(currentSpeed));

            float rate = isAccelerating 
                ? (stats.maxRunSpeed / Mathf.Max(0.001f, stats.accelerationTime))
                : (stats.maxRunSpeed / Mathf.Max(0.001f, stats.decelerationTime));

            return Mathf.MoveTowards(currentSpeed, targetSpeed, rate * Time.fixedDeltaTime);
        }

        // ================================================================
        // CÁC HÀM CẦU NỐI SỰ KIỆN (EVENT DISPATCHERS)
        // ================================================================
        private void HandleMoveInputReceived(Vector2 input)
        {
            CurrentInputVector = input;
            if (StateMachine != null && (StateMachine.CurrentState == DeathState || StateMachine.CurrentState == DashState))
                return;
            OrientFacingDirection(input.x);
        }

        private void ForwardJumpPressedToCurrentState()
        {
            if (StateMachine.CurrentState is CharacterBaseState baseState)
                baseState.HandleJumpPressed();
        }

        private void ForwardJumpReleasedToCurrentState()
        {
            if (StateMachine.CurrentState is CharacterBaseState baseState)
                baseState.HandleJumpReleased();
        }

        private void ForwardAttackPressedToCurrentState()
        {
            if (StateMachine.CurrentState is CharacterBaseState baseState)
                baseState.HandleAttackPressed();
        }

        private void ForwardAttackReleasedToCurrentState()
        {
            if (StateMachine.CurrentState is CharacterBaseState baseState)
                baseState.HandleAttackReleased();
        }

        private void ForwardRollPressedToCurrentState()
        {
            if (StateMachine.CurrentState is CharacterBaseState baseState)
                baseState.HandleDodgePressed(); 
        }

        // ================================================================
        // CÁC HÀM TIỆN ÍCH DÙNG CHUNG (SHARED UTILITIES)
        // ================================================================
        public bool CheckGrounded()
        {
            if (GroundCheckPoint == null)
            {
                return false;
            }

            // LayerMask ưu tiên lớp Ground (layer 7) hoặc Default (layer 0)
            LayerMask mask = GroundLayerMask.value == 0 ? LayerMask.GetMask("Ground", "Default") : GroundLayerMask;
            if (mask.value == 0) mask = ~0;

            int hitCount = Physics2D.OverlapBoxNonAlloc(
                GroundCheckPoint.position,
                GroundCheckDimensions,
                0f,
                groundHitBuffer,
                mask
            );

            for (int i = 0; i < hitCount; i++)
            {
                Collider2D hit = groundHitBuffer[i];
                if (hit == null || hit.isTrigger)
                    continue;

                // TUYỆT ĐỐI BỎ QUA chính bản thân nhân vật và mọi collider con
                if (hit.gameObject == gameObject || hit.transform.IsChildOf(transform))
                    continue;

                return true;
            }

            return false;
        }

        /// <summary>Quay mặt theo hướng ngang (bỏ qua nếu gần 0).</summary>
        public void FaceTowards(float horizontalInput) => OrientFacingDirection(horizontalInput);

        private void OrientFacingDirection(float horizontalInput)
        {
            if ((horizontalInput > 0.05f && !IsFacingRight) || (horizontalInput < -0.05f && IsFacingRight))
            {
                IsFacingRight = !IsFacingRight;
                Vector3 currentScale = transform.localScale;
                currentScale.x *= -1f;
                transform.localScale = currentScale;
            }
        }

        [Header("Animation (FR-ART)")]
        [Tooltip("Thời gian trộn tư thế khi đổi animation (giây). Đòn đánh nên trộn ngắn để ra đòn ngay.")]
        [SerializeField] private float visualCrossFade = 0.08f;
        [SerializeField] private float attackCrossFade = 0.03f;

        [Tooltip("Thời gian animation Hit được ưu tiên, không bị chạy/nhảy/rơi ghi đè (giây)")]
        [SerializeField] private float hitVisualDuration = 0.25f;

        private string currentVisual;
        private float hitVisualUntil;
        private float attackVisualStartTime;
        private Woodcutter.VFX.AfterimageTrail afterimageTrail;

        /// <summary>
        /// Phát animation có tên <paramref name="stateName"/> trên Animator của hình nhân vật (PF_WoodcutterV2_Pixel).
        /// Tên state: Idle, Run, Jump, Fall, Attack1, Attack2, HeavyCharge, HeavyAttack, Dodge, Hit, Die.
        /// <paramref name="color"/> chỉ còn dùng cho bản gray-box chưa có Animator.
        /// </summary>
        public void SetVisualState(string stateName, Color color)
        {
            currentVisual = stateName;

            if (afterimageTrail != null)
                afterimageTrail.SetEmitting(stateName == "Dodge" || stateName == "Dash");

            if (Animator == null || Animator.runtimeAnimatorController == null)
            {
                if (SpriteRenderer != null) SpriteRenderer.color = color;
                return;
            }

            int stateHash = Animator.StringToHash(stateName);
            if (!Animator.HasState(0, stateHash)) return;

            // Đòn đánh luôn phát lại từ đầu; state khác chỉ đổi khi đang không phát đúng state đó
            bool isAttack = IsAttackVisual(stateName);

            // Đang phát Hit: chạy/nhảy/rơi/đứng chờ Hit xong mới phát (ResumeVisualAfterHit); đòn đánh, né, chết thì phát ngay
            bool overridesHit = isAttack || stateName == "HeavyCharge" || stateName == "Dodge" || stateName == "Dash" || stateName == "Die";
            if (Time.time < hitVisualUntil && !overridesHit) return;
            if (overridesHit) hitVisualUntil = 0f;

            // Đang trộn animation thì so với state sắp tới: state hiện tại vẫn là state cũ,
            // nên đổi hướng nhanh (Run -> Idle -> Run) sẽ bị bỏ qua và kẹt ở Idle khi đang chạy
            AnimatorStateInfo playing = Animator.IsInTransition(0)
                ? Animator.GetNextAnimatorStateInfo(0)
                : Animator.GetCurrentAnimatorStateInfo(0);
            if (!isAttack && playing.shortNameHash == stateHash) return;

            if (isAttack) attackVisualStartTime = Time.time;
            Animator.CrossFadeInFixedTime(stateHash, isAttack ? attackCrossFade : visualCrossFade, 0, 0f);
        }

        /// <summary>Độ dài clip có tên kết thúc bằng "_<paramref name="stateName"/>" (vd. AN_WoodcutterV2_Attack1).</summary>
        private float GetClipLength(string stateName)
        {
            if (Animator == null || Animator.runtimeAnimatorController == null) return 0f;
            foreach (AnimationClip clip in Animator.runtimeAnimatorController.animationClips)
                if (clip != null && clip.name.EndsWith("_" + stateName)) return clip.length;
            return 0f;
        }

        private static bool IsAttackVisual(string stateName) =>
            stateName == "Attack1" || stateName == "Attack2" || stateName == "HeavyAttack";

        private void HandleDamagedVisual(DamageData _)
        {
            if (playerHealth != null && playerHealth.IsDead) return;
            if (Animator == null || !Animator.HasState(0, Animator.StringToHash("Hit"))) return;
            hitVisualUntil = Time.time + hitVisualDuration;
            Animator.CrossFadeInFixedTime("Hit", attackCrossFade, 0, 0f);
        }

        // Hết thời gian ưu tiên Hit: phát lại animation của state hiện tại (chạy, rơi, đứng...)
        private void ResumeVisualAfterHit()
        {
            if (hitVisualUntil <= 0f || Time.time < hitVisualUntil) return;
            hitVisualUntil = 0f;
            if (currentVisual == null) return;

            // Đòn đánh bị Hit chen ngang: phát tiếp từ đúng thời điểm của đòn, không chém lại từ khung đầu
            // (hết clip thì Animator tự về Idle theo exit time)
            if (IsAttackVisual(currentVisual) && Animator != null)
            {
                float elapsed = Time.time - attackVisualStartTime;
                float length = GetClipLength(currentVisual);
                // Đòn đã hết (hoặc sắp hết) trong lúc phát Hit: về Idle luôn,
                // vì vào state khi đã qua exit time thì Animator không tự chuyển về Idle
                if (length <= 0f || elapsed >= length - Time.deltaTime)
                {
                    currentVisual = "Idle";
                    SetVisualState("Idle", Color.white);
                    return;
                }
                // Play (không trộn) để exit time của đòn vẫn được Animator xét bình thường
                Animator.Play(currentVisual, 0, elapsed / length);
                return;
            }
            SetVisualState(currentVisual, Color.white);
        }

        private void OnDrawGizmos()
        {
            if (GroundCheckPoint != null)
            {
                Gizmos.color = Application.isPlaying && CheckGrounded() ? Color.green : Color.red;
                Gizmos.DrawWireCube(GroundCheckPoint.position, GroundCheckDimensions);
            }
        }

        public void HandleLandingTransition()
        {
            if (TryConsumeBufferedRoll())
            {
                return;
            }

            if (HasBufferedJump())
            {
                ConsumeJumpBuffer();
                StateMachine.ChangeState(JumpState);
            }
            else if (Mathf.Abs(CurrentInputVector.x) > 0.05f)
            {
                StateMachine.ChangeState(MoveState);
            }
            else
            {
                StateMachine.ChangeState(IdleState);
            }
        }

        // ================================================================
        // QUẢN LÝ KỸ NĂNG: LĂN / NÉ (ROLL) VÀ I-FRAME
        // ================================================================
        private float lastRollTime = -100f;

        public bool CanRoll()
        {
            return Time.time >= lastRollTime + Stats.rollCooldown;
        }

        public void MarkRollUsed()
        {
            lastRollTime = Time.time;
        }

        // --- MỚI THÊM: Hàm xử lý I-frame an toàn ---
        public bool IsInvulnerable { get; private set; }
        public void EnableIFrames() { IsInvulnerable = true; }
        public void DisableIFrames() { IsInvulnerable = false; }

        // ================================================================
        // XỬ LÝ HITBOX VÀ SÁT THƯƠNG ĐÒN ĐÁNH (FR-CMB-01, FR-CMB-02, FR-CMB-04)
        // ================================================================
        private readonly Collider2D[] attackHitBuffer = new Collider2D[16];
        private readonly System.Collections.Generic.HashSet<object> hitTargetsThisSwing = new System.Collections.Generic.HashSet<object>();

        public void PerformAttackHitbox(int damage, DamageType damageType, float knockbackForce = 5f)
        {
            hitTargetsThisSwing.Clear();

            Vector2 hitboxSize = combatStats != null ? combatStats.hitboxSize : new Vector2(1.5f, 1.5f);
            float dirX = IsFacingRight ? 1f : -1f;
            Vector2 origin = (Vector2)transform.position + Vector2.up * 0.9f + Vector2.right * (dirX * hitboxSize.x * 0.5f);

            int hitCount = Physics2D.OverlapBox(origin, hitboxSize, 0f, ContactFilter2D.noFilter, attackHitBuffer);
            bool landedHit = false;

            for (int i = 0; i < hitCount; i++)
            {
                Collider2D hit = attackHitBuffer[i];
                if (hit == null || hit.gameObject == gameObject || hit.transform.IsChildOf(transform))
                    continue;

                // 1. Gửi qua IDamageable
                var damageable = hit.GetComponent<IDamageable>() ?? hit.GetComponentInParent<IDamageable>();
                if (damageable != null && !hitTargetsThisSwing.Contains(damageable))
                {
                    hitTargetsThisSwing.Add(damageable);
                    Vector2 knockDir = ((Vector2)(hit.transform.position - transform.position)).normalized;
                    if (knockDir.sqrMagnitude < 0.01f) knockDir = IsFacingRight ? Vector2.right : Vector2.left;

                    var dmgData = new DamageData(damage, damageType, hit.transform.position, knockDir, knockbackForce, gameObject);
                    if (damageable.TakeDamage(dmgData))
                    {
                        landedHit = true;
                    }
                    continue;
                }

                // 2. Tương thích ngược với DemoDamageable trong Demo scene
                var demoDmg = hit.GetComponent<Demo.DemoDamageable>() ?? hit.GetComponentInParent<Demo.DemoDamageable>();
                if (demoDmg != null && !hitTargetsThisSwing.Contains(demoDmg))
                {
                    hitTargetsThisSwing.Add(demoDmg);
                    float iceMult = abilitiesStats != null ? abilitiesStats.iceEnemyDamageMultiplier : 2f;
                    if (demoDmg.TakeHit(damage, damageType == DamageType.Fire, iceMult))
                    {
                        landedHit = true;
                    }
                }
            }

            if (landedHit)
            {
                // Phát âm thanh trúng đòn tương ứng (FR-AUD-02)
                if (damageType == DamageType.Heavy)
                {
                    GameAudioManager.Instance?.PlayAxeHeavyHit();
                }
                else
                {
                    GameAudioManager.Instance?.PlayHit();
                }

                float hitStop = damageType == DamageType.Heavy
                    ? (combatStats != null ? combatStats.heavyHitStop : 0.1f)
                    : (combatStats != null ? combatStats.normalHitStop : 0.05f);
                ApplyHitFeedback(hitStop, damageType == DamageType.Heavy ? 1.5f : 1f);
            }
        }

        // ================================================================
        // GAME FEEL & PHẢN HỒI CHIẾN ĐẤU (FR-CMB-04)
        // ================================================================
        public void ApplyHitFeedback(float hitStopDuration, float shakeIntensity = 1f)
        {
            // 1. Dừng đọng thời gian (Hit-stop)
            if (hitStopDuration > 0f)
            {
                HitStop.Request(hitStopDuration);
            }

            // 2. Rung màn hình (Camera Shake)
            if (ImpulseSource != null)
            {
                ImpulseSource.GenerateImpulseWithForce(shakeIntensity);
            }

            if (hitFlashComponent != null)
            {
                hitFlashComponent.TriggerFlash();
            }
        }

        public static class HitStop
        {
            static float endTime;
            public static bool IsPaused; // menu tạm dừng bật/tắt cờ này

            // Project tắt Domain Reload khi vào Play (Enter Play Mode Options), nên biến static giữ giá trị
            // của lần Play trước. Time.unscaledTime lại đếm từ 0 -> endTime cũ (vd 64 s) làm cú đánh đầu tiên
            // dừng game hàng chục giây. Unity gọi hàm này đầu mỗi lần vào Play để đặt lại.
            [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
            static void ResetStatics()
            {
                endTime = 0f;
                IsPaused = false;
                Time.timeScale = 1f;
            }
            public static void Request(float duration)
            {
                endTime = Mathf.Max(endTime, Time.unscaledTime + duration);
                if (!IsPaused) Time.timeScale = 0f;
            }
            // Gọi mỗi khung (ví dụ từ một MonoBehaviour quản lý)
            public static void Tick()
            {
                if (!IsPaused && Time.timeScale == 0f && Time.unscaledTime >= endTime)
                    Time.timeScale = 1f;
            }
        }

        // ================================================================
        // CẦU NỐI TRẠNG THÁI CHẾT & HỒI SINH (CHỜ NỐI VỚI SYS #16/#18)
        // ================================================================
        public void EnterDeathState()
        {
            if (StateMachine != null && DeathState != null && StateMachine.CurrentState != DeathState)
            {
                StateMachine.ChangeState(DeathState);
            }
        }

        public void Revive()
        {
            if (Rigidbody != null)
            {
                Rigidbody.linearVelocity = Vector2.zero;
                Rigidbody.gravityScale = stats.fallingGravity;
            }

            CanAirAttack = true;
            CanAirDash = true;

            if (CheckGrounded())
                StateMachine.ChangeState(IdleState);
            else
                StateMachine.ChangeState(FallState);
        }

        private void ForwardFireAxePressedToCurrentState()
        {
            if (StateMachine.CurrentState is CharacterBaseState baseState)
                baseState.HandleFireAxePressed();
        }

        public bool HasAnimatorState(string stateName)
        {
            if (Animator == null)
                Animator = GetComponent<Animator>();

            return Animator != null && Animator.HasState(0, Animator.StringToHash(stateName));
        }

        // ================================================================
        // QUẢN LÝ KỸ NĂNG: ĐÁ ĐỎ - RÌU LỬA (FR-ABL-01)
        // ================================================================
        private float lastFireAxeTime = -100f;

        /// <summary>Bắn ra khi tung Rìu Lửa (tham số: thời gian hồi chiêu) để HUD hiển thị cooldown.</summary>
        public event Action<float> OnFireAxeUsed;

        public float FireAxeCooldownRemaining =>
            abilitiesStats != null ? Mathf.Max(0f, (lastFireAxeTime + abilitiesStats.fireAxeCooldown) - Time.time) : 0f;

        public bool HasRedStone()
        {
            return GameProgress.Instance != null && GameProgress.Instance.HasStone(StoneId.Red);
        }

        public bool CanUseFireAxe()
        {
            if (abilitiesStats == null) return false;
            return HasRedStone() && Time.time >= lastFireAxeTime + abilitiesStats.fireAxeCooldown;
        }

        public void MarkFireAxeUsed()
        {
            lastFireAxeTime = Time.time;
            if (abilitiesStats != null)
            {
                OnFireAxeUsed?.Invoke(abilitiesStats.fireAxeCooldown);
            }
        }

        private void ForwardDashPressedToCurrentState()
        {
            if (StateMachine.CurrentState is CharacterBaseState baseState)
                baseState.HandleDashPressed();
        }

        public void SetFacingDirection(bool faceRight)
        {
            if (IsFacingRight == faceRight) return;
            IsFacingRight = faceRight;
            Vector3 currentScale = transform.localScale;
            currentScale.x *= -1f;
            transform.localScale = currentScale;
        }

        public void SyncFacingWithInput()
        {
            if (StateMachine != null && StateMachine.CurrentState == DeathState) return;
            OrientFacingDirection(CurrentInputVector.x);
        }

        // ================================================================
        // QUẢN LÝ KỸ NĂNG: ĐÁ VÀNG - DASH (FR-ABL-02)
        // ================================================================
        public bool HasYellowStone()
        {
            return GameProgress.Instance != null && GameProgress.Instance.HasStone(StoneId.Yellow);
        }

        public bool CanUseGroundDash()
        {
            return abilitiesStats != null && HasYellowStone() && CanRoll();
        }

        public bool CanUseAirDash()
        {
            return abilitiesStats != null && HasYellowStone() && CanAirDash;
        }

        /// <summary>
        /// Cấp quyền và vào DashState bằng cùng một lần kiểm tra CheckGrounded().
        /// Chặn lỗi bấm Nhảy + Dash trong cùng frame (trước bước physics) bỏ qua cooldown đất.
        /// </summary>
        public bool TryStartDash()
        {
            if (abilitiesStats == null || !HasYellowStone())
                return false;

            bool isGrounded = CheckGrounded();
            if (isGrounded)
            {
                if (!CanRoll()) return false;
                DashState.Prepare(airDash: false);
            }
            else
            {
                if (!CanAirDash) return false;
                DashState.Prepare(airDash: true);
            }

            StateMachine.ChangeState(DashState);
            return true;
        }

        /// <summary>
        /// Điểm vào chung cho phím Né/Lăn (Idle, Move, hủy đòn, input buffer):
        /// - Có Đá Vàng: ưu tiên Dash (theo đúng phân loại đất/trên không).
        /// - Chưa có Đá Vàng: chỉ lăn né (RollState) khi đang chạm đất và hết cooldown.
        /// </summary>
        public bool TryStartDodgeOrDash()
        {
            if (HasYellowStone())
                return TryStartDash();

            if (CheckGrounded() && CanRoll())
            {
                StateMachine.ChangeState(RollState);
                return true;
            }

            return false;
        }

        private void ForwardPlantSeedPressedToCurrentState()
        {
            if (StateMachine?.CurrentState is CharacterBaseState characterState)
            {
                characterState.HandlePlantSeedPressed();
            }
        }

        public bool HasGreenStone()
        {
            return GameProgress.Instance != null && GameProgress.Instance.HasStone(StoneId.Green);
        }

        /// <summary>
        /// Thử gieo hạt Đá Xanh tại ô đánh dấu đang đứng (FR-ABL-03).
        /// Không thông báo nếu chưa có đá hoặc không đứng trên ô đánh dấu.
        /// </summary>
        public bool TryPlantSeed()
        {
            if (abilitiesStats == null || !HasGreenStone())
                return false;

            if (!CheckGrounded())
                return false;

            SeedPlantSpot targetSpot = FindPlantSpotAtPosition(transform.position);
            if (targetSpot == null || targetSpot.IsOccupied)
                return false;

            bool planted = targetSpot.TryPlant(abilitiesStats.platformHeight, abilitiesStats.seedGrowDuration);
            if (!planted)
                return false;

            // Khóa tạm di chuyển ngang trong lúc gieo (gieo ngay trong state hiện tại, chưa có animation)
            if (Rigidbody != null)
            {
                Rigidbody.linearVelocity = new Vector2(0f, Rigidbody.linearVelocity.y);
            }

            TriggerPlantSeedVisualFeedback();
            GameAudioManager.Instance?.PlaySeedPlatform();
            return true;
        }

        private SeedPlantSpot FindPlantSpotAtPosition(Vector2 worldPos)
        {
            // Tìm các SeedPlantSpot đang active (ưu tiên trong scene hiện tại nếu có)
            var spots = FindObjectsByType<Woodcutter.Abilities.GreenStone.SeedPlantSpot>(FindObjectsSortMode.None);
            foreach (var spot in spots)
            {
                if (spot != null && spot.isActiveAndEnabled && spot.ContainsPoint(worldPos))
                {
                    return spot;
                }
            }
            return null;
        }

        private Coroutine plantSeedVisualRoutine;

        private void TriggerPlantSeedVisualFeedback()
        {
            Color previousColor = SpriteRenderer != null ? SpriteRenderer.color : Color.white;
            SetVisualState("PlantSeed", plantSeedFlashColor);

            if (plantSeedVisualRoutine != null)
                StopCoroutine(plantSeedVisualRoutine);

            plantSeedVisualRoutine = StartCoroutine(RestoreVisualAfterPlantSeed(previousColor));
        }

        private System.Collections.IEnumerator RestoreVisualAfterPlantSeed(Color fallbackColor)
        {
            yield return new WaitForSeconds(plantSeedFlashDuration);

            // Nếu trong lúc chờ 0.15s, màu đã bị hệ thống khác (như trúng đòn) đổi sang màu khác thì KHÔNG ghi đè lại
            if (SpriteRenderer != null && SpriteRenderer.color != plantSeedFlashColor)
            {
                plantSeedVisualRoutine = null;
                yield break;
            }

            if (SpriteRenderer != null)
            {
                SpriteRenderer.color = fallbackColor;
            }

            if (StateMachine?.CurrentState == IdleState)
            {
                SetVisualState("Idle", Color.white);
            }

            plantSeedVisualRoutine = null;
        }

#if UNITY_EDITOR
        [ContextMenu("Test: Cấp Đá Vàng (Yellow Stone)")]
        private void DebugGrantYellowStone()
        {
            if (GameProgress.Instance != null)
                GameProgress.Instance.AddStone(StoneId.Yellow);
            else
                Debug.LogWarning("[CharacterContext] Scene hiện tại chưa có GameProgress.", this);
        }
#endif

#if UNITY_EDITOR
        [ContextMenu("Test: Cấp Đá Xanh (Green Stone)")]
        private void DebugGrantGreenStone()
        {
            if (GameProgress.Instance != null)
            {
                GameProgress.Instance.GrantStoneWithoutSaving(StoneId.Green);
                Debug.Log("[CharacterContext] Đã cấp Đá Xanh tạm thời cho phiên test (không ghi file save).", this);
            }
            else
            {
                Debug.LogWarning("[CharacterContext] Scene hiện tại chưa có GameProgress.", this);
            }
        }
#endif
    }
}
