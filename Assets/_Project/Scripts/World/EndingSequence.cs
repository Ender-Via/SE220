using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Woodcutter.Data;
using Woodcutter.UI;

namespace Woodcutter.World
{
    /// <summary>
    /// Cảnh kết ở R3-05 (SRS FR-NAR-04, UC-06 bước 4):
    /// đặt 3 viên đá vào phiến đá → cây chưa hồi sinh → trả cán rìu về gốc cây → hồi màu toàn cảnh
    /// → credits → về menu chính. Đặt trong scene phòng R3-05.
    ///
    /// Phiến đá khóa tới khi boss cuối bị hạ: boss gọi <see cref="BeginEnding"/> sau khi quỳ, đặt rìu, tan biến.
    /// Vào lại phòng khi boss đã nằm trong bosses_defeated thì phiến đá mở sẵn.
    /// </summary>
    public class EndingSequence : MonoBehaviour
    {
        private enum Stage { Locked, AwaitAltar, AwaitRoot, Playing, Finished }

        /// <summary>Đang chạy cảnh cắt (khóa menu tạm dừng).</summary>
        public static bool IsPlaying { get; private set; }

        [SerializeField] private EndingSettingsSO settings;

        [Header("Phiến đá")]
        [SerializeField] private EndingInteractPoint altarPoint;
        [Tooltip("Viên đá hiện trên phiến đá, cùng thứ tự với Required Stones trong EndingSettings. Ẩn tới lúc đặt.")]
        [SerializeField] private GameObject[] placedStones;

        [Header("Gốc cây")]
        [SerializeField] private EndingInteractPoint rootPoint;
        [Tooltip("Cán rìu cắm ở gốc cây, hiện khi người chơi trả cán rìu.")]
        [SerializeField] private GameObject axeHandleAtRoot;

        [Header("Giao diện")]
        [SerializeField] private EndingUI ui;

        [Header("Thử nghiệm")]
        [Tooltip("Mở phiến đá ngay khi vào phòng, không cần hạ boss (sandbox).")]
        [SerializeField] private bool unlockOnStart;
        [Tooltip("Ghi game_completed vào file lưu khi xem ending. Tắt trong sandbox để không ghi đè file lưu thật.")]
        [SerializeField] private bool saveCompletion = true;

        private Stage stage = Stage.Locked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => IsPlaying = false;

        private void Awake()
        {
            if (settings == null) settings = ScriptableObject.CreateInstance<EndingSettingsSO>();
            if (ui == null) ui = FindAnyObjectByType<EndingUI>();

            if (placedStones != null)
                foreach (GameObject s in placedStones)
                    if (s != null) s.SetActive(false);
            if (axeHandleAtRoot != null) axeHandleAtRoot.SetActive(false);
        }

        private void OnEnable()
        {
            if (altarPoint != null) altarPoint.Interacted += HandleAltar;
            if (rootPoint != null) rootPoint.Interacted += HandleRoot;
        }

        private void OnDisable()
        {
            if (altarPoint != null) altarPoint.Interacted -= HandleAltar;
            if (rootPoint != null) rootPoint.Interacted -= HandleRoot;
            if (IsPlaying) Release();
        }

        private void Start()
        {
            SetPoints(false, false);

            GameProgress progress = GameProgress.Instance;
            bool bossDown = progress != null && !string.IsNullOrEmpty(settings.finalBossId)
                            && progress.IsBossDefeated(settings.finalBossId);
            if (unlockOnStart || bossDown)
                BeginEnding();
        }

        // ================================================================
        // API
        // ================================================================

        /// <summary>Boss cuối bị hạ: mở phiến đá. Boss tự ghi bosses_defeated (finalBossId) trước khi gọi.</summary>
        public void BeginEnding()
        {
            if (stage != Stage.Locked) return;
            stage = Stage.AwaitAltar;
            SetPoints(true, false);
        }

        /// <summary>Người chơi có đủ đá để đặt vào phiến đá chưa.</summary>
        public bool HasAllStones()
        {
            GameProgress progress = GameProgress.Instance;
            if (progress == null) return false;
            foreach (string id in settings.requiredStones)
                if (!progress.HasStone(id)) return false;
            return true;
        }

        // ================================================================
        // PHIẾN ĐÁ
        // ================================================================

        private void HandleAltar()
        {
            if (stage != Stage.AwaitAltar || IsPlaying) return;
            StartCoroutine(HasAllStones() ? AltarRoutine() : MissingStonesRoutine());
        }

        private IEnumerator MissingStonesRoutine()
        {
            Hold();
            yield return Caption("ending.missing_stones");
            Release();
        }

        private IEnumerator AltarRoutine()
        {
            Hold();
            SetPoints(false, false);

            for (int i = 0; i < settings.requiredStones.Length; i++)
            {
                yield return Wait(settings.stonePlaceInterval);
                if (placedStones != null && i < placedStones.Length && placedStones[i] != null)
                    placedStones[i].SetActive(true);
            }

            yield return Wait(settings.pauseAfterStones);
            yield return Caption("ending.tree_silent");
            yield return Caption("ending.axe_handle_hint");

            stage = Stage.AwaitRoot;
            SetPoints(false, true);
            Release();
        }

        // ================================================================
        // GỐC CÂY → HỒI MÀU → CREDITS
        // ================================================================

        private void HandleRoot()
        {
            if (stage != Stage.AwaitRoot || IsPlaying) return;
            StartCoroutine(RootRoutine());
        }

        private IEnumerator RootRoutine()
        {
            stage = Stage.Playing;
            Hold();
            SetPoints(false, false);

            if (axeHandleAtRoot != null) axeHandleAtRoot.SetActive(true);
            yield return Caption("ending.return_handle");
            yield return Wait(settings.pauseBeforeRestore);

            ColorRestoreController restore = ColorRestoreController.Instance;
            if (restore != null)
                yield return Wait(restore.PlayGlobalRestore());
            else
                Debug.LogWarning("[Ending] Không có ColorRestoreController trong scene nền: bỏ qua hồi màu.", this);

            yield return Caption("ending.color_returns");
            yield return Wait(settings.pauseAfterRestore);

            // Đánh dấu đã xem ending trước credits: tắt game giữa credits vẫn tính là đã xong.
            GameProgress progress = GameProgress.Instance;
            if (saveCompletion && progress != null)
                progress.MarkGameCompleted();

            if (ui != null)
            {
                yield return ui.PlayCredits(settings);
                yield return ui.FadeToBlack(settings.finalFadeOutDuration);
            }

            stage = Stage.Finished;
            ReturnToMainMenu();
        }

        private void ReturnToMainMenu()
        {
            IsPlaying = false;
            Time.timeScale = 1f;

            if (!Application.CanStreamedLevelBeLoaded(settings.mainMenuSceneName))
            {
                Debug.LogError($"[Ending] Không nạp được scene '{settings.mainMenuSceneName}'. Thêm vào Build Profiles > Scene List.", this);
                Release();
                return;
            }
            SceneManager.LoadScene(settings.mainMenuSceneName, LoadSceneMode.Single);
        }

        // ================================================================
        // TIỆN ÍCH
        // ================================================================

        private void SetPoints(bool altar, bool root)
        {
            if (altarPoint != null) altarPoint.Available = altar;
            if (rootPoint != null) rootPoint.Available = root;
        }

        /// <summary>Khóa nhân vật trong cảnh cắt.</summary>
        private void Hold()
        {
            IsPlaying = true;
            RoomManager.Instance?.SetPlayerFrozen(true);
        }

        private void Release()
        {
            IsPlaying = false;
            RoomManager.Instance?.SetPlayerFrozen(false);
        }

        private IEnumerator Caption(string key)
        {
            if (ui != null) yield return ui.ShowCaption(key, settings);
        }

        private static IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                yield return null;
            }
        }
    }
}
