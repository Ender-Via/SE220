using UnityEngine;
using UnityEngine.SceneManagement;
using Woodcutter.UI;

namespace Woodcutter.World
{
    /// <summary>
    /// Chỉ dùng để thử cảnh kết trong Sandbox_Ending và Sandbox_FinalBoss: tự cho người chơi đủ 3 viên đá khi vào,
    /// kèm nút trên màn hình để nhét lại đủ đá hoặc xóa hết đá (thử trường hợp thiếu đá).
    /// Cả phiên dùng tiến trình mới trong bộ nhớ, không đọc và không ghi file lưu. Tự tạo khi một trong hai scene đó đang mở, không cần đặt vào scene.
    /// </summary>
    public class EndingSandboxStones : MonoBehaviour
    {
        private const string SandboxSceneName = "Sandbox_Ending";
        public const string FinalBossSceneName = "Sandbox_FinalBoss";
        private static readonly string[] AllStones = { StoneId.Red, StoneId.Yellow, StoneId.Green };

        [Tooltip("Tự cho đủ 3 viên đá ngay khi GameProgress sẵn sàng.")]
        [SerializeField] private bool giveAllOnStart = true;

        private bool gaveOnStart;
        private GUIStyle buttonStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                string sceneName = SceneManager.GetSceneAt(i).name;
                if (sceneName != SandboxSceneName && sceneName != FinalBossSceneName) continue;
                GameProgress.StartSandboxSession();
                if (FindAnyObjectByType<EndingSandboxStones>() == null)
                    new GameObject(nameof(EndingSandboxStones)).AddComponent<EndingSandboxStones>();
                return;
            }
        }

        private void Update()
        {
            if (!giveAllOnStart || gaveOnStart || GameProgress.Instance == null) return;
            gaveOnStart = true;
            // Chuyển sang scene nền để không mất khi chết và phòng được nạp lại
            SceneManager.MoveGameObjectToScene(gameObject, GameProgress.Instance.gameObject.scene);
            GiveAll();
        }

        public static void GiveAll()
        {
            GameProgress progress = GameProgress.Instance;
            if (progress == null) return;
            foreach (string id in AllStones)
                if (!progress.Data.stones.Contains(id)) progress.Data.stones.Add(id);
            Debug.Log("[EndingSandbox] Người chơi có đủ 3 viên đá (không ghi file).");
        }

        public static void RemoveAll()
        {
            GameProgress progress = GameProgress.Instance;
            if (progress == null) return;
            progress.Data.stones.Clear();
            Debug.Log("[EndingSandbox] Đã xóa hết đá (không ghi file).");
        }

        private void OnGUI()
        {
            if (EndingSequence.IsPlaying) return;
            if (buttonStyle == null) buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 16 };

            GameProgress progress = GameProgress.Instance;
            int count = progress != null ? progress.Data.stones.Count : 0;

            // Góc phải trên: góc trái đã có cảnh báo của Pixel Perfect Camera
            GUILayout.BeginArea(new Rect(Screen.width - 270f, 10f, 260f, 120f));
            GUILayout.Label($"{Localization.Get("debug.stones_held")}: {count}/3");
            if (GUILayout.Button(Localization.Get("debug.give_all_stones"), buttonStyle, GUILayout.Height(32f))) GiveAll();
            if (GUILayout.Button(Localization.Get("debug.remove_all_stones"), buttonStyle, GUILayout.Height(32f))) RemoveAll();
            GUILayout.EndArea();
        }
    }
}
