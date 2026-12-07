using System;
using UnityEngine;
using UnityEngine.UI;
using Woodcutter.Player;
using Woodcutter.World;

namespace Woodcutter.UI
{
    /// <summary>
    /// HUD người chơi góc trên trái (SRS FR-SYS-03, T035): vạch máu và 3 ô viên đá, cập nhật ngay khi đổi.
    /// Gắn lên gốc PF_HUD (hình của ARTE, T024). Vạch máu: hiện đúng số vạch tối đa (5–8), vạch đầy/rỗng theo máu hiện tại,
    /// vạch vừa mất nảy lên một chút. Ô đá: bản xám khi chưa có, bản màu khi đã nhận (mỗi viên khác hình, NFR-12).
    /// Không tìm thấy người chơi (vd. Sandbox_UI) thì giữ nguyên hình như lúc dựng để xem thử.
    /// </summary>
    public sealed class PlayerHUD : MonoBehaviour
    {
        [Serializable]
        public class StoneSlot
        {
            [Tooltip("Mã viên đá trong file lưu: red / yellow / green")]
            public string stoneId;
            public Image icon;
            public Sprite owned;
            public Sprite missing;
        }

        [Header("Nguồn dữ liệu (để trống thì tự tìm)")]
        [SerializeField] private PlayerHealth playerHealth;

        [Header("Vạch máu (thứ tự trái → phải)")]
        [SerializeField] private Image[] pips = Array.Empty<Image>();
        [SerializeField] private Sprite pipFull;
        [SerializeField] private Sprite pipEmpty;

        [Header("Ô viên đá")]
        [SerializeField] private StoneSlot[] stones = Array.Empty<StoneSlot>();

        [Header("Hiệu ứng mất máu")]
        [Tooltip("Vạch vừa mất phóng to tới cỡ này rồi thu về")]
        [SerializeField] private float lostPipPunchScale = 1.4f;
        [SerializeField] private float lostPipPunchTime = 0.25f;

        private GameProgress progress;
        private int shownHp = -1;
        private int punchIndex = -1;
        private float punchStart;
        private float nextSearchTime;

        private void OnEnable()
        {
            TryBind();
            RefreshAll();
        }

        private void OnDisable()
        {
            Unbind();
            ResetPunch();
        }

        private void Update()
        {
            // Người chơi / GameProgress có thể sinh sau HUD (nạp scene, hồi sinh): tìm lại thưa thưa
            if ((playerHealth == null || progress == null) && Time.unscaledTime >= nextSearchTime)
            {
                nextSearchTime = Time.unscaledTime + 0.5f;
                if (TryBind()) RefreshAll();
            }

            AnimatePunch();
        }

        // ================================================================
        // NỐI SỰ KIỆN
        // ================================================================

        private bool subscribedHealth, subscribedProgress;

        /// <summary>Trả về true nếu vừa nối thêm được nguồn mới.</summary>
        private bool TryBind()
        {
            bool changed = false;

            // Nguồn cũ đã bị hủy (đổi scene): nối lại với nguồn mới
            if (playerHealth == null) subscribedHealth = false;
            if (progress == null) subscribedProgress = false;

            if (playerHealth == null) playerHealth = FindAnyObjectByType<PlayerHealth>();
            if (playerHealth != null && !subscribedHealth)
            {
                playerHealth.OnHealthChanged += HandleHealthChanged;
                subscribedHealth = true;
                changed = true;
            }

            if (progress == null && GameProgress.Instance != null)
            {
                progress = GameProgress.Instance;
                progress.OnProgressChanged += RefreshStones;
                progress.OnStoneAdded += HandleStoneAdded;
                subscribedProgress = true;
                changed = true;
            }

            return changed;
        }

        private void Unbind()
        {
            if (subscribedHealth && playerHealth != null) playerHealth.OnHealthChanged -= HandleHealthChanged;
            subscribedHealth = false;

            if (subscribedProgress && progress != null)
            {
                progress.OnProgressChanged -= RefreshStones;
                progress.OnStoneAdded -= HandleStoneAdded;
            }
            subscribedProgress = false;
            progress = null;
        }

        private void HandleHealthChanged(int current, int max) => RefreshHealth(current, max);
        private void HandleStoneAdded(string _) => RefreshStones();

        // ================================================================
        // VẼ
        // ================================================================

        private void RefreshAll()
        {
            if (playerHealth != null && playerHealth.MaxHp > 0)
                RefreshHealth(playerHealth.CurrentHp, playerHealth.MaxHp);
            if (progress != null)
                RefreshStones();
        }

        private void RefreshHealth(int current, int max)
        {
            if (max <= 0) return; // PlayerHealth chưa khởi tạo

            for (int i = 0; i < pips.Length; i++)
            {
                Image pip = pips[i];
                if (pip == null) continue;
                bool inUse = i < max;
                if (pip.gameObject.activeSelf != inUse) pip.gameObject.SetActive(inUse);
                if (inUse) pip.sprite = i < current ? pipFull : pipEmpty;
            }

            if (max > pips.Length)
                Debug.LogWarning($"[PlayerHUD] Máu tối đa {max} nhưng HUD chỉ có {pips.Length} vạch.", this);

            // Mất máu: nảy vạch cuối cùng vừa rỗng (hồi máu/hồi sinh thì không)
            if (shownHp >= 0 && current < shownHp)
            {
                ResetPunch();
                punchIndex = Mathf.Clamp(shownHp - 1, 0, pips.Length - 1);
                punchStart = Time.unscaledTime;
            }
            shownHp = current;
        }

        private void RefreshStones()
        {
            if (progress == null) return;
            for (int i = 0; i < stones.Length; i++)
            {
                StoneSlot slot = stones[i];
                if (slot == null || slot.icon == null) continue;
                slot.icon.sprite = progress.HasStone(slot.stoneId) ? slot.owned : slot.missing;
            }
        }

        // Dùng thời gian không scale: vẫn chạy trong hit-stop
        private void AnimatePunch()
        {
            if (punchIndex < 0 || punchIndex >= pips.Length || pips[punchIndex] == null) return;

            float t = (Time.unscaledTime - punchStart) / Mathf.Max(0.01f, lostPipPunchTime);
            if (t >= 1f)
            {
                ResetPunch();
                return;
            }
            float s = Mathf.Lerp(lostPipPunchScale, 1f, t * t);
            pips[punchIndex].rectTransform.localScale = new Vector3(s, s, 1f);
        }

        private void ResetPunch()
        {
            if (punchIndex >= 0 && punchIndex < pips.Length && pips[punchIndex] != null)
                pips[punchIndex].rectTransform.localScale = Vector3.one;
            punchIndex = -1;
        }
    }
}
