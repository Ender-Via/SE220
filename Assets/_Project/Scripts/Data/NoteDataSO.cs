using UnityEngine;

namespace Woodcutter.Data
{
    [CreateAssetMenu(fileName = "Note", menuName = "Woodcutter/Notes/Note")]
    public class NoteDataSO : ScriptableObject
    {
        [Min(1)] public int noteId;
        public string titleKey;
        public string bodyKey;
        public Sprite mapSketch;
    }
}