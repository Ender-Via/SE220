using System.Collections;
using UnityEngine;
using Woodcutter.World;

namespace Woodcutter.Audio
{
    public enum BossTrack
    {
        None,
        IceGolem,   // Boss1_VachBang (Người gác vách băng)
        FinalShadow // BossFinal_BongCoiNguon (Bóng của nhóm phiêu lưu)
    }

    /// <summary>
    /// Quản lý tập trung SFX (FR-AUD-02), âm gió (Wind_Loop) và nhạc Boss (FR-AUD-03).
    /// Tự động điều chỉnh volume RootMusic khi vào/ra trận boss.
    /// </summary>
    public class GameAudioManager : MonoBehaviour
    {
        public static GameAudioManager Instance { get; private set; }

        [Header("Tham chiếu Nhạc Nền (RootMusic)")]
        [SerializeField] private RootMusic rootMusic;

        [Header("Nhạc Boss (FR-AUD-03)")]
        [SerializeField] private AudioClip boss1Clip;
        [SerializeField] private AudioClip bossFinalClip;
        [Range(0f, 1f)][SerializeField] private float bossVolume = 0.7f;
        [Min(0.05f)][SerializeField] private float bossFadeSeconds = 1.0f;

        [Header("Môi trường (Wind_Loop)")]
        [SerializeField] private AudioClip windLoopClip;
        [Range(0f, 1f)][SerializeField] private float outdoorWindVolume = 0.3f;
        [Range(0f, 1f)][SerializeField] private float indoorWindVolume = 0.05f;
        [Min(0.05f)][SerializeField] private float windFadeSeconds = 1.2f;

        [Header("Di chuyển (FR-AUD-02)")]
        [SerializeField] private AudioClip[] snowOddClips;  // Snow_01, 03, 05 (tuyết xạo)
        [SerializeField] private AudioClip[] snowEvenClips; // Snow_02, 04, 06 (tuyết nén)
        [SerializeField] private AudioClip landSnowClip;

        [Header("Rìu & Va chạm (FR-AUD-02)")]
        [SerializeField] private AudioClip axeSwing01;
        [SerializeField] private AudioClip axeSwing02;
        [SerializeField] private AudioClip axeHeavy;
        [SerializeField] private AudioClip hit01;
        [SerializeField] private AudioClip hit02;
        [SerializeField] private AudioClip axeHeavyHit;
        [SerializeField] private AudioClip axeWood;

        [Header("Đá & Năng lực (FR-AUD-02)")]
        [SerializeField] private AudioClip gemRed;
        [SerializeField] private AudioClip gemYellow;
        [SerializeField] private AudioClip gemGreen;
        [SerializeField] private AudioClip fireAxe;
        [SerializeField] private AudioClip dash;
        [SerializeField] private AudioClip seedPlatform;
        [SerializeField] private AudioClip iceBreak;

        [Header("Boss SFX (FR-AUD-02)")]
        [SerializeField] private AudioClip boss1IceSlam;
        [SerializeField] private AudioClip bossFinalShadowDash;

        [Header("Âm lượng SFX")]
        [Range(0f, 1f)][SerializeField] private float sfxVolume = 1f;

        private AudioSource sfxSource;
        private AudioSource windSource;
        private AudioSource bossSource;

        private bool nextStepOdd = true;
        private float lastLandTime = -10f;
        private float savedRootMusicVolume = 0.65f;
        private float targetWindVolume;
        private Coroutine bossFadeRoutine;
        private bool isBossPlaying;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (rootMusic == null)
                rootMusic = FindAnyObjectByType<RootMusic>();

            sfxSource = CreateAudioSource(loop: false);
            windSource = CreateAudioSource(loop: true);
            bossSource = CreateAudioSource(loop: true);

            if (windLoopClip != null)
            {
                windSource.clip = windLoopClip;
                targetWindVolume = outdoorWindVolume;
                windSource.volume = outdoorWindVolume;
                windSource.Play();
            }
        }

        private void Update()
        {
            if (windSource != null && windSource.clip != null)
            {
                windSource.volume = Mathf.MoveTowards(
                    windSource.volume,
                    targetWindVolume,
                    Time.unscaledDeltaTime / Mathf.Max(0.05f, windFadeSeconds));
            }
        }

        private AudioSource CreateAudioSource(bool loop)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f; // 2D
            return src;
        }

        private void PlayOneShot(AudioClip clip, float volumeScale = 1f)
        {
            if (clip == null || sfxSource == null) return;
            sfxSource.PlayOneShot(clip, sfxVolume * volumeScale);
        }

        private AudioClip PickRandom(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0) return null;
            return clips[Random.Range(0, clips.Length)];
        }

        // ================================================================
        // MÔI TRƯỜNG (Wind_Loop)
        // ================================================================

        public void SetOutdoor(bool isOutdoor)
        {
            targetWindVolume = isOutdoor ? outdoorWindVolume : indoorWindVolume;
        }

        // ================================================================
        // NHẠC BOSS (FR-AUD-03)
        // ================================================================

        public void PlayBossMusic(BossTrack track)
        {
            AudioClip clip = track == BossTrack.IceGolem ? boss1Clip :
                             track == BossTrack.FinalShadow ? bossFinalClip : null;
            if (clip == null) return;

            if (rootMusic != null && !isBossPlaying)
            {
                savedRootMusicVolume = rootMusic.volume;
                rootMusic.volume = 0f;
            }

            isBossPlaying = true;
            if (bossFadeRoutine != null) StopCoroutine(bossFadeRoutine);

            bossSource.clip = clip;
            bossSource.volume = bossVolume;
            bossSource.Play();
        }

        /// <param name="restoreRootMusic">true nếu quay lại khám phá; false nếu sang ending sau boss cuối.</param>
        public void StopBossMusic(bool restoreRootMusic = true)
        {
            if (!isBossPlaying && !bossSource.isPlaying) return;

            if (bossFadeRoutine != null) StopCoroutine(bossFadeRoutine);
            bossFadeRoutine = StartCoroutine(FadeOutBossRoutine(restoreRootMusic));
        }

        private IEnumerator FadeOutBossRoutine(bool restoreRootMusic)
        {
            float startVol = bossSource.volume;
            float duration = Mathf.Max(0.05f, bossFadeSeconds);
            float t = 0f;

            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                bossSource.volume = Mathf.Lerp(startVol, 0f, t / duration);
                yield return null;
            }

            bossSource.Stop();
            bossSource.volume = 0f;
            isBossPlaying = false;

            if (restoreRootMusic && rootMusic != null)
                rootMusic.volume = savedRootMusicVolume;

            bossFadeRoutine = null;
        }

        // ================================================================
        // DI CHUYỂN
        // ================================================================

        public void PlayFootstepSnow(bool isGrounded)
        {
            if (!isGrounded) return;
            // Bỏ qua bước chân trùng thời điểm tiếp đất (0.12s)
            if (Time.time - lastLandTime < 0.12f) return;

            AudioClip clip = nextStepOdd ? PickRandom(snowOddClips) : PickRandom(snowEvenClips);
            nextStepOdd = !nextStepOdd;
            PlayOneShot(clip, 0.85f);
        }

        public void PlayLandSnow()
        {
            lastLandTime = Time.time;
            PlayOneShot(landSnowClip);
        }

        // ================================================================
        // RÌU & VA CHẠM
        // ================================================================

        public void PlayAxeSwing(int comboIndex)
        {
            PlayOneShot(comboIndex % 2 == 0 ? axeSwing01 : axeSwing02);
        }

        public void PlayAxeHeavy() => PlayOneShot(axeHeavy);
        public void PlayHit() => PlayOneShot(Random.value < 0.5f ? hit01 : hit02);
        public void PlayAxeHeavyHit() => PlayOneShot(axeHeavyHit);
        public void PlayAxeWood() => PlayOneShot(axeWood);

        // ================================================================
        // ĐÁ & NĂNG LỰC
        // ================================================================

        public void PlayGemPickup(string stoneId)
        {
            switch (stoneId)
            {
                case StoneId.Red: PlayOneShot(gemRed); break;
                case StoneId.Yellow: PlayOneShot(gemYellow); break;
                case StoneId.Green: PlayOneShot(gemGreen); break;
            }
        }

        public void PlayFireAxe() => PlayOneShot(fireAxe);
        public void PlayDash() => PlayOneShot(dash);
        public void PlaySeedPlatform() => PlayOneShot(seedPlatform);
        public void PlayIceBreak() => PlayOneShot(iceBreak);

        // ================================================================
        // BOSS SFX
        // ================================================================

        public void PlayBoss1IceSlam() => PlayOneShot(boss1IceSlam);
        public void PlayBossFinalShadowDash() => PlayOneShot(bossFinalShadowDash);
        
        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }
    }
}