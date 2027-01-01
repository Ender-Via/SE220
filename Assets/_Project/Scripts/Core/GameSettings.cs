using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace Woodcutter.Core
{
    /// <summary>Nội dung file <c>settings.json</c> (SRS mục 9): lưu riêng, không nằm trong file tiến trình.</summary>
    [Serializable]
    public class GameSettingsData
    {
        public int version = 1;
        public float music_volume = 1f;
        public float sfx_volume = 1f;
        public bool fullscreen = true;
    }

    /// <summary>
    /// Tùy chọn của người chơi (SRS FR-SYS-04): âm lượng nhạc, âm lượng hiệu ứng, toàn màn hình.
    /// Tự nạp trước scene đầu tiên và áp dụng chế độ màn hình, nên giữ nguyên giữa các lần mở game.
    ///
    /// Hệ thống âm thanh nhân <see cref="MusicVolume"/> / <see cref="SfxVolume"/> vào âm lượng của mình
    /// và nghe <see cref="Changed"/> để cập nhật ngay khi người chơi kéo thanh trượt.
    /// </summary>
    public static class GameSettings
    {
        public const string DefaultFileName = "settings.json";

        // Cỡ cửa sổ khi tắt toàn màn hình: mức nhỏ nhất game hỗ trợ (CLAUDE.md mục 1), vừa mọi màn hình.
        private const int WindowedWidth = 1280;
        private const int WindowedHeight = 720;

        private static GameSettingsData data = new GameSettingsData();
        private static string fileName = DefaultFileName;

        /// <summary>Bắn ra mỗi khi một tùy chọn đổi giá trị.</summary>
        public static event Action Changed;

        public static string FilePath => Path.Combine(Application.persistentDataPath, fileName);

        /// <summary>Âm lượng nhạc 0–1.</summary>
        public static float MusicVolume
        {
            get => data.music_volume;
            set => SetVolume(ref data.music_volume, value);
        }

        /// <summary>Âm lượng hiệu ứng 0–1 (gồm cả tiếng gió).</summary>
        public static float SfxVolume
        {
            get => data.sfx_volume;
            set => SetVolume(ref data.sfx_volume, value);
        }

        public static bool Fullscreen
        {
            get => data.fullscreen;
            set
            {
                if (data.fullscreen == value) return;
                data.fullscreen = value;
                ApplyDisplay();
                Changed?.Invoke();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            // Project tắt Domain Reload khi vào Play nên phải tự xóa trạng thái tĩnh
            data = new GameSettingsData();
            fileName = DefaultFileName;
            Changed = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void LoadOnStartup()
        {
            Load();
            ApplyDisplay();
        }

        /// <summary>Đổi tên file (test dùng để không đụng file thật). Chỉ nhận tên file, không nhận đường dẫn.</summary>
        public static void Configure(string settingsFileName)
        {
            fileName = string.IsNullOrWhiteSpace(settingsFileName)
                ? DefaultFileName
                : Path.GetFileName(settingsFileName.Trim());
        }

        /// <summary>Đọc file. Thiếu file hoặc file hỏng thì dùng giá trị mặc định, không chặn vào game.</summary>
        public static void Load()
        {
            GameSettingsData loaded = null;
            try
            {
                if (File.Exists(FilePath))
                    loaded = JsonUtility.FromJson<GameSettingsData>(File.ReadAllText(FilePath, Encoding.UTF8));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[GameSettings] Không đọc được {FilePath}, dùng tùy chọn mặc định: {e.Message}");
            }

            data = loaded ?? new GameSettingsData();
            data.music_volume = Mathf.Clamp01(data.music_volume);
            data.sfx_volume = Mathf.Clamp01(data.sfx_volume);
            Changed?.Invoke();
        }

        /// <summary>Ghi file tạm rồi thay file chính, tắt ngang giữa chừng không làm hỏng file.</summary>
        public static bool Save()
        {
            string temp = FilePath + ".tmp";
            try
            {
                File.WriteAllText(temp, JsonUtility.ToJson(data, true), new UTF8Encoding(false));
                if (File.Exists(FilePath)) File.Replace(temp, FilePath, null);
                else File.Move(temp, FilePath);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[GameSettings] Không ghi được {FilePath}: {e.Message}");
                return false;
            }
        }

        /// <summary>Lấy lại trạng thái thật của cửa sổ (người chơi có thể đã bấm Alt+Enter).</summary>
        public static void SyncDisplay()
        {
            if (!Application.isEditor) data.fullscreen = Screen.fullScreen;
        }

        private static void ApplyDisplay()
        {
            // Trong Editor, Game view không có chế độ toàn màn hình
            if (Application.isEditor || Screen.fullScreen == data.fullscreen) return;

            if (data.fullscreen)
            {
                Resolution native = Screen.currentResolution;
                Screen.SetResolution(native.width, native.height, FullScreenMode.FullScreenWindow);
            }
            else
            {
                Screen.SetResolution(WindowedWidth, WindowedHeight, FullScreenMode.Windowed);
            }
        }

        private static void SetVolume(ref float field, float value)
        {
            value = Mathf.Clamp01(value);
            if (Mathf.Approximately(field, value)) return;
            field = value;
            Changed?.Invoke();
        }
    }
}
