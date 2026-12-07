using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Woodcutter.Core;

namespace Woodcutter.UI
{
    /// <summary>
    /// Thanh máu boss ở giữa đáy màn hình (T035). Tự dựng canvas riêng lúc chạy, không cần đặt vào scene:
    /// boss gọi <see cref="Create"/> khi bắt đầu. Khung băng (9-slice), máu đỏ, vệt trắng tụt chậm sau khi trúng đòn,
    /// lớp băng mờ phủ lên máu khi boss có giáp, vạch đánh dấu mốc chuyển giai đoạn.
    /// Kích thước tính theo điểm ảnh của độ phân giải tham chiếu 640×360 (giống HUD).
    /// </summary>
    public sealed class BossHealthBarUI : MonoBehaviour
    {
        [Serializable]
        public class Style
        {
            public Sprite frame;
            [Tooltip("Hình máu (gradient đỏ), kéo giãn theo chiều ngang")]
            public Sprite fill;
            [Tooltip("Hình trắng trơn, tô màu bằng code (vệt tụt máu, lớp giáp, vạch giai đoạn)")]
            public Sprite solid;
            [Tooltip("File ngôn ngữ, nạp nếu scene chưa nạp (vd. Sandbox) để hiện tên boss")]
            public TextAsset languageFile;
            [Tooltip("Kích thước khung (px ở 640×360). Chiều cao nên bằng chiều cao hình khung")]
            public Vector2 size = new Vector2(300f, 26f);
            [Tooltip("Cách đáy màn hình (px ở 640×360)")]
            public float bottomMargin = 12f;
            [Tooltip("Ô chứa máu nằm trong khung: cách trái/phải, cách đáy, cao (px của hình khung)")]
            public float wellInsetX = 9f, wellBottom = 10f, wellHeight = 6f;
            public Color trailColor = new Color(1f, 0.95f, 0.9f, 0.9f);
            public Color frostColor = new Color(0.86f, 0.95f, 1f, 0.6f);
            public Color markerColor = new Color(0.12f, 0.16f, 0.23f, 1f);
            public Color nameColor = new Color(0.87f, 0.93f, 0.97f, 1f);
            public float nameFontSize = 12f;
            [Tooltip("Vệt trắng đứng yên bao lâu sau khi trúng đòn rồi mới tụt (giây)")]
            public float trailDelay = 0.4f;
            [Tooltip("Tốc độ vệt trắng tụt (phần thanh / giây)")]
            public float trailSpeed = 0.7f;
            public float fadeTime = 0.4f;
        }

        private IBossHealthSource source;
        private UnityEngine.Object sourceObject;
        private Style style;
        private CanvasGroup group;
        private RectTransform root;
        private Image fill, trail, frost, marker;
        private TMP_Text nameText;
        private float shown, trailHoldUntil, shakeUntil, deadSince = -1f;
        private int lastHp = -1;
        private Vector2 rootPos;

        public static BossHealthBarUI Create(IBossHealthSource source, Style style)
        {
            var go = new GameObject("BossHealthBar");
            var bar = go.AddComponent<BossHealthBarUI>();
            bar.source = source;
            bar.sourceObject = source as UnityEngine.Object;
            bar.style = style ?? new Style();
            bar.Build();
            return bar;
        }

        private void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(640f, 360f);
            group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;

            // Khung
            root = NewRect("Frame", transform);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0f);
            root.pivot = new Vector2(0.5f, 0f);
            root.sizeDelta = style.size;
            rootPos = new Vector2(0f, style.bottomMargin);
            root.anchoredPosition = rootPos;
            var frameImg = root.gameObject.AddComponent<Image>();
            frameImg.sprite = style.frame;
            frameImg.type = Image.Type.Sliced;
            frameImg.raycastTarget = false;
            // 1 px của hình = 1 px ở độ phân giải tham chiếu, viền 9-slice không bị phóng to
            if (style.frame != null) frameImg.pixelsPerUnitMultiplier = scaler.referencePixelsPerUnit / style.frame.pixelsPerUnit;

            // Ô chứa máu
            var well = NewRect("Well", root);
            well.anchorMin = new Vector2(0f, 0f);
            well.anchorMax = new Vector2(1f, 0f);
            well.pivot = new Vector2(0.5f, 0f);
            well.offsetMin = new Vector2(style.wellInsetX, style.wellBottom);
            well.offsetMax = new Vector2(-style.wellInsetX, style.wellBottom + style.wellHeight);

            trail = FillImage("Trail", well, style.solid, style.trailColor);
            fill = FillImage("Fill", well, style.fill, Color.white);
            frost = FillImage("ArmorFrost", well, style.solid, style.frostColor);
            frost.fillAmount = 0f;

            // Vạch mốc giai đoạn
            var markerRect = NewRect("PhaseMarker", well);
            markerRect.anchorMin = new Vector2(0f, 0f);
            markerRect.anchorMax = new Vector2(0f, 1f);
            markerRect.pivot = new Vector2(0.5f, 0.5f);
            markerRect.sizeDelta = new Vector2(1f, 0f);
            marker = markerRect.gameObject.AddComponent<Image>();
            marker.sprite = style.solid;
            marker.color = style.markerColor;
            marker.raycastTarget = false;

            // Tên boss
            if (!Localization.IsLoaded && style.languageFile != null) Localization.Load(style.languageFile);
            var nameRect = NewRect("Name", root);
            nameRect.anchorMin = new Vector2(0f, 1f);
            nameRect.anchorMax = new Vector2(1f, 1f);
            nameRect.pivot = new Vector2(0f, 0f);
            nameRect.offsetMin = new Vector2(style.wellInsetX + 4f, -4f);
            nameRect.offsetMax = new Vector2(-style.wellInsetX, 12f);
            nameText = nameRect.gameObject.AddComponent<TextMeshProUGUI>();
            nameText.text = Localization.Get(source.DisplayNameKey);
            nameText.fontSize = style.nameFontSize;
            nameText.color = style.nameColor;
            nameText.alignment = TextAlignmentOptions.BottomLeft;
            nameText.textWrappingMode = TextWrappingModes.NoWrap;
            nameText.raycastTarget = false;
            Localization.OnLanguageChanged += RefreshName;

            Refresh(true);
        }

        private void OnDestroy() => Localization.OnLanguageChanged -= RefreshName;

        private void RefreshName()
        {
            if (nameText != null && source != null) nameText.text = Localization.Get(source.DisplayNameKey);
        }

        private void Update()
        {
            if (sourceObject == null) { Destroy(gameObject); return; } // boss bị xóa
            Refresh(false);
        }

        private void Refresh(bool instant)
        {
            float ratio = source.MaxHp > 0 ? Mathf.Clamp01(source.CurrentHp / (float)source.MaxHp) : 0f;
            fill.fillAmount = ratio;

            if (lastHp >= 0 && source.CurrentHp < lastHp)
            {
                trailHoldUntil = Time.unscaledTime + style.trailDelay;
                shakeUntil = Time.unscaledTime + 0.12f;
            }
            lastHp = source.CurrentHp;

            if (instant || trail.fillAmount < ratio) trail.fillAmount = ratio;
            else if (Time.unscaledTime >= trailHoldUntil)
                trail.fillAmount = Mathf.MoveTowards(trail.fillAmount, ratio, style.trailSpeed * Time.unscaledDeltaTime);

            // Lớp băng phủ lên phần máu còn lại, mỏng dần theo giáp
            frost.fillAmount = ratio * Mathf.Clamp01(source.ArmorRatio);

            float m = source.PhaseMarker;
            marker.enabled = m > 0f && m < 1f;
            if (marker.enabled)
            {
                var r = marker.rectTransform;
                r.anchorMin = new Vector2(m, 0f);
                r.anchorMax = new Vector2(m, 1f);
            }

            // Rung nhẹ khi boss mất máu
            root.anchoredPosition = Time.unscaledTime < shakeUntil
                ? rootPos + new Vector2(UnityEngine.Random.Range(-2, 3), UnityEngine.Random.Range(-1, 2))
                : rootPos;

            // Hiện khi vào trận, ẩn sau khi boss chết
            bool visible = source.IsEngaged && !source.IsDead;
            if (source.IsDead)
            {
                if (deadSince < 0f) deadSince = Time.unscaledTime;
                visible = Time.unscaledTime - deadSince < 1.2f;
            }
            float target = visible ? 1f : 0f;
            shown = instant ? target : Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, style.fadeTime));
            group.alpha = shown;
            if (source.IsDead && shown <= 0f && deadSince >= 0f) Destroy(gameObject);
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        private static Image FillImage(string name, RectTransform parent, Sprite sprite, Color color)
        {
            var rt = NewRect(name, parent);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillOrigin = (int)Image.OriginHorizontal.Left;
            img.raycastTarget = false;
            return img;
        }
    }
}
