using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ThereIsNoGhostHere.Kam
{
    public sealed class KamPuzzleView : MonoBehaviour
    {
        private static readonly Color Ink = new(.21f, .13f, .08f);
        private static readonly Color[] WireColors =
        {
            new(.77f,.19f,.25f), new(.13f,.42f,.72f), new(.24f,.55f,.21f),
            new(.71f,.41f,.08f), new(.51f,.25f,.65f), new(.09f,.57f,.55f)
        };
        private BookReadingSession reader;
        private KamAttempt attempt;
        private KamPuzzleTier tier;
        private Transform root;
        private Text status;
        private Font font;
        private Button[] sideA, sideB;
        private Image[] wires, indicators, zones, targetWave, currentWave;
        private RectTransform[] needles;
        private Text[] dialValues;
        private int selected = -1;
        private int frequency, phase;
        private double nextDialSend;
        private bool pendingDial;

        public void Initialize(Text statusLabel)
        {
            status = statusLabel;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        public void Show(BookReadingSession session, KamAttempt snapshot)
        {
            reader = session;
            bool rebuild = root == null || snapshot.Id != attempt.Id || snapshot.Task != attempt.Task;
            attempt = snapshot;
            tier = reader.Tasks.GetTier(attempt.Tier);
            if (rebuild)
            {
                if (root != null)
                {
                    root.gameObject.SetActive(false);
                    Destroy(root.gameObject);
                }

                root = Rect("PuzzleControls", transform, Vector2.zero, Vector2.zero);
                selected = -1;
                frequency = attempt.CurrentA;
                phase = attempt.CurrentB;
                pendingDial = false;
                Build();
            }
            Refresh();
        }

        public void Hide()
        {
            reader = null;
            if (root == null)
                return;

            root.gameObject.SetActive(false);
            Destroy(root.gameObject);
            root = null;
        }

        private void Build()
        {
            switch (attempt.Task)
            {
                case KamTaskType.RestoreLights: BuildWires(); break;
                case KamTaskType.UnlockDoor: BuildDoor(); break;
                case KamTaskType.RemoveRadioStatic: BuildRadio(); break;
            }
        }

        private void BuildWires()
        {
            sideA = new Button[attempt.Length];
            sideB = new Button[attempt.Length];
            wires = new Image[attempt.Length * 3];
            Label("A", new Vector2(-225, 70), new Vector2(45, 22), 16);
            Label("B", new Vector2(225, 70), new Vector2(45, 22), 16);
            for (int i = 0; i < attempt.Length; i++)
            {
                int row = i;
                float y = 49f - i * 23f;
                Color color = WireColors[KamPuzzleRules.WireColor(attempt, i)];
                sideA[i] = ButtonAt((i + 1).ToString(), new Vector2(-225, y), color, () => selected = row);
                sideB[i] = ButtonAt((i + 1).ToString(), new Vector2(225, y), color, () =>
                {
                    if (selected < 0)
                        return;
                    reader.SubmitPuzzleInput(attempt.Id, 0, selected, row);
                    selected = -1;
                });
                float offset = tier.wireObstacles ? (i % 2 == 0 ? 8 : -8) : 0;
                Vector2 left = new(-207, y), bend1 = new(-105, y + offset);
                Vector2 bend2 = new(105, y + offset), right = new(207, y);
                wires[i * 3] = Segment(left, bend1, 3, color);
                wires[i * 3 + 1] = Segment(bend1, bend2, 3, color);
                wires[i * 3 + 2] = Segment(bend2, right, 3, color);
                if (tier.wireObstacles)
                    InkRect("Insulator", new Vector2(0, y - offset * .55f), new Vector2(50, 7), new Color(.3f,.27f,.23f));
            }
        }

        private void BuildDoor()
        {
            indicators = new Image[attempt.Length];
            zones = new Image[attempt.Length];
            for (int i = 0; i < attempt.Length; i++)
            {
                float y = 40f - i * 45f;
                InkRect("Lane", new Vector2(22, y), new Vector2(370, 17), new Color(.52f,.47f,.38f));
                zones[i] = InkRect("Target", new Vector2(-163 + KamPuzzleRules.DoorTarget(attempt, i) * 370, y),
                    new Vector2(tier.doorHalfZone * 740, 17), new Color(.33f,.68f,.36f));
                indicators[i] = InkRect("Indicator", new Vector2(-163, y), new Vector2(7, 24), new Color(.22f,.37f,.78f));
                Label(reader.GetComponent<ThereIsNoGhostHere.Input.PlayerInputReader>().Hint(
                    KamPuzzleRules.DoorKey(attempt, i) == 0 ? "DoorPrimary" : "DoorSecondary"),
                    new Vector2(-218,y), new Vector2(84,25), 14);
            }
        }

        private void BuildRadio()
        {
            targetWave = WaveLines(new Color(.22f,.48f,.72f));
            currentWave = WaveLines(new Color(.76f,.34f,.12f));
            Label("Target  /  Signal", new Vector2(0, 73), new Vector2(300, 20), 15);
            needles = new RectTransform[2];
            dialValues = new Text[2];
            BuildDial(0, new Vector2(-92, -56), "Frequency");
            BuildDial(1, new Vector2(92, -56), "Phase");
        }

        private void BuildDial(int index, Vector2 pos, string caption)
        {
            Image dial = InkRect(caption + "Dial", pos, new Vector2(52,52), new Color(.56f,.45f,.29f));
            dial.raycastTarget = index == 0 || tier.radioPhase;
            needles[index] = Rect("Needle", dial.transform, new Vector2(4,22), Vector2.zero);
            needles[index].pivot = new Vector2(.5f,0);
            needles[index].gameObject.AddComponent<Image>().color = Color.white;
            needles[index].GetComponent<Image>().raycastTarget = false;
            dialValues[index] = Label(caption, pos + Vector2.down * 37, new Vector2(160,20), 15);
            if (!dial.raycastTarget)
                return;

            var trigger = dial.gameObject.AddComponent<EventTrigger>();
            var down = new EventTrigger.Entry{eventID=EventTriggerType.PointerDown};
            var drag = new EventTrigger.Entry{eventID=EventTriggerType.Drag};
            down.callback.AddListener(data => AdjustDial(index, dial.rectTransform, (PointerEventData)data));
            drag.callback.AddListener(data => AdjustDial(index, dial.rectTransform, (PointerEventData)data));
            trigger.triggers.Add(down);
            trigger.triggers.Add(drag);
        }

        private void AdjustDial(int index, RectTransform dial, PointerEventData data)
        {
            if (reader == null || attempt.Stage != KamAttemptStage.Playing)
                return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(dial, data.position, data.pressEventCamera, out Vector2 point) ||
                point.sqrMagnitude < 4)
                return;

            float angle = Mathf.Atan2(point.x, point.y) * Mathf.Rad2Deg;
            int value = Mathf.RoundToInt(Mathf.InverseLerp(-135, 135, angle) * 100);
            if (index == 0) frequency = value;
            else phase = value;
            pendingDial = true;
        }

        private void Update()
        {
            if (reader == null || !reader.IsSpawned)
                return;

            if (attempt.Stage == KamAttemptStage.Playing && attempt.Task == KamTaskType.UnlockDoor)
            {
                var key = reader.GetComponent<ThereIsNoGhostHere.Input.PlayerInputReader>().RuntimeControls;
                if (key != null)
                {
                    if (key["DoorPrimary"].WasPressedThisFrame()) reader.SubmitPuzzleInput(attempt.Id, 0, 0, 0);
                    if (key["DoorSecondary"].WasPressedThisFrame()) reader.SubmitPuzzleInput(attempt.Id, 0, 1, 0);
                    if (key["DoorPrimary"].WasReleasedThisFrame()) reader.SubmitPuzzleInput(attempt.Id, 1, 0, 0);
                    if (key["DoorSecondary"].WasReleasedThisFrame()) reader.SubmitPuzzleInput(attempt.Id, 1, 1, 0);
                }
            }
            else if (pendingDial && attempt.Stage == KamAttemptStage.Playing && reader.PuzzleTime >= nextDialSend)
            {
                pendingDial = false;
                nextDialSend = reader.PuzzleTime + .12;
                reader.SubmitPuzzleInput(attempt.Id, 0, frequency, phase);
            }

            Refresh();
        }

        private void Refresh()
        {
            if (attempt.Stage == KamAttemptStage.Success)
            {
                status.text = "Task completed";
                root.gameObject.SetActive(false);
                return;
            }

            double now = reader.PuzzleTime;
            string prefix = $"Tier {attempt.Tier + 1} · ";
            if (attempt.Retrying && attempt.Progress == 0 && now - attempt.Started < 1.5)
                prefix += "Retry · ";

            switch (attempt.Task)
            {
                case KamTaskType.RestoreLights:
                    bool window = KamPuzzleRules.WireWindowOpen(attempt, tier, now);
                    string timer = tier.wireTimeLimit > 0
                        ? $" · {Mathf.Max(0, Mathf.CeilToInt(tier.wireTimeLimit - (float)(now - attempt.Started)))} s" : "";
                    status.text = prefix + (!window ? "Wait for power" : tier.orderedWires
                        ? $"Connect pair {KamPuzzleRules.OrderedWire(attempt) + 1}" : "Connect matching endpoints") + timer;
                    for (int i = 0; i < sideA.Length; i++)
                    {
                        bool connected = (attempt.Mask & (1 << i)) != 0;
                        sideA[i].interactable = window && !connected;
                        sideB[i].interactable = window && selected >= 0 && !connected;
                        sideA[i].image.color = i == selected ? Color.white : WireColors[KamPuzzleRules.WireColor(attempt, i)];
                        for (int j = 0; j < 3; j++) wires[i * 3 + j].enabled = connected;
                    }
                    break;
                case KamTaskType.UnlockDoor:
                    status.text = prefix + (tier.doorHold
                        ? (attempt.Held ? "Release in the green zone" : "Press and hold in the green zone") : "Press the lane key in green");
                    for (int i = 0; i < indicators.Length; i++)
                    {
                        indicators[i].rectTransform.anchoredPosition = new Vector2(
                            -163 + KamPuzzleRules.DoorPosition(attempt, tier, i, now) * 370, 40 - i * 45);
                        indicators[i].enabled = i >= attempt.Progress;
                        zones[i].color = i == attempt.Progress ? new Color(.33f,.68f,.36f) : new Color(.48f,.51f,.36f);
                    }
                    break;
                case KamTaskType.RemoveRadioStatic:
                    float error = Mathf.Max(Mathf.Abs(attempt.TargetA-frequency),
                        tier.radioPhase ? Mathf.Abs(attempt.TargetB-phase) : 0);
                    float quality = Mathf.Clamp01(1 - error / 100f);
                    string hold = attempt.HoldStarted > 0
                        ? $" · Hold {Mathf.Clamp01((float)(now-attempt.HoldStarted)/tier.radioHold):P0}" : "";
                    status.text = prefix + $"Signal {quality:P0}" + hold;
                    DrawWave(targetWave, attempt.TargetA, tier.radioPhase ? attempt.TargetB : 0);
                    DrawWave(currentWave, frequency, tier.radioPhase ? phase : 0);
                    needles[0].localRotation = Quaternion.Euler(0,0,135-frequency*2.7f);
                    needles[1].localRotation = Quaternion.Euler(0,0,135-phase*2.7f);
                    dialValues[0].text = $"Frequency {frequency}";
                    dialValues[1].text = tier.radioPhase ? $"Phase {phase}" : "Phase locked";
                    break;
            }
        }

        private Image[] WaveLines(Color color)
        {
            var result = new Image[48];
            for (int i = 0; i < result.Length; i++) result[i] = InkRect("WaveSegment", Vector2.zero, Vector2.one, color);
            return result;
        }

        private void DrawWave(Image[] line, int f, int phaseValue)
        {
            for (int i = 0; i < line.Length; i++)
            {
                float a = (float)i / line.Length, b = (float)(i+1) / line.Length;
                SetSegment(line[i].rectTransform,
                    new Vector2(a*430-215, 25+KamPuzzleRules.Wave(a,f,phaseValue,tier.harmonics)*23),
                    new Vector2(b*430-215, 25+KamPuzzleRules.Wave(b,f,phaseValue,tier.harmonics)*23), 2);
            }
        }

        private Image Segment(Vector2 from, Vector2 to, float width, Color color)
        {
            Image line = InkRect("Wire", Vector2.zero, Vector2.one, color);
            SetSegment(line.rectTransform, from, to, width);
            return line;
        }

        private static void SetSegment(RectTransform line, Vector2 from, Vector2 to, float width)
        {
            Vector2 offset = to-from;
            line.anchoredPosition = (to+from)*.5f;
            line.sizeDelta = new Vector2(offset.magnitude+1,width);
            line.localRotation = Quaternion.Euler(0,0,Mathf.Atan2(offset.y,offset.x)*Mathf.Rad2Deg);
        }

        private Button ButtonAt(string caption, Vector2 pos, Color color, UnityEngine.Events.UnityAction action)
        {
            Image image = InkRect("Endpoint",pos,new Vector2(32,20),color);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            Text label = MakeLabel(image.transform,caption,Vector2.zero,new Vector2(32,20),14);
            label.color = Color.white;
            button.onClick.AddListener(action);
            return button;
        }

        private Text Label(string caption, Vector2 pos, Vector2 size, int height) => MakeLabel(root,caption,pos,size,height);

        private Text MakeLabel(Transform parent, string caption, Vector2 pos, Vector2 size, int height)
        {
            var label = Rect("Label",parent,pos,size).gameObject.AddComponent<Text>();
            label.alignment = TextAnchor.MiddleCenter;
            label.font = font;
            label.color = Ink;
            label.fontSize = height;
            label.text = caption;
            label.raycastTarget = false;
            return label;
        }

        private Image InkRect(string name, Vector2 pos, Vector2 size, Color color)
        {
            var image = Rect(name,root,pos,size).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 pos, Vector2 size)
        {
            var rect = new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent,false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f,.5f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            return rect;
        }
    }
}
