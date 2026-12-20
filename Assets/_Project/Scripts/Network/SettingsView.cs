using System;
using System.Collections.Generic;
using ThereIsNoGhostHere.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using static ThereIsNoGhostHere.Networking.MenuStyle;

namespace ThereIsNoGhostHere.Networking
{
    internal sealed class SettingsView : IDisposable
    {
        private static readonly string[] Tabs = { "Controls", "Audio", "Graphics", "Gameplay" };
        private static readonly int[] Limits = { 0, 30, 60, 90, 120, 144, 240 };
        private static readonly FullScreenMode[] Modes =
        {
            FullScreenMode.FullScreenWindow, FullScreenMode.Windowed, FullScreenMode.ExclusiveFullScreen
        };
        private readonly ClientPresentation presentation;
        private readonly InputActionAsset draft;
        private readonly PlayerInputReader owner;
        private readonly List<Vector2Int> resolutions = new();
        private readonly List<string> devices = new() { "" };
        private LocalPlayerSettings values;
        private InputActionRebindingExtensions.RebindingOperation capture;
        private int blockFrame = -1;
        private int tab, page;
        private readonly bool openedInRound;
        private string message = "";
        private bool reset;
        private float deadline;
        private int previousWidth, previousHeight;
        private FullScreenMode previousMode;
        private MenuStyle menu;

        internal SettingsView(ClientPresentation client, InputActionAsset template, PlayerInputReader input)
        {
            presentation = client;
            owner = input;
            openedInRound = input != null;
            draft = UnityEngine.Object.Instantiate(template);
            draft.Disable();
            foreach (var r in Screen.resolutions)
            {
                var size = new Vector2Int(r.width, r.height);
                if (!resolutions.Contains(size)) resolutions.Add(size);
            }
            devices.AddRange(Microphone.devices);
            Reload();
        }

        private void Reload()
        {
            values = LocalPlayerSettings.Current.Copy();
            values.Apply(draft);
            var size = new Vector2Int(values.width, values.height);
            if (!resolutions.Contains(size)) resolutions.Add(size);
        }

        private void BeginBinding(string name, int index)
        {
            var action = draft[name];
            message = "Press a key or mouse button.   Esc cancels.";
            capture = action.PerformInteractiveRebinding(index)
                .WithExpectedControlType("Button")
                .WithControlsHavingToMatchPath("<Keyboard>")
                .WithControlsHavingToMatchPath("<Mouse>")
                .WithCancelingThrough("<Keyboard>/escape")
                .OnApplyBinding((operation, path) =>
                {
                    if (!LocalPlayerSettings.CanBind(action, index, path))
                    {
                        message = "Already assigned or reserved. Choose another control.";
                        return;
                    }
                    action.ApplyBindingOverride(index, path);
                    message = "Binding changed. Apply to save.";
                })
                .OnCancel(operation => { message = "Binding cancelled."; FinishCapture(); })
                .OnComplete(operation => FinishCapture());
            capture.Start();
        }

        private void FinishCapture()
        {
            blockFrame = Time.frameCount;
            capture?.Dispose();
            capture = null;
        }

        private void Apply()
        {
            values.Validate();
            var saved = LocalPlayerSettings.Current;
            if (values.width == saved.width && values.height == saved.height && values.mode == saved.mode)
            {
                Commit();
                return;
            }
            previousWidth = Screen.width;
            previousHeight = Screen.height;
            previousMode = Screen.fullScreenMode;
            deadline = Time.realtimeSinceStartup + 15;
            Screen.SetResolution(values.width, values.height, values.mode);
        }

        private void Commit()
        {
            deadline = 0;
            values.Commit(draft, owner != null ? owner.RuntimeControls : null);
            presentation.Apply(values);
            Reload();
            message = "Settings saved.";
        }

        private void Revert()
        {
            if (deadline == 0) return;
            deadline = 0;
            Screen.SetResolution(previousWidth, previousHeight, previousMode);
            var saved = LocalPlayerSettings.Current;
            values.width = saved.width;
            values.height = saved.height;
            values.mode = saved.mode;
            message = "Display restored. Other edits are still pending.";
        }

        public void Dispose()
        {
            Revert();
            capture?.Cancel();
            UnityEngine.Object.Destroy(draft);
        }

        // True only when returning to the parent menu.
        internal bool Tick()
        {
            if (openedInRound && owner == null) return true;
            if (deadline > 0 && Time.realtimeSinceStartup >= deadline) Revert();
            if (capture != null || blockFrame == Time.frameCount) return false;
            if (Keyboard.current?.escapeKey.wasPressedThisFrame != true &&
                (owner == null || !owner.CursorUnlockPressed)) return false;
            if (deadline > 0) Revert();
            else if (reset) reset = false;
            else return true;
            return false;
        }

        internal bool Draw(MenuStyle style)
        {
            menu = style;
            Fill(new Rect(62, 44, 1156, 630), new Color(.029f, .033f, .038f, .93f));
            if (deadline > 0)
            {
                menu.Heading("Keep display changes?", $"Restoring previous display in {Mathf.CeilToInt(deadline - Time.realtimeSinceStartup)} seconds.");
                if (menu.Button(300, "Revert")) Revert();
                else if (menu.Button(358, "Keep and apply")) Commit();
                return false;
            }
            if (reset)
            {
                menu.Heading("Reset all settings?", "Restores controls and preferences. Choose Apply afterwards to save.");
                if (menu.Button(300, "Cancel")) reset = false;
                else if (menu.Button(358, "Reset Defaults"))
                {
                    reset = false;
                    values = new LocalPlayerSettings();
                    ClientPresentation.NormalizeDisplay(values);
                    draft.RemoveAllBindingOverrides();
                    message = "Defaults restored. Apply to save.";
                }
                return false;
            }
            Fill(new Rect(104, 88, 48, 3), Accent);
            menu.Label(104, 104, "Settings", 42, Paper, true);
            if (capture != null || blockFrame == Time.frameCount)
            {
                menu.Label(105, 268, message, 24, Paper);
                return false;
            }
            for (int i = 0; i < Tabs.Length; i++)
            {
                int y = 205 + i * 58;
                if (tab == i) Fill(new Rect(104, y + 5, 3, 38), Accent);
                if (menu.Button(y, Tabs[i], 104, 248))
                {
                    tab = i;
                    page = 0;
                    message = "";
                }
            }
            Fill(new Rect(378, 105, 1, 416), new Color(1, 1, 1, .13f));
            int pages = tab == 0 ? 4 : tab == 1 ? 2 : tab == 2 ? 2 : 1;
            menu.Label(424, 116, Tabs[tab], 26, Paper, true);
            if (pages > 1)
            {
                if (menu.Button(111, "<", 926, 60)) page = (page + pages - 1) % pages;
                menu.Label(1009, 122, $"{page + 1} / {pages}", 18, Muted);
                if (menu.Button(111, ">", 1106, 60)) page = (page + 1) % pages;
            }
            switch (tab)
            {
                case 0: Controls(); break;
                case 1: Audio(); break;
                case 2: Graphics(); break;
                case 3: Gameplay(); break;
            }
            menu.Label(424, 530, message, 17, Paper, false, 750);
            Fill(new Rect(104, 573, 1065, 1), new Color(1, 1, 1, .16f));
            if (menu.Button(593, "Back", 104, 160)) return true;
            if (menu.Button(593, "Reset Defaults", 424, 246)) reset = true;
            if (menu.Button(593, "Cancel", 828, 160)) { Reload(); message = "Edits discarded."; }
            if (menu.Button(593, "Apply", 1010, 160)) Apply();
            return false;
        }

        private void Controls()
        {
            switch (page)
            {
                case 0:
                    Binding(0, "Move forward", "Move", 1);
                    Binding(1, "Move backward", "Move", 2);
                    Binding(2, "Move left", "Move", 3);
                    Binding(3, "Move right", "Move", 4);
                    Binding(4, "Crouch", "Crouch");
                    Sensitivity(5);
                    break;
                case 1:
                    Binding(0, "Pick up / place", "InteractPress");
                    Binding(1, "Interact / hold", "InteractHold");
                    Binding(2, "Throw inventory", "ThrowInventory");
                    Binding(3, "Pocket slot 1", "SelectPocket1");
                    Binding(4, "Pocket slot 2", "SelectPocket2");
                    Binding(5, "Pocket slot 3", "SelectPocket3");
                    break;
                case 2:
                    Binding(0, "Drop pocket item", "ThrowPocketItem");
                    Binding(1, "Proximity voice", "ProximityVoice");
                    Binding(2, "Radio voice", "RadioVoice");
                    Binding(3, "Game menu / close", "Pause");
                    Binding(4, "Spectate previous", "SpectatePrevious");
                    Binding(5, "Spectate next", "SpectateNext");
                    break;
                default:
                    Binding(0, "Astral floor up", "AstralNext");
                    Binding(1, "Astral floor down", "AstralPrevious");
                    Binding(2, "Door lane 1", "DoorPrimary");
                    Binding(3, "Door lane 2", "DoorSecondary");
                    if (menu.Button(435, "Restore all bindings", 424))
                    {
                        draft.RemoveAllBindingOverrides();
                        message = "Default bindings loaded. Apply to save.";
                    }
                    break;
            }
        }

        private void Binding(int row, string title, string name, int index = 0)
        {
            int y = 178 + row * 56;
            var action = draft[name];
            menu.Label(424, y + 8, title, 20, Muted);
            if (menu.Button(y, action.GetBindingDisplayString(index), 710, 322)) BeginBinding(name, index);
            if (!menu.Button(y, "Reset", 1042, 125)) return;
            if (!LocalPlayerSettings.CanBind(action, index, action.bindings[index].path))
                message = "Default already in use. Change the other binding first.";
            else
            {
                action.RemoveBindingOverride(index);
                message = "Binding restored. Apply to save.";
            }
        }

        private int Step(int row, string title, string value)
        {
            int y = 178 + row * 56;
            menu.Label(424, y + 9, title, 20, Muted);
            menu.Label(783, y + 9, value, 19, Paper, false, 317);
            if (menu.Button(y, "<", 708, 60)) return -1;
            return menu.Button(y, ">", 1106, 60) ? 1 : 0;
        }

        private bool Toggle(int row, string label, bool value) =>
            Step(row, label, value ? "On" : "Off") != 0 ? !value : value;

        private int Choice(int row, string title, string caption, int current, int count) =>
            (current + Step(row, title, caption) + count) % count;

        private float Range(int row, string title, float value, float min = 0, float max = 1) =>
            Mathf.Clamp(Mathf.Round(value * 100 + 5 * Step(row, title, $"{value:P0}")) / 100, min, max);

        private void Sensitivity(int row) =>
            values.lookSpeed = Range(row, "Mouse sensitivity", values.lookSpeed, .25f, 3);

        private void Gameplay()
        {
            Sensitivity(0);
            values.invertY = Toggle(1, "Invert mouse Y", values.invertY);
            values.fov = Mathf.Clamp(values.fov + Step(2, "Field of view", values.fov + "°"), 55, 80);
            values.hints = Toggle(3, "Interaction hints", values.hints);
            menu.Label(424, 449, "Essential warnings remain visible.", 17, Muted);
        }

        private void Audio()
        {
            if (page == 0)
            {
                values.master = Range(0, "Master volume", values.master);
                values.music = Range(1, "Music", values.music);
                values.sfx = Range(2, "Sound effects", values.sfx);
                values.ambience = Range(3, "Ambience", values.ambience);
                values.voiceVolume = Range(4, "Voice", values.voiceVolume);
                menu.Label(424, 477, "Microphone and transmit modes on page 2.", 17, Muted);
                return;
            }
            values.microphoneEnabled = Toggle(0, "Enable microphone", values.microphoneEnabled);
            values.muted = Toggle(1, "Mute microphone", values.muted);
            int device = devices.IndexOf(values.microphone);
            int step = Step(2, "Input device", device < 0 ? "Unavailable" :
                device == 0 ? "System default" : devices[device]);
            if (step != 0) values.microphone = devices[(Math.Max(device, 0) + step + devices.Count) % devices.Count];
            values.sensitivity = Range(3, "Mic sensitivity", values.sensitivity, 0, 4);
            string[] proximity = { "Disabled", "Push to talk", "Open mic" };
            string[] radio = { "Disabled", "Push to talk", "Toggle" };
            values.proximity = (ProximityMode)Choice(4, "Proximity", proximity[(int)values.proximity], (int)values.proximity, 3);
            values.radio = (RadioMode)Choice(5, "Radio", radio[(int)values.radio], (int)values.radio, 3);
        }

        private void Graphics()
        {
            if (page == 0)
            {
                var size = new Vector2Int(values.width, values.height);
                int index = Choice(0, "Resolution", $"{size.x} × {size.y}", resolutions.IndexOf(size), resolutions.Count);
                values.width = resolutions[index].x;
                values.height = resolutions[index].y;
                string mode = values.mode == FullScreenMode.FullScreenWindow ? "Borderless" :
                    values.mode == FullScreenMode.Windowed ? "Windowed" : "Fullscreen";
                values.mode = Modes[Choice(1, "Display mode", mode, Array.IndexOf(Modes, values.mode), Modes.Length)];
                string[] names = { "Performance", "Balanced", "Native", "High" };
                int preset = values.Preset;
                int step = Step(2, "Quality preset", preset < 0 ? "Custom" : names[preset]);
                if (step != 0)
                    values.SetPreset(((preset < 0 ? 2 : preset) + step + names.Length) % names.Length);
                values.vsync = Toggle(3, "VSync", values.vsync);
                if (!values.vsync)
                    values.fps = Limits[Choice(4, "FPS limit", values.fps == 0 ? "Unlimited" : values.fps.ToString(),
                        Array.IndexOf(Limits, values.fps), Limits.Length)];
                else menu.Label(424, 413, "VSync controls the frame rate.", 18, Muted);
                menu.Label(424, 477, "Display changes require confirmation within 15 seconds.", 17, Muted);
                return;
            }
            string[] quality = { "Low", "Medium", "High" };
            string[] aa = { "Off", "FXAA", "SMAA" };
            values.shadows = Choice(0, "Main light shadows", quality[values.shadows], values.shadows, 3);
            values.aa = Choice(1, "Anti-aliasing", aa[values.aa], values.aa, 3);
            values.scale = Range(2, "Render scale", values.scale, .7f, 1.2f);
        }
    }
}
