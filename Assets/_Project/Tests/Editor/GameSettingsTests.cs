using System.IO;
using NUnit.Framework;
using Woodcutter.Core;

namespace Woodcutter.Tests
{
    /// <summary>Tùy chọn được giữ giữa các lần mở game (FR-SYS-04). Dùng file riêng, không đụng settings.json thật.</summary>
    public class GameSettingsTests
    {
        [SetUp]
        public void SetUp()
        {
            GameSettings.Configure("settings_test.json");
            File.Delete(GameSettings.FilePath);
            GameSettings.Load();
        }

        [TearDown]
        public void TearDown()
        {
            File.Delete(GameSettings.FilePath);
            GameSettings.Configure(null);
            GameSettings.Load();
        }

        [Test]
        public void MissingFile_UsesDefaults()
        {
            Assert.AreEqual(1f, GameSettings.MusicVolume);
            Assert.AreEqual(1f, GameSettings.SfxVolume);
            Assert.IsTrue(GameSettings.Fullscreen);
        }

        [Test]
        public void SaveThenLoad_KeepsValues()
        {
            GameSettings.MusicVolume = 0.3f;
            GameSettings.SfxVolume = 0f;
            GameSettings.Fullscreen = false;
            Assert.IsTrue(GameSettings.Save());
            Assert.IsTrue(GameSettings.Save(), "Ghi đè file đã có");

            GameSettings.MusicVolume = 1f;
            GameSettings.SfxVolume = 1f;
            GameSettings.Fullscreen = true;
            GameSettings.Load();

            Assert.AreEqual(0.3f, GameSettings.MusicVolume, 1e-4f);
            Assert.AreEqual(0f, GameSettings.SfxVolume);
            Assert.IsFalse(GameSettings.Fullscreen);
        }

        [Test]
        public void CorruptFile_FallsBackToDefaults()
        {
            File.WriteAllText(GameSettings.FilePath, "{ hỏng");
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            GameSettings.Load();
            Assert.AreEqual(1f, GameSettings.MusicVolume);
        }

        [Test]
        public void OutOfRangeAndMissingFields_AreSafe()
        {
            File.WriteAllText(GameSettings.FilePath, "{\"music_volume\": 7}");
            GameSettings.Load();
            Assert.AreEqual(1f, GameSettings.MusicVolume);
            Assert.AreEqual(1f, GameSettings.SfxVolume);
        }

        [Test]
        public void Changed_FiresOnlyOnRealChange()
        {
            int count = 0;
            void Count() => count++;
            GameSettings.Changed += Count;
            try
            {
                GameSettings.MusicVolume = 0.5f;
                GameSettings.MusicVolume = 0.5f;
            }
            finally { GameSettings.Changed -= Count; }
            Assert.AreEqual(1, count);
        }
    }
}
