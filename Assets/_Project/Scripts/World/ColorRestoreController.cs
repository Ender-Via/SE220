using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using Woodcutter.Data;

namespace Woodcutter.World
{
    /// <summary>
    /// Điều khiển hiệu ứng hồi màu (SRS FR-NAR-02, FR-NAR-04). Đặt trong scene nền (cùng GameProgress).
    ///
    /// Cách hoạt động: Full Screen Pass Renderer Feature trên Renderer2D chạy shader
    /// <c>Woodcutter/ColorRestoreFullscreen</c> làm xám toàn màn hình, trừ các vòng tròn của
    /// <see cref="ColorRestoreZone"/>. Script này đẩy vị trí/bán kính các vòng và khung camera
    /// vào biến toàn cục của shader mỗi khung hình. Dựng renderer feature: Woodcutter > Color Restore > Setup.
    ///
    /// Không có controller (ví dụ menu chính) thì shader tắt (_CR_Enabled = 0), màn hình giữ màu gốc.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class ColorRestoreController : MonoBehaviour
    {
        /// <summary>Số vùng tối đa cùng lúc, khớp CR_MAX_ZONES trong ColorRestore.hlsl.</summary>
        public const int MaxZones = 16;

        public static ColorRestoreController Instance { get; private set; }

        [SerializeField] private ColorRestoreSettingsSO settings;

        [Tooltip("Tắt để xem màu gốc khi chỉnh art (chỉ ảnh hưởng hiển thị).")]
        [SerializeField] private bool effectEnabled = true;

        private static readonly int EnabledId = Shader.PropertyToID("_CR_Enabled");
        private static readonly int CameraRectId = Shader.PropertyToID("_CR_CameraRect");
        private static readonly int ZonesId = Shader.PropertyToID("_CR_Zones");
        private static readonly int ZoneCountId = Shader.PropertyToID("_CR_ZoneCount");
        private static readonly int ParamsId = Shader.PropertyToID("_CR_Params");
        private static readonly int GrayTintId = Shader.PropertyToID("_CR_GrayTint");
        private static readonly int IceKeepId = Shader.PropertyToID("_CR_IceKeep");

        private readonly Vector4[] zoneData = new Vector4[MaxZones];
        private GameProgress subscribedProgress;
        private Coroutine globalRoutine;
        private bool warnedTooManyZones;

        /// <summary>Mức hồi màu toàn cảnh 0–1 (ending).</summary>
        public float GlobalRestore { get; private set; }

        public ColorRestoreSettingsSO Settings => settings;

        /// <summary>Có vùng nào đang loang màu không (để khóa điều khiển khi nhận đá, UC-03).</summary>
        public bool IsAnimating
        {
            get
            {
                if (globalRoutine != null) return true;
                foreach (ColorRestoreZone z in ColorRestoreZone.ActiveZones)
                    if (z != null && z.IsAnimating) return true;
                return false;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogError("[ColorRestore] Có hơn một ColorRestoreController đang chạy.", this);
                enabled = false;
                return;
            }
            Instance = this;
            if (settings == null) settings = ScriptableObject.CreateInstance<ColorRestoreSettingsSO>();
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        private void Start()
        {
            TrySubscribe();
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            Shader.SetGlobalFloat(EnabledId, 0f);
        }

        private void OnDestroy()
        {
            if (subscribedProgress != null) subscribedProgress.OnStoneAdded -= HandleStoneAdded;
            if (Instance == this) Instance = null;
        }

        private void TrySubscribe()
        {
            if (subscribedProgress != null || GameProgress.Instance == null) return;
            subscribedProgress = GameProgress.Instance;
            subscribedProgress.OnStoneAdded += HandleStoneAdded;
        }

        private void HandleStoneAdded(string stoneId)
        {
            PlayRestore(stoneId);
        }

        // ================================================================
        // API
        // ================================================================

        /// <summary>
        /// Loang màu các vùng của viên đá đang có trong phòng. GameProgress.AddStone tự gọi qua sự kiện,
        /// nên chỉ cần gọi tay khi muốn chạy lại. Trả về thời gian hiệu ứng để bên nhận đá chờ (UC-03).
        /// </summary>
        public float PlayRestore(string stoneId)
        {
            foreach (ColorRestoreZone z in ColorRestoreZone.ActiveZones)
            {
                if (z == null || z.StoneId != stoneId) continue;
                z.PlayRestore(settings.restoreDuration, settings.restoreCurve);
            }
            return settings.restoreDuration;
        }

        /// <summary>Hồi màu toàn cảnh ở ending (FR-NAR-04). Trả về thời gian hiệu ứng.</summary>
        public float PlayGlobalRestore()
        {
            if (globalRoutine != null) StopCoroutine(globalRoutine);
            globalRoutine = StartCoroutine(GlobalRoutine(settings.endingRestoreDuration));
            return settings.endingRestoreDuration;
        }

        /// <summary>Đặt ngay mức hồi màu toàn cảnh (credits, thử nghiệm).</summary>
        public void SetGlobalRestore(float amount)
        {
            if (globalRoutine != null) StopCoroutine(globalRoutine);
            globalRoutine = null;
            GlobalRestore = Mathf.Clamp01(amount);
        }

        private IEnumerator GlobalRoutine(float duration)
        {
            float t = 0f;
            while (t < duration)
            {
                GlobalRestore = Mathf.SmoothStep(0f, 1f, t / duration);
                t += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                yield return null;
            }
            GlobalRestore = 1f;
            globalRoutine = null;
        }

        // ================================================================
        // ĐẨY DỮ LIỆU SANG SHADER
        // ================================================================

        private void LateUpdate()
        {
            TrySubscribe();

            int count = 0;
            foreach (ColorRestoreZone z in ColorRestoreZone.ActiveZones)
            {
                if (z == null || z.CurrentRadius <= 0f) continue;
                if (count >= MaxZones)
                {
                    if (!warnedTooManyZones)
                    {
                        Debug.LogWarning($"[ColorRestore] Quá {MaxZones} vùng hồi màu đang có màu, bỏ bớt.", this);
                        warnedTooManyZones = true;
                    }
                    break;
                }
                Vector2 c = z.Center;
                zoneData[count++] = new Vector4(c.x, c.y, z.CurrentRadius, 0f);
            }
            for (int i = count; i < MaxZones; i++) zoneData[i] = Vector4.zero;

            Shader.SetGlobalFloat(EnabledId, effectEnabled ? 1f : 0f);
            Shader.SetGlobalVectorArray(ZonesId, zoneData);
            Shader.SetGlobalFloat(ZoneCountId, count);
            Shader.SetGlobalVector(ParamsId, new Vector4(
                settings.edgeSoftness, settings.edgeNoiseAmount, settings.edgeNoiseScale, GlobalRestore));
            Shader.SetGlobalColor(GrayTintId, settings.grayTint);
            Shader.SetGlobalVector(IceKeepId, new Vector4(
                settings.keepIceBlue, settings.iceHueCenter, settings.iceHueRange, settings.flipScreenY ? 1f : 0f));
        }

        /// <summary>Khung nhìn thế giới của từng camera (camera game, Scene view) để shader đổi UV màn hình → tọa độ thế giới.</summary>
        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera cam)
        {
            if (cam == null) return;
            if (!cam.orthographic || cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection)
            {
                Shader.SetGlobalFloat(EnabledId, 0f);
                return;
            }

            float h = cam.orthographicSize * 2f;
            float w = h * cam.aspect;
            Vector3 p = cam.transform.position;
            Shader.SetGlobalVector(CameraRectId, new Vector4(p.x - w * 0.5f, p.y - h * 0.5f, w, h));
            Shader.SetGlobalFloat(EnabledId, effectEnabled ? 1f : 0f);
        }
    }
}
