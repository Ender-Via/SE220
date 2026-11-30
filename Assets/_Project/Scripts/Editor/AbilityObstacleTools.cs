using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Woodcutter.Core;
using Woodcutter.Data;
using Woodcutter.World;

namespace Woodcutter.EditorTools
{
    /// <summary>
    /// Dựng prefab vật cản (T027) và đặt vật cản + vùng hồi màu (T028) vào các phòng khu 1.
    /// - Woodcutter > World > Build Obstacle Prefabs: PF_IceBarrier, PF_SpiderWeb, PF_Campfire (hình gray-box).
    /// - Woodcutter > World > Place Khu 1 Obstacles + Color Zones: đặt vào R1-01…R1-06 theo SRS mục 7.
    ///   Mọi thứ nằm dưới GameObject "AbilityContent" ở gốc scene; chạy lại sẽ dựng lại nhóm này.
    /// Vị trí tính theo ô của tilemap "Ground" nên không phụ thuộc vị trí Grid trong scene.
    /// </summary>
    public static class AbilityObstacleTools
    {
        private const string PrefabFolder = "Assets/_Project/Prefabs/World";
        private const string IcePrefabPath = PrefabFolder + "/PF_IceBarrier.prefab";
        private const string WebPrefabPath = PrefabFolder + "/PF_SpiderWeb.prefab";
        private const string CampfirePrefabPath = PrefabFolder + "/PF_Campfire.prefab";
        private const string ObstacleSettingsPath = "Assets/_Project/Data/AbilityObstacleSettings.asset";
        private const string SquareSpritePath = "Assets/_Project/Art/Characters/Square.png";
        private const string RoomFolder = "Assets/_Project/Scenes/Rooms";
        private const string ContentRootName = "AbilityContent";

        // ================================================================
        // PREFAB
        // ================================================================

        [MenuItem("Woodcutter/World/Build Obstacle Prefabs")]
        public static void BuildPrefabs()
        {
            Sprite square = AssetDatabase.LoadAssetAtPath<Sprite>(SquareSpritePath);
            var settings = AssetDatabase.LoadAssetAtPath<AbilityObstacleSettingsSO>(ObstacleSettingsPath);
            int ground = LayerMask.NameToLayer("Ground");

            // Tường/nắp băng: khối đặc, đứng lên được, rìu lửa làm tan (R1-04, R2-03)
            {
                var root = NewRoot("PF_IceBarrier", ground, false);
                var visual = Child("Visual", root.transform);
                Quad("Ice", visual.transform, square, Vector2.zero, Vector2.one, 0f, new Color(0.72f, 0.88f, 1f), 4);
                // Vệt nứt chéo để nhận ra băng khi xem trắng đen (NFR-11)
                Quad("Crack", visual.transform, square, new Vector2(0.1f, 0.05f), new Vector2(0.06f, 0.7f), 35f, new Color(0.95f, 1f, 1f), 5);
                SetupObstacle(root, "ice", settings, visual, null, null);
                Save(root, IcePrefabPath);
            }

            // Mạng nhện: chặn lối, rìu lửa đốt cháy (R1-06)
            {
                var root = NewRoot("PF_SpiderWeb", ground, false);
                var visual = Child("Visual", root.transform);
                Quad("Back", visual.transform, square, Vector2.zero, Vector2.one, 0f, new Color(0.85f, 0.85f, 0.85f, 0.35f), 4);
                Quad("StrandA", visual.transform, square, Vector2.zero, new Vector2(0.08f, 1.35f), 45f, new Color(0.95f, 0.95f, 0.95f), 5);
                Quad("StrandB", visual.transform, square, Vector2.zero, new Vector2(0.08f, 1.35f), -45f, new Color(0.95f, 0.95f, 0.95f), 5);
                Quad("StrandC", visual.transform, square, Vector2.zero, new Vector2(0.08f, 1f), 0f, new Color(0.95f, 0.95f, 0.95f), 5);
                SetupObstacle(root, "web", settings, visual, null, null);
                Save(root, WebPrefabPath);
            }

            // Đống lửa xám: không chặn đường (trigger), rìu lửa thắp lửa (R1-01)
            {
                var root = NewRoot("PF_Campfire", 0, true);
                var visual = Child("Visual", root.transform);
                Quad("LogA", visual.transform, square, new Vector2(0f, -0.35f), new Vector2(1f, 0.18f), 12f, new Color(0.3f, 0.3f, 0.3f), 4);
                Quad("LogB", visual.transform, square, new Vector2(0f, -0.35f), new Vector2(1f, 0.18f), -12f, new Color(0.35f, 0.35f, 0.35f), 4);
                var ash = Child("Ash", visual.transform);
                Quad("AshPile", ash.transform, square, new Vector2(0f, -0.15f), new Vector2(0.35f, 0.35f), 45f, new Color(0.6f, 0.6f, 0.6f), 5);
                var flame = Child("Flame", visual.transform);
                Quad("Outer", flame.transform, square, new Vector2(0f, 0.05f), new Vector2(0.45f, 0.45f), 45f, new Color(1f, 0.55f, 0.15f), 6);
                Quad("Inner", flame.transform, square, new Vector2(0f, 0f), new Vector2(0.22f, 0.22f), 45f, new Color(1f, 0.9f, 0.4f), 7);
                flame.SetActive(false);
                SetupObstacle(root, "campfire", settings, visual, new[] { ash }, new[] { flame });
                Save(root, CampfirePrefabPath);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[AbilityObstacleTools] Đã dựng PF_IceBarrier, PF_SpiderWeb, PF_Campfire.");
        }

        private static GameObject NewRoot(string name, int layer, bool trigger)
        {
            var root = new GameObject(name) { layer = layer };
            var col = root.AddComponent<BoxCollider2D>();
            col.size = Vector2.one;
            col.isTrigger = trigger;
            return root;
        }

        private static GameObject Child(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
            return go;
        }

        /// <summary>Hình vuông kích thước <paramref name="size"/> (đơn vị thế giới), không phụ thuộc kích thước sprite gốc.</summary>
        private static void Quad(string name, Transform parent, Sprite sprite, Vector2 pos, Vector2 size, float rotZ, Color color, int order)
        {
            var go = Child(name, parent);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, 0f, rotZ);
            Vector2 spriteSize = sprite != null ? (Vector2)sprite.bounds.size : Vector2.one;
            go.transform.localScale = new Vector3(size.x / Mathf.Max(spriteSize.x, 1e-4f), size.y / Mathf.Max(spriteSize.y, 1e-4f), 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = order;
        }

        private static void SetupObstacle(GameObject root, string localId, AbilityObstacleSettingsSO settings,
            GameObject visual, GameObject[] hide, GameObject[] show)
        {
            var obstacle = root.AddComponent<AbilityObstacle>();
            var so = new SerializedObject(obstacle);
            so.FindProperty("localId").stringValue = localId;
            so.FindProperty("requiredDamageType").enumValueIndex = (int)DamageType.Fire;
            so.FindProperty("settings").objectReferenceValue = settings;
            so.FindProperty("visualRoot").objectReferenceValue = visual.transform;
            SetArray(so.FindProperty("hideWhenOpened"), hide);
            SetArray(so.FindProperty("showWhenOpened"), show);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(SerializedProperty prop, GameObject[] items)
        {
            prop.arraySize = items != null ? items.Length : 0;
            for (int i = 0; i < prop.arraySize; i++)
                prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }

        private static void Save(GameObject root, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
        }

        // ================================================================
        // ĐẶT VÀO PHÒNG KHU 1 (SRS mục 7)
        // ================================================================

        [MenuItem("Woodcutter/World/Place Khu 1 Obstacles + Color Zones")]
        public static void PlaceKhu1Menu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            PlaceKhu1();
        }

        /// <summary>Unity -batchmode -executeMethod Woodcutter.EditorTools.AbilityObstacleTools.SetupBatch</summary>
        public static void SetupBatch()
        {
            BuildPrefabs();
            PlaceKhu1();
            AssetDatabase.SaveAssets();
        }

        public static void PlaceKhu1()
        {
            // Ô tính theo tilemap "Ground" của từng phòng (xem gray-box của LVL).
            // R1-01 Lều: đống lửa xám cạnh lều, thắp bằng rìu lửa.
            PlaceRoom("R1-01", room =>
            {
                PlaceObstacle(room, CampfirePrefabPath, "campfire", new Vector2Int(4, -4), new Vector2Int(5, -4), 0.8f);
            });
            PlaceRoom("R1-02", null);
            PlaceRoom("R1-03", null);
            // R1-04 Rừng chết: nắp băng trên miệng giếng xuống hầm (lối sang R2-01, cần đá đỏ).
            PlaceRoom("R1-04", room =>
            {
                PlaceObstacle(room, IcePrefabPath, "ice", new Vector2Int(26, -6), new Vector2Int(32, -5), 1f);
            });
            PlaceRoom("R1-05", null);
            // R1-06 Xác thám hiểm: mạng nhện chắn hốc nhỏ ở vách trái, chỗ đốt thử rìu lửa sau khi nhặt đá.
            PlaceRoom("R1-06", room =>
            {
                PlaceObstacle(room, WebPrefabPath, "web", new Vector2Int(-10, -8), new Vector2Int(-10, -7), 1f);
            });

            Debug.Log("[AbilityObstacleTools] Đã đặt vật cản + vùng hồi màu đỏ vào R1-01…R1-06.");
        }

        private struct RoomContext
        {
            public Scene Scene;
            public Transform Root;
            public Tilemap Ground;
        }

        private static void PlaceRoom(string roomId, System.Action<RoomContext> placeObstacles)
        {
            string path = $"{RoomFolder}/{roomId}.unity";
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);

            foreach (GameObject go in scene.GetRootGameObjects())
                if (go.name == ContentRootName) Object.DestroyImmediate(go);

            var content = new GameObject(ContentRootName);
            SceneManager.MoveGameObjectToScene(content, scene);

            Tilemap ground = null;
            foreach (Tilemap t in Object.FindObjectsByType<Tilemap>())
                if (t.gameObject.scene == scene && t.name == "Ground") { ground = t; break; }

            var ctx = new RoomContext { Scene = scene, Root = content.transform, Ground = ground };
            if (placeObstacles != null)
            {
                if (ground == null) Debug.LogError($"[AbilityObstacleTools] {roomId} không có tilemap 'Ground'.");
                else placeObstacles(ctx);
            }

            // Vùng hồi màu đỏ: cả khu 1 có màu khi nhận đá đỏ ở R1-06 (SRS mục 4, 7)
            Room room = Object.FindAnyObjectByType<Room>();
            Bounds b = room != null && room.CameraBounds != null
                ? room.CameraBounds.bounds
                : (ground != null ? ground.localBounds : new Bounds(Vector3.zero, new Vector3(40f, 23f, 0f)));
            var zoneGo = new GameObject("ColorZone_Red");
            zoneGo.transform.SetParent(content.transform, false);
            zoneGo.transform.position = new Vector3(b.center.x, b.center.y, 0f);
            var zone = zoneGo.AddComponent<ColorRestoreZone>();
            var zso = new SerializedObject(zone);
            zso.FindProperty("stone").enumValueIndex = (int)StoneType.Red;
            // Phủ cả khung camera + mép loang
            zso.FindProperty("radius").floatValue = Mathf.Ceil(new Vector2(b.extents.x, b.extents.y).magnitude + 3f);
            zso.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>Đặt prefab phủ các ô từ <paramref name="minCell"/> tới <paramref name="maxCell"/> (tính cả hai đầu).</summary>
        private static void PlaceObstacle(RoomContext ctx, string prefabPath, string localId,
            Vector2Int minCell, Vector2Int maxCell, float heightScale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                Debug.LogError($"[AbilityObstacleTools] Thiếu prefab {prefabPath}. Chạy Build Obstacle Prefabs trước.");
                return;
            }

            Vector3 lo = ctx.Ground.CellToWorld(new Vector3Int(minCell.x, minCell.y, 0));
            Vector3 hi = ctx.Ground.CellToWorld(new Vector3Int(maxCell.x + 1, maxCell.y + 1, 0));
            Vector3 size = hi - lo;
            size.y *= heightScale;

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, ctx.Scene);
            go.transform.SetParent(ctx.Root, true);
            go.name = $"{prefab.name}_{localId}";
            go.transform.position = new Vector3(lo.x + size.x * 0.5f, lo.y + size.y * 0.5f, 0f);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);

            var so = new SerializedObject(go.GetComponent<AbilityObstacle>());
            so.FindProperty("localId").stringValue = localId;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
