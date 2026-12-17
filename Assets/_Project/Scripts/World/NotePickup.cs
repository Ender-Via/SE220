using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Woodcutter.Data;
using Woodcutter.Player;
using Woodcutter.UI;

namespace Woodcutter.World
{
    [RequireComponent(typeof(Collider2D))]
    public class NotePickup : MonoBehaviour
    {
        private const string PromptKey = "note.pickup.prompt";
        private const float BobHeight = 0.1f;
        private const float BobSpeed = 4.5f;
        private const float PromptHeight = 0.85f;

        [SerializeField] private NoteDataSO note;
        [SerializeField] private SpriteRenderer visual;
        [SerializeField] private TextAsset defaultLanguageFile;

        private readonly HashSet<Collider2D> nearbyPlayerColliders = new();
        private PlayerInputBroker playerInput;
        private TextMeshPro prompt;
        private Vector3 visualRestPosition;
        private float bobTime;

        private void Reset()
        {
            GetComponent<Collider2D>().isTrigger = true;
            visual = GetComponentInChildren<SpriteRenderer>();
        }

        private void Awake()
        {
            if (visual != null)
                visualRestPosition = visual.transform.localPosition;
        }

        private void Start()
        {
            var progress = GameProgress.Instance;
            if (note != null && progress != null && progress.HasNote(note.noteId))
                gameObject.SetActive(false);
        }

        private void Update()
        {
            if (visual == null) return;

            bobTime += Time.deltaTime;
            float offset = Mathf.Sin(bobTime * BobSpeed) * BobHeight;
            visual.transform.localPosition = visualRestPosition + Vector3.up * offset;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            var manager = RoomManager.Instance;
            if (note == null || manager == null || !manager.IsPlayer(other))
                return;

            var broker = other.attachedRigidbody.GetComponent<PlayerInputBroker>();
            if (broker == null || !nearbyPlayerColliders.Add(other) || playerInput != null)
                return;

            playerInput = broker;
            playerInput.OnInteractPressed += PickUp;
            if (!Localization.IsLoaded && defaultLanguageFile != null)
                Localization.Load(defaultLanguageFile);

            Localization.OnLanguageChanged += UpdatePromptText;
            ShowPrompt();
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (nearbyPlayerColliders.Remove(other) && nearbyPlayerColliders.Count == 0)
                StopInteraction();
        }

        private void OnDisable()
        {
            nearbyPlayerColliders.Clear();
            StopInteraction();
        }

        private void ShowPrompt()
        {
            if (prompt == null)
            {
                var label = new GameObject("PickupPrompt", typeof(TextMeshPro));
                label.transform.SetParent(transform, false);
                label.transform.localPosition = Vector3.up * PromptHeight;

                prompt = label.GetComponent<TextMeshPro>();
                prompt.alignment = TextAlignmentOptions.Center;
                prompt.fontSize = 3f;
                prompt.textWrappingMode = TextWrappingModes.NoWrap;
                prompt.outlineColor = new Color32(24, 21, 16, 255);
                prompt.outlineWidth = 0.18f;

                if (visual != null)
                {
                    var renderer = label.GetComponent<MeshRenderer>();
                    renderer.sortingLayerID = visual.sortingLayerID;
                    renderer.sortingOrder = visual.sortingOrder + 1;
                }
            }

            UpdatePromptText();
            prompt.gameObject.SetActive(true);
        }

        private void UpdatePromptText()
        {
            if (prompt != null)
                prompt.text = Localization.Get(PromptKey);
        }

        private void StopInteraction()
        {
            if (playerInput != null)
                playerInput.OnInteractPressed -= PickUp;

            playerInput = null;
            Localization.OnLanguageChanged -= UpdatePromptText;
            if (prompt != null)
                prompt.gameObject.SetActive(false);
        }

        private void PickUp()
        {
            var progress = GameProgress.Instance;
            if (note == null || progress == null)
                return;

            if (progress.AddNote(note.noteId))
            {
                progress.SaveGame();
                NotePanelController.Instance?.OpenNote(note);
                gameObject.SetActive(false);
            }
        }
    }
}
