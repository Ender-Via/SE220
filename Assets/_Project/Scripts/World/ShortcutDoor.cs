using UnityEngine;
using Woodcutter.Player;

namespace Woodcutter.World
{
    [RequireComponent(typeof(RoomDoor), typeof(BoxCollider2D))]
    public class ShortcutDoor : MonoBehaviour
    {
        [SerializeField]
        private string shortcutId = "shortcut_r2_07_r1_01";

        [SerializeField]
        private bool canUnlockShortcut;

        [SerializeField]
        private string requiredBossId = "boss_1";

        private RoomDoor door;
        private BoxCollider2D originalCollider;
        private GameObject triggerObject;

        private PlayerHealth player;

        private void Awake()
        {
            door = GetComponent<RoomDoor>();
            originalCollider = GetComponent<BoxCollider2D>();

            // Đặt trigger trên object con để RoomDoor
            // không nhận sự kiện từ trigger này.
            triggerObject = new GameObject("ShortcutTrigger");
            triggerObject.layer = gameObject.layer;
            triggerObject.transform.SetParent(transform, false);

            var trigger = triggerObject.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.offset = originalCollider.offset;
            trigger.size = originalCollider.size;
            trigger.edgeRadius = originalCollider.edgeRadius;

            triggerObject
                .AddComponent<ShortcutTriggerRelay>()
                .Initialize(this);

            originalCollider.enabled = false;
        }

        internal void Enter(Collider2D other)
        {
            if (!isActiveAndEnabled)
                return;

            RoomManager manager = RoomManager.Instance;
            GameProgress progress = GameProgress.Instance;

            if (manager == null ||
                progress == null ||
                !manager.IsPlayer(other))
            {
                return;
            }

            Debug.Log($"[ShortcutDoor] {gameObject.scene.name}/{name}: " +
                      $"id={shortcutId}, đã mở={progress.IsShortcutOpened(shortcutId)}, " +
                      $"được mở tại đây={canUnlockShortcut}.", this);

            // Kể cả save cũ đã đánh dấu lối tắt, cửa vẫn khóa đến khi Boss 1 bị hạ.
            if (string.IsNullOrWhiteSpace(requiredBossId) ||
                !progress.IsBossDefeated(requiredBossId))
                return;

            // Lối tắt đã mở: chạm cửa để chuyển phòng.
            if (progress.IsShortcutOpened(shortcutId))
            {
                manager.RequestTransition(door);
                return;
            }

            // Chỉ phía R2-07 được phép mở lối tắt.
            if (!canUnlockShortcut || other.attachedRigidbody == null)
                return;

            Unbind();
            player = other.attachedRigidbody.GetComponent<PlayerHealth>();
            Unlock();
        }

        internal void Exit(Collider2D other)
        {
            if (player != null &&
                other.attachedRigidbody != null &&
                other.attachedRigidbody.gameObject == player.gameObject)
            {
                Unbind();
            }
        }

        private void Unlock()
        {
            GameProgress progress = GameProgress.Instance;
            RoomManager manager = RoomManager.Instance;

            if (progress == null ||
                progress.IsPaused ||
                string.IsNullOrWhiteSpace(requiredBossId) ||
                !progress.IsBossDefeated(requiredBossId) ||
                manager == null ||
                manager.IsTransitioning ||
                player == null ||
                player.IsDead)
            {
                return;
            }

            progress.MarkShortcutOpened(shortcutId);

            if (!progress.SaveGame())
            {
                Debug.LogWarning(
                    "[ShortcutDoor] Không lưu được lối tắt.",
                    this
                );
            }

            Unbind();
            manager.RequestTransition(door);
        }

        private void OnEnable()
        {
            if (triggerObject != null)
                triggerObject.SetActive(true);
        }

        private void OnDisable()
        {
            Unbind();

            if (triggerObject != null)
                triggerObject.SetActive(false);
        }

        private void Unbind()
        {
            player = null;
        }
    }

    public class ShortcutTriggerRelay : MonoBehaviour
    {
        private ShortcutDoor owner;

        public void Initialize(ShortcutDoor shortcut)
        {
            owner = shortcut;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            owner.Enter(other);
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            owner.Exit(other);
        }
    }
}
