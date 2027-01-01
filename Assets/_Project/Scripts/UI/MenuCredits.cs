using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Woodcutter.Data;

namespace Woodcutter.UI
{
    /// <summary>
    /// Xem credits từ menu chính (T048). Dùng lại <see cref="EndingUI"/> và chuỗi credits.body của cảnh kết,
    /// nên chỉ có một danh sách credits. Bỏ qua bằng Esc, Enter, chuột trái, A hoặc B.
    /// </summary>
    public class MenuCredits : MonoBehaviour
    {
        [SerializeField] private EndingUI ui;
        [SerializeField] private EndingSettingsSO settings;

        private Action onDone;
        private int startFrame;

        public bool IsPlaying { get; private set; }

        public void Play(Action done)
        {
            if (IsPlaying) return;
            if (ui == null || settings == null)
            {
                Debug.LogWarning("[MenuCredits] Chưa gán EndingUI hoặc EndingSettings.", this);
                done?.Invoke();
                return;
            }

            IsPlaying = true;
            onDone = done;
            startFrame = Time.frameCount;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            yield return ui.PlayCredits(settings);
            Finish();
        }

        private void Update()
        {
            if (IsPlaying && Time.frameCount != startFrame && SkipPressed()) Finish();
        }

        private void Finish()
        {
            if (!IsPlaying) return;
            IsPlaying = false;
            StopAllCoroutines();
            ui.HideCredits();

            Action callback = onDone;
            onDone = null;
            callback?.Invoke();
        }

        private static bool SkipPressed()
        {
            return OptionsPanel.CancelPressed()
                || (Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame)
                || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);
        }
    }
}
