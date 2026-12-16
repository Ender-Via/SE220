using System;
using UnityEngine;
using Woodcutter.Player;

namespace Woodcutter.World
{
    /// <summary>
    /// Điểm bấm Tương tác trong cảnh kết (phiến đá, gốc cây cội nguồn). <see cref="EndingSequence"/> bật/tắt
    /// và nghe sự kiện <see cref="Interacted"/>. Cùng cách bắt phím với <see cref="Checkpoint"/>.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class EndingInteractPoint : MonoBehaviour
    {
        [Tooltip("Biểu tượng gợi ý bấm Tương tác, hiện khi đứng trong vùng và điểm đang mở (không dùng chữ, NFR-12).")]
        [SerializeField] private GameObject promptIcon;

        private PlayerInputBroker inputInside;
        private PlayerHealth playerInside;
        private bool available;

        /// <summary>Bắn ra khi người chơi bấm Tương tác trong vùng lúc điểm đang mở.</summary>
        public event Action Interacted;

        public bool Available
        {
            get => available;
            set
            {
                available = value;
                RefreshPrompt();
            }
        }

        private void Reset()
        {
            GetComponent<Collider2D>().isTrigger = true;
        }

        private void Start()
        {
            RefreshPrompt();
        }

        private void OnDisable()
        {
            UnbindInput();
            playerInside = null;
            RefreshPrompt();
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            RoomManager manager = RoomManager.Instance;
            if (manager == null || !manager.IsPlayer(other) || other.attachedRigidbody == null)
                return;

            UnbindInput();
            playerInside = other.attachedRigidbody.GetComponent<PlayerHealth>();
            inputInside = other.attachedRigidbody.GetComponent<PlayerInputBroker>();
            if (inputInside != null) inputInside.OnInteractPressed += HandleInteract;
            RefreshPrompt();
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (other.attachedRigidbody == null || playerInside == null ||
                other.attachedRigidbody.gameObject != playerInside.gameObject)
                return;

            UnbindInput();
            playerInside = null;
            RefreshPrompt();
        }

        private void HandleInteract()
        {
            if (!available || playerInside == null || playerInside.IsDead) return;
            Interacted?.Invoke();
        }

        private void RefreshPrompt()
        {
            if (promptIcon != null)
                promptIcon.SetActive(available && playerInside != null);
        }

        private void UnbindInput()
        {
            if (inputInside != null) inputInside.OnInteractPressed -= HandleInteract;
            inputInside = null;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.85f, 0.3f, 0.8f);
            Gizmos.DrawWireCube(transform.position, new Vector3(2f, 2f, 0f));
        }
    }
}
