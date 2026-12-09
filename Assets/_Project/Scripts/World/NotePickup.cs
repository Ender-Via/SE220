using UnityEngine;
using Woodcutter.Data;
using Woodcutter.Player;

namespace Woodcutter.World
{
    [RequireComponent(typeof(Collider2D))]
    public class NotePickup : MonoBehaviour
    {
        [SerializeField] private NoteDataSO note;

        private PlayerInputBroker playerInput;

        private void Reset()
        {
            GetComponent<Collider2D>().isTrigger = true;
        }

        private void Start()
        {
            var progress = GameProgress.Instance;
            if (note != null && progress != null && progress.HasNote(note.noteId))
                gameObject.SetActive(false);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            var manager = RoomManager.Instance;
            if (manager == null || !manager.IsPlayer(other) || other.attachedRigidbody == null)
                return;

            UnbindInput();
            playerInput = other.attachedRigidbody.GetComponent<PlayerInputBroker>();
            if (playerInput != null)
                playerInput.OnInteractPressed += PickUp;
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (other.attachedRigidbody != null &&
                other.attachedRigidbody.GetComponent<PlayerInputBroker>() == playerInput)
                UnbindInput();
        }

        private void OnDisable()
        {
            UnbindInput();
        }

        private void UnbindInput()
        {
            if (playerInput != null)
                playerInput.OnInteractPressed -= PickUp;
            playerInput = null;
        }

        private void PickUp()
        {
            var progress = GameProgress.Instance;
            if (note == null || progress == null)
                return;

            if (progress.AddNote(note.noteId))
            {
                progress.SaveGame();
                Woodcutter.UI.NotePanelController.Instance?.OpenNote(note);
                gameObject.SetActive(false);
            }
        }
    }
}