using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Woodcutter.Core;

namespace Woodcutter.UI
{
    /// <summary>
    /// Màn hình Tùy chọn (SRS FR-SYS-04), dùng chung cho menu chính và menu tạm dừng (prefab PF_OptionsPanel):
    /// âm lượng nhạc, âm lượng hiệu ứng, toàn màn hình. Đổi là áp dụng ngay, ghi settings.json khi đóng.
    /// Ở menu chính có thêm nút Credits; trong menu tạm dừng <see cref="credits"/> để trống nên nút ẩn.
    /// Quay lại bằng nút, Esc hoặc B.
    /// </summary>
    public class OptionsPanel : MonoBehaviour
    {
        [SerializeField] private GameObject root;

        [Header("Âm lượng (thanh trượt 0–10)")]
        [SerializeField] private Slider musicSlider;
        [SerializeField] private Text musicValue;
        [SerializeField] private Slider sfxSlider;
        [SerializeField] private Text sfxValue;

        [Header("Màn hình")]
        [SerializeField] private Toggle fullscreenToggle;

        [Header("Nút")]
        [SerializeField] private Button creditsButton;
        [SerializeField] private Button backButton;

        [Header("Tham chiếu nơi đặt")]
        [Tooltip("Ẩn khi mở Tùy chọn, hiện lại khi đóng (nút menu, logo).")]
        [SerializeField] private GameObject[] hideWhileOpen;
        [Tooltip("Màn hình credits (chỉ có ở menu chính). Để trống = ẩn nút Credits.")]
        [SerializeField] private MenuCredits credits;

        private Action onClosed;
        private int shownFrame;

        public bool IsOpen { get; private set; }

        private void Awake()
        {
            if (musicSlider != null) musicSlider.onValueChanged.AddListener(OnMusicChanged);
            if (sfxSlider != null) sfxSlider.onValueChanged.AddListener(OnSfxChanged);
            if (fullscreenToggle != null) fullscreenToggle.onValueChanged.AddListener(OnFullscreenChanged);
            if (backButton != null) backButton.onClick.AddListener(Close);
            if (creditsButton != null)
            {
                creditsButton.gameObject.SetActive(credits != null);
                creditsButton.onClick.AddListener(PlayCredits);
            }
            if (!IsOpen && root != null) root.SetActive(false);
        }

        private void OnDisable()
        {
            // Rời scene khi đang mở: vẫn giữ những gì người chơi vừa chỉnh
            if (IsOpen) GameSettings.Save();
        }

        private void Update()
        {
            if (!IsOpen || root == null || !root.activeSelf || Time.frameCount == shownFrame) return;
            if (CancelPressed()) Close();
        }

        public void Open(Action closed = null)
        {
            if (IsOpen) return;
            IsOpen = true;
            onClosed = closed;

            GameSettings.SyncDisplay();
            if (musicSlider != null) musicSlider.SetValueWithoutNotify(ToStep(GameSettings.MusicVolume, musicSlider));
            if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(ToStep(GameSettings.SfxVolume, sfxSlider));
            if (fullscreenToggle != null) fullscreenToggle.SetIsOnWithoutNotify(GameSettings.Fullscreen);
            RefreshValues();

            SetOthersVisible(false);
            Show(musicSlider != null ? musicSlider.gameObject : null);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            GameSettings.Save();
            if (root != null) root.SetActive(false);
            SetOthersVisible(true);

            Action callback = onClosed;
            onClosed = null;
            callback?.Invoke();
        }

        private void PlayCredits()
        {
            if (credits == null) return;
            root.SetActive(false);
            credits.Play(() => Show(creditsButton.gameObject));
        }

        private void Show(GameObject selected)
        {
            if (root != null) root.SetActive(true);
            shownFrame = Time.frameCount; // phím vừa đóng màn hình trước không đóng luôn màn hình này
            if (EventSystem.current != null && selected != null)
                EventSystem.current.SetSelectedGameObject(selected);
        }

        private void SetOthersVisible(bool visible)
        {
            if (hideWhileOpen == null) return;
            foreach (GameObject go in hideWhileOpen)
                if (go != null) go.SetActive(visible);
        }

        private void OnMusicChanged(float step)
        {
            GameSettings.MusicVolume = step / musicSlider.maxValue;
            RefreshValues();
        }

        private void OnSfxChanged(float step)
        {
            GameSettings.SfxVolume = step / sfxSlider.maxValue;
            RefreshValues();
        }

        private static void OnFullscreenChanged(bool on) => GameSettings.Fullscreen = on;

        private void RefreshValues()
        {
            if (musicValue != null) musicValue.text = $"{Mathf.RoundToInt(GameSettings.MusicVolume * 100f)}%";
            if (sfxValue != null) sfxValue.text = $"{Mathf.RoundToInt(GameSettings.SfxVolume * 100f)}%";
        }

        private static float ToStep(float volume, Slider slider) => Mathf.Round(volume * slider.maxValue);

        /// <summary>Esc hoặc B vừa được bấm trong khung hình này.</summary>
        internal static bool CancelPressed()
        {
            return (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
        }
    }
}
