using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Woodcutter.Audio;
using Woodcutter.Data;
using Woodcutter.UI;
using Debug = UnityEngine.Debug;

namespace Woodcutter.World
{
    /// <summary>
    /// Điều phối chuyển phòng (SRS FR-LVL-01, NFR-03: ≤ 1 giây).
    /// Nằm trong scene nền cùng Player + camera; mỗi phòng là một scene nạp kiểu Additive.
    /// Gỡ phòng cũ khi rời nên quái tự hồi sinh khi quay lại (SRS mục 6).
    /// Lưu/tải và hồi sinh ở checkpoint dùng lại <see cref="LoadRoom"/>.
    /// </summary>
    public class RoomManager : MonoBehaviour
    {
        public static RoomManager Instance { get; private set; }

        /// <summary>Mã điểm xuất hiện đặc biệt: đặt nhân vật ở checkpoint của phòng (hồi sinh, tải game).</summary>
        public const string CheckpointSpawnId = "@checkpoint";

        /// <summary>Tên scene nền mặc định chứa Player + camera + RoomManager.</summary>
        public const string DefaultPersistentSceneName = "Sandbox_RoomTransition";

        [Header("Thông số")]
        [SerializeField] private CameraRoomSettingsSO settings;

        [Header("Tham chiếu trong scene nền")]
        [SerializeField] private RoomCamera roomCamera;
        [SerializeField] private ScreenFader fader;
        [SerializeField] private Rigidbody2D playerBody;
        [SerializeField] private PlayerInput playerInput;

        [Header("Phòng bắt đầu (khi không có phòng nào đang mở)")]
        [Tooltip("Tên scene phòng nạp khi vào game, ví dụ R1-01.")]
        [SerializeField] private string startRoomId;
        [Tooltip("Cửa xuất hiện ở phòng bắt đầu. Để trống = Default Spawn của phòng.")]
        [SerializeField] private string startDoorId;

        private static bool isBootstrapping;

        private float doorCooldownUntil;
        private Vector2 pendingArrivalVelocity;
        private readonly Stopwatch transitionTimer = new Stopwatch();

        public Room CurrentRoom { get; private set; }
        public bool IsTransitioning { get; private set; }

        /// <summary>Bắn ra mỗi khi nhân vật vào một phòng (dùng cho lưu game, nhạc, hồi màu...).</summary>
        public event Action<Room> OnRoomEntered;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            isBootstrapping = false;
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogError("[RoomManager] Có hơn một RoomManager đang chạy. Phòng không được chứa Player/camera/RoomManager.", this);
                enabled = false;
                return;
            }

            Instance = this;
            isBootstrapping = false;

            if (settings == null && roomCamera != null) settings = roomCamera.Settings;
            if (settings == null) settings = ScriptableObject.CreateInstance<CameraRoomSettingsSO>();
            if (playerInput == null && playerBody != null) playerInput = playerBody.GetComponent<PlayerInput>();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            if (roomCamera != null && playerBody != null)
                roomCamera.SetTarget(playerBody.transform);

            // Đã có phòng mở sẵn (mở thẳng scene phòng để thử) -> nhận phòng đó, không nạp phòng bắt đầu.
            if (Room.LoadedRooms.Count > 0)
            {
                Room existing = Room.LoadedRooms[0];
                if (Room.LoadedRooms.Count > 1)
                {
                    Debug.LogWarning($"[RoomManager] Phát hiện {Room.LoadedRooms.Count} phòng đang mở cùng lúc. Chỉ giữ phòng đầu '{existing.RoomId}' và tự động gỡ các phòng thừa để tránh chồng chéo.", this);
                    for (int i = Room.LoadedRooms.Count - 1; i >= 1; i--)
                    {
                        Room extra = Room.LoadedRooms[i];
                        if (extra != null && extra.Scene.IsValid() && extra.Scene.isLoaded)
                        {
                            SceneManager.UnloadSceneAsync(extra.Scene);
                        }
                    }
                }

                SceneManager.SetActiveScene(existing.Scene);
                EnterRoom(existing, null);
                CompleteArrival();
                if (fader != null) fader.SetAlpha(0f);
                return;
            }

            // Có file lưu với checkpoint hợp lệ -> vào checkpoint cuối (UC-01 Tiếp tục, FR-SYS-06)
            GameProgress progress = GameProgress.Instance;
            if (progress != null && progress.Data.HasCheckpoint)
            {
                if (Application.CanStreamedLevelBeLoaded(progress.CheckpointRoomId))
                {
                    LoadRoom(progress.CheckpointRoomId, CheckpointSpawnId);
                    return;
                }
                Debug.LogError($"[RoomManager] Checkpoint '{progress.CheckpointRoomId}' trong file lưu không có trong Build Profiles. Vào phòng bắt đầu.", this);
            }

            if (!string.IsNullOrEmpty(startRoomId))
                LoadRoom(startRoomId, startDoorId);
            else
                Debug.LogWarning("[RoomManager] Chưa đặt Start Room Id và không có phòng nào đang mở.", this);
        }

        // ================================================================
        // API CÔNG KHAI
        // ================================================================

        public bool IsPlayer(Collider2D other)
        {
            return playerBody != null && other != null && other.attachedRigidbody == playerBody;
        }

        /// <summary>Gọi bởi <see cref="RoomDoor"/> khi nhân vật chạm cửa.</summary>
        public void RequestTransition(RoomDoor door)
        {
            if (IsTransitioning || Time.unscaledTime < doorCooldownUntil)
                return;

            LoadRoom(door.TargetRoomId, door.TargetDoorId);
        }

        /// <summary>
        /// Nạp phòng <paramref name="roomId"/> và đặt nhân vật ở cửa <paramref name="doorId"/>
        /// (để trống = Default Spawn). Dùng cho cửa, checkpoint, tải game.
        /// </summary>
        public bool LoadRoom(string roomId, string doorId)
        {
            if (IsTransitioning)
                return false;

            if (!Application.CanStreamedLevelBeLoaded(roomId) && !IsOpenSandboxRoom(roomId))
            {
                Debug.LogError($"[RoomManager] Không nạp được scene '{roomId}'. Kiểm tra tên và thêm scene vào Build Profiles > Scene List.", this);
                return false;
            }

            StartCoroutine(TransitionRoutine(roomId, doorId));
            return true;
        }

        /// <summary>
        /// Mở thẳng một scene phòng trong Editor để thử: tự nạp thêm scene nền chứa Player + camera.
        /// </summary>
        public static void BootstrapFromRoom(Room room)
        {
            if (isBootstrapping || Instance != null || string.IsNullOrEmpty(room.PersistentSceneName))
                return;

            if (!Application.CanStreamedLevelBeLoaded(room.PersistentSceneName))
            {
                Debug.LogWarning($"[RoomManager] Không tìm thấy scene nền '{room.PersistentSceneName}' trong Build Profiles; phòng chạy không có Player.", room);
                return;
            }

            isBootstrapping = true;
            AsyncOperation op = SceneManager.LoadSceneAsync(room.PersistentSceneName, LoadSceneMode.Additive);
            if (op != null)
            {
                op.completed += _ =>
                {
                    if (Instance == null)
                    {
                        Debug.LogWarning($"[RoomManager] Scene nền '{room.PersistentSceneName}' đã nạp nhưng không tìm thấy RoomManager.", room);
                        isBootstrapping = false;
                    }
                };
            }
            else
            {
                isBootstrapping = false;
            }
        }

        // ================================================================
        // QUY TRÌNH CHUYỂN PHÒNG
        // ================================================================

        private IEnumerator TransitionRoutine(string roomId, string doorId)
        {
            IsTransitioning = true;
            transitionTimer.Restart();
            string fromRoom = CurrentRoom != null ? CurrentRoom.RoomId : "-";

            SetPlayerFrozen(true);
            ThreadPriority previousPriority = Application.backgroundLoadingPriority;
            Application.backgroundLoadingPriority = ThreadPriority.High;

            // 1. Tối màn hình
            if (fader != null)
                yield return fader.FadeTo(1f, settings.fadeOutDuration);

            // 2. Nạp phòng mới TRƯỚC khi gỡ phòng cũ để kiểm tra an toàn (tránh softlock nếu thiếu component Room).
            // Nạp lại chính phòng đang đứng (hồi sinh ở checkpoint cùng phòng FR-CMB-06, tải game) sẽ có 2 scene trùng tên,
            // nên phải lấy đúng bản vừa nạp, không dùng GetSceneByName (trả về bản cũ).
            var scenesBefore = new HashSet<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
                scenesBefore.Add(SceneManager.GetSceneAt(i));

            yield return LoadRoomScene(roomId);

            Scene scene = FindNewlyLoadedScene(roomId, scenesBefore);
            Room newRoom = scene.IsValid() ? Room.FindInScene(scene) : null;
            Application.backgroundLoadingPriority = previousPriority;

            // Kiểm tra an toàn: nếu scene mới không có component Room
            if (newRoom == null)
            {
                Debug.LogError($"[RoomManager] Scene '{roomId}' không có component Room. Hủy chuyển phòng để tránh softlock.", this);
                if (scene.IsValid() && scene.isLoaded)
                {
                    AsyncOperation unloadBad = SceneManager.UnloadSceneAsync(scene);
                    if (unloadBad != null) yield return unloadBad;
                }

                // Giữ nguyên phòng cũ, đặt lại cooldown cửa để tránh lặp trigger ngay lập tức
                doorCooldownUntil = Time.unscaledTime + settings.doorCooldownAfterArrival;
                if (fader != null)
                    yield return fader.FadeTo(0f, settings.fadeInDuration);

                SetPlayerFrozen(false);
                IsTransitioning = false;
                yield break;
            }

            // 3. Scene mới hợp lệ -> Gỡ phòng cũ
            Room oldRoom = CurrentRoom;
            CurrentRoom = null;
            if (oldRoom != null && oldRoom.Scene.IsValid() && oldRoom.Scene.isLoaded)
            {
                AsyncOperation unload = SceneManager.UnloadSceneAsync(oldRoom.Scene);
                if (unload != null)
                    yield return unload;
            }

            SceneManager.SetActiveScene(scene); // Object sinh ra lúc chạy (quái, hiệu ứng) thuộc phòng, gỡ theo phòng

            // 4. Đặt nhân vật đúng cửa, đổi biên camera, cho camera nhảy thẳng tới
            EnterRoom(newRoom, doorId);

            // Chờ 1 khung hình để Cinemachine cập nhật vị trí mới trước khi sáng màn hình
            yield return null;

            // 5. Thả nhân vật ngay khi bắt đầu sáng để không tăng độ trễ input
            CompleteArrival();
            if (fader != null)
                yield return fader.FadeTo(0f, settings.fadeInDuration);

            transitionTimer.Stop();
            IsTransitioning = false;

            float seconds = (float)transitionTimer.Elapsed.TotalSeconds;
            if (seconds > settings.transitionWarningThreshold)
                Debug.LogWarning($"[RoomManager] Chuyển {fromRoom} -> {roomId} mất {seconds:0.000}s, vượt ngưỡng {settings.transitionWarningThreshold}s (FR-LVL-01).", this);
            else
                Debug.Log($"[RoomManager] Chuyển {fromRoom} -> {roomId} ({doorId}) mất {seconds:0.000}s.", this);
        }

        /// <summary>
        /// Phòng đang mở thẳng trong Editor mà không có trong Build Profiles (scene Sandbox): vẫn nạp lại được khi hồi sinh.
        /// </summary>
        private bool IsOpenSandboxRoom(string roomId)
        {
#if UNITY_EDITOR
            return CurrentRoom != null && CurrentRoom.RoomId == roomId && !string.IsNullOrEmpty(CurrentRoom.Scene.path);
#else
            return false;
#endif
        }

        private AsyncOperation LoadRoomScene(string roomId)
        {
#if UNITY_EDITOR
            if (!Application.CanStreamedLevelBeLoaded(roomId) && IsOpenSandboxRoom(roomId))
                return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                    CurrentRoom.Scene.path, new LoadSceneParameters(LoadSceneMode.Additive));
#endif
            return SceneManager.LoadSceneAsync(roomId, LoadSceneMode.Additive);
        }

        /// <summary>Tìm scene tên <paramref name="roomId"/> vừa được nạp (không có trong <paramref name="scenesBefore"/>).</summary>
        private static Scene FindNewlyLoadedScene(string roomId, HashSet<Scene> scenesBefore)
        {
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                Scene s = SceneManager.GetSceneAt(i);
                if (s.name == roomId && !scenesBefore.Contains(s))
                    return s;
            }
            return default;
        }

        private void EnterRoom(Room room, string doorId)
        {
            Vector2 position = room.DefaultSpawnPosition;
            pendingArrivalVelocity = Vector2.zero;

            if (doorId == CheckpointSpawnId)
            {
                if (room.Checkpoint != null)
                    position = room.Checkpoint.SpawnPosition;
                else
                    Debug.LogWarning($"[RoomManager] Phòng {room.RoomId} không có Checkpoint. Đặt nhân vật ở Default Spawn.", room);
            }
            else if (!string.IsNullOrEmpty(doorId))
            {
                if (room.TryGetDoor(doorId, out RoomDoor door))
                {
                    position = door.SpawnPosition;
                    pendingArrivalVelocity = door.ArrivalVelocity;
                }
                else
                {
                    Debug.LogError($"[RoomManager] Phòng {room.RoomId} không có cửa '{doorId}'. Đặt nhân vật ở Default Spawn.", room);
                }
            }

            if (playerBody != null)
            {
                playerBody.position = position;
                playerBody.transform.position = new Vector3(position.x, position.y, playerBody.transform.position.z);
            }

            if (roomCamera != null)
            {
                roomCamera.SetBounds(room.CameraBounds);
                roomCamera.SnapToTarget();
            }

            CurrentRoom = room;
            GameAudioManager.Instance?.SetOutdoor(room.IsOutdoor);
            OnRoomEntered?.Invoke(room);
        }

        private void CompleteArrival()
        {
            SetPlayerFrozen(false);
            if (playerBody != null)
            {
                playerBody.linearVelocity = pendingArrivalVelocity;
                if (Mathf.Abs(pendingArrivalVelocity.x) > 0.01f)
                {
                    var context = playerBody.GetComponent<Woodcutter.Player.CharacterContext>();
                    if (context != null)
                    {
                        // Giữ vận tốc ngang trong 0.2s để FSM không giảm tốc về 0 trong 0.06s
                        context.OverrideHorizontalVelocity(pendingArrivalVelocity, 0.2f);
                    }
                }
            }

            doorCooldownUntil = Time.unscaledTime + settings.doorCooldownAfterArrival;
        }

        /// <summary>Khóa/mở nhân vật (vật lý + input). Dùng khi chuyển phòng, chết, cắt cảnh.</summary>
        public void SetPlayerFrozen(bool frozen)
        {
            if (playerBody != null)
            {
                if (frozen) playerBody.linearVelocity = Vector2.zero;
                playerBody.simulated = !frozen;
            }

            if (playerInput != null)
            {
                if (frozen) playerInput.DeactivateInput();
                else playerInput.ActivateInput();
            }
        }
    }
}
