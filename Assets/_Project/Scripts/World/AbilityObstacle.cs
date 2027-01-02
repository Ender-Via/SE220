using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using Woodcutter.Audio;
using Woodcutter.Core;
using Woodcutter.Data;

namespace Woodcutter.World
{
    /// <summary>
    /// Vật cản khóa theo năng lực (SRS FR-LVL-02, UC-04): băng, mạng nhện, dây leo, đống lửa...
    /// Chỉ loại sát thương đúng (mặc định Rìu lửa) mới mở được. Đánh sai thì rung nhẹ + bắn sự kiện để phát "coong".
    /// Khi mở: tắt va chạm, mờ dần trong ≤ 1 giây, ghi ID vào <c>opened_obstacles</c> của file lưu.
    /// Vào lại phòng / tải game: vật cản đã mở thì biến mất ngay.
    ///
    /// Cách dựng: đặt component lên GameObject có Collider2D (layer Ground để chặn đường).
    /// Hình vẽ nên nằm ở con <see cref="visualRoot"/> để rung không làm lệch va chạm.
    /// </summary>
    public class AbilityObstacle : MonoBehaviour, IDamageable
    {
        [Header("Nhận dạng")]
        [Tooltip("Phần đuôi ID, ví dụ \"ice\". ID đầy đủ = <mã phòng>_<phần đuôi>, ví dụ \"R1-04_ice\" (SRS mục 9). " +
                 "Trong cùng một phòng không được trùng.")]
        [SerializeField] private string localId = "ice";

        [Header("Điều kiện mở")]
        [Tooltip("Loại sát thương mở được vật cản. Băng/mạng nhện/dây leo/đống lửa: Fire (rìu lửa, đá đỏ).")]
        [SerializeField] private DamageType requiredDamageType = DamageType.Fire;

        [Header("Thông số")]
        [SerializeField] private AbilityObstacleSettingsSO settings;

        [Header("Hình và va chạm")]
        [Tooltip("Gốc hình vẽ để rung khi đánh sai. Trống = dùng chính transform này.")]
        [SerializeField] private Transform visualRoot;

        [Tooltip("Các đối tượng ẩn đi khi mở (băng, mạng nhện...). Trống = ẩn visualRoot.")]
        [SerializeField] private GameObject[] hideWhenOpened;

        [Tooltip("Các đối tượng hiện ra khi mở (ví dụ ngọn lửa của đống lửa).")]
        [SerializeField] private GameObject[] showWhenOpened;

        [Tooltip("Va chạm bị tắt khi mở. Trống = mọi Collider2D trên đối tượng này và con.")]
        [SerializeField] private Collider2D[] blockingColliders;

        [Header("Sự kiện (SFX/VFX gắn sau)")]
        [Tooltip("Trúng đúng năng lực, bắt đầu tan/cháy.")]
        public UnityEvent onOpened;

        [Tooltip("Đánh sai/chưa có năng lực: phát âm \"coong\".")]
        public UnityEvent onWrongHit;

        private bool isOpened;
        private float lastWrongHitTime = float.NegativeInfinity;
        private Coroutine shakeRoutine;
        private Vector3 visualBaseLocalPos;

        /// <summary>ID đầy đủ ghi vào file lưu, ví dụ "R1-04_ice".</summary>
        public string ObstacleId
        {
            get
            {
                string room = gameObject.scene.IsValid() && !string.IsNullOrEmpty(gameObject.scene.name)
                    ? gameObject.scene.name
                    : "NoScene";
                return $"{room}_{localId}";
            }
        }

        public bool IsOpened => isOpened;
        public DamageType RequiredDamageType => requiredDamageType;

        private void Awake()
        {
            if (settings == null) settings = ScriptableObject.CreateInstance<AbilityObstacleSettingsSO>();
            if (visualRoot == null) visualRoot = transform;
            visualBaseLocalPos = visualRoot.localPosition;
            if (blockingColliders == null || blockingColliders.Length == 0)
                blockingColliders = GetComponentsInChildren<Collider2D>(true);
        }

        private void Start()
        {
            // Trạng thái đã mở lấy từ tiến trình (giữ nguyên khi chết / tải lại game)
            GameProgress progress = GameProgress.Instance;
            if (progress != null && progress.IsObstacleOpened(ObstacleId))
                ApplyOpenedInstant();
        }

        // ================================================================
        // NHẬN ĐÒN
        // ================================================================

        public bool TakeDamage(DamageData damageData)
        {
            if (isOpened) return false;

            if (damageData.DamageType == requiredDamageType)
            {
                Open();
                return true;
            }

            WrongHit();
            // Trả false: không hit-stop như trúng quái; phản hồi riêng là rung nhẹ + "coong"
            return false;
        }

        /// <summary>Mở vật cản: ghi tiến trình, tắt va chạm, mờ dần.</summary>
        public void Open()
        {
            if (isOpened) return;
            isOpened = true;

            GameProgress progress = GameProgress.Instance;
            if (progress != null)
            {
                progress.MarkObstacleOpened(ObstacleId);
                if (settings.saveImmediately) progress.SaveGame();
            }
            else
            {
                Debug.LogWarning($"[AbilityObstacle] Không có GameProgress, trạng thái '{ObstacleId}' sẽ không được lưu.", this);
            }

            if (shakeRoutine != null) StopCoroutine(shakeRoutine);
            visualRoot.localPosition = visualBaseLocalPos;

            if (settings.disableCollidersImmediately) SetCollidersEnabled(false);
            SetActiveAll(showWhenOpened, true);
            GameAudioManager.Instance?.PlayIceBreak();
            onOpened?.Invoke();

            if (settings.openDuration > 0f && isActiveAndEnabled)
                StartCoroutine(FadeOutRoutine(settings.openDuration));
            else
                FinishOpen();
        }

        private void WrongHit()
        {
            if (Time.time - lastWrongHitTime < settings.wrongHitCooldown) return;
            lastWrongHitTime = Time.time;

            GameAudioManager.Instance?.PlayAxeWood();
            onWrongHit?.Invoke();
            if (settings.wrongHitShakeDuration > 0f && settings.wrongHitShakeAmplitude > 0f)
            {
                if (shakeRoutine != null) StopCoroutine(shakeRoutine);
                shakeRoutine = StartCoroutine(ShakeRoutine());
            }
        }

        // ================================================================
        // HIỆU ỨNG
        // ================================================================

        private IEnumerator ShakeRoutine()
        {
            float t = 0f;
            float duration = settings.wrongHitShakeDuration;
            while (t < duration)
            {
                float falloff = 1f - t / duration;
                float offset = Mathf.Sin(t * 90f) * settings.wrongHitShakeAmplitude * falloff;
                visualRoot.localPosition = visualBaseLocalPos + new Vector3(offset, 0f, 0f);
                t += Time.deltaTime;
                yield return null;
            }
            visualRoot.localPosition = visualBaseLocalPos;
            shakeRoutine = null;
        }

        private IEnumerator FadeOutRoutine(float duration)
        {
            List<SpriteRenderer> renderers = CollectHiddenRenderers();
            var baseColors = new Color[renderers.Count];
            for (int i = 0; i < renderers.Count; i++) baseColors[i] = renderers[i].color;

            float t = 0f;
            while (t < duration)
            {
                float k = 1f - t / duration;
                for (int i = 0; i < renderers.Count; i++)
                {
                    if (renderers[i] == null) continue;
                    Color c = baseColors[i];
                    c.a *= k;
                    renderers[i].color = c;
                }
                t += Time.deltaTime;
                yield return null;
            }

            // Trả màu gốc để lần bật lại (nếu có) không bị trong suốt
            for (int i = 0; i < renderers.Count; i++)
                if (renderers[i] != null) renderers[i].color = baseColors[i];

            FinishOpen();
        }

        private void FinishOpen()
        {
            SetCollidersEnabled(false);
            if (hideWhenOpened != null && hideWhenOpened.Length > 0)
                SetActiveAll(hideWhenOpened, false);
            else if (visualRoot != transform)
                visualRoot.gameObject.SetActive(false);
            else
            {
                // Không có danh sách riêng và hình nằm chung đối tượng: tắt renderer thay vì tắt cả GameObject
                foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            }
        }

        private void ApplyOpenedInstant()
        {
            isOpened = true;
            SetActiveAll(showWhenOpened, true);
            FinishOpen();
        }

        private List<SpriteRenderer> CollectHiddenRenderers()
        {
            var list = new List<SpriteRenderer>();
            if (hideWhenOpened != null && hideWhenOpened.Length > 0)
            {
                foreach (GameObject go in hideWhenOpened)
                    if (go != null) list.AddRange(go.GetComponentsInChildren<SpriteRenderer>());
            }
            else
            {
                list.AddRange(visualRoot.GetComponentsInChildren<SpriteRenderer>());
            }
            return list;
        }

        private void SetCollidersEnabled(bool value)
        {
            if (blockingColliders == null) return;
            foreach (Collider2D c in blockingColliders)
                if (c != null) c.enabled = value;
        }

        private static void SetActiveAll(GameObject[] objects, bool value)
        {
            if (objects == null) return;
            foreach (GameObject go in objects)
                if (go != null) go.SetActive(value);
        }

        // ================================================================
        // THỬ TRONG EDITOR (rìu lửa chưa có)
        // ================================================================

        [ContextMenu("Test: Trúng rìu lửa")]
        private void DebugFireHit()
        {
            TakeDamage(new DamageData(2, DamageType.Fire, transform.position, Vector2.right));
        }

        [ContextMenu("Test: Trúng đòn thường (sai)")]
        private void DebugNormalHit()
        {
            TakeDamage(new DamageData(1, DamageType.Normal, transform.position, Vector2.right));
        }

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(localId))
                Debug.LogWarning($"[AbilityObstacle] '{name}' chưa đặt Local Id; trạng thái đã mở sẽ không lưu đúng.", this);
        }
    }
}
