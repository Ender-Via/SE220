using System.Collections;
using System.Collections.Generic;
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

        /// <summary>Thời gian vùng năng lực chạy theo nhân vật (giây), đủ cho một lần dash 0,2 s.</summary>
        private const float PulseFollowTime = 0.25f;

        public static ColorRestoreController Instance { get; private set; }

        [SerializeField] private ColorRestoreSettingsSO settings;

        [Tooltip("Tắt để xem màu gốc khi chỉnh art (chỉ ảnh hưởng hiển thị).")]
        [SerializeField] private bool effectEnabled = true;

        private static readonly int EnabledId = Shader.PropertyToID("_CR_Enabled");
        private static readonly int CameraRectId = Shader.PropertyToID("_CR_CameraRect");
        private static readonly int ZonesId = Shader.PropertyToID("_CR_Zones");
        private static readonly int ZoneColorsId = Shader.PropertyToID("_CR_ZoneColors");
        private static readonly int ZoneCountId = Shader.PropertyToID("_CR_ZoneCount");
        private static readonly int ParamsId = Shader.PropertyToID("_CR_Params");
        private static readonly int GrayTintId = Shader.PropertyToID("_CR_GrayTint");
        private static readonly int IceKeepId = Shader.PropertyToID("_CR_IceKeep");

        private readonly Vector4[] zoneData = new Vector4[MaxZones];
        private readonly Vector4[] zoneColors = new Vector4[MaxZones];
        private readonly List<AbilityPulse> pulses = new List<AbilityPulse>();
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
                if (z == null) continue;

                // Kiểu tạm thời: phòng đang đứng hiện màu của viên đá vừa nhận, dù vùng đặt cho viên nào
                if (settings.temporaryStoneColor)
                {
                    z.PlayTemporary(StoneTypeExtensions.FromId(stoneId), settings.restoreDuration, settings.restoreCurve,
                        settings.holdDuration, settings.fadeOutDuration);
                    continue;
                }

                if (z.StoneId != stoneId) continue;
                z.PlayRestore(settings.restoreDuration, settings.restoreCurve);
            }
            return settings.restoreDuration;
        }

        /// <summary>Vùng màu ngắn quanh nhân vật khi dùng năng lực của viên đá.</summary>
        private class AbilityPulse
        {
            public StoneType stone;
            public Transform target;
            public Vector2 offset, start, end;
            public float age;
        }

        /// <summary>
        /// Dùng năng lực: những thứ cùng màu <paramref name="stone"/> quanh <paramref name="target"/> hiện màu rồi phai.
        /// Trong lúc loang và giữ, tâm vùng nằm giữa chỗ bắt đầu và chỗ đang đứng nên phủ được cả đường dash.
        /// </summary>
        public void PlayAbilityPulse(StoneType stone, Transform target, Vector2 offset)
        {
            if (!settings.temporaryStoneColor || settings.abilityRadius <= 0f || target == null) return;
            Vector2 p = (Vector2)target.position + offset;
            pulses.Add(new AbilityPulse { stone = stone, target = target, offset = offset, start = p, end = p });
        }

        /// <summary>Cập nhật các vùng năng lực và ghi vào mảng của shader, trả về số vùng đã ghi.</summary>
        private int WritePulses()
        {
            float grow = settings.abilityGrowDuration, hold = settings.abilityHoldDuration, fade = settings.abilityFadeDuration;
            int count = 0;
            for (int i = pulses.Count - 1; i >= 0; i--)
            {
                AbilityPulse p = pulses[i];
                p.age += Time.deltaTime;
                if (p.age >= grow + hold + fade)
                {
                    pulses.RemoveAt(i);
                    continue;
                }
                if (count >= MaxZones / 2) continue; // chừa chỗ cho vùng của phòng

                // Chỉ theo nhân vật trong lúc ra chiêu, sau đó vùng màu đứng yên tại chỗ
                if (p.target != null && p.age <= PulseFollowTime) p.end = (Vector2)p.target.position + p.offset;
                Vector2 c = (p.start + p.end) * 0.5f;
                float strength = 1f - Mathf.SmoothStep(0f, 1f, (p.age - grow - hold) / fade);
                Vector2 hue = settings.HueOf(p.stone);
                zoneColors[count] = new Vector4(strength, 1f, hue.x, hue.y);
                zoneData[count++] = new Vector4(c.x, c.y, settings.abilityRadius * Mathf.Clamp01(p.age / grow), 0f);
            }
            return count;
        }

        /// <summary>Ghi các vòng giữ màu (đống lửa đã thắp), trả về tổng số vùng đã ghi.</summary>
        private int WriteAuras(int count)
        {
            foreach (StoneColorAura aura in StoneColorAura.Active)
            {
                if (count >= MaxZones - 2) break; // chừa chỗ cho vùng của phòng
                if (aura == null || aura.CurrentRadius <= 0f) continue;
                Vector2 hue = settings.HueOf(aura.Stone);
                Vector2 c = aura.Center;
                zoneColors[count] = new Vector4(1f, 1f, hue.x, hue.y);
                zoneData[count++] = new Vector4(c.x, c.y, aura.CurrentRadius, 0f);
            }
            return count;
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

            int count = WriteAuras(WritePulses());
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
                Vector2 hue = settings.HueOf(z.PlayingStone);
                zoneColors[count] = new Vector4(z.Strength, z.OnlyStoneColor ? 1f : 0f, hue.x, hue.y);
                zoneData[count++] = new Vector4(c.x, c.y, z.CurrentRadius, 0f);
            }
            for (int i = count; i < MaxZones; i++) zoneData[i] = zoneColors[i] = Vector4.zero;

            Shader.SetGlobalFloat(EnabledId, effectEnabled ? 1f : 0f);
            Shader.SetGlobalVectorArray(ZonesId, zoneData);
            Shader.SetGlobalVectorArray(ZoneColorsId, zoneColors);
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
