using UnityEngine;

namespace Woodcutter.Audio
{
    public sealed class RootMusic : MonoBehaviour
    {
        public AudioClip red, yellow, green;
        [Range(0, 3)] public int stones;
        [Range(0, 1)] public float volume = 0.65f;
        [Min(.05f)] public float fadeSeconds = 2;
        readonly AudioSource[] sources = new AudioSource[3];
        readonly float[] levels = new float[3];
        public void SetStones(int count) => stones = Mathf.Clamp(count, 0, 3);
        void Awake()
        {
            var clips = new[] { red, yellow, green };
            for (int i = 0; i < 3; i++)
            {
                if (!clips[i] || clips[i].samples != red.samples || clips[i].frequency != red.frequency)
                {
                    Debug.LogError("RootMusic requires three matching clips.", this);
                    enabled = false;
                    return;
                }
                var a = sources[i] = gameObject.AddComponent<AudioSource>();
                a.playOnAwake = false;
                a.loop = true;
                a.spatialBlend = 0;
                a.clip = clips[i];
                a.volume = 0;
            }
        }
        void OnEnable()
        {
            double start = AudioSettings.dspTime + 0.3;
            foreach (var a in sources) a.PlayScheduled(start);
        }
        void Update()
        {
            for (int i = 0; i < 3; i++)
            {
                levels[i] = Mathf.MoveTowards(levels[i], i < stones ? 1f : 0f, Time.unscaledDeltaTime / Mathf.Max(.05f, fadeSeconds));
                sources[i].volume = volume * Mathf.SmoothStep(0, 1, levels[i]);
            }
        }
        void OnDisable()
        {
            foreach (var a in sources) if (a) a.Stop();
        }
    }
}