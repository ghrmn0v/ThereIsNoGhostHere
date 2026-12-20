using UnityEngine;
using UnityEngine.UI;

namespace ThereIsNoGhostHere.Kam
{
    public sealed class BookReadingView : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private GameObject[] pages;
        [SerializeField] private Button previousButton;
        [SerializeField] private Button nextButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private Text pageIndicator;
        [SerializeField] private Text instructions;
        [SerializeField] private RuneEntry[] runes;
        [SerializeField] private Button[] runeButtons;
        [SerializeField] private Button[] taskButtons;
        [SerializeField] private Text points;
        [SerializeField] private GameObject challengePanel;
        [SerializeField] private Text challengeTitle;
        [SerializeField] private Text challengeSequence;
        [SerializeField] private Text challengeProgress;
        [SerializeField] private Button cancelButton;

        private KamPuzzleView puzzleView;
        private static readonly Color SelectedRune = new(.78f, .61f, .33f);
        private static readonly Color ActiveTask = new(.63f, .76f, .49f);
        private static readonly Color DefaultButton = new(.91f, .81f, .63f);
        private BookReadingSession reader;
        private KamTasks tasks;
        private int page;

        private void Awake()
        {
            previousButton.onClick.AddListener(PreviousPage);
            nextButton.onClick.AddListener(NextPage);
            closeButton.onClick.AddListener(Close);
            cancelButton.onClick.AddListener(Close);

            for (int i = 0; i < runeButtons.Length; i++)
            {
                RuneEntry rune = runes[i];
                Button button = runeButtons[i];
                button.GetComponentInChildren<Text>().text = rune.displayName;
                if (rune.sprite != null)
                    button.image.sprite = rune.sprite;
                button.onClick.AddListener(() => reader?.RequestRune(rune));
            }
            for (int i = 0; i < taskButtons.Length; i++)
            {
                KamTaskType task = (KamTaskType)i;
                taskButtons[i].onClick.AddListener(() => reader?.RequestVanTask(task));
            }
            puzzleView = challengePanel.AddComponent<KamPuzzleView>();
            puzzleView.Initialize(challengeSequence);

            Refresh();
        }

        internal void ApplyRunes(RuneSelection selection, int main, int item, int action)
        {
            if (main < 0)
            {
                selection.Reset();
                return;
            }

            SelectGlyph(selection, RuneCategory.Main, main);
            if (item >= 0) SelectGlyph(selection, RuneCategory.Item, item);
            if (action >= 0) SelectGlyph(selection, RuneCategory.Action, action);
        }

        private void SelectGlyph(RuneSelection selection, RuneCategory category, int glyph)
        {
            foreach (RuneEntry rune in runes)
            {
                if (rune.category == category && rune.id.EndsWith((glyph + 1).ToString(), System.StringComparison.Ordinal))
                {
                    selection.Select(runes, category, rune.id);
                    return;
                }
            }
        }

        private void OnDestroy() => SetSession(null);

        public void SetSession(BookReadingSession session)
        {
            if (reader != session)
            {
                if (reader != null)
                    reader.Runes.Changed -= Refresh;
                if (tasks != null)
                    tasks.Changed -= Refresh;

                reader = session;
                tasks = reader != null ? reader.Tasks : null;
                if (reader != null)
                    reader.Runes.Changed += Refresh;
                if (tasks != null)
                    tasks.Changed += Refresh;

                page = 0;
            }

            if (reader != null && reader.IsReading && reader.Attempt.Stage != KamAttemptStage.Closed)
                page = 2;

            Refresh();
        }

        private void PreviousPage() => SetPage(page - 1);
        private void NextPage() => SetPage(page + 1);

        private void SetPage(int target)
        {
            if (reader == null || target < 0 || target >= pages.Length)
                return;

            page = target;
            Refresh();
        }

        private void Refresh()
        {
            if (panel == null || challengePanel == null)
                return;

            bool challengeOpen = reader != null && reader.Attempt.Stage != KamAttemptStage.Closed;
            panel.SetActive(reader != null && reader.IsReading && !challengeOpen);
            challengePanel.SetActive(challengeOpen);
            if (challengeOpen)
                ShowChallenge(reader.Attempt);
            else
            {
                if (puzzleView != null) puzzleView.Hide();
                if (panel.activeSelf) ShowBook();
            }
        }

        internal void RefreshRuneResults() => Refresh();

        private void ShowBook()
        {
            for (int i = 0; i < pages.Length; i++)
                pages[i].SetActive(i == page);

            previousButton.interactable = page > 0;
            nextButton.interactable = page < pages.Length - 1;
            pageIndicator.text = $"{page + 1} / {pages.Length}";

            RuneSelection selection = reader.Runes;
            for (int i = 0; i < runeButtons.Length; i++)
            {
                RuneEntry rune = runes[i];
                Button button = runeButtons[i];
                button.interactable = rune.category == RuneCategory.Main ||
                    (rune.category == RuneCategory.Item && selection.Main != null) ||
                    (rune.category == RuneCategory.Action && selection.Item != null);
                bool selected = rune == selection.Main || rune == selection.Item || rune == selection.Action;
                button.image.color = !selected ? DefaultButton : reader.GetRuneResult(rune.category) switch
                {
                    1 => new Color(.42f, .79f, .48f),
                    2 => new Color(.86f, .37f, .35f),
                    _ => SelectedRune
                };
            }

            instructions.text = reader.GetRitualInstructions();

            points.text = $"Points: {tasks?.Points ?? 0}";
            for (int i = 0; i < taskButtons.Length; i++)
            {
                KamTaskType task = (KamTaskType)i;
                KamTaskState state = tasks != null ? tasks.GetState(task) : KamTaskState.Inactive;
                bool atBook = tasks != null && tasks.UsesLocation(task, KamTaskLocation.Book);
                Button button = taskButtons[i];
                button.interactable = state == KamTaskState.Active && atBook;
                button.image.color = state == KamTaskState.Active ? ActiveTask : DefaultButton;
                string location = atBook ? "" : " · Electrical panel";
                button.GetComponentInChildren<Text>().text = $"{KamTasks.DisplayName(task)} · {state}{location}";
            }
        }

        private void ShowChallenge(KamAttempt attempt)
        {
            challengeTitle.text = KamTasks.DisplayName(attempt.Task);
            challengeProgress.text = string.Empty;
            cancelButton.interactable = attempt.Stage != KamAttemptStage.Success;
            puzzleView.Show(reader, attempt);
        }

        private void Close() => reader?.RequestClose();
    }
}
