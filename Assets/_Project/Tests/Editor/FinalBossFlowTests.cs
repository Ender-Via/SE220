using System.Collections;
using System.Reflection;
using NUnit.Framework;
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
    /// (tiêu chí nghiệm thu FR-NAR-04, SRS 6.3, UC-06). Không ghi file lưu.
    /// </summary>
    public class FinalBossFlowTests
    {
        private const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;
        private const string ScenePath = "Assets/_Project/Scenes/Sandbox/Sandbox_FinalBoss.unity";

        private EndingSettingsSO endingSettings;
        private float normalCreditsSpeed;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (endingSettings != null) endingSettings.creditsScrollSpeed = normalCreditsSpeed;
            endingSettings = null;
            if (Application.isPlaying) yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [UnityTest]
        public IEnumerator FromArenaEntrance_ToMainMenu()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            yield return new EnterPlayMode();

            yield return Until(() => RoomManager.Instance != null && RoomManager.Instance.CurrentRoom != null
                                     && GameProgress.Instance != null, 20f, "scene nền nạp xong");
            typeof(GameProgress).GetField("persistToDisk", Priv).SetValue(GameProgress.Instance, false);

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
        }

        // ================================================================
        // TIỆN ÍCH
        // ================================================================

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
