using UnityEngine;
using UnityEngine.SceneManagement;
namespace Woodcutter.Abilities.GreenStone
{
    /// <summary>
    /// Ô đất đánh dấu cho phép gieo hạt Đá Xanh (FR-ABL-03).
    /// Khóa không cho gieo tiếp trên cùng ô khi bệ đang mọc hoặc đang tồn tại.
    /// </summary>
    public class SeedPlantSpot : MonoBehaviour
    {
        [Header("Vùng đứng gieo hạt")]
        [SerializeField] private Vector2 interactionSize = new Vector2(1.5f, 1.5f);
        [SerializeField] private Vector2 interactionOffset = Vector2.zero;

        [Header("Bệ cây mọc")]
        [SerializeField] private GrownSeedPlatform platformPrefab;
        [SerializeField] private Transform spawnPoint;

        [Header("Visual đánh dấu ô (tùy chọn)")]
        [SerializeField] private GameObject availableIndicator;

        private GrownSeedPlatform activePlatform;

        /// <summary>Ô hiện đã có bệ đang mọc hoặc đang tồn tại hay chưa.</summary>
        public bool IsOccupied => activePlatform != null;

        private void OnEnable()
        {
            RefreshIndicator();
        }

        /// <summary>Kiểm tra vị trí người chơi có nằm trong phạm vi ô đánh dấu không.</summary>
        public bool ContainsPoint(Vector2 worldPoint)
        {
            Vector2 center = (Vector2)transform.position + interactionOffset;
            Vector2 halfExtents = interactionSize * 0.5f;

            return Mathf.Abs(worldPoint.x - center.x) <= halfExtents.x &&
                   Mathf.Abs(worldPoint.y - center.y) <= halfExtents.y;
        }

        /// <summary>
        /// Thử gieo hạt và mọc bệ tại ô này. Trả về true nếu gieo thành công.
        /// </summary>
        public bool TryPlant(float platformHeight, float growDuration)
        {
            if (IsOccupied || platformPrefab == null)
                return false;

            Vector3 spawnPos = spawnPoint != null ? spawnPoint.position : transform.position;
            Quaternion spawnRot = spawnPoint != null ? spawnPoint.rotation : Quaternion.identity;

            GrownSeedPlatform platform = Instantiate(platformPrefab, spawnPos, spawnRot);
            SceneManager.MoveGameObjectToScene(platform.gameObject, gameObject.scene);
            activePlatform = platform;
            RefreshIndicator();

            platform.BeginGrow(platformHeight, growDuration, HandlePlatformDestroyed);
            return true;
        }

        private void HandlePlatformDestroyed()
        {
            activePlatform = null;
            RefreshIndicator();
        }

        private void RefreshIndicator()
        {
            if (availableIndicator != null)
                availableIndicator.SetActive(!IsOccupied);
        }

        private void OnDrawGizmos()
        {
            Vector2 center = (Vector2)transform.position + interactionOffset;
            Gizmos.color = IsOccupied
                ? new Color(0.2f, 0.85f, 0.45f, 0.25f)
                : new Color(0.1f, 0.9f, 0.55f, 0.45f);
            Gizmos.DrawCube(center, interactionSize);

            Gizmos.color = new Color(0.1f, 0.9f, 0.55f, 0.9f);
            Gizmos.DrawWireCube(center, interactionSize);
        }
    }
}