using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Woodcutter.Core;
using Woodcutter.Data;
using Woodcutter.World;

namespace Woodcutter.EditorTools
{
    /// <summary>
    /// Công cụ cho T027 (vật cản theo năng lực, FR-LVL-02) và T028 (hồi màu, FR-NAR-02).
    /// - Woodcutter > Color Restore > Setup: tạo material + asset thông số, thêm Full Screen Pass Renderer Feature
    ///   vào Renderer2D, thêm ColorRestoreController vào scene nền Sandbox_RoomTransition.
    /// - Woodcutter > Color Restore > Setup Test In Sandbox_RoomA: thêm vùng hồi màu đỏ, ô màu mẫu và tường băng để thử.
    /// - Các mục (Play Mode): nhận đá đỏ, bỏ đá, hồi màu toàn cảnh, bắn rìu lửa vào vật cản gần nhân vật.
    /// </summary>
    public static class ColorRestoreTools
    {
        private const string ShaderName = "Woodcutter/ColorRestoreFullscreen";
        private const string MaterialPath = "Assets/_Project/Materials/M_ColorRestoreFullscreen.mat";
        private const string RendererDataPath = "Assets/Settings/Renderer2D.asset";
        private const string ColorSettingsPath = "Assets/_Project/Data/ColorRestoreSettings.asset";
        private const string ObstacleSettingsPath = "Assets/_Project/Data/AbilityObstacleSettings.asset";
        private const string FeatureName = "ColorRestore";
        private const string PersistentScenePath = "Assets/_Project/Scenes/Sandbox/Sandbox_RoomTransition.unity";
        private const string RoomAPath = "Assets/_Project/Scenes/Sandbox/Sandbox_RoomA.unity";
        private const string SquareSpritePath = "Assets/_Project/Art/Characters/Square.png";

        // ================================================================
        // DỰNG
        // ================================================================

        [MenuItem("Woodcutter/Color Restore/Setup (Renderer Feature + Controller)")]
        public static void Setup()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            SetupAssetsAndRenderer();
            AddControllerToPersistentScene();
            Debug.Log("[ColorRestoreTools] Xong. Renderer2D đã có feature 'ColorRestore'; Sandbox_RoomTransition đã có ColorRestoreController.");
        }

        [MenuItem("Woodcutter/Color Restore/Setup Test In Sandbox_RoomA")]
        public static void SetupTestRoom()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildTestRoom();
            EditorSceneManager.OpenScene(PersistentScenePath, OpenSceneMode.Single);
            Debug.Log("[ColorRestoreTools] Đã thêm vùng hồi màu đỏ + tường băng vào Sandbox_RoomA. Bấm Play rồi dùng " +
                      "Woodcutter > Color Restore > Give Red Stone / Fire Hit Nearest Obstacle.");
        }

        /// <summary>Unity -batchmode -executeMethod Woodcutter.EditorTools.ColorRestoreTools.SetupBatch</summary>
        public static void SetupBatch()
        {
            SetupAssetsAndRenderer();
            AddControllerToPersistentScene();
            BuildTestRoom();
            AssetDatabase.SaveAssets();
        }

        private static void SetupAssetsAndRenderer()
        {
            Shader shader = Shader.Find(ShaderName);
            if (shader == null)
            {
                Debug.LogError($"[ColorRestoreTools] Không tìm thấy shader '{ShaderName}'.");
                return;
            }

            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "M_ColorRestoreFullscreen" };
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }

            EnsureAsset<ColorRestoreSettingsSO>(ColorSettingsPath);
            EnsureAsset<AbilityObstacleSettingsSO>(ObstacleSettingsPath);

            var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(RendererDataPath);
            if (data == null)
            {
                Debug.LogError($"[ColorRestoreTools] Không tìm thấy {RendererDataPath}.");
                return;
            }

            foreach (ScriptableRendererFeature f in data.rendererFeatures)
            {
                if (f is FullScreenPassRendererFeature fs && f.name == FeatureName)
                {
                    fs.passMaterial = mat;
                    EditorUtility.SetDirty(fs);
                    AssetDatabase.SaveAssets();
                    return; // đã có
                }
            }

            var feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
            feature.name = FeatureName;
            feature.passMaterial = mat;
            feature.passIndex = 0;
            feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.AfterRenderingPostProcessing;
            feature.fetchColorBuffer = true;
            feature.requirements = ScriptableRenderPassInput.None;

            AssetDatabase.AddObjectToAsset(feature, data);
            data.rendererFeatures.Add(feature);

            // Cập nhật m_RendererFeatureMap (internal) giống khi bấm "Add Renderer Feature" trong Inspector
            MethodInfo validate = typeof(ScriptableRendererData).GetMethod("ValidateRendererFeatures",
                BindingFlags.Instance | BindingFlags.NonPublic);
            validate?.Invoke(data, null);
            data.SetDirty();
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
        }

        private static T EnsureAsset<T>(string path) where T : ScriptableObject
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            var created = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(created, path);
            return created;
        }

        private static void AddControllerToPersistentScene()
        {
            Scene scene = EditorSceneManager.OpenScene(PersistentScenePath, OpenSceneMode.Single);
            if (Object.FindAnyObjectByType<ColorRestoreController>() != null) return;

            var go = new GameObject("ColorRestoreController");
            var controller = go.AddComponent<ColorRestoreController>();
            SetRef(controller, "settings", AssetDatabase.LoadAssetAtPath<ColorRestoreSettingsSO>(ColorSettingsPath));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void BuildTestRoom()
        {
            Scene scene = EditorSceneManager.OpenScene(RoomAPath, OpenSceneMode.Single);
            Room room = Object.FindAnyObjectByType<Room>();
            if (room == null)
            {
                Debug.LogError($"[ColorRestoreTools] {RoomAPath} không có Room.");
                return;
            }
            if (room.GetComponentInChildren<ColorRestoreZone>(true) != null) return; // đã có

            Sprite square = AssetDatabase.LoadAssetAtPath<Sprite>(SquareSpritePath);

            // Vùng hồi màu đỏ phủ cả phòng, tâm gần checkpoint để thấy vòng loang
            var zoneGo = new GameObject("ColorZone_Red");
            zoneGo.transform.SetParent(room.transform, false);
            zoneGo.transform.localPosition = new Vector3(12f, 4f, 0f);
            var zone = zoneGo.AddComponent<ColorRestoreZone>();
            var zoneSo = new SerializedObject(zone);
            zoneSo.FindProperty("radius").floatValue = 45f;
            zoneSo.ApplyModifiedPropertiesWithoutUndo();

            // Ô màu mẫu để thấy rõ xám → màu (đỏ/vàng/xanh lá/xanh băng)
            var swatches = new GameObject("ColorSwatches");
            swatches.transform.SetParent(room.transform, false);
            Color[] colors =
            {
                new Color(0.85f, 0.2f, 0.15f), new Color(0.95f, 0.8f, 0.2f),
                new Color(0.3f, 0.75f, 0.3f), new Color(0.55f, 0.8f, 0.95f)
            };
            for (int i = 0; i < colors.Length; i++)
                CreateSprite($"Swatch_{i}", swatches.transform, square, new Vector3(4f + i * 1.5f, 6f, 0f),
                    Vector3.one, colors[i]);

            // Tường băng: chỉ rìu lửa phá được
            var ice = new GameObject("IceWall");
            ice.transform.SetParent(room.transform, false);
            ice.transform.localPosition = new Vector3(40f, 2f, 0f);
            int groundLayer = LayerMask.NameToLayer("Ground");
            if (groundLayer >= 0) ice.layer = groundLayer;
            var col = ice.AddComponent<BoxCollider2D>();
            col.size = new Vector2(1.5f, 6f);
            col.offset = new Vector2(0f, 3f);
            GameObject visual = CreateSprite("Visual", ice.transform, square, new Vector3(0f, 3f, 0f),
                new Vector3(1.5f, 6f, 1f), new Color(0.7f, 0.9f, 1f));
            var obstacle = ice.AddComponent<AbilityObstacle>();
            var so = new SerializedObject(obstacle);
            so.FindProperty("localId").stringValue = "ice";
            so.FindProperty("requiredDamageType").enumValueIndex = (int)DamageType.Fire;
            so.FindProperty("settings").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AbilityObstacleSettingsSO>(ObstacleSettingsPath);
            so.FindProperty("visualRoot").objectReferenceValue = visual.transform;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static GameObject CreateSprite(string name, Transform parent, Sprite sprite, Vector3 localPos,
            Vector3 scale, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = 4;
            return go;
        }

        private static void SetRef(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(field);
            if (prop == null)
            {
                Debug.LogError($"[ColorRestoreTools] {target.GetType().Name} không có trường '{field}'.");
                return;
            }
            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ================================================================
        // THỬ TRONG PLAY MODE
        // ================================================================

        [MenuItem("Woodcutter/Color Restore/Give Red Stone (Play Mode)")]
        private static void GiveRed() => GiveStone(StoneId.Red);

        [MenuItem("Woodcutter/Color Restore/Give Yellow Stone (Play Mode)")]
        private static void GiveYellow() => GiveStone(StoneId.Yellow);

        [MenuItem("Woodcutter/Color Restore/Give Green Stone (Play Mode)")]
        private static void GiveGreen() => GiveStone(StoneId.Green);

        private static void GiveStone(string id)
        {
            if (GameProgress.Instance == null)
            {
                Debug.LogWarning("[ColorRestoreTools] Không có GameProgress trong scene.");
                return;
            }
            if (!GameProgress.Instance.AddStone(id))
                ColorRestoreController.Instance?.PlayRestore(id); // đã có: chạy lại hiệu ứng
        }

        [MenuItem("Woodcutter/Color Restore/Remove All Stones (Play Mode, không ghi file)")]
        private static void RemoveStones()
        {
            if (GameProgress.Instance == null) return;
            GameProgress.Instance.Data.stones.Clear();
            foreach (ColorRestoreZone z in ColorRestoreZone.ActiveZones) z.SetRestored(false);
            ColorRestoreController.Instance?.SetGlobalRestore(0f);
        }

        [MenuItem("Woodcutter/Color Restore/Play Ending Global Restore (Play Mode)")]
        private static void PlayGlobal() => ColorRestoreController.Instance?.PlayGlobalRestore();

        [MenuItem("Woodcutter/Color Restore/Fire Hit Nearest Obstacle (Play Mode)")]
        private static void FireHitNearest() => HitNearest(DamageType.Fire);

        [MenuItem("Woodcutter/Color Restore/Normal Hit Nearest Obstacle (Play Mode)")]
        private static void NormalHitNearest() => HitNearest(DamageType.Normal);

        private static void HitNearest(DamageType type)
        {
            var player = Object.FindAnyObjectByType<Woodcutter.Player.CharacterContext>();
            Vector3 from = player != null ? player.transform.position : Vector3.zero;
            AbilityObstacle best = null;
            float bestDist = float.MaxValue;
            foreach (AbilityObstacle o in Object.FindObjectsByType<AbilityObstacle>())
            {
                if (o.IsOpened) continue;
                float d = Vector2.Distance(from, o.transform.position);
                if (d < bestDist) { bestDist = d; best = o; }
            }
            if (best == null)
            {
                Debug.Log("[ColorRestoreTools] Không còn vật cản chưa mở.");
                return;
            }
            best.TakeDamage(new DamageData(2, type, best.transform.position, Vector2.right));
            Debug.Log($"[ColorRestoreTools] Đánh {type} vào '{best.ObstacleId}' → {(best.IsOpened ? "đã mở" : "không đổi")}.");
        }

        [MenuItem("Woodcutter/Color Restore/Give Red Stone (Play Mode)", true)]
        [MenuItem("Woodcutter/Color Restore/Give Yellow Stone (Play Mode)", true)]
        [MenuItem("Woodcutter/Color Restore/Give Green Stone (Play Mode)", true)]
        [MenuItem("Woodcutter/Color Restore/Remove All Stones (Play Mode, không ghi file)", true)]
        [MenuItem("Woodcutter/Color Restore/Play Ending Global Restore (Play Mode)", true)]
        [MenuItem("Woodcutter/Color Restore/Fire Hit Nearest Obstacle (Play Mode)", true)]
        [MenuItem("Woodcutter/Color Restore/Normal Hit Nearest Obstacle (Play Mode)", true)]
        private static bool PlayModeOnly() => Application.isPlaying;
    }
}
