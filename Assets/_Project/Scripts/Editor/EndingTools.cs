using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Woodcutter.Data;
using Woodcutter.UI;
using Woodcutter.World;

namespace Woodcutter.EditorTools
{
    /// <summary>
    /// Công cụ thử cảnh kết (FR-NAR-04) khi chưa có R3-05 và boss cuối.
    /// Woodcutter > Ending > Build Sandbox_Ending: dựng phòng gray-box có phiến đá, gốc cây, giao diện ending.
    /// Mở Sandbox_Ending, bấm Play (scene nền tự nạp), dùng "Give All Stones" rồi bấm E ở phiến đá.
    /// </summary>
    public static class EndingTools
    {
        private const string SceneFolder = "Assets/_Project/Scenes/Sandbox";
        private const string SceneName = "Sandbox_Ending";
        internal const string SettingsPath = "Assets/_Project/Data/EndingSettings.asset";
        internal const string SquareSpritePath = "Assets/_Project/Art/Characters/Square.png";
        internal const string LanguagePath = "Assets/_Project/Localization/vi.json";

        private static readonly Color WallColor = new Color(0.22f, 0.25f, 0.3f);
        private static readonly Color AltarColor = new Color(0.45f, 0.45f, 0.48f);
        private static readonly Color TreeColor = new Color(0.4f, 0.3f, 0.22f);
        private static readonly Color HandleColor = new Color(0.75f, 0.55f, 0.3f);
        private static readonly Color PromptColor = new Color(1f, 0.95f, 0.6f);
        private static readonly Color[] StoneColors =
        {
            new Color(0.9f, 0.2f, 0.15f), new Color(0.95f, 0.8f, 0.2f), new Color(0.3f, 0.8f, 0.3f)
        };

        [MenuItem("Woodcutter/Ending/Build Sandbox_Ending")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Sprite sq = AssetDatabase.LoadAssetAtPath<Sprite>(SquareSpritePath);
            if (sq == null)
            {
                Debug.LogError($"[EndingTools] Thiếu {SquareSpritePath}.");
                return;
            }

            EndingSettingsSO settings = EnsureSettings();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Phòng 40×14 ô: phiến đá giữa trái, gốc cây bên phải
            var root = new GameObject($"Room_{SceneName}");
            Room room = root.AddComponent<Room>();
            var boundsGo = new GameObject("CameraBounds");
            boundsGo.transform.SetParent(root.transform, false);
            boundsGo.layer = LayerMask.NameToLayer("Ignore Raycast");
            var bounds = boundsGo.AddComponent<BoxCollider2D>();
            bounds.isTrigger = true;
            bounds.size = new Vector2(40f, 14f);
            bounds.offset = bounds.size * 0.5f;
            var spawn = new GameObject("DefaultSpawn");
            spawn.transform.SetParent(root.transform, false);
            spawn.transform.localPosition = new Vector3(4f, 3f, 0f);
            SetRef(room, "cameraBounds", bounds);
            SetRef(room, "defaultSpawn", spawn.transform);

            var geo = new GameObject("Geometry").transform;
            geo.SetParent(root.transform, false);
            Block(geo, sq, "Floor", 0, 0, 40, 2, WallColor, true);
            Block(geo, sq, "Wall_Left", 0, 2, 1, 14, WallColor, true);
            Block(geo, sq, "Wall_Right", 39, 2, 40, 14, WallColor, true);

            // Phiến đá: khối đá + 3 viên đá (ẩn tới lúc đặt)
            var altar = new GameObject("StoneAltar").transform;
            altar.SetParent(root.transform, false);
            altar.localPosition = new Vector3(16f, 2f, 0f);
            Block(altar, sq, "Slab", -1.5f, 0, 1.5f, 1.5f, AltarColor, false);
            var stones = new GameObject[3];
            for (int i = 0; i < 3; i++)
            {
                stones[i] = MakeSprite(altar, sq, $"Stone_{i}", new Vector3(-0.9f + i * 0.9f, 1.85f, 0f),
                    new Vector3(0.5f, 0.5f, 1f), StoneColors[i], 6);
            }
            EndingInteractPoint altarPoint = InteractPoint(altar, sq, new Vector3(0f, 1f, 0f), 3.5f);

            // Gốc cây cội nguồn + cán rìu (ẩn tới lúc trả)
            var tree = new GameObject("TreeRoot").transform;
            tree.SetParent(root.transform, false);
            tree.localPosition = new Vector3(30f, 2f, 0f);
            Block(tree, sq, "Trunk", -1.5f, 0, 1.5f, 9f, TreeColor, false);
            Block(tree, sq, "Root_L", -3f, 0, -1.5f, 0.8f, TreeColor, false);
            Block(tree, sq, "Root_R", 1.5f, 0, 3f, 0.8f, TreeColor, false);
            GameObject handle = MakeSprite(tree, sq, "AxeHandle", new Vector3(-2.2f, 1.2f, 0f),
                new Vector3(0.2f, 1.6f, 1f), HandleColor, 6);
            handle.transform.localRotation = Quaternion.Euler(0f, 0f, 15f);
            EndingInteractPoint rootPoint = InteractPoint(tree, sq, new Vector3(-3f, 1f, 0f), 3f);

            EndingUI ui = BuildUI();

            var seqGo = new GameObject("EndingSequence");
            seqGo.transform.SetParent(root.transform, false);
            var seq = seqGo.AddComponent<EndingSequence>();
            var so = new SerializedObject(seq);
            so.FindProperty("settings").objectReferenceValue = settings;
            so.FindProperty("altarPoint").objectReferenceValue = altarPoint;
            so.FindProperty("rootPoint").objectReferenceValue = rootPoint;
            so.FindProperty("axeHandleAtRoot").objectReferenceValue = handle;
            so.FindProperty("ui").objectReferenceValue = ui;
            so.FindProperty("unlockOnStart").boolValue = true;
            so.FindProperty("saveCompletion").boolValue = false;
            SerializedProperty arr = so.FindProperty("placedStones");
            arr.arraySize = stones.Length;
            for (int i = 0; i < stones.Length; i++)
                arr.GetArrayElementAtIndex(i).objectReferenceValue = stones[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            string path = $"{SceneFolder}/{SceneName}.unity";
            Directory.CreateDirectory(SceneFolder);
            EditorSceneManager.SaveScene(scene, path);
            Debug.Log($"[EndingTools] Đã dựng {path}. Bấm Play, chọn Woodcutter > Ending > Give All Stones, đi tới phiến đá bấm E.");
        }

        internal static EndingUI BuildUI()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvasGo = new GameObject("EndingCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            // Chữ dẫn truyện: dải dưới màn hình
            RectTransform captionRt = MakeRect("Caption", canvasGo.transform, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(-200f, 90f));
            CanvasGroup captionGroup = captionRt.gameObject.AddComponent<CanvasGroup>();
            Image captionBg = captionRt.gameObject.AddComponent<Image>();
            captionBg.color = new Color(0f, 0f, 0f, 0.55f);
            Text caption = Label("Text", captionRt, font, 28, FontStyle.Italic);
            Stretch(caption.rectTransform, 20f);

            // Credits: nền mờ phủ màn hình (vẫn thấy cảnh đã hồi màu) + chữ cuộn
            RectTransform creditsRt = MakeRect("Credits", canvasGo.transform, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            CanvasGroup creditsGroup = creditsRt.gameObject.AddComponent<CanvasGroup>();
            Image creditsBg = creditsRt.gameObject.AddComponent<Image>();
            creditsBg.color = new Color(0f, 0f, 0f, 0.45f);
            creditsRt.gameObject.AddComponent<RectMask2D>();
            Text credits = Label("CreditsText", creditsRt, font, 26, FontStyle.Normal);
            RectTransform ct = credits.rectTransform;
            ct.anchorMin = ct.anchorMax = new Vector2(0.5f, 0f);
            ct.pivot = new Vector2(0.5f, 1f);
            ct.sizeDelta = new Vector2(900f, 100f);
            ct.anchoredPosition = Vector2.zero;
            credits.alignment = TextAnchor.UpperCenter;
            credits.verticalOverflow = VerticalWrapMode.Overflow;
            credits.lineSpacing = 1.2f;

            // Màn tối cuối
            RectTransform blackRt = MakeRect("BlackOverlay", canvasGo.transform, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            CanvasGroup blackGroup = blackRt.gameObject.AddComponent<CanvasGroup>();
            blackRt.gameObject.AddComponent<Image>().color = Color.black;

            var ui = canvasGo.AddComponent<EndingUI>();
            var so = new SerializedObject(ui);
            so.FindProperty("captionGroup").objectReferenceValue = captionGroup;
            so.FindProperty("captionText").objectReferenceValue = caption;
            so.FindProperty("creditsGroup").objectReferenceValue = creditsGroup;
            so.FindProperty("creditsViewport").objectReferenceValue = creditsRt;
            so.FindProperty("creditsText").objectReferenceValue = credits;
            so.FindProperty("blackOverlay").objectReferenceValue = blackGroup;
            so.FindProperty("languageFile").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(LanguagePath);
            so.ApplyModifiedPropertiesWithoutUndo();

            captionGroup.alpha = 0f;
            creditsGroup.alpha = 0f;
            blackGroup.alpha = 0f;
            return ui;
        }

        // ================================================================
        // THỬ TRONG PLAY MODE
        // ================================================================

        /// <summary>Mở Sandbox_Ending và vào Play. Gọi được bằng -executeMethod khi mở Unity.</summary>
        [MenuItem("Woodcutter/Ending/Open And Play Sandbox_Ending")]
        public static void OpenAndPlay()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene($"{SceneFolder}/{SceneName}.unity", OpenSceneMode.Single);
                EditorApplication.EnterPlaymode();
            };
        }

        [MenuItem("Woodcutter/Ending/Give All Stones (Play Mode, không ghi file)")]
        private static void GiveAllStones()
        {
            GameProgress progress = GameProgress.Instance;
            if (progress == null)
            {
                Debug.LogWarning("[EndingTools] Chưa có GameProgress (scene nền chưa nạp).");
                return;
            }
            foreach (string id in new[] { StoneId.Red, StoneId.Yellow, StoneId.Green })
                if (!progress.Data.stones.Contains(id)) progress.Data.stones.Add(id);
            Debug.Log("[EndingTools] Đã thêm đủ 3 viên đá vào tiến trình đang chơi (không ghi file).");
        }

        [MenuItem("Woodcutter/Ending/Begin Ending (Play Mode)")]
        private static void BeginEnding()
        {
            EndingSequence seq = Object.FindAnyObjectByType<EndingSequence>();
            if (seq != null) seq.BeginEnding();
            else Debug.LogWarning("[EndingTools] Không có EndingSequence trong scene đang mở.");
        }

        [MenuItem("Woodcutter/Ending/Give All Stones (Play Mode, không ghi file)", true)]
        [MenuItem("Woodcutter/Ending/Begin Ending (Play Mode)", true)]
        private static bool ValidatePlayMode() => Application.isPlaying;

        // ================================================================
        // TIỆN ÍCH
        // ================================================================

        private static EndingSettingsSO EnsureSettings()
        {
            var existing = AssetDatabase.LoadAssetAtPath<EndingSettingsSO>(SettingsPath);
            if (existing != null) return existing;
            var created = ScriptableObject.CreateInstance<EndingSettingsSO>();
            AssetDatabase.CreateAsset(created, SettingsPath);
            AssetDatabase.SaveAssets();
            return created;
        }

        internal static EndingInteractPoint InteractPoint(Transform parent, Sprite sq, Vector3 localPos, float width)
        {
            var go = new GameObject("InteractPoint");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.layer = LayerMask.NameToLayer("Ignore Raycast");
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(width, 2f);

            // Biểu tượng hình thoi phía trên (gợi ý bấm Tương tác, không dùng chữ)
            GameObject icon = MakeSprite(go.transform, sq, "PromptIcon", new Vector3(0f, 2.2f, 0f),
                new Vector3(0.4f, 0.4f, 1f), PromptColor, 10);
            icon.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            icon.SetActive(false);

            var point = go.AddComponent<EndingInteractPoint>();
            SetRef(point, "promptIcon", icon);
            return point;
        }

        internal static void Block(Transform parent, Sprite sq, string name, float xMin, float yMin, float xMax, float yMax,
            Color color, bool solid)
        {
            GameObject go = MakeSprite(parent, sq, name, new Vector3((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f, 0f),
                new Vector3(xMax - xMin, yMax - yMin, 1f), color, solid ? 0 : 2);
            if (!solid) return;
            int ground = LayerMask.NameToLayer("Ground");
            go.layer = ground >= 0 ? ground : 0;
            go.AddComponent<BoxCollider2D>().size = Vector2.one;
        }

        internal static GameObject MakeSprite(Transform parent, Sprite sq, string name, Vector3 localPos, Vector3 scale,
            Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sq;
            sr.color = color;
            sr.sortingOrder = order;
            return go;
        }

        private static RectTransform MakeRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        private static Text Label(string name, Transform parent, Font font, int size, FontStyle style)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = style;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.raycastTarget = false;
            return text;
        }

        private static void Stretch(RectTransform rt, float padding)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padding, 0f);
            rt.offsetMax = new Vector2(-padding, 0f);
        }

        internal static void SetRef(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
