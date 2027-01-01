using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Woodcutter.Core;
using Woodcutter.Data;
using Woodcutter.Player;
using Woodcutter.World;

namespace Woodcutter.UI
{
    /// <summary>
    /// Menu chính (SRS FR-SYS-01, UC-01): Chơi mới, Tiếp tục, Tùy chọn, Thoát.
    /// - "Tiếp tục" mờ khi chưa có file lưu.
    /// - "Chơi mới" khi đã có file lưu thì hỏi xác nhận ghi đè.
    /// - File lưu hỏng thì thông báo và cho chơi mới.
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        [Header("Thông số")]
        [Tooltip("Dùng chung tên file lưu với GameProgress.")]
        [SerializeField] private SaveRespawnSettingsSO saveSettings;

        [Tooltip("Scene nền chứa Player + camera + RoomManager + GameProgress. " +
                 "Hiện là Sandbox_RoomTransition; phòng bắt đầu đặt ở RoomManager.startRoomId (R1-01).")]
        [SerializeField] private string gameSceneName = RoomManager.DefaultPersistentSceneName;

        [Header("Nút")]
        [SerializeField] private Button newGameButton;
        [SerializeField] private Button continueButton;
        [SerializeField] private Button optionsButton;
        [SerializeField] private Button quitButton;

        [Header("Hộp thoại")]
        [SerializeField] private ConfirmDialog dialog;

        [Header("Tùy chọn")]
        [SerializeField] private OptionsPanel optionsPanel;

        private bool isStarting;

        private void Awake()
        {
            if (newGameButton != null) newGameButton.onClick.AddListener(OnNewGame);
            if (continueButton != null) continueButton.onClick.AddListener(OnContinue);
            if (quitButton != null) quitButton.onClick.AddListener(OnQuit);
            if (optionsButton != null)
            {
                optionsButton.interactable = optionsPanel != null;
                optionsButton.onClick.AddListener(OnOptions);
            }
        }

        private void Start()
        {
            // Về từ menu tạm dừng: đảm bảo thời gian và âm thanh chạy lại
            Time.timeScale = 1f;
            CharacterContext.HitStop.IsPaused = false;
            AudioListener.pause = false;

            SaveSystem.Configure(saveSettings != null ? saveSettings.saveFileName : SaveSystem.DefaultFileName);
            RefreshButtons();
            SelectDefault();
        }

        private void RefreshButtons()
        {
            if (continueButton != null) continueButton.interactable = SaveSystem.HasSave();
        }

        private void SelectDefault()
        {
            Button first = continueButton != null && continueButton.interactable ? continueButton : newGameButton;
            Select(first);
        }

        private static void Select(Button button)
        {
            if (EventSystem.current != null && button != null)
                EventSystem.current.SetSelectedGameObject(button.gameObject);
        }

        private void OnNewGame()
        {
            if (isStarting) return;

            if (SaveSystem.HasSave() && dialog != null)
                dialog.Show("menu.confirm_overwrite", () => StartGame(GameStartMode.NewGame));
            else
                StartGame(GameStartMode.NewGame);
        }

        private void OnContinue()
        {
            if (isStarting) return;

            switch (SaveSystem.TryLoad(out _))
            {
                case SaveLoadResult.Ok:
                    StartGame(GameStartMode.Continue);
                    break;
                case SaveLoadResult.Corrupt:
                    if (dialog != null)
                        dialog.Show("menu.save_corrupt", () => StartGame(GameStartMode.NewGame));
                    else
                        StartGame(GameStartMode.NewGame);
                    break;
                default:
                    RefreshButtons();
                    SelectDefault();
                    break;
            }
        }

        private void OnOptions()
        {
            if (isStarting || optionsPanel == null) return;
            optionsPanel.Open(() => Select(optionsButton));
        }

        private void StartGame(GameStartMode mode)
        {
            if (!Application.CanStreamedLevelBeLoaded(gameSceneName))
            {
                Debug.LogError($"[MainMenu] Không nạp được scene '{gameSceneName}'. Thêm vào Build Profiles > Scene List.", this);
                return;
            }

            isStarting = true;
            SetButtonsInteractable(false);
            GameProgress.RequestStart(mode);
            SceneManager.LoadSceneAsync(gameSceneName, LoadSceneMode.Single);
        }

        private void SetButtonsInteractable(bool value)
        {
            if (newGameButton != null) newGameButton.interactable = value;
            if (continueButton != null) continueButton.interactable = value;
            if (optionsButton != null) optionsButton.interactable = value && optionsPanel != null;
            if (quitButton != null) quitButton.interactable = value;
        }

        private void OnQuit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
