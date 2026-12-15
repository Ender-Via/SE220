using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Woodcutter.World;

namespace Woodcutter.EditorTools
{
    /// <summary>
    /// Kiểm tra sơ đồ phòng (FR-LVL-01): mở lần lượt các scene trong Scenes/Rooms có trong Build Profiles,
    /// liệt kê Room, cửa, checkpoint và báo cửa một chiều / sai đích / phòng thiếu.
    /// Menu: Woodcutter > World > Room Graph Report. Kết quả ghi ra Logs/RoomGraphReport.txt.
    /// </summary>
    public static class RoomGraphReport
    {
        private const string RoomsFolder = "Assets/_Project/Scenes/Rooms/";
        private const string ReportPath = "Logs/RoomGraphReport.txt";

        private struct DoorInfo
        {
            public string room, id, targetRoom, targetDoor;
            public bool active, colliderEnabled, shortcut;
            public Vector2 pos, spawn, size;
        }

        [MenuItem("Woodcutter/World/Room Graph Report")]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string report = BuildReport();
            Debug.Log(report);
            EditorUtility.RevealInFinder(ReportPath);
        }

        /// <summary>Gọi từ dòng lệnh: Unity -batchmode -executeMethod Woodcutter.EditorTools.RoomGraphReport.RunBatch</summary>
        public static void RunBatch()
        {
            BuildReport();
        }

        /// <summary>Vẽ sơ đồ phòng ra Logs/RoomMaps/&lt;phòng&gt;.png: 4 px mỗi ô 0,5 unit; đất xám, cửa đỏ, spawn cửa xanh lá, DefaultSpawn xanh dương.</summary>
        private static void RenderMap(string roomId, Room[] rooms, RoomDoor[] doors)
        {
            const int px = 4;          // pixel cho mỗi ô tilemap (0,5 unit)
            const float cell = 0.5f;
            var tilemaps = Object.FindObjectsByType<UnityEngine.Tilemaps.Tilemap>(FindObjectsInactive.Exclude);
            if (tilemaps.Length == 0 || rooms.Length == 0 || rooms[0].CameraBounds == null) return;

            Bounds cam = rooms[0].CameraBounds.bounds;
            int w = Mathf.CeilToInt(cam.size.x / cell), h = Mathf.CeilToInt(cam.size.y / cell);
            var tex = new Texture2D(w * px, h * px, TextureFormat.RGB24, false);
            var bg = new Color32(250, 250, 250, 255);
            var pixels = Enumerable.Repeat(bg, tex.width * tex.height).ToArray();

            void Fill(Vector2 world, Vector2 size, Color32 c)
            {
                int x0 = Mathf.FloorToInt((world.x - size.x / 2f - cam.min.x) / cell * px);
                int y0 = Mathf.FloorToInt((world.y - size.y / 2f - cam.min.y) / cell * px);
                int x1 = Mathf.CeilToInt((world.x + size.x / 2f - cam.min.x) / cell * px);
                int y1 = Mathf.CeilToInt((world.y + size.y / 2f - cam.min.y) / cell * px);
                for (int y = Mathf.Max(0, y0); y < Mathf.Min(tex.height, y1); y++)
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(tex.width, x1); x++)
                    pixels[y * tex.width + x] = c;
            }

            foreach (var tm in tilemaps)
            {
                bool solid = tm.GetComponent<UnityEngine.Tilemaps.TilemapCollider2D>() != null;
                var c = solid ? new Color32(60, 60, 60, 255) : new Color32(200, 205, 215, 255);
                foreach (Vector3Int p in tm.cellBounds.allPositionsWithin)
                    if (tm.HasTile(p)) Fill(tm.GetCellCenterWorld(p), tm.layoutGrid.cellSize, c);
            }
            foreach (RoomDoor d in doors)
            {
                Collider2D col = d.GetComponent<Collider2D>();
                if (col != null) Fill(col.bounds.center, col.bounds.size, new Color32(230, 40, 40, 255));
                Fill(d.SpawnPosition, new Vector2(1f, 1.8f), new Color32(30, 180, 60, 255));
            }
            Fill(rooms[0].DefaultSpawnPosition, new Vector2(1f, 1.8f), new Color32(40, 90, 240, 255));

            tex.SetPixels32(pixels);
            Directory.CreateDirectory("Logs/RoomMaps");
            File.WriteAllBytes($"Logs/RoomMaps/{roomId}.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static string BuildReport()
        {
            var sb = new StringBuilder();
            var doors = new List<DoorInfo>();
            var roomIds = new HashSet<string>();

            List<string> buildRooms = EditorBuildSettings.scenes
                .Where(s => s.enabled && s.path.StartsWith(RoomsFolder))
                .Select(s => s.path).ToList();

            foreach (string path in buildRooms)
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                string roomId = scene.name;
                roomIds.Add(roomId);

                Room[] rooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include);
                Checkpoint[] cps = Object.FindObjectsByType<Checkpoint>(FindObjectsInactive.Include);
                sb.AppendLine($"=== {roomId}  Room={rooms.Length}  Checkpoint={cps.Length}");

                foreach (Room r in rooms)
                {
                    Bounds b = r.CameraBounds != null ? r.CameraBounds.bounds : default;
                    sb.AppendLine($"  Room '{r.name}' active={r.gameObject.activeInHierarchy} default={r.DefaultSpawnPosition} " +
                                  $"camBounds min={(Vector2)b.min} max={(Vector2)b.max}");
                }
                foreach (Checkpoint c in cps)
                    sb.AppendLine($"  Checkpoint '{c.name}' at {(Vector2)c.transform.position} spawn={c.SpawnPosition} active={c.gameObject.activeInHierarchy}");

                foreach (RoomDoor d in Object.FindObjectsByType<RoomDoor>(FindObjectsInactive.Include))
                {
                    Collider2D col = d.GetComponent<Collider2D>();
                    var info = new DoorInfo
                    {
                        room = roomId, id = d.DoorId, targetRoom = d.TargetRoomId, targetDoor = d.TargetDoorId,
                        active = d.gameObject.activeInHierarchy, colliderEnabled = col != null && col.enabled,
                        shortcut = d.GetComponent<ShortcutDoor>() != null,
                        pos = col != null ? (Vector2)col.bounds.center : (Vector2)d.transform.position,
                        size = col != null ? (Vector2)col.bounds.size : Vector2.zero,
                        spawn = d.SpawnPosition,
                    };
                    doors.Add(info);
                    sb.AppendLine($"  Door '{d.name}' id={info.id} -> {info.targetRoom}/{info.targetDoor} active={info.active} " +
                                  $"collider={info.colliderEnabled} shortcut={info.shortcut} center={info.pos} size={info.size} spawn={info.spawn}");
                }

                RenderMap(roomId, rooms, Object.FindObjectsByType<RoomDoor>(FindObjectsInactive.Include));

                foreach (MonoBehaviour mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
                {
                    string type = mb.GetType().Name;
                    if (type is "Room" or "RoomDoor" or "Checkpoint" or "ShortcutDoor" or "ShortcutTriggerRelay"
                        or "TilemapRenderer" or "Tilemap" || mb.GetType().Namespace == null || mb.GetType().Namespace.StartsWith("UnityEngine"))
                        continue;
                    sb.AppendLine($"  {type} '{mb.name}' at {(Vector2)mb.transform.position} active={mb.gameObject.activeInHierarchy}");
                }
            }

            sb.AppendLine();
            sb.AppendLine("=== KIỂM TRA LIÊN KẾT");
            foreach (DoorInfo d in doors)
            {
                if (string.IsNullOrEmpty(d.targetRoom)) { sb.AppendLine($"  [THIẾU ĐÍCH] {d.room}/{d.id}"); continue; }
                if (!roomIds.Contains(d.targetRoom)) { sb.AppendLine($"  [PHÒNG KHÔNG CÓ TRONG BUILD] {d.room}/{d.id} -> {d.targetRoom}"); continue; }
                bool targetExists = doors.Any(o => o.room == d.targetRoom && o.id == d.targetDoor);
                if (!targetExists) sb.AppendLine($"  [CỬA ĐÍCH KHÔNG TỒN TẠI] {d.room}/{d.id} -> {d.targetRoom}/{d.targetDoor}");
                bool back = doors.Any(o => o.room == d.targetRoom && o.id == d.targetDoor && o.targetRoom == d.room && o.targetDoor == d.id);
                if (targetExists && !back) sb.AppendLine($"  [MỘT CHIỀU] {d.room}/{d.id} -> {d.targetRoom}/{d.targetDoor}");
            }

            string text = sb.ToString();
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, text, Encoding.UTF8);
            return text;
        }
    }
}
