using UnityEngine;
using UnityEngine.Events;
using Woodcutter.Audio;
using Woodcutter.Core;
using Woodcutter.Data;
using Woodcutter.Player;
using Woodcutter.UI;
using Woodcutter.World;

namespace Woodcutter.Bosses
{
    /// <summary>
    /// Trận boss cuối trong phòng R3-05 (SRS 6.3, UC-06), nằm ở gốc prefab PF_FinalBossArena:
    /// người chơi bước vào sân → khóa hai cửa, hiện thanh máu, boss bắt đầu đánh
    /// → bóng tiều phu tan biến → mở cửa, ghi boss đã hạ, mở phiến đá (<see cref="EndingSequence"/>).
    ///
    /// Boss đứng yên chờ tới khi vào trận. Người chơi chết thì phòng được nạp lại nên boss hồi đầy máu (UC-05).
    /// Vào lại phòng khi boss đã bị hạ thì boss không xuất hiện, phiến đá tự mở.
    /// </summary>
    public sealed class FinalBossEncounter : MonoBehaviour, IBossHealthSource
    {
        // Người chơi phải qua cửa hẳn một khoảng này rồi cửa mới khóa, để không bị kẹt trong cửa.
        private const float GateClearance = 1.5f;
        // Còn đang rơi vào sân thì chưa bắt đầu trận.
        private const float FloorTolerance = 2f;

        [SerializeField] private Boss2Battle battle;
        [SerializeField] private EndingSequence ending;
        [Tooltip("Lấy finalBossId ở đây, cùng chỗ với EndingSequence.")]
        [SerializeField] private EndingSettingsSO endingSettings;
        [Tooltip("Rễ chặn hai đầu sân, chỉ hiện trong lúc đánh boss.")]
        [SerializeField] private GameObject[] gates;
        [Tooltip("Biên camera trong lúc đánh, để luôn thấy trọn boss và các đòn rơi từ trên. Xong trận thì trả về biên của phòng.")]
        [SerializeField] private Collider2D cameraBounds;
        [SerializeField] private BossHealthBarUI.Style healthBar = new BossHealthBarUI.Style();

        [Header("Sự kiện (nhạc boss, hiệu ứng)")]
        public UnityEvent onEngaged;
        public UnityEvent onDefeated;

        [Header("Thử nghiệm")]
        [Tooltip("Ghi boss đã hạ vào file lưu. Tắt trong sandbox để không đụng file lưu thật.")]
        [SerializeField] private bool recordDefeat = true;

        private Boss2Struggle firstPhase;
        private PlayerHealth player;

        // IBossHealthSource: hai giai đoạn nối thành một thanh, vạch ở chỗ chuyển giai đoạn.
        public string DisplayNameKey => "boss.boss2.name";
        public int MaxHp => battle.stats.phase1Health + battle.stats.phase2Health;
        public int CurrentHp => IsEngaged && battle.Shift != null ? firstPhase.Health + battle.HP : MaxHp;
        public float ArmorRatio => 0f;
        public bool IsEngaged { get; private set; }
        public bool IsDead => IsEngaged && battle.Shift != null && battle.HP <= 0;
        public float PhaseMarker => battle.Shadow != null ? 0f : battle.stats.phase2Health / (float)MaxHp;

        private void Awake()
        {
            if (battle == null || battle.stats == null || ending == null || endingSettings == null)
            {
                Debug.LogError("[FinalBoss] Thiếu battle (hoặc Boss2Stats), ending hay endingSettings.", this);
                enabled = false;
                return;
            }
            firstPhase = battle.GetComponent<Boss2PhaseShift>().first;
            battle.enabled = false; // Boss2Battle.Start chỉ chạy khi vào trận
            SetGates(false);
        }

        private void Start()
        {
            GameProgress progress = GameProgress.Instance;
            if (progress != null && progress.IsBossDefeated(endingSettings.finalBossId))
            {
                battle.gameObject.SetActive(false);
                enabled = false;
                return;
            }
            battle.Defeated += HandleDefeated;
            BossHealthBarUI.Create(this, healthBar);
        }

        private void OnDestroy()
        {
            if (battle != null) battle.Defeated -= HandleDefeated;
            GameAudioManager.Instance?.StopBossMusic();
        }

        private void Update()
        {
            if (IsEngaged) return;
            if (player == null) player = FindAnyObjectByType<PlayerHealth>();
            if (player == null || player.IsDead) return;
            RoomManager manager = RoomManager.Instance;
            if (manager != null && manager.IsTransitioning) return;

            Vector2 offset = player.transform.position - battle.transform.position;
            if (Mathf.Abs(offset.x) <= battle.arenaHalfWidth - GateClearance && Mathf.Abs(offset.y) <= FloorTolerance)
                Engage();
        }

        private void Engage()
        {
            IsEngaged = true;
            SetGates(true);
            SetCameraBounds(cameraBounds);
            battle.target = player.GetComponent<CharacterContext>();
            battle.enabled = true;
            GameAudioManager.Instance?.PlayBossMusic(BossTrack.FinalShadow); // Bật nhạc Boss cuối
            onEngaged?.Invoke();
        }

        private void HandleDefeated()
        {
            GameAudioManager.Instance?.StopBossMusic();
            SetGates(false);
            Room room = RoomManager.Instance != null ? RoomManager.Instance.CurrentRoom : null;
            if (room != null) SetCameraBounds(room.CameraBounds);
            GameProgress progress = GameProgress.Instance;
            if (recordDefeat && progress != null) progress.MarkBossDefeated(endingSettings.finalBossId);
            ending.BeginEnding();
            onDefeated?.Invoke();
        }

        private static void SetCameraBounds(Collider2D bounds)
        {
            RoomCamera roomCamera = FindAnyObjectByType<RoomCamera>();
            if (roomCamera != null && bounds != null) roomCamera.SetBounds(bounds);
        }

        private void SetGates(bool closed)
        {
            if (gates == null) return;
            foreach (GameObject gate in gates)
                if (gate != null) gate.SetActive(closed);
        }
    }
}
