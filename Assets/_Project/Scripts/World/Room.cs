using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Woodcutter.World
{
    /// <summary>
    /// Gốc của một phòng. Mỗi scene phòng (R1-01, R1-02...) có đúng một Room.
    /// Giữ biên camera và danh sách cửa để RoomManager đặt nhân vật đúng cửa (FR-LVL-01).
    /// </summary>
    public class Room : MonoBehaviour
    {
        [Tooltip("Collider giới hạn camera (BoxCollider2D hoặc PolygonCollider2D, đặt Is Trigger). " +
                 "Nên rộng/cao ít nhất bằng một màn hình.")]
        [SerializeField] private Collider2D cameraBounds;

        [Tooltip("Điểm xuất hiện khi vào phòng không qua cửa (bắt đầu game, mở thẳng scene để thử).")]
        [SerializeField] private Transform defaultSpawn;

        [Tooltip("Ghi đè scene nền nếu cần (để trống = dùng hằng số mặc định RoomManager.DefaultPersistentSceneName).")]
        [SerializeField] private string persistentSceneOverride;

        [Tooltip("Tích nếu là phòng ngoài trời (bật âm thanh gió/môi trường ngoài trời). Bỏ tích nếu là trong hầm/hang động.")]
        [SerializeField] private bool isOutdoor = true;

        private static readonly List<Room> loadedRooms = new List<Room>();
        private readonly Dictionary<string, RoomDoor> doorLookup = new Dictionary<string, RoomDoor>();
        private Checkpoint checkpoint;
        private bool doorsCached;

        /// <summary>Các phòng đang được nạp (thường chỉ có 1).</summary>
        public static IReadOnlyList<Room> LoadedRooms => loadedRooms;

        /// <summary>Mã phòng luôn lấy theo tên scene để tránh lệch tên và lỗi khi tải game/checkpoint.</summary>
        public string RoomId => gameObject.scene.IsValid() && !string.IsNullOrEmpty(gameObject.scene.name)
            ? gameObject.scene.name
            : name;

        public Collider2D CameraBounds => cameraBounds;
        public Scene Scene => gameObject.scene;
        public bool IsOutdoor => isOutdoor;
        public string PersistentSceneName => !string.IsNullOrEmpty(persistentSceneOverride)
            ? persistentSceneOverride
            : RoomManager.DefaultPersistentSceneName;

        /// <summary>Checkpoint của phòng (mỗi phòng tối đa 1, SRS mục 7). Null nếu phòng không có.</summary>
        public Checkpoint Checkpoint
        {
            get
            {
                if (!doorsCached) CacheDoors();
                return checkpoint;
            }
        }

        public Vector2 DefaultSpawnPosition => defaultSpawn != null ? (Vector2)defaultSpawn.position : (Vector2)transform.position;

        private void Awake()
        {
            CacheDoors();
        }

        private void OnEnable()
        {
            if (!loadedRooms.Contains(this))
                loadedRooms.Add(this);
        }

        private void OnDisable()
        {
            loadedRooms.Remove(this);
        }

        private void Start()
        {
            // Mở thẳng scene phòng để thử (chưa có RoomManager) -> tự nạp scene nền có Player + camera.
            if (RoomManager.Instance == null)
                RoomManager.BootstrapFromRoom(this);
        }

        private void CacheDoors()
        {
            doorLookup.Clear();
            foreach (RoomDoor door in GetComponentsInChildren<RoomDoor>(true))
            {
                if (string.IsNullOrEmpty(door.DoorId))
                {
                    Debug.LogWarning($"[Room] Cửa '{door.name}' trong phòng {RoomId} chưa đặt Door Id.", door);
                    continue;
                }

                if (doorLookup.ContainsKey(door.DoorId))
                {
                    Debug.LogError($"[Room] Trùng Door Id '{door.DoorId}' trong phòng {RoomId}.", door);
                    continue;
                }

                doorLookup.Add(door.DoorId, door);
            }

            Checkpoint[] checkpoints = GetComponentsInChildren<Checkpoint>(true);
            checkpoint = checkpoints.Length > 0 ? checkpoints[0] : null;
            if (checkpoints.Length > 1)
                Debug.LogError($"[Room] Phòng {RoomId} có {checkpoints.Length} checkpoint; mỗi phòng chỉ được 1 (checkpoint_id = mã phòng).", this);

            doorsCached = true;
        }

        public bool TryGetDoor(string doorId, out RoomDoor door)
        {
            if (!doorsCached) CacheDoors();
            return doorLookup.TryGetValue(doorId ?? string.Empty, out door);
        }

        public static Room FindInScene(Scene scene)
        {
            for (int i = 0; i < loadedRooms.Count; i++)
            {
                if (loadedRooms[i] != null && loadedRooms[i].gameObject.scene == scene)
                    return loadedRooms[i];
            }
            return null;
        }

        private void OnValidate()
        {
            if (cameraBounds != null && !cameraBounds.isTrigger)
                Debug.LogWarning($"[Room] Camera Bounds của {name} nên bật Is Trigger để không chặn nhân vật.", this);
        }

        private void OnDrawGizmos()
        {
            if (cameraBounds == null) return;
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.6f);
            Bounds b = cameraBounds.bounds;
            Gizmos.DrawWireCube(b.center, b.size);
        }
    }
}
