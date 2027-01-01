using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Woodcutter.Bosses;
using Woodcutter.Data;
using Woodcutter.UI;
using Woodcutter.World;
using Object = UnityEngine.Object;

namespace Woodcutter.EditorTools
{
    /// <summary>
    /// Ghép trận boss cuối với cảnh kết (T041, T042) thành một prefab PF_FinalBossArena để đặt vào R3-05:
    /// boss + hai cửa rễ + phiến đá + gốc cây + giao diện ending. Gốc prefab nằm ở mặt sàn, giữa sân boss.
    /// Sandbox_FinalBoss là phòng thử, không ghi file lưu.
    /// </summary>
    public static class FinalBossArenaTools
    {
        public const string PrefabPath = "Assets/_Project/Prefabs/Bosses/PF_FinalBossArena.prefab";
        public const string SandboxPath = "Assets/_Project/Scenes/Sandbox/" + EndingSandboxStones.FinalBossSceneName + ".unity";
        public const string RoomPath = "Assets/_Project/Scenes/Rooms/R3-05.unity";

        private const string BattlePrefabPath = "Assets/_Project/Prefabs/Bosses/PF_Boss2_Battle.prefab";
        private const string PropFolder = "Assets/_Project/Art/Environment/SourceTree/Props/SPR_SourceTree_";
        private const string HudFolder = "Assets/_Project/Art/UI/HUD/";

        // Khoảng cách từ giữa sân (ô). Phiến đá và gốc cây nằm ngoài sân để không vướng lúc đánh.
        private const float AltarX = 13f, TreeX = 19f, FloorRight = 24f;
        private const float GateHeight = 14f;

        // Giữa sân boss trong R3-05: trên thềm phẳng bên phải (x từ 8 tới 62, mặt sàn y = 5).
        internal static readonly Vector3 RoomPosition = new Vector3(24f, 5f, 0f);

        // Tâm ba hốc đá so với pivot phiến đá (README_SourceTree.md)
        private static readonly Vector2[] Sockets =
        {
            new Vector2(0.203f, 0.453f), new Vector2(0.516f, 0.453f), new Vector2(0.828f, 0.453f)
        };

        [MenuItem("Woodcutter/Bosses/Build PF_FinalBossArena And Sandbox")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildBatch();
        }

        /// <summary>Dòng lệnh: -executeMethod Woodcutter.EditorTools.FinalBossArenaTools.BuildBatch</summary>
        public static void BuildBatch()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject prefab = BuildPrefab();
            BuildSandbox(scene, prefab);
            AssetDatabase.SaveAssets();
            Debug.Log($"[FinalBossArenaTools] Đã dựng {PrefabPath} và {SandboxPath}.");
        }

        /// <summary>Đặt prefab vào R3-05 (scene của LVL, báo nhóm trước khi chạy). Đã có sẵn thì chỉ dời về đúng chỗ.</summary>
        [MenuItem("Woodcutter/Bosses/Place PF_FinalBossArena Into R3-05")]
        public static void PlaceInRoom()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                Debug.LogError($"[FinalBossArenaTools] Thiếu {PrefabPath}, chạy menu Build trước.");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(RoomPath, OpenSceneMode.Single);
            var existing = Object.FindAnyObjectByType<FinalBossEncounter>();
            GameObject arena = existing != null
                ? existing.gameObject
                : (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            arena.transform.position = RoomPosition;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        // ================================================================
        // PREFAB
        // ================================================================

        private static GameObject BuildPrefab()
        {
            var settings = AssetDatabase.LoadAssetAtPath<EndingSettingsSO>(EndingTools.SettingsPath);
            Sprite square = AssetDatabase.LoadAssetAtPath<Sprite>(EndingTools.SquareSpritePath);

            var root = new GameObject("PF_FinalBossArena");
            var battleGo = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>(BattlePrefabPath), root.transform);
            battleGo.transform.localPosition = Vector3.zero;
            var battle = battleGo.GetComponent<Boss2Battle>();

            float gateX = battle.arenaHalfWidth + 0.5f;
            GameObject left = BuildGate(root.transform, "Gate_Left", -gateX);
            GameObject right = BuildGate(root.transform, "Gate_Right", gateX);

            // Cao hơn một màn hình (11,25 ô) một chút: sàn ở gần đáy, thấy trọn boss
            GameObject cameraGo = Child(root.transform, "BattleCameraBounds", Vector3.zero).gameObject;
            cameraGo.layer = LayerMask.NameToLayer("Ignore Raycast");
            var cameraBounds = cameraGo.AddComponent<BoxCollider2D>();
            cameraBounds.isTrigger = true;
            cameraBounds.size = new Vector2(gateX * 2f + 3f, 12.5f);
            cameraBounds.offset = new Vector2(0f, 4.25f);

            // Phiến đá thật của ARTE, ba viên đá nằm đúng hốc
            Transform altar = Child(root.transform, "StoneAltar", new Vector3(AltarX, 0f, 0f));
            Prop(altar, "Altar_Clean", new Vector3(-0.5f, 0.25f, 0f), 3);
            string[] stoneNames = { "Red", "Yellow", "Green" };
            var stones = new GameObject[stoneNames.Length];
            for (int i = 0; i < stones.Length; i++)
            {
                var icon = Load<Sprite>($"{HudFolder}SPR_UI_Stone_{stoneNames[i]}.png");
                Vector3 position = new Vector3(-0.5f + Sockets[i].x, 0.25f + Sockets[i].y, 0f);
                float scale = 0.28f / Mathf.Max(icon.bounds.size.x, icon.bounds.size.y);
                stones[i] = EndingTools.MakeSprite(altar, icon, $"Stone_{stoneNames[i]}", position,
                    new Vector3(scale, scale, 1f), Color.white, 6);
            }
            EndingInteractPoint altarPoint = EndingTools.InteractPoint(altar, square, new Vector3(0.25f, 1f, 0f), 3f);

            // Gốc cây cội nguồn: art tạm bằng rễ và gốc của bộ SourceTree
            Transform tree = Child(root.transform, "TreeRoot", new Vector3(TreeX, 0f, 0f));
            Prop(tree, "Root_Arch_01", new Vector3(-1.6f, 0.25f, 0f), 2);
            Prop(tree, "Stump_L", new Vector3(0f, 0.25f, 0f), 3);
            Prop(tree, "Root_Arch_02", new Vector3(1.2f, 0.25f, 0f), 2);
            GameObject handle = EndingTools.MakeSprite(tree, square, "AxeHandle", new Vector3(-0.5f, 0.7f, 0f),
                new Vector3(0.12f, 1.4f, 1f), new Color(0.75f, 0.55f, 0.3f), 6);
            handle.transform.localRotation = Quaternion.Euler(0f, 0f, 15f);
            EndingInteractPoint rootPoint = EndingTools.InteractPoint(tree, square, new Vector3(0f, 1f, 0f), 3f);

            EndingUI ui = EndingTools.BuildUI();
            ui.transform.SetParent(root.transform, false);

            var ending = Child(root.transform, "EndingSequence", Vector3.zero).gameObject.AddComponent<EndingSequence>();
            var so = new SerializedObject(ending);
            so.FindProperty("settings").objectReferenceValue = settings;
            so.FindProperty("altarPoint").objectReferenceValue = altarPoint;
            so.FindProperty("rootPoint").objectReferenceValue = rootPoint;
            so.FindProperty("axeHandleAtRoot").objectReferenceValue = handle;
            so.FindProperty("ui").objectReferenceValue = ui;
            SetArray(so.FindProperty("placedStones"), stones);
            so.ApplyModifiedPropertiesWithoutUndo();

            var encounter = root.AddComponent<FinalBossEncounter>();
            so = new SerializedObject(encounter);
            so.FindProperty("battle").objectReferenceValue = battle;
            so.FindProperty("ending").objectReferenceValue = ending;
            so.FindProperty("endingSettings").objectReferenceValue = settings;
            SetArray(so.FindProperty("gates"), new[] { left, right });
            so.FindProperty("cameraBounds").objectReferenceValue = cameraBounds;
            SerializedProperty bar = so.FindProperty("healthBar");
            bar.FindPropertyRelative("frame").objectReferenceValue = Load<Sprite>(HudFolder + "SPR_UI_BossBar_Frame.png");
            bar.FindPropertyRelative("fill").objectReferenceValue = Load<Sprite>(HudFolder + "SPR_UI_BossBar_Fill.png");
            bar.FindPropertyRelative("solid").objectReferenceValue = Load<Sprite>(HudFolder + "SPR_UI_BossBar_Solid.png");
            bar.FindPropertyRelative("languageFile").objectReferenceValue = Load<TextAsset>(EndingTools.LanguagePath);
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>Bức rễ cao hơn tầm nhảy + dash, layer Ground nên chặn được người chơi.</summary>
        private static GameObject BuildGate(Transform parent, string name, float x)
        {
            GameObject gate = Child(parent, name, new Vector3(x, 0f, 0f)).gameObject;
            gate.layer = LayerMask.NameToLayer("Ground");
            var box = gate.AddComponent<BoxCollider2D>();
            box.size = new Vector2(1f, GateHeight);
            box.offset = new Vector2(0f, GateHeight * 0.5f);

            // Ba hàng rễ so le để không hở khe; khúc dưới cùng cắm xuống sàn
            const float step = 1.8f;
            for (int i = 0; i * step < GateHeight; i++)
            {
                float y = i * step;
                Prop(gate.transform, "Root_Vertical_01", new Vector3(-0.3f, y, 0f), 4);
                Prop(gate.transform, "Root_Vertical_02", new Vector3(0.3f, y, 0f), 4);
                Prop(gate.transform, "Root_Vertical_01", new Vector3(0f, y + step * 0.5f, 0f), 5);
            }
            return gate;
        }

        // ================================================================
        // SANDBOX
        // ================================================================

        private static void BuildSandbox(Scene scene, GameObject prefab)
        {
            Sprite square = AssetDatabase.LoadAssetAtPath<Sprite>(EndingTools.SquareSpritePath);
            const float left = -16f, height = 14f;
            float width = FloorRight - left;

            var root = new GameObject("Room_" + EndingSandboxStones.FinalBossSceneName);
            Room room = root.AddComponent<Room>();
            GameObject boundsGo = Child(root.transform, "CameraBounds", Vector3.zero).gameObject;
            boundsGo.layer = LayerMask.NameToLayer("Ignore Raycast");
            var bounds = boundsGo.AddComponent<BoxCollider2D>();
            bounds.isTrigger = true;
            bounds.size = new Vector2(width, height + 2f);
            bounds.offset = new Vector2(left + width * 0.5f, height * 0.5f - 1f);
            EndingTools.SetRef(room, "cameraBounds", bounds);
            EndingTools.SetRef(room, "defaultSpawn", Child(root.transform, "DefaultSpawn", new Vector3(-13f, 1f, 0f)));

            var wall = new Color(0.22f, 0.25f, 0.3f);
            EndingTools.Block(root.transform, square, "Floor", left, -2f, FloorRight, 0f, wall, true);
            EndingTools.Block(root.transform, square, "Wall_Left", left, 0f, left + 1f, height, wall, true);
            EndingTools.Block(root.transform, square, "Wall_Right", FloorRight - 1f, 0f, FloorRight, height, wall, true);
            EndingTools.Block(root.transform, square, "Backdrop", left, 0f, FloorRight, height, new Color(0.62f, 0.68f, 0.74f), false);
            root.transform.Find("Backdrop").GetComponent<SpriteRenderer>().sortingOrder = -50;

            var arena = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            SetBool(arena.GetComponent<FinalBossEncounter>(), "recordDefeat", false);
            SetBool(arena.GetComponentInChildren<EndingSequence>(), "saveCompletion", false);

            Directory.CreateDirectory(Path.GetDirectoryName(SandboxPath));
            EditorSceneManager.SaveScene(scene, SandboxPath);
        }

        // ================================================================
        // TIỆN ÍCH
        // ================================================================

        private static Transform Child(Transform parent, string name, Vector3 localPosition)
        {
            Transform child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = localPosition;
            return child;
        }

        private static void Prop(Transform parent, string spriteName, Vector3 localPosition, int order)
        {
            EndingTools.MakeSprite(parent, Load<Sprite>(PropFolder + spriteName + ".png"), spriteName, localPosition,
                Vector3.one, Color.white, order);
        }

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new FileNotFoundException($"[FinalBossArenaTools] Thiếu {path}.");
            return asset;
        }

        private static void SetArray(SerializedProperty array, GameObject[] values)
        {
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        private static void SetBool(Object target, string field, bool value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
