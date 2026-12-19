using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using Woodcutter.Player;
using Woodcutter.UI;

namespace Woodcutter.World
{
    public sealed class IntroControlHint : MonoBehaviour
    {
        [SerializeField] private Transform anchor;
        [SerializeField] private Vector2 approachOffset;
        [SerializeField] private string textKey;
        [SerializeField] private TextAsset defaultLanguageFile;
        [SerializeField, Min(0)] private float radius = 5.5f;

        [SerializeField] private string dismissOnRoom = "R1-02";

        private static readonly HashSet<string> visitedRooms = new();
        private PlayerInputBroker player;
        private TextMeshPro label;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void BeginPlay()
        {
            visitedRooms.Clear();
            SceneManager.activeSceneChanged -= TrackRoom;
            SceneManager.activeSceneChanged += TrackRoom;
        }

        private static void TrackRoom(Scene previous, Scene current)
        {
            if (Room.FindInScene(current) != null)
                visitedRooms.Add(current.name);
        }

        private void Start()
        {
            var progress = GameProgress.Instance;
            if (!anchor || visitedRooms.Contains(dismissOnRoom) ||
                (progress != null && progress.Data.HasCheckpoint))
            {
                enabled = false;
                return;
            }

            var hint = new GameObject(textKey, typeof(TextMeshPro));
            hint.transform.SetParent(transform, false);
            hint.transform.position = ApproachPosition + Vector3.up * 2.3f;
            label = hint.GetComponent<TextMeshPro>();
            label.alignment = TextAlignmentOptions.Center;
            label.fontSize = 7f;
            label.fontStyle = FontStyles.Bold;
            label.richText = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.rectTransform.sizeDelta = new Vector2(8f, 2f);
            label.outlineColor = new Color32(26, 22, 20, 255);
            label.outlineWidth = 0.22f;
            label.sortingOrder = 50;
            if (!Localization.IsLoaded) Localization.Load(defaultLanguageFile);
            Localization.OnLanguageChanged += RefreshText;
            RefreshText();
            hint.SetActive(false);
        }

        private Vector3 ApproachPosition => anchor.TransformPoint(approachOffset);

        private void RefreshText() => label.text = Localization.Get(textKey);

        private void LateUpdate()
        {
            if (!player) player = FindAnyObjectByType<PlayerInputBroker>();
            bool visible = player &&
                ((Vector2)(player.transform.position - ApproachPosition)).sqrMagnitude <= radius * radius;
            if (label.gameObject.activeSelf != visible) label.gameObject.SetActive(visible);
        }

        private void OnDestroy() => Localization.OnLanguageChanged -= RefreshText;
    }
}
