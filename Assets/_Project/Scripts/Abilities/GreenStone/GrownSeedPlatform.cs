using System;
using System.Collections;
using UnityEngine;

namespace Woodcutter.Abilities.GreenStone
{
    /// <summary>
    /// Bệ cây mọc lên từ ô đất đánh dấu khi gieo hạt Đá Xanh (FR-ABL-03).
    /// Mọc trong thời gian seedGrowDuration (<= 0.5s), đạt chiều cao platformHeight (3 ô).
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class GrownSeedPlatform : MonoBehaviour
    {
        [Header("Kích thước & thời gian mọc")]
        [SerializeField] private float platformWidth = 2f;
        [SerializeField] private float defaultHeight = 3f;
        [SerializeField] private float defaultGrowDuration = 0.5f;

        [Header("Visual (tùy chọn)")]
        [SerializeField] private SpriteRenderer visualRenderer;

        private BoxCollider2D boxCollider;
        private Action onPlatformDestroyed;
        private Coroutine growRoutine;

        public bool IsGrown { get; private set; }

        private void Awake()
        {
            boxCollider = GetComponent<BoxCollider2D>();
            if (visualRenderer == null)
                visualRenderer = GetComponentInChildren<SpriteRenderer>();
        }

        /// <summary>
        /// Khởi tạo và bắt đầu mọc bệ từ đáy (vị trí spawn) lên độ cao <paramref name="targetHeight"/>.
        /// </summary>
        public void BeginGrow(float targetHeight, float growDuration, Action onDestroyedCallback)
        {
            onPlatformDestroyed = onDestroyedCallback;

            float height = Mathf.Max(0.1f, targetHeight > 0f ? targetHeight : defaultHeight);
            float duration = Mathf.Max(0.01f, growDuration > 0f ? growDuration : defaultGrowDuration);

            // Đặt gốc bệ ở đáy (y = 0 local) để scale Y mọc thẳng đứng lên trên
            SetPlatformGeometry(height, scaleY: 0.02f);

            if (growRoutine != null)
                StopCoroutine(growRoutine);

            growRoutine = StartCoroutine(GrowRoutine(height, duration));
        }

        private IEnumerator GrowRoutine(float targetHeight, float duration)
        {
            float elapsed = 0f;
            const float minScaleY = 0.02f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                // Ease-out nhẹ để bệ vươn lên gọn và đứng được sớm
                float eased = 1f - Mathf.Pow(1f - t, 2f);
                float currentScaleY = Mathf.Lerp(minScaleY, 1f, eased);

                ApplyScaleY(targetHeight, currentScaleY);
                yield return null;
            }

            ApplyScaleY(targetHeight, 1f);
            IsGrown = true;
            growRoutine = null;
        }

        private void SetPlatformGeometry(float height, float scaleY)
        {
            if (boxCollider != null)
            {
                boxCollider.size = new Vector2(platformWidth, height);
            }

            if (visualRenderer != null && visualRenderer.transform != transform)
            {
                visualRenderer.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
                visualRenderer.transform.localScale = new Vector3(platformWidth, height, 1f);
            }
            else if (visualRenderer != null)
            {
                visualRenderer.drawMode = SpriteDrawMode.Sliced;
                visualRenderer.size = new Vector2(platformWidth, height);
            }

            ApplyScaleY(height, scaleY);
        }

        private void ApplyScaleY(float height, float scaleY)
        {
            transform.localScale = new Vector3(1f, scaleY, 1f);
            if (boxCollider != null)
            {
                boxCollider.offset = new Vector2(0f, height * 0.5f);
            }
        }

        private void OnDestroy()
        {
            if (growRoutine != null)
            {
                StopCoroutine(growRoutine);
                growRoutine = null;
            }

            onPlatformDestroyed?.Invoke();
            onPlatformDestroyed = null;
        }
    }
}