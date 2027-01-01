using UnityEngine;
using Woodcutter.World;

namespace Woodcutter.Audio
{
    /// <summary>
    /// Kết nối GameProgress với RootMusic (FR-AUD-01) và phát âm nhận đá (FR-AUD-02).
    /// </summary>
    public class RootMusicBridge : MonoBehaviour
    {
        [SerializeField] private RootMusic rootMusic;

        private void Awake()
        {
            if (rootMusic == null)
                rootMusic = GetComponent<RootMusic>() ?? FindAnyObjectByType<RootMusic>();
        }

        private void Start()
        {
            if (GameProgress.Instance == null) return;

            SyncStoneCount();
            GameProgress.Instance.OnStoneAdded += HandleStoneAdded;
            GameProgress.Instance.OnProgressChanged += SyncStoneCount;
        }

        private void OnDestroy()
        {
            if (GameProgress.Instance == null) return;

            GameProgress.Instance.OnStoneAdded -= HandleStoneAdded;
            GameProgress.Instance.OnProgressChanged -= SyncStoneCount;
        }

        private void HandleStoneAdded(string stoneId)
        {
            SyncStoneCount();
            GameAudioManager.Instance?.PlayGemPickup(stoneId);
        }

        private void SyncStoneCount()
        {
            if (rootMusic == null || GameProgress.Instance?.Data?.stones == null) return;
            rootMusic.SetStones(GameProgress.Instance.Data.stones.Count);
        }
    }
}