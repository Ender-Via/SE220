using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using Unity.Cinemachine;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Woodcutter.Bosses;
using Woodcutter.Core;
using Woodcutter.Data;
using Woodcutter.Player;
using Woodcutter.UI;
using Woodcutter.World;

namespace Woodcutter.Tests
{
    /// <summary>
    /// Chạy thật Sandbox_FinalBoss từ lúc vào sân boss cuối tới khi credits đưa về menu chính
    /// (tiêu chí nghiệm thu FR-NAR-04, SRS 6.3, UC-06). Khi test chạy, SaveSystem trỏ sang
    /// file lưu riêng để kiểm tra sandbox không ghi file mà không đụng file lưu thật.
    /// </summary>
    public class FinalBossFlowTests
    {
        private const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;
        private const string ScenePath = "Assets/_Project/Scenes/Sandbox/Sandbox_FinalBoss.unity";

        private const string TestSaveFile = "save_test_finalboss.json";
        private const string TestSave = "{ \"version\": 1, \"checkpoint_id\": \"R1-01\", \"max_hp\": 5, \"bosses_defeated\": [\"boss_final\"] }";

        private static string TestSavePath => Path.Combine(Application.persistentDataPath, TestSaveFile);

        private EndingSettingsSO endingSettings;
        private float normalCreditsSpeed;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (endingSettings != null) endingSettings.creditsScrollSpeed = normalCreditsSpeed;
            endingSettings = null;
            if (Application.isPlaying) yield return new ExitPlayMode();
            SaveSystem.Configure(SaveSystem.DefaultFileName);
            File.Delete(TestSavePath);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [UnityTest]
        public IEnumerator FromArenaEntrance_ToMainMenu()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            yield return new EnterPlayMode();
            yield return WaitForSandbox();

            var encounter = Object.FindAnyObjectByType<FinalBossEncounter>();
            var ending = Object.FindAnyObjectByType<EndingSequence>();
            var player = Object.FindAnyObjectByType<PlayerHealth>();
            var battle = Get<Boss2Battle>(encounter, "battle");
            var gates = Get<GameObject[]>(encounter, "gates");
            var altar = Get<EndingInteractPoint>(ending, "altarPoint");
            var root = Get<EndingInteractPoint>(ending, "rootPoint");
            endingSettings = Get<EndingSettingsSO>(ending, "settings");
            normalCreditsSpeed = endingSettings.creditsScrollSpeed;
            endingSettings.creditsScrollSpeed = 2000f;

            // Ngoài sân: boss chờ, cửa mở, phiến đá khóa
            yield return Seconds(1f);
            Assert.IsFalse(encounter.IsEngaged, "Chưa vào sân thì chưa đánh");
            Assert.IsFalse(gates[0].activeSelf || gates[1].activeSelf, "Cửa mở trước trận");
            Assert.IsFalse(altar.Available, "Phiến đá khóa trước khi hạ boss");

            // Vào sân: khóa cửa, hiện thanh máu
            Teleport(player, encounter.transform.position + new Vector3(-5f, 0.5f, 0f));
            yield return Until(() => encounter.IsEngaged, 3f, "vào trận");
            yield return Seconds(1f);
            Assert.IsTrue(gates[0].activeSelf && gates[1].activeSelf, "Cửa khóa trong trận");
            Assert.IsNotNull(Object.FindAnyObjectByType<BossHealthBarUI>(), "Có thanh máu boss");
            Assert.AreEqual(encounter.MaxHp, encounter.CurrentHp);
            Assert.AreEqual(battle.stats.phase1Health + battle.stats.phase2Health, encounter.MaxHp);

            // Hết giai đoạn 1: còn đúng máu giai đoạn 2
            battle.SkipFirstPhase();
            yield return Until(() => battle.Shadow != null, 40f, "sang giai đoạn 2", player);
            Assert.AreEqual(battle.stats.phase2Health, encounter.CurrentHp);
            Assert.IsFalse(encounter.IsDead);

            // Hạ bóng tiều phu: cửa mở, phiến đá mở
            battle.TakeDamage(new DamageData(battle.stats.phase2Health, DamageType.Normal, player.transform.position,
                Vector2.right, 0f, player.gameObject));
            yield return Until(() => battle.Won, 15f, "bóng tiều phu tan biến", player);
            yield return null;
            Assert.IsFalse(gates[0].activeSelf || gates[1].activeSelf, "Cửa mở sau trận");
            Assert.IsTrue(altar.Available, "Phiến đá mở sau khi hạ boss");

            // Đặt đá → trả cán rìu → credits → menu chính
            Teleport(player, altar.transform.position);
            yield return Seconds(0.5f);
            Interact(altar);
            yield return Until(() => root.Available, 30f, "đặt đủ 3 viên đá");
            Teleport(player, root.transform.position);
            yield return Seconds(0.5f);
            Interact(root);
            yield return Until(() => SceneManager.GetActiveScene().name == "MainMenu", 60f, "credits xong, về menu chính");
            Assert.IsFalse(EndingSequence.IsPlaying);
            Assert.AreEqual(TestSave, File.ReadAllText(TestSavePath), "Sandbox không ghi file lưu");
        }

        [UnityTest]
        public IEnumerator PlayerDiesMidFight_ArenaResets()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            yield return new EnterPlayMode();
            yield return WaitForSandbox();
            GameProgress progress = GameProgress.Instance;
            Assert.IsFalse(progress.Data.HasCheckpoint, "Không lấy checkpoint từ file lưu");
            Assert.IsFalse(progress.IsBossDefeated("boss_final"), "Không lấy boss đã hạ từ file lưu");
            yield return Until(() => progress.Data.stones.Count == 3, 3f, "sandbox cho đủ 3 viên đá");

            var player = Object.FindAnyObjectByType<PlayerHealth>();
            var respawn = Object.FindAnyObjectByType<RespawnController>();
            var confiner = Object.FindAnyObjectByType<RoomCamera>().GetComponent<CinemachineConfiner2D>();
            var encounter = Object.FindAnyObjectByType<FinalBossEncounter>();
            var battle = Get<Boss2Battle>(encounter, "battle");

            // Đánh tới giai đoạn 2 để máu boss, cửa và camera đều khác lúc đầu
            Teleport(player, encounter.transform.position + new Vector3(-5f, 0.5f, 0f));
            yield return Until(() => encounter.IsEngaged, 3f, "vào trận");
            battle.SkipFirstPhase();
            yield return Until(() => battle.Shadow != null, 40f, "sang giai đoạn 2", player);
            Assert.Less(encounter.CurrentHp, encounter.MaxHp);
            Assert.AreEqual(Get<Collider2D>(encounter, "cameraBounds"), confiner.BoundingShape2D, "Camera giữ sân boss");

            yield return Until(() =>
            {
                player.TakeDamage(new DamageData(99, DamageType.Normal, battle.transform.position, Vector2.left, 0f, battle.gameObject));
                return player.IsDead;
            }, 5f, "người chơi chết");
            yield return Until(() => respawn.IsRespawning, 2f, "bắt đầu hồi sinh");
            yield return Until(() => !respawn.IsRespawning, 15f, "hồi sinh xong");
            yield return null;

            // Phòng được nạp lại: boss mới, đầy máu, chưa vào trận
            Assert.IsTrue(encounter == null, "Trận cũ đã bị gỡ");
            var fresh = Object.FindObjectsByType<FinalBossEncounter>(FindObjectsInactive.Exclude);
            Assert.AreEqual(1, fresh.Length);
            encounter = fresh[0];
            Room room = RoomManager.Instance.CurrentRoom;
            var gates = Get<GameObject[]>(encounter, "gates");
            Assert.IsFalse(encounter.IsEngaged, "Chờ người chơi vào sân lại");
            Assert.AreEqual(encounter.MaxHp, encounter.CurrentHp, "Boss hồi đầy máu");
            Assert.IsFalse(gates[0].activeSelf || gates[1].activeSelf, "Cửa mở lại");
            Assert.AreEqual(room.CameraBounds, confiner.BoundingShape2D, "Camera về biên của phòng");
            Assert.AreEqual(1, Object.FindObjectsByType<BossHealthBarUI>(FindObjectsInactive.Include).Length, "Chỉ còn thanh máu của trận mới");
            Assert.AreEqual(player.MaxHp, player.CurrentHp, "Người chơi đầy máu");
            Assert.Less(Vector2.Distance(player.transform.position, room.DefaultSpawnPosition), 2f, "Về điểm xuất hiện của phòng");
            Assert.AreEqual(3, progress.Data.stones.Count, "Đá giữ nguyên khi chết");

            // Đánh lại được, và đường ghi checkpoint không đụng file lưu
            Teleport(player, encounter.transform.position + new Vector3(-5f, 0.5f, 0f));
            yield return Until(() => encounter.IsEngaged, 3f, "vào trận lần hai");
            Assert.IsTrue(gates[0].activeSelf && gates[1].activeSelf, "Cửa khóa lại");
            Assert.IsFalse(progress.SetCheckpointAndSave("R1-01"));
            Assert.AreEqual(TestSave, File.ReadAllText(TestSavePath), "Sandbox không ghi file lưu");
        }

        // ================================================================
        // TIỆN ÍCH
        // ================================================================

        private static IEnumerator WaitForSandbox()
        {
            yield return Until(() => RoomManager.Instance != null && RoomManager.Instance.CurrentRoom != null
                                     && GameProgress.Instance != null, 20f, "scene nền nạp xong");
            Assert.AreEqual(SaveLoadResult.NoSave, GameProgress.Instance.LastLoadResult, "Sandbox không đọc file lưu");
            File.WriteAllText(TestSavePath, TestSave);
            SaveSystem.Configure(TestSaveFile);
        }

        private static T Get<T>(object target, string field) => (T)target.GetType().GetField(field, Priv).GetValue(target);

        private static void Interact(EndingInteractPoint point) =>
            typeof(EndingInteractPoint).GetMethod("HandleInteract", Priv).Invoke(point, null);

        private static void Teleport(PlayerHealth player, Vector3 position)
        {
            var body = player.GetComponent<Rigidbody2D>();
            body.linearVelocity = Vector2.zero;
            body.position = position;
            player.transform.position = position;
        }

        private static IEnumerator Seconds(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        /// <summary>Chờ điều kiện; <paramref name="keepAlive"/> được hồi đầy máu để boss không kết thúc test sớm.</summary>
        private static IEnumerator Until(System.Func<bool> done, float timeout, string what, PlayerHealth keepAlive = null)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!done())
            {
                Assert.Less(Time.realtimeSinceStartup, end, $"Quá {timeout} s: {what}");
                if (keepAlive != null) keepAlive.Heal(keepAlive.MaxHp);
                yield return null;
            }
        }
    }
}
