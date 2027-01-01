using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Woodcutter.Data;
using Woodcutter.UI;
using B = Woodcutter.EditorTools.MenuSceneBuilder;

namespace Woodcutter.EditorTools
{
    /// <summary>
    /// Dựng màn hình Tùy chọn (T048, FR-SYS-04): prefab PF_OptionsPanel, gắn vào menu chính (có thêm Credits)
    /// và PF_PauseMenu. Chạy lại được nhiều lần; chỉ thay phần Tùy chọn, không đụng phần còn lại của hai menu.
    /// </summary>
    public static class OptionsMenuTools
    {
        private const string PanelPrefabPath = "Assets/_Project/Prefabs/UI/PF_OptionsPanel.prefab";
        private const string EndingSettingsPath = "Assets/_Project/Data/EndingSettings.asset";
        private const string PanelName = "PF_OptionsPanel";
        private const string CreditsName = "MenuCredits";
        private const string CreditsCanvasName = "EndingCanvas";

        [MenuItem("Woodcutter/UI/Add Options Panel To Menus")]
        public static void AddAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            AddAllBatch();
        }

        /// <summary>Dòng lệnh: -executeMethod Woodcutter.EditorTools.OptionsMenuTools.AddAllBatch</summary>
        public static void AddAllBatch()
        {
            if (!B.LoadSharedAssets()) return;
            GameObject prefab = BuildPanelPrefab();
            AddToPauseMenu(prefab);
            AddToMainMenu(prefab);
            AssetDatabase.SaveAssets();
            Debug.Log("[OptionsMenuTools] Đã gắn màn hình Tùy chọn vào menu chính và menu tạm dừng.");
        }

        private static GameObject BuildPanelPrefab()
        {
            RectTransform host = B.CreateRect(PanelName, null, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            RectTransform root = B.CreateRect("Root", host, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            root.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f); // chặn bấm phía sau

            var center = new Vector2(0.5f, 0.5f);
            RectTransform panel = B.CreateRect("Panel", root, center, center, Vector2.zero, new Vector2(680f, 460f));
            panel.gameObject.AddComponent<Image>().color = B.PanelColor;

            RectTransform title = B.CreateText("Title", panel, "options.title", 34, FontStyle.Bold);
            B.SetAnchored(title, new Vector2(0.5f, 1f), new Vector2(0f, -45f), new Vector2(600f, 60f));

            Slider music = CreateSliderRow(panel, "Row_Music", "options.music", -115f, out Text musicValue);
            Slider sfx = CreateSliderRow(panel, "Row_Sfx", "options.sfx", -180f, out Text sfxValue);
            Toggle fullscreen = CreateToggleRow(panel, "Row_Fullscreen", "options.fullscreen", -245f);

            Button credits = B.CreateButton("Btn_Credits", panel, "options.credits");
            B.SetAnchored((RectTransform)credits.transform, new Vector2(0.5f, 1f), new Vector2(0f, -325f), new Vector2(320f, 50f));
            Button back = B.CreateButton("Btn_Back", panel, "options.back");
            B.SetAnchored((RectTransform)back.transform, new Vector2(0.5f, 1f), new Vector2(0f, -395f), new Vector2(320f, 50f));

            var options = host.gameObject.AddComponent<OptionsPanel>();
            B.SetRefs(options, ("root", root.gameObject), ("musicSlider", music), ("musicValue", musicValue),
                ("sfxSlider", sfx), ("sfxValue", sfxValue), ("fullscreenToggle", fullscreen),
                ("creditsButton", credits), ("backButton", back));
            root.gameObject.SetActive(false);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(host.gameObject, PanelPrefabPath);
            Object.DestroyImmediate(host.gameObject);
            return prefab;
        }

        private static void AddToPauseMenu(GameObject panelPrefab)
        {
            GameObject pause = PrefabUtility.LoadPrefabContents(B.PauseMenuPrefabPath);
            try
            {
                Remove(pause.transform.Find(PanelName));
                OptionsPanel options = Place(panelPrefab, pause.transform, pause.transform.Find("Root").gameObject);
                B.SetRefs(pause.GetComponent<PauseMenuController>(), ("optionsPanel", options));
                PrefabUtility.SaveAsPrefabAsset(pause, B.PauseMenuPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(pause);
            }
        }

        private static void AddToMainMenu(GameObject panelPrefab)
        {
            Scene scene = EditorSceneManager.OpenScene(B.MainMenuScenePath, OpenSceneMode.Single);
            var controller = Object.FindAnyObjectByType<MainMenuController>();
            Transform canvas = GameObject.Find("MainMenuCanvas").transform;

            Remove(canvas.Find(PanelName));
            GameObject oldCredits = GameObject.Find(CreditsName), oldCanvas = GameObject.Find(CreditsCanvasName);
            if (oldCredits != null) Remove(oldCredits.transform);
            if (oldCanvas != null) Remove(oldCanvas.transform);

            EndingUI endingUi = EndingTools.BuildUI();
            var credits = new GameObject(CreditsName).AddComponent<MenuCredits>();
            B.SetRefs(credits, ("ui", endingUi),
                ("settings", AssetDatabase.LoadAssetAtPath<EndingSettingsSO>(EndingSettingsPath)));

            OptionsPanel options = Place(panelPrefab, canvas, canvas.Find("Title").gameObject, canvas.Find("Buttons").gameObject);
            B.SetRefs(options, ("credits", credits));
            B.SetRefs(controller, ("optionsPanel", options));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static OptionsPanel Place(GameObject prefab, Transform parent, params GameObject[] hideWhileOpen)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            var options = instance.GetComponent<OptionsPanel>();
            var so = new SerializedObject(options);
            SerializedProperty list = so.FindProperty("hideWhileOpen");
            list.arraySize = hideWhileOpen.Length;
            for (int i = 0; i < hideWhileOpen.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = hideWhileOpen[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return options;
        }

        private static void Remove(Transform old)
        {
            if (old != null) Object.DestroyImmediate(old.gameObject);
        }

        // ================================================================
        // HÀNG THANH TRƯỢT / Ô BẬT TẮT
        // ================================================================

        private static RectTransform CreateRow(Transform panel, string name, string key, float y)
        {
            RectTransform row = B.CreateRect(name, panel, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            B.SetAnchored(row, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(600f, 50f));
            RectTransform label = B.CreateText("Label", row, key, 24, FontStyle.Normal);
            B.SetAnchored(label, new Vector2(0f, 0.5f), new Vector2(125f, 0f), new Vector2(250f, 50f));
            label.GetComponent<Text>().alignment = TextAnchor.MiddleLeft;
            return row;
        }

        private static Slider CreateSliderRow(Transform panel, string name, string key, float y, out Text value)
        {
            RectTransform row = CreateRow(panel, name, key, y);

            var middleLeft = new Vector2(0f, 0.5f);
            RectTransform rect = B.CreateRect("Slider", row, middleLeft, middleLeft, new Vector2(385f, 0f), new Vector2(250f, 28f));
            rect.gameObject.AddComponent<Image>().color = Color.clear; // vùng bấm cao bằng nút kéo

            RectTransform track = B.CreateRect("Track", rect, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(0f, 8f));
            track.gameObject.AddComponent<Image>().color = new Color(0.32f, 0.35f, 0.39f);
            RectTransform fill = B.CreateRect("Fill", track, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            fill.gameObject.AddComponent<Image>().color = B.TextColor;

            RectTransform handleArea = B.CreateRect("HandleArea", rect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            RectTransform handle = B.CreateRect("Handle", handleArea, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(16f, 0f));
            var handleImage = handle.gameObject.AddComponent<Image>();

            var slider = rect.gameObject.AddComponent<Slider>();
            slider.targetGraphic = handleImage;
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.minValue = 0f;
            slider.maxValue = 10f;
            slider.wholeNumbers = true; // phím và tay cầm chỉnh từng nấc 10%
            slider.value = 10f;
            Highlight(slider, handleImage);

            RectTransform valueRect = B.CreateRect("Value", row, middleLeft, middleLeft, new Vector2(560f, 0f), new Vector2(80f, 50f));
            value = valueRect.gameObject.AddComponent<Text>();
            value.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            value.fontSize = 24;
            value.color = B.TextColor;
            value.alignment = TextAnchor.MiddleRight;
            value.raycastTarget = false;
            value.text = "100%";
            return slider;
        }

        private static Toggle CreateToggleRow(Transform panel, string name, string key, float y)
        {
            RectTransform row = CreateRow(panel, name, key, y);
            var middleLeft = new Vector2(0f, 0.5f);
            RectTransform box = B.CreateRect("Toggle", row, middleLeft, middleLeft, new Vector2(276f, 0f), new Vector2(32f, 32f));
            var boxImage = box.gameObject.AddComponent<Image>();
            RectTransform mark = B.CreateRect("Checkmark", box, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-12f, -12f));
            var markImage = mark.gameObject.AddComponent<Image>();
            markImage.color = B.TextColor; // ô tối: có dấu sáng bên trong = đang bật
            boxImage.color = new Color(0.45f, 0.48f, 0.52f);

            var toggle = box.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = boxImage;
            toggle.graphic = markImage;
            toggle.isOn = true;
            Highlight(toggle, boxImage);
            return toggle;
        }

        /// <summary>Mục đang chọn sáng hơn và có viền, để không chỉ dựa vào màu (NFR-12).</summary>
        private static void Highlight(Selectable selectable, Image target)
        {
            ColorBlock colors = selectable.colors;
            colors.normalColor = new Color(0.62f, 0.65f, 0.69f);
            colors.highlightedColor = colors.selectedColor = colors.pressedColor = Color.white;
            selectable.colors = colors;
            target.gameObject.AddComponent<Outline>().effectDistance = new Vector2(3f, -3f);
        }
    }
}
