using ThereIsNoGhostHere.Items;
using UnityEngine;

namespace ThereIsNoGhostHere.Rituals
{
    public enum RitualAction { CrossSacredFire, SpreadSacredMilk }

    [CreateAssetMenu(menuName = "There Is No Ghost Here/Rituals/Ritual Definition")]
    public sealed class RitualDefinition : ScriptableObject
    {
        [SerializeField] private string ritualId;
        [SerializeField] private RitualMainRune mainRune;
        [SerializeField] private ItemData requiredItem;
        [SerializeField, Min(1)] private int requiredCount = 1;
        [SerializeField, TextArea(2, 6)] private string itemInstruction;
        [SerializeField] private RitualAction action;
        [SerializeField, TextArea(2, 6)] private string actionInstruction;

        public string RitualId => ritualId;
        public RitualMainRune MainRune => mainRune;
        public ItemData RequiredItem => requiredItem;
        public int RequiredCount => requiredCount;
        public string ItemInstruction => itemInstruction;
        public RitualAction Action => action;
        public string ActionInstruction => actionInstruction;
    }
}
