using System;
using UnityEngine;
using Woodcutter.World;

namespace Woodcutter.Data
{
    [Serializable]
    public class AbilityUnlockEntry
    {
        [Tooltip("Viên đá kích hoạt thông báo này.")]
        public StoneType stoneType = StoneType.Red;

        [Tooltip("Tên Input Action trong InputActionAsset (khớp PlayerInputBroker: FireAxe, Dash, PlantSeed).")]
        public string inputActionName = "FireAxe";

        [Tooltip("Khóa chữ ngắn trong vi.json (NFR-15), ví dụ: ability.fire_axe")]
        public string abilityNameKey = "ability.fire_axe";

        [Tooltip("Tên ngắn dự phòng nếu test ở scene chưa nạp Localization.")]
        public string fallbackAbilityName = "RÌU LỬA";

        [Tooltip("Phím dự phòng nếu không tìm thấy PlayerInput trong scene.")]
        public string fallbackKeyHint = "L";

        [Header("Hình ảnh (Art kéo Sprite vào đây sau)")]
        [Tooltip("Hình minh họa năng lực. Để trống sẽ hiện tên ngắn + khung màu đại diện.")]
        public Sprite abilityIllustration;

        [Tooltip("Icon viên đá (tùy chọn).")]
        public Sprite stoneIcon;

        [Tooltip("Màu nhấn theo viên đá (Đỏ / Vàng / Xanh lá).")]
        public Color accentColor = new Color(0.95f, 0.35f, 0.2f, 1f);
    }

    /// <summary>
    /// Cấu hình thông báo năng lực mới khi nhận đá màu (SRS FR-ABL-04).
    /// </summary>
    [CreateAssetMenu(fileName = "AbilityUnlockSettings", menuName = "Woodcutter/UI/AbilityUnlockSettings")]
    public class AbilityUnlockSettingsSO : ScriptableObject
    {
        [Header("Thời lượng hiển thị (tổng ~1.8s - 2s)")]
        [Range(0.05f, 0.5f)]
        public float fadeInDuration = 0.2f;

        [Range(0.5f, 3.0f)]
        public float holdDuration = 1.4f;

        [Range(0.05f, 0.5f)]
        public float fadeOutDuration = 0.25f;

        [Header("Danh sách năng lực theo viên đá")]
        public AbilityUnlockEntry[] entries = new[]
        {
            new AbilityUnlockEntry
            {
                stoneType = StoneType.Red,
                inputActionName = "FireAxe",
                abilityNameKey = "ability.fire_axe",
                fallbackAbilityName = "RÌU LỬA",
                fallbackKeyHint = "L",
                accentColor = new Color(0.95f, 0.32f, 0.2f, 1f)
            },
            new AbilityUnlockEntry
            {
                stoneType = StoneType.Yellow,
                inputActionName = "Dash",
                abilityNameKey = "ability.dash",
                fallbackAbilityName = "LƯỚT",
                fallbackKeyHint = "SHIFT",
                accentColor = new Color(0.98f, 0.82f, 0.2f, 1f)
            },
            new AbilityUnlockEntry
            {
                stoneType = StoneType.Green,
                inputActionName = "PlantSeed",
                abilityNameKey = "ability.plant_seed",
                fallbackAbilityName = "TRỒNG CÂY",
                fallbackKeyHint = "I",
                accentColor = new Color(0.3f, 0.82f, 0.42f, 1f)
            }
        };

        public AbilityUnlockEntry GetEntry(string stoneId)
        {
            if (entries == null || string.IsNullOrEmpty(stoneId)) return null;

            for (int i = 0; i < entries.Length; i++)
            {
                if (entries[i] != null && entries[i].stoneType.ToId() == stoneId)
                    return entries[i];
            }

            return null;
        }
    }
}