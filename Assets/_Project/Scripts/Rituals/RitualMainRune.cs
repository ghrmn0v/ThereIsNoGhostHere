using UnityEngine;

namespace ThereIsNoGhostHere.Rituals
{
    [CreateAssetMenu(menuName = "There Is No Ghost Here/Rituals/Main Rune")]
    public sealed class RitualMainRune : ScriptableObject
    {
        [SerializeField] private string runeId;
        [SerializeField] private string displayName;
        [SerializeField, TextArea(2, 6)] private string instruction;
        [SerializeField] private Sprite glyph;

        public string RuneId => runeId;
        public string DisplayName => displayName;
        public string Instruction => instruction;
        public Sprite Glyph => glyph;
    }
}
