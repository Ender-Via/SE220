using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Woodcutter.Data;

namespace Woodcutter.UI
{
    /// <summary>
    /// Giao diện cảnh kết (FR-NAR-04, SRS mục UI "Credits"): dòng chữ dẫn truyện, credits cuộn trên nền
    /// đã hồi màu, màn tối cuối trước khi về menu chính. Chữ lấy từ file ngôn ngữ (NFR-15).
    /// <see cref="Woodcutter.World.EndingSequence"/> điều khiển; mọi hiệu ứng chạy theo thời gian thực.
    /// </summary>
    public class EndingUI : MonoBehaviour
    {
        [Header("Chữ dẫn truyện")]
        [SerializeField] private CanvasGroup captionGroup;
        [SerializeField] private Text captionText;

        [Header("Credits")]
        [Tooltip("Nhóm chứa nền mờ + chữ credits.")]
        [SerializeField] private CanvasGroup creditsGroup;
        [Tooltip("Khung nhìn của credits (thường phủ cả màn hình).")]
        [SerializeField] private RectTransform creditsViewport;
        [Tooltip("Chữ credits, anchor dưới-giữa, pivot trên-giữa: cuộn từ dưới lên.")]
        [SerializeField] private Text creditsText;
        [SerializeField] private string creditsKey = "credits.body";

        [Header("Màn tối cuối")]
        [SerializeField] private CanvasGroup blackOverlay;

        [Tooltip("File ngôn ngữ mặc định, dùng khi bảng chữ chưa nạp (mở thẳng scene để thử).")]
        [SerializeField] private TextAsset languageFile;

        private void Awake()
        {
            if (!Localization.IsLoaded && languageFile != null)
                Localization.Load(languageFile);

            SetGroup(captionGroup, 0f);
            SetGroup(creditsGroup, 0f);
            SetGroup(blackOverlay, 0f);
        }

        /// <summary>Hiện một dòng chữ theo khóa: hiện dần, giữ, mờ dần.</summary>
        public IEnumerator ShowCaption(string key, EndingSettingsSO settings)
        {
            if (captionText != null) captionText.text = Localization.Get(key);
            yield return Fade(captionGroup, 1f, settings.captionFadeDuration);
            yield return Wait(settings.captionHoldDuration);
            yield return Fade(captionGroup, 0f, settings.captionFadeDuration);
        }

        /// <summary>Cuộn credits từ dưới lên tới khi dòng cuối ở giữa màn hình, giữ lại rồi kết thúc.</summary>
        public IEnumerator PlayCredits(EndingSettingsSO settings)
        {
            if (creditsText == null || creditsViewport == null)
            {
                Debug.LogWarning("[EndingUI] Chưa gán creditsText/creditsViewport, bỏ qua credits.", this);
                yield break;
            }

            creditsText.text = Localization.Get(creditsKey);
            RectTransform content = creditsText.rectTransform;
            Canvas.ForceUpdateCanvases();
            float contentHeight = creditsText.preferredHeight;
            content.sizeDelta = new Vector2(content.sizeDelta.x, contentHeight);

            float viewHeight = creditsViewport.rect.height;
            float y = 0f;
            float endY = contentHeight + viewHeight * 0.5f;
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, y);

            yield return Fade(creditsGroup, 1f, settings.creditsFadeInDuration);

            while (y < endY)
            {
                y = Mathf.Min(endY, y + settings.creditsScrollSpeed * Step());
                content.anchoredPosition = new Vector2(content.anchoredPosition.x, y);
                yield return null;
            }

            yield return Wait(settings.creditsHoldAtEnd);
        }

        /// <summary>Ẩn credits ngay (xem từ menu chính rồi bỏ qua hoặc xem hết).</summary>
        public void HideCredits() => SetGroup(creditsGroup, 0f);

        public IEnumerator FadeToBlack(float duration)
        {
            yield return Fade(blackOverlay, 1f, duration);
        }

        // ================================================================
        // TIỆN ÍCH
        // ================================================================

        private static float Step() => Mathf.Min(Time.unscaledDeltaTime, 0.1f);

        private static IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Step();
                yield return null;
            }
        }

        private static IEnumerator Fade(CanvasGroup group, float target, float duration)
        {
            if (group == null) yield break;
            float start = group.alpha;
            float t = 0f;
            while (t < duration)
            {
                t += Step();
                group.alpha = Mathf.Lerp(start, target, Mathf.Clamp01(t / duration));
                yield return null;
            }
            group.alpha = target;
        }

        private static void SetGroup(CanvasGroup group, float alpha)
        {
            if (group == null) return;
            group.alpha = alpha;
            group.blocksRaycasts = false;
            group.interactable = false;
        }
    }
}
