using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Woodcutter.Core;
using Woodcutter.UI;
using Woodcutter.World;

namespace Woodcutter.Tests
{
    /// <summary>
    /// Màn hình Tùy chọn trong menu chính và menu tạm dừng (FR-SYS-04, T048), chạy trong Play Mode.
    /// Dùng file tùy chọn riêng và không ghi file lưu.
    /// </summary>
    public class OptionsMenuFlowTests
    {
        private const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            GameSettings.Configure("settings_test.json");
            File.Delete(GameSettings.FilePath);
            GameSettings.Configure(null);
            if (Application.isPlaying) yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [UnityTest]
        public IEnumerator MainMenu_OptionsAndCredits()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/MainMenu.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode();
            UseTestFile();
            yield return null;

            var menu = Object.FindAnyObjectByType<MainMenuController>();
            var options = Get<OptionsPanel>(menu, "optionsPanel");
            var openButton = Get<Button>(menu, "optionsButton");
            Assert.IsTrue(openButton.interactable);
            openButton.onClick.Invoke();
            Assert.IsTrue(options.IsOpen);
            Assert.IsFalse(openButton.gameObject.activeInHierarchy, "Nút menu ẩn sau Tùy chọn");
            Assert.AreEqual(Get<Slider>(options, "musicSlider").gameObject, EventSystem.current.currentSelectedGameObject);

            Get<Slider>(options, "musicSlider").value = 4f;
            Get<Slider>(options, "sfxSlider").value = 0f;
            Get<Toggle>(options, "fullscreenToggle").isOn = false;
            Assert.AreEqual(0.4f, GameSettings.MusicVolume, 1e-4f);
            Assert.AreEqual("40%", Get<Text>(options, "musicValue").text);
            yield return null;

            // Credits: ẩn bảng tùy chọn, xong thì quay lại
            var credits = Get<MenuCredits>(options, "credits");
            var creditsButton = Get<Button>(options, "creditsButton");
            Assert.IsTrue(creditsButton.gameObject.activeSelf);
            creditsButton.onClick.Invoke();
            Assert.IsTrue(credits.IsPlaying);
            Assert.IsFalse(creditsButton.gameObject.activeInHierarchy);
            float end = Time.realtimeSinceStartup + 6f;
            while (Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(credits.IsPlaying);
            typeof(MenuCredits).GetMethod("Finish", Priv).Invoke(credits, null);
            Assert.IsTrue(creditsButton.gameObject.activeInHierarchy, "Quay lại Tùy chọn sau credits");

            Get<Button>(options, "backButton").onClick.Invoke();
            Assert.IsFalse(options.IsOpen);
            Assert.AreEqual(openButton.gameObject, EventSystem.current.currentSelectedGameObject);

            // Mở lại game: đọc từ file ra đúng những gì vừa chỉnh
            GameSettings.MusicVolume = 1f;
            GameSettings.Load();
            Assert.AreEqual(0.4f, GameSettings.MusicVolume, 1e-4f);
            Assert.AreEqual(0f, GameSettings.SfxVolume);
            Assert.IsFalse(GameSettings.Fullscreen);
        }

        [UnityTest]
        public IEnumerator PauseMenu_OptionsKeepsGamePaused()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Sandbox/Sandbox_Ending.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode();
            UseTestFile();
            float end = Time.realtimeSinceStartup + 20f;
            while (RoomManager.Instance == null || RoomManager.Instance.CurrentRoom == null)
            {
                Assert.Less(Time.realtimeSinceStartup, end, "Scene nền không nạp xong");
                yield return null;
            }
            typeof(GameProgress).GetField("persistToDisk", Priv).SetValue(GameProgress.Instance, false);
            yield return null;

            var pause = Object.FindAnyObjectByType<PauseMenuController>();
            var options = Get<OptionsPanel>(pause, "optionsPanel");
            var root = Get<GameObject>(pause, "root");
            pause.Open();
            Assert.IsTrue(pause.IsOpen);
            Get<Button>(pause, "optionsButton").onClick.Invoke();
            Assert.IsTrue(options.IsOpen);
            Assert.IsFalse(root.activeSelf);
            Assert.IsFalse(Get<Button>(options, "creditsButton").gameObject.activeSelf, "Không có Credits khi đang chơi");
            yield return null;
            Assert.AreEqual(0f, Time.timeScale);

            options.Close();
            Assert.IsTrue(root.activeSelf, "Quay lại menu tạm dừng");
            Assert.AreEqual(0f, Time.timeScale);

            // Đóng thẳng menu tạm dừng khi Tùy chọn đang mở: không để sót bảng nào
            Get<Button>(pause, "optionsButton").onClick.Invoke();
            pause.Close();
            Assert.IsFalse(options.IsOpen);
            Assert.IsFalse(root.activeSelf);
            Assert.AreEqual(1f, Time.timeScale);
        }

        private static void UseTestFile()
        {
            GameSettings.Configure("settings_test.json");
            File.Delete(GameSettings.FilePath);
            GameSettings.Load();
        }

        private static T Get<T>(object target, string field) => (T)target.GetType().GetField(field, Priv).GetValue(target);
    }
}
