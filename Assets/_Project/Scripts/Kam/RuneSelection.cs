using System;
using UnityEngine;

namespace ThereIsNoGhostHere.Kam
{
    public enum RuneCategory { Main, Item, Action }

    [Serializable]
    public sealed class RuneEntry
    {
        public string id;
        public RuneCategory category;
        public string displayName;
        public Sprite sprite;
    }

    public sealed class RuneSelection
    {
        public RuneEntry Main { get; private set; }
        public RuneEntry Item { get; private set; }
        public RuneEntry Action { get; private set; }
        public bool IsComplete => Main != null && Item != null && Action != null;
        public event System.Action Changed;

        public bool Select(RuneEntry[] catalog, RuneCategory category, string id)
        {
            if (string.IsNullOrWhiteSpace(id) ||
                (category == RuneCategory.Item && Main == null) ||
                (category == RuneCategory.Action && Item == null))
                return false;

            RuneEntry entry = Array.Find(catalog, rune => rune != null && rune.category == category && rune.id == id);
            if (entry == null)
                return false;

            switch (category)
            {
                case RuneCategory.Main:
                    if (Main?.id == id) return true;
                    Main = entry;
                    Item = null;
                    Action = null;
                    break;
                case RuneCategory.Item:
                    if (Item?.id == id) return true;
                    Item = entry;
                    Action = null;
                    break;
                case RuneCategory.Action:
                    if (Action?.id == id) return true;
                    Action = entry;
                    break;
                default:
                    return false;
            }

            Changed?.Invoke();
            return true;
        }

        public void Reset()
        {
            Main = Item = Action = null;
            Changed?.Invoke();
        }
    }
}
