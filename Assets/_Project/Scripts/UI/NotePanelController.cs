using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Woodcutter.Data;
using Woodcutter.World;

namespace Woodcutter.UI
{
    public class NotePanelController : MonoBehaviour
    {
        public static NotePanelController Instance { get; private set; }
        public static bool IsShowing =>
            Instance != null && Instance.panelCanvas != null && Instance.panelCanvas.enabled;

        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI bodyText;
        [SerializeField] private TextMeshProUGUI pageText;
        [SerializeField] private Image mapSketch;
        [SerializeField] private Button prevButton;
        [SerializeField] private Button nextButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private NoteDataSO[] notes;

        private sealed class Page
        {
            public NoteDataSO note;
            public string body;
        }

        private readonly List<Page> pages = new List<Page>();
        private Canvas panelCanvas;
        private GraphicRaycaster panelRaycaster;
        private Sprite defaultSketch;
        private PauseMenuController pauseMenu;
        private bool openedPauseForNote;
        private int pageIndex;
        private InputActionMap readingInput;

        private void Awake()
        {
            Instance = this;
            panelCanvas = GetComponent<Canvas>();
            panelRaycaster = GetComponent<GraphicRaycaster>();
            defaultSketch = mapSketch != null ? mapSketch.sprite : null;

            if (panelCanvas != null)
            {
                panelCanvas.sortingOrder = 600;
                panelCanvas.enabled = false;
            }
            if (panelRaycaster != null) panelRaycaster.enabled = false;

            if (prevButton != null) prevButton.onClick.AddListener(PreviousPage);
            if (nextButton != null) nextButton.onClick.AddListener(NextPage);
            if (closeButton != null) closeButton.onClick.AddListener(Close);

            readingInput = new InputActionMap("ReadNote");
            var previous = readingInput.AddAction("Previous", InputActionType.Button);
            previous.AddBinding("<Keyboard>/a");
            previous.AddBinding("<Keyboard>/leftArrow");
            previous.AddBinding("<Gamepad>/dpad/left");
            previous.AddBinding("<Gamepad>/leftStick/left");
            previous.performed += _ => PreviousPage();

            var next = readingInput.AddAction("Next", InputActionType.Button);
            next.AddBinding("<Keyboard>/d");
            next.AddBinding("<Keyboard>/rightArrow");
            next.AddBinding("<Gamepad>/dpad/right");
            next.AddBinding("<Gamepad>/leftStick/right");
            next.performed += _ => NextPage();

            var cancel = readingInput.AddAction("Cancel", InputActionType.Button, "<Gamepad>/buttonEast");
            cancel.performed += _ => Close();
        }

        private void OnDestroy()
        {
            readingInput?.Dispose();
            if (Instance == this) Instance = null;
        }

        private void LateUpdate()
        {
            var events = EventSystem.current;
            if (panelCanvas != null && panelCanvas.enabled && events != null &&
                events.currentSelectedGameObject == null)
                SelectPageButton(events);
        }

        public void OpenNote(NoteDataSO selectedNote)
        {
            if (selectedNote == null) return;
            BuildPages();

            for (int i = 0; i < pages.Count; i++)
            {
                if (pages[i].note == selectedNote)
                {
                    OpenAt(i);
                    return;
                }
            }
        }

        public void OpenCollection()
        {
            BuildPages();
            if (pages.Count > 0) OpenAt(0);
        }

        private void BuildPages()
        {
            pages.Clear();
            var progress = GameProgress.Instance;
            if (progress == null || notes == null) return;

            foreach (var note in notes)
            {
                if (note == null || !progress.HasNote(note.noteId)) continue;

                string content = Localization.Get(note.bodyKey);
                string[] paragraphs = content.Split(
                    new[] { "\n\n" }, StringSplitOptions.None);

                foreach (string paragraph in paragraphs)
                {
                    if (!string.IsNullOrWhiteSpace(paragraph))
                        pages.Add(new Page { note = note, body = paragraph.Trim() });
                }
            }
        }

        private void OpenAt(int index)
        {
            if (panelCanvas == null || pages.Count == 0) return;

            if (!panelCanvas.enabled)
            {
                pauseMenu = FindAnyObjectByType<PauseMenuController>();
                if (pauseMenu == null)
                {
                    Debug.LogError("[NotePanel] Không tìm thấy PauseMenuController.");
                    return;
                }

                openedPauseForNote = !pauseMenu.IsOpen;
                if (openedPauseForNote) pauseMenu.Open();
                if (!pauseMenu.IsOpen) return;

                pauseMenu.SetNotesOverlay(true);
                panelCanvas.enabled = true;
                if (panelRaycaster != null) panelRaycaster.enabled = true;
                readingInput.Enable();
            }

            pageIndex = Mathf.Clamp(index, 0, pages.Count - 1);
            ShowPage();
        }

        private void ShowPage()
        {
            Page page = pages[pageIndex];
            titleText.text = Localization.Get(page.note.titleKey);
            bodyText.text = page.body;
            pageText.text = $"{pageIndex + 1}/{pages.Count}";

            if (mapSketch != null)
                mapSketch.sprite = page.note.mapSketch != null
                    ? page.note.mapSketch : defaultSketch;

            prevButton.interactable = pageIndex > 0;
            nextButton.interactable = pageIndex < pages.Count - 1;

            if (EventSystem.current != null)
                SelectPageButton(EventSystem.current);
        }

        private void SelectPageButton(EventSystem events)
        {
            var selected = nextButton.interactable ? nextButton
                : prevButton.interactable ? prevButton : closeButton;
            events.SetSelectedGameObject(selected != null ? selected.gameObject : null);
        }

        private void PreviousPage()
        {
            if (pageIndex > 0) OpenAt(pageIndex - 1);
        }

        private void NextPage()
        {
            if (pageIndex < pages.Count - 1) OpenAt(pageIndex + 1);
        }

        public void Close()
        {
            if (!IsShowing) return;

            bool resumeGame = openedPauseForNote;
            Hide();
            if (pauseMenu == null) return;
            if (resumeGame) pauseMenu.Close();
            else pauseMenu.SetNotesOverlay(false);
        }

        internal void Hide()
        {
            if (panelCanvas == null || !panelCanvas.enabled) return;
            readingInput.Disable();
            panelCanvas.enabled = false;
            if (panelRaycaster != null) panelRaycaster.enabled = false;
            openedPauseForNote = false;
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }
    }
}
