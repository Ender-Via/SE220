using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Woodcutter.World;

namespace Woodcutter.VFX
{
    /// <summary>
    /// Phần hạt và ánh sáng của hiệu ứng hồi màu (SRS FR-NAR-02, FR-NAR-04), đi kèm vòng loang bằng shader.
    /// Chỉ đọc trạng thái của <see cref="ColorRestoreZone"/> và <see cref="ColorRestoreController"/>, không điều khiển gì.
    /// - Bắt đầu loang: chớp sáng và hạt bắn ra từ tâm vùng.
    /// - Đang loang: hạt màu bám theo mép vòng, để lại đốm sáng bay lên trong vùng vừa có màu.
    /// - Hồi màu toàn cảnh (ending): đốm sáng đủ 3 màu bay lên khắp màn hình.
    /// Lúc nhận đá game đang dừng (timeScale = 0) nên các hệ hạt phải bật Use Unscaled Time.
    /// Đặt prefab PF_VFX_ColorRestore trong scene nền, cạnh ColorRestoreController.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class ColorRestoreVFX : MonoBehaviour
    {
        [Header("Hệ hạt (phát bằng code, để Emission tắt)")]
        [SerializeField] private ParticleSystem edge;
        [SerializeField] private ParticleSystem motes;
        [SerializeField] private ParticleSystem burst;

        [Header("Đèn chớp ở tâm")]
        [SerializeField] private Light2D flash;
        [SerializeField, Min(0f)] private float flashIntensity = 1.6f;
        [SerializeField, Min(0.05f)] private float flashDuration = 0.7f;

        [Header("Số lượng")]
        [Tooltip("Hạt mỗi giây dọc mép vòng đang loang")]
        [SerializeField, Min(0f)] private float edgePerSecond = 900f;
        [Tooltip("Đốm bay lên mỗi giây trong vùng vừa có màu")]
        [SerializeField, Min(0f)] private float motesPerSecond = 130f;
        [Tooltip("Số hạt bắn ra ở tâm lúc bắt đầu")]
        [SerializeField, Min(0)] private int burstCount = 110;
        [Tooltip("Chờ vòng loang tới bán kính này (ô) mới bắn hạt, để hạt không vượt ra phần còn xám")]
        [SerializeField, Min(0f)] private float burstAtRadius = 2.5f;
        [Tooltip("Đốm mỗi giây khi hồi màu toàn cảnh ở ending")]
        [SerializeField, Min(0f)] private float endingMotesPerSecond = 90f;
        [Tooltip("Lùi hạt vào trong mép vòng (ô) để hạt nằm ở phần đã có màu, không bị shader làm xám")]
        [SerializeField, Min(0f)] private float edgeInset = 1.6f;

        [Header("Màu theo viên đá")]
        [Tooltip("Phải nằm trong khoảng hue của viên đá ở ColorRestoreSettings, nếu không shader sẽ làm hạt thành xám")]
        [SerializeField] private Color[] redColors = { new Color32(255, 150, 130, 255), new Color32(248, 88, 66, 255), new Color32(214, 44, 40, 255) };
        [SerializeField] private Color[] yellowColors = { new Color32(255, 236, 150, 255), new Color32(255, 206, 72, 255), new Color32(232, 176, 36, 255) };
        [SerializeField] private Color[] greenColors = { new Color32(186, 240, 140, 255), new Color32(122, 206, 86, 255), new Color32(46, 146, 74, 255) };

        private readonly Dictionary<ColorRestoreZone, float> lastRadius = new Dictionary<ColorRestoreZone, float>();
        private float edgeDebt, motesDebt, flashLeft;

        private void OnEnable()
        {
            if (flash != null) flash.enabled = false;
        }

        private void OnDisable()
        {
            lastRadius.Clear();
        }

        private void LateUpdate()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            UpdateFlash(dt);

            Camera cam = Camera.main;
            if (cam == null) return;
            Rect view = ViewRect(cam);

            foreach (ColorRestoreZone zone in ColorRestoreZone.ActiveZones)
            {
                if (zone == null) continue;
                if (!zone.IsAnimating)
                {
                    lastRadius.Remove(zone);
                    continue;
                }

                if (!lastRadius.TryGetValue(zone, out float from))
                {
                    from = 0f;
                    PlayFlash(zone);
                }
                if (from < burstAtRadius && zone.CurrentRadius >= burstAtRadius) PlayBurst(zone);
                EmitAlongEdge(zone, from, zone.CurrentRadius, view, dt);
                lastRadius[zone] = zone.CurrentRadius;
            }

            ColorRestoreController controller = ColorRestoreController.Instance;
            if (controller != null && controller.GlobalRestore > 0f && controller.GlobalRestore < 1f)
                EmitEndingMotes(view, dt);
        }

        private void PlayBurst(ColorRestoreZone zone)
        {
            Color[] colors = ColorsOf(zone.PlayingStone);
            for (int i = 0; i < burstCount; i++)
            {
                Vector2 dir = Random.insideUnitCircle.normalized;
                Emit(burst, zone.Center + dir * Random.Range(0f, 0.8f), dir * Random.Range(2f, 9f), Pick(colors));
            }
        }

        private void PlayFlash(ColorRestoreZone zone)
        {
            Color[] colors = ColorsOf(zone.PlayingStone);
            if (flash == null) return;
            flash.transform.position = zone.Center;
            flash.color = colors.Length > 1 ? colors[1] : Color.white;
            flash.enabled = true;
            flashLeft = flashDuration;
        }

        private void UpdateFlash(float dt)
        {
            if (flash == null || !flash.enabled) return;
            flashLeft -= dt;
            float k = Mathf.Clamp01(flashLeft / flashDuration);
            flash.intensity = flashIntensity * k * k;
            if (flashLeft <= 0f) flash.enabled = false;
        }

        private void EmitAlongEdge(ColorRestoreZone zone, float from, float to, Rect view, float dt)
        {
            Vector2 center = zone.Center;
            Color[] colors = ColorsOf(zone.PlayingStone);
            AngleRange(center, view, out float mid, out float half);

            edgeDebt = Mathf.Min(edgeDebt + edgePerSecond * dt, 90f);
            motesDebt = Mathf.Min(motesDebt + motesPerSecond * dt, 20f);

            // Vòng lớn chỉ có một đoạn cung lọt vào màn hình, nên thử thêm vài lần rồi thôi
            for (int tries = 0; tries < 150 && (edgeDebt >= 1f || motesDebt >= 1f); tries++)
            {
                float angle = mid + Random.Range(-half, half);
                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float r = Mathf.Lerp(from, to, Random.value) - edgeInset + Random.Range(-0.5f, 0.5f);
                Vector2 pos = center + dir * r;
                if (r <= 0f || !view.Contains(pos)) continue;

                if (edgeDebt >= 1f)
                {
                    edgeDebt -= 1f;
                    Emit(edge, pos, dir * Random.Range(1f, 5f), Pick(colors));
                }
                if (motesDebt >= 1f)
                {
                    motesDebt -= 1f;
                    Emit(motes, pos, new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(0.4f, 1.3f)), Pick(colors));
                }
            }
        }

        private void EmitEndingMotes(Rect view, float dt)
        {
            motesDebt = Mathf.Min(motesDebt + endingMotesPerSecond * dt, 20f);
            while (motesDebt >= 1f)
            {
                motesDebt -= 1f;
                Vector2 pos = new Vector2(Random.Range(view.xMin, view.xMax), Random.Range(view.yMin, view.yMax));
                Emit(motes, pos, new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(0.6f, 1.8f)),
                    Pick(ColorsOf((StoneType)Random.Range(0, 3))));
            }
        }

        private static void Emit(ParticleSystem system, Vector2 position, Vector2 velocity, Color color)
        {
            if (system == null) return;
            system.Emit(new ParticleSystem.EmitParams { position = position, velocity = velocity, startColor = color }, 1);
        }

        private Color[] ColorsOf(StoneType stone)
        {
            switch (stone)
            {
                case StoneType.Yellow: return yellowColors;
                case StoneType.Green: return greenColors;
                default: return redColors;
            }
        }

        private static Color Pick(Color[] colors) =>
            colors.Length > 0 ? colors[Random.Range(0, colors.Length)] : Color.white;

        private static Rect ViewRect(Camera cam)
        {
            float h = cam.orthographicSize * 2f;
            float w = h * cam.aspect;
            Vector3 p = cam.transform.position;
            return new Rect(p.x - w * 0.5f, p.y - h * 0.5f, w, h);
        }

        /// <summary>Khoảng góc (radian) nhìn từ tâm vùng tới màn hình; tâm nằm trong màn hình thì lấy cả vòng.</summary>
        private static void AngleRange(Vector2 center, Rect view, out float mid, out float half)
        {
            mid = 0f;
            half = Mathf.PI;
            if (view.Contains(center)) return;

            Vector2 toView = view.center - center;
            mid = Mathf.Atan2(toView.y, toView.x);
            half = 0f;
            for (int i = 0; i < 4; i++)
            {
                Vector2 corner = new Vector2(i < 2 ? view.xMin : view.xMax, i % 2 == 0 ? view.yMin : view.yMax);
                half = Mathf.Max(half, Vector2.Angle(toView, corner - center) * Mathf.Deg2Rad);
            }
        }
    }
}
