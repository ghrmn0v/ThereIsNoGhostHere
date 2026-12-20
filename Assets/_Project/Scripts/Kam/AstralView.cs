using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ThereIsNoGhostHere.Kam
{
    public sealed class AstralView : MonoBehaviour
    {
        [System.Serializable]
        private sealed class FloorView
        {
            public string displayName;
            public Transform cameraPose;
            public LayerMask environmentMask;
        }

        [SerializeField] private Camera astralCamera;
        [SerializeField] private FloorView[] floors;
        [SerializeField] private GameObject panel;
        [SerializeField] private Button enterButton;
        [SerializeField] private Button previousButton;
        [SerializeField] private Button nextButton;
        [SerializeField] private Button exitButton;
        [SerializeField] private Text floorLabel;
        [SerializeField] private Text remainingLabel;


        private readonly System.Collections.Generic.List<GameObject> markers = new();
        private Material markerMaterial;
        private MaterialPropertyBlock markerProperties;
        private AstralSession session;
        private Camera normalCamera;
        private bool restoreNormalCamera;
        private bool showing;
        private int floor;
        private int displayedSeconds = -1;

        private void Awake()
        {
            markerProperties = new MaterialPropertyBlock();
            astralCamera.enabled = false;
            panel.SetActive(false);
            var locateFirst = CreateAbilityButton("Locate Ghost · First · 5", -40f);
            locateFirst.onClick.AddListener(() => session?.RequestAbility(AstralAbility.GhostLocation, 1));
            var ground = CreateAbilityButton("Verify clones · Ground · 10", -80f);
            var first = CreateAbilityButton("Verify clones · First · 10", -120f);
            ground.onClick.AddListener(() => session?.RequestAbility(AstralAbility.CloneVerification, 0));
            first.onClick.AddListener(() => session?.RequestAbility(AstralAbility.CloneVerification, 1));
            enterButton.GetComponentInChildren<Text>().text = "Locate Ghost · Ground · 5";
            enterButton.onClick.AddListener(Enter);
            previousButton.onClick.AddListener(Previous);
            nextButton.onClick.AddListener(Next);
            exitButton.onClick.AddListener(Exit);
        }

        private Button CreateAbilityButton(string label, float offset)
        {
            var button = Instantiate(enterButton, enterButton.transform.parent);
            button.name = label;
            var rect = (RectTransform)button.transform;
            rect.anchoredPosition += Vector2.up * offset;
            button.GetComponentInChildren<Text>().text = label;
            return button;
        }

        private void OnDestroy()
        {
            ClearMarkers();
            if (markerMaterial != null)
                Destroy(markerMaterial);
            if (showing && normalCamera != null)
                normalCamera.enabled = restoreNormalCamera;
        }

        public void SetSession(AstralSession owner)
        {
            ShowAstral(false);
            session = owner;
            normalCamera = owner != null ? owner.GetComponentInChildren<Camera>(true) : null;
        }

        public void ShowAstral(bool active)
        {
            if (showing == active)
                return;

            showing = active;
            if (active)
            {
                if (normalCamera != null)
                {
                    restoreNormalCamera = normalCamera.enabled;
                    normalCamera.enabled = false;
                }

                displayedSeconds = -1;
                SetFloor(session.CurrentFloor);
                UpdateDuration();
            }
            else if (normalCamera != null)
            {
                normalCamera.enabled = restoreNormalCamera;
            }

            if (!active)
                ClearMarkers();
            astralCamera.enabled = active;
            panel.SetActive(active);
        }

        private void Update()
        {
            if (!showing)
                return;

            if (floor != session.CurrentFloor)
                SetFloor(session.CurrentFloor);
            UpdateMarkers();

            var input = session.GetComponent<ThereIsNoGhostHere.Input.PlayerInputReader>();
            if (input != null && !input.PauseOpen)
            {
                if (input.RuntimeControls["AstralNext"].WasPressedThisFrame())
                    Next();
                else if (input.RuntimeControls["AstralPrevious"].WasPressedThisFrame())
                    Previous();
            }

            UpdateDuration();
        }

        private void SetFloor(int index)
        {
            if (index < 0 || index >= floors.Length)
                return;

            floor = index;
            FloorView view = floors[floor];
            astralCamera.transform.SetPositionAndRotation(view.cameraPose.position, view.cameraPose.rotation);
            astralCamera.cullingMask = view.environmentMask;
            floorLabel.text = view.displayName;
            bool canSwitch = session.Ability != AstralAbility.CloneVerification;
            previousButton.interactable = canSwitch && floor > 0;
            nextButton.interactable = canSwitch && floor < floors.Length - 1;
        }

        private void UpdateMarkers()
        {
            while (markers.Count > session.MarkerCount)
            {
                int last = markers.Count - 1;
                Destroy(markers[last]);
                markers.RemoveAt(last);
            }

            while (markers.Count < session.MarkerCount)
            {
                var marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                marker.name = "Astral Marker";
                var collider = marker.GetComponent<Collider>();
                collider.enabled = false;
                Destroy(collider);
                marker.transform.localScale = Vector3.one * 0.7f;
                if (markerMaterial == null)
                    markerMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                marker.GetComponent<Renderer>().sharedMaterial = markerMaterial;
                markers.Add(marker);
            }

            for (int i = 0; i < markers.Count; i++)
            {
                AstralMarker sample = session.MarkerAt(i);
                GameObject marker = markers[i];
                marker.layer = 10 + floor;
                marker.transform.position = sample.Position + Vector3.up * 0.85f;
                var color = sample.Kind == 2 ? Color.red : sample.Kind == 1 ? Color.white : new Color(1f, 0.55f, 0.1f);
                markerProperties.SetColor("_BaseColor", color);
                marker.GetComponent<Renderer>().SetPropertyBlock(markerProperties);
            }
        }

        private void ClearMarkers()
        {
            foreach (var marker in markers)
                Destroy(marker);
            markers.Clear();
        }

        private void UpdateDuration()
        {
            int seconds = Mathf.CeilToInt((float)session.RemainingDuration);
            if (displayedSeconds == seconds)
                return;

            displayedSeconds = seconds;
            remainingLabel.text = $"{seconds} s";
        }

        private void Enter() => session?.RequestEntry();
        private void Exit() => session?.RequestExit();
        private void Previous() => session?.RequestFloor(floor - 1);
        private void Next() => session?.RequestFloor(floor + 1);
    }
}
