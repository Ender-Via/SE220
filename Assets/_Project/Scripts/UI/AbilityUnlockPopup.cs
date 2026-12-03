using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Woodcutter.Data;
using Woodcutter.Player;
using Woodcutter.World;

namespace Woodcutter.UI
{
    /// <summary>
    /// Thông báo mở khóa năng lực mới khi nhận viên đá (SRS FR-ABL-04).
    /// - Lắng nghe GameProgress.OnStoneAdded nên chỉ hiện đúng 1 lần cho mỗi viên đá.
    /// - Hiển thị hình minh họa (hoặc tên ngắn tạm thời nếu chưa có Sprite) + gợi ý phím đọc động từ Input Action.
    /// - Tạm khóa màn hình và input trong ~1.5-2 giây rồi tự tắt và trả lại điều khiển.
    /// </summary>
    public class AbilityUnlockPopup : MonoBehaviour
    {
        public static bool IsShowing { get; private set; }

        [Header("Cấu hình")]
        [SerializeField] private AbilityUnlockSettingsSO settings;

        [Header("Giao diện")]
        [SerializeField] private GameObject root;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private Image illustrationImage;
        [SerializeField] private Image stoneIconImage;
        [SerializeField] private Image accentBorderImage;
        [SerializeField] private TMP_Text abilityNameText;
        [SerializeField] private TMP_Text keyHintText;

        [Header("Tham chiếu (để trống = tự tìm trong scene)")]
        [SerializeField] private PlayerInput playerInput;
        [SerializeField] private PauseMenuController pauseMenu;

        private readonly Queue<string> pendingStones = new Queue<string>();
        private bool isSubscribed;
        private bool hasLockedGameplay;

        private enum Phase { Hidden, FadeIn, Hold, FadeOut }
        private Phase currentPhase = Phase.Hidden;
        private float phaseTimer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsShowing = false;
        }

        private void Awake()
        {
            if (settings == null)
                settings = ScriptableObject.CreateInstance<AbilityUnlockSettingsSO>();

            if (playerInput == null)
                playerInput = FindAnyObjectByType<PlayerInput>();

            if (pauseMenu == null)
                pauseMenu = FindAnyObjectByType<PauseMenuController>();

            if (root != null)
                root.SetActive(false);

            if (canvasGroup != null)
                canvasGroup.alpha = 0f;

            if (illustrationImage != null) illustrationImage.preserveAspect = true;
            if (stoneIconImage != null) stoneIconImage.preserveAspect = true;
        }

        private void OnEnable()
        {
            TrySubscribeProgress();
        }

        private void Start()
        {
            // Đảm bảo đăng ký nếu GameProgress khởi tạo sau OnEnable
            TrySubscribeProgress();
        }

        private void OnDisable()
        {
            UnsubscribeProgress();
            pendingStones.Clear();

            if (IsShowing || hasLockedGameplay)
                FinishAndRestore();
        }

        private void Update()
        {
            if (currentPhase == Phase.Hidden) return;

            // Nếu PauseMenu đang mở (trường hợp ngoại lệ), giữ nguyên tiến độ hiển thị
            if (pauseMenu != null && pauseMenu.IsOpen) return;

            // Giữ màn hình dừng hẳn trong thời gian hiển thị thông báo
            if (Time.timeScale != 0f)
                Time.timeScale = 0f;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            phaseTimer += dt;

            switch (currentPhase)
            {
                case Phase.FadeIn:
                    {
                        float dur = Mathf.Max(0.01f, settings.fadeInDuration);
                        SetAlpha(Mathf.Clamp01(phaseTimer / dur));
                        if (phaseTimer >= dur)
                        {
                            SetAlpha(1f);
                            currentPhase = Phase.Hold;
                            phaseTimer = 0f;
                        }
                        break;
                    }

                case Phase.Hold:
                    {
                        if (phaseTimer >= settings.holdDuration)
                        {
                            currentPhase = Phase.FadeOut;
                            phaseTimer = 0f;
                        }
                        break;
                    }

                case Phase.FadeOut:
                    {
                        float dur = Mathf.Max(0.01f, settings.fadeOutDuration);
                        SetAlpha(1f - Mathf.Clamp01(phaseTimer / dur));
                        if (phaseTimer >= dur)
                        {
                            SetAlpha(0f);
                            if (pendingStones.Count > 0)
                            {
                                ShowEntry(pendingStones.Dequeue());
                            }
                            else
                            {
                                FinishAndRestore();
                            }
                        }
                        break;
                    }
            }
        }

        private void TrySubscribeProgress()
        {
            if (isSubscribed || GameProgress.Instance == null) return;
            GameProgress.Instance.OnStoneAdded += HandleStoneAdded;
            isSubscribed = true;
        }

        private void UnsubscribeProgress()
        {
            if (!isSubscribed) return;
            if (GameProgress.Instance != null)
                GameProgress.Instance.OnStoneAdded -= HandleStoneAdded;
            isSubscribed = false;
        }

        private void HandleStoneAdded(string stoneId)
        {
            if (string.IsNullOrEmpty(stoneId)) return;

            if (currentPhase != Phase.Hidden)
            {
                pendingStones.Enqueue(stoneId);
                return;
            }

            ShowEntry(stoneId);
        }

        private void ShowEntry(string stoneId)
        {
            AbilityUnlockEntry entry = settings.GetEntry(stoneId);
            if (entry == null)
            {
                Debug.LogWarning($"[AbilityUnlockPopup] Không tìm thấy cấu hình cho viên đá '{stoneId}'.", this);
                return;
            }

            ApplyVisuals(entry);
            LockGameplay();

            if (root != null)
                root.SetActive(true);

            IsShowing = true;
            currentPhase = Phase.FadeIn;
            phaseTimer = 0f;
            SetAlpha(0f);
        }

        private void ApplyVisuals(AbilityUnlockEntry entry)
        {
            // 1. Hình minh họa năng lực (ẩn nếu Art chưa gán Sprite)
            if (illustrationImage != null)
            {
                bool hasIllustration = entry.abilityIllustration != null;
                illustrationImage.sprite = entry.abilityIllustration;
                illustrationImage.gameObject.SetActive(hasIllustration);
            }

            // 2. Icon viên đá (tùy chọn)
            if (stoneIconImage != null)
            {
                bool hasStoneIcon = entry.stoneIcon != null;
                stoneIconImage.sprite = entry.stoneIcon;
                stoneIconImage.gameObject.SetActive(hasStoneIcon);
            }

            // 3. Viền màu theo đá
            if (accentBorderImage != null)
                accentBorderImage.color = entry.accentColor;

            // 4. Tên năng lực ngắn (ưu tiên Localization theo NFR-15, fallback nếu chưa nạp file ngôn ngữ)
            if (abilityNameText != null)
            {
                string displayName = Localization.IsLoaded && !string.IsNullOrEmpty(entry.abilityNameKey)
                    ? Localization.Get(entry.abilityNameKey)
                    : entry.fallbackAbilityName;

                if (string.IsNullOrEmpty(displayName) || displayName.StartsWith("#"))
                    displayName = entry.fallbackAbilityName;

                abilityNameText.text = displayName;
            }

            // 5. Gợi ý phím đọc động trực tiếp từ Input Action
            if (keyHintText != null)
                keyHintText.text = ResolveBindingDisplay(entry);
        }

        private string ResolveBindingDisplay(AbilityUnlockEntry entry)
        {
            if (playerInput == null)
                playerInput = FindAnyObjectByType<PlayerInput>();

            if (playerInput != null && playerInput.actions != null && !string.IsNullOrEmpty(entry.inputActionName))
            {
                InputAction action = playerInput.actions.FindAction(entry.inputActionName, false);
                if (action != null)
                {
                    const InputBinding.DisplayStringOptions options = InputBinding.DisplayStringOptions.DontIncludeInteractions;
                    string scheme = playerInput.currentControlScheme;

                    string display = !string.IsNullOrEmpty(scheme)
                        ? action.GetBindingDisplayString(options, scheme)
                        : string.Empty;

                    if (string.IsNullOrEmpty(display))
                        display = action.GetBindingDisplayString(options);

                    if (!string.IsNullOrEmpty(display))
                        return display.ToUpperInvariant();
                }
            }

            return entry.fallbackKeyHint;
        }

        private void LockGameplay()
        {
            if (hasLockedGameplay) return;
            hasLockedGameplay = true;

            if (playerInput == null)
                playerInput = FindAnyObjectByType<PlayerInput>();

            Time.timeScale = 0f;
            CharacterContext.HitStop.IsPaused = true;

            if (GameProgress.Instance != null)
                GameProgress.Instance.IsPaused = true;

            if (playerInput != null)
                playerInput.DeactivateInput();
        }

        private void FinishAndRestore()
        {
            currentPhase = Phase.Hidden;
            phaseTimer = 0f;
            IsShowing = false;

            if (root != null)
                root.SetActive(false);

            if (!hasLockedGameplay) return;
            hasLockedGameplay = false;

            // Chỉ mở lại timeScale & input nếu PauseMenu không đang mở
            if (pauseMenu != null && pauseMenu.IsOpen) return;

            CharacterContext.HitStop.IsPaused = false;
            Time.timeScale = 1f;

            if (GameProgress.Instance != null)
                GameProgress.Instance.IsPaused = false;

            if (playerInput != null)
                playerInput.ActivateInput();
        }

        private void SetAlpha(float alpha)
        {
            if (canvasGroup != null)
                canvasGroup.alpha = alpha;
        }

        // ================================================================
        // TEST NHANH TRONG EDITOR
        // ================================================================

        [ContextMenu("Test: Thông báo Đá Đỏ (Rìu Lửa)")]
        private void DebugShowRedStone() => HandleStoneAdded(StoneId.Red);

        [ContextMenu("Test: Thông báo Đá Vàng (Lướt)")]
        private void DebugShowYellowStone() => HandleStoneAdded(StoneId.Yellow);

        [ContextMenu("Test: Thông báo Đá Xanh (Trồng Cây)")]
        private void DebugShowGreenStone() => HandleStoneAdded(StoneId.Green);
    }
}