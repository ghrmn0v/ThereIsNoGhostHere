using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace ThereIsNoGhostHere.Input
{
    public enum ProximityMode { Disabled, PushToTalk, OpenMic }
    public enum RadioMode { Disabled, PushToTalk, Toggle }

    [Serializable]
    public sealed class LocalPlayerSettings
    {
        public ProximityMode proximity;
        public RadioMode radio;
        public string microphone = "";
        public float sensitivity = 1f;
        public bool microphoneEnabled;
        public bool muted = true;
        public float master = 1, music = 1, sfx = 1, ambience = 1, voiceVolume = 1;
        public float lookSpeed = 1;
        public bool invertY;
        public int fov = 60;
        public bool hints = true;
        public int width, height;
        public FullScreenMode mode = FullScreenMode.FullScreenWindow;
        public int fps, shadows = 2, aa;

        // Windows ships one PC pipeline. Presets are combinations of its runtime options.
        public int Preset
        {
            get
            {
                if (shadows == 0 && scale == .75f && aa == 0) return 0;
                if (shadows == 1 && scale == .9f && aa == 1) return 1;
                if (shadows == 2 && scale == 1f && aa == 0) return 2;
                if (shadows == 2 && scale == 1f && aa == 2) return 3;
                return -1;
            }
        }

        public void SetPreset(int index)
        {
            shadows = Mathf.Min(2, index);
            scale = index == 0 ? .75f : index == 1 ? .9f : 1;
            aa = index == 1 ? 1 : index == 3 ? 2 : 0;
        }
        public bool vsync;
        public float scale = 1;
        [SerializeField] private string overrides = "";
        private static string key = "LocalPlayer.v1.default";
        public static LocalPlayerSettings Current { get; private set; } = Load();
        public LocalPlayerSettings Copy() => (LocalPlayerSettings)MemberwiseClone();

        private static LocalPlayerSettings Load()
        {
            var result = new LocalPlayerSettings();
            string json = PlayerPrefs.GetString(key, "");
            try
            {
                if (!string.IsNullOrWhiteSpace(json)) JsonUtility.FromJsonOverwrite(json, result);
                result.Validate();
                return result;
            }
            catch (ArgumentException) { return new LocalPlayerSettings(); }
        }

        private static float Limit(float x, float min, float max) =>
            float.IsFinite(x) ? Mathf.Clamp(x, min, max) : 1;

        public void Validate()
        {
            master = Limit(master, 0, 1);
            music = Limit(music, 0, 1);
            sfx = Limit(sfx, 0, 1);
            ambience = Limit(ambience, 0, 1);
            voiceVolume = Limit(voiceVolume, 0, 1);
            sensitivity = Limit(sensitivity, 0, 4);
            lookSpeed = Limit(lookSpeed, .25f, 3);
            scale = Limit(scale, .7f, 1.2f);
            fov = Mathf.Clamp(fov, 55, 80);
            aa = Mathf.Clamp(aa, 0, 2);
            shadows = Mathf.Clamp(shadows, 0, 2);
            if (!Enum.IsDefined(typeof(ProximityMode), proximity)) proximity = ProximityMode.Disabled;
            if (!Enum.IsDefined(typeof(RadioMode), radio)) radio = RadioMode.Disabled;
            microphone ??= "";
            if (fps != 30 && fps != 60 && fps != 90 && fps != 120 && fps != 144 && fps != 240) fps = 0;
            if (mode != FullScreenMode.FullScreenWindow && mode != FullScreenMode.Windowed &&
                mode != FullScreenMode.ExclusiveFullScreen) width = height = 0;
        }

        public static void SelectProfile(string profile, InputActionAsset controls)
        {
            key = "LocalPlayer.v1." + profile;
            Current = Load();
            Current.Apply(controls);
        }

        public void Apply(InputActionAsset controls)
        {
            controls.RemoveAllBindingOverrides();
            if (string.IsNullOrEmpty(overrides)) return;
            try
            {
                controls.LoadBindingOverridesFromJson(overrides);
                foreach (var action in controls.FindActionMap("Player"))
                for (int i = 0; i < action.bindings.Count; i++)
                {
                    var b = action.bindings[i];
                    if (!b.hasOverrides) continue;
                    if (CanBind(action, i, b.effectivePath)) continue;
                    throw new ArgumentException();
                }
            }
            catch (Exception)
            {
                controls.RemoveAllBindingOverrides();
                overrides = "";
            }
        }

        public void Save()
        {
            Validate();
            PlayerPrefs.SetString(key, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }

        // Door lanes, spectator and Astral controls run in mutually exclusive contexts.
        private static string Context(string name)
        {
            if (name == "Pause" || name.EndsWith("Voice")) return "Global";
            if (name.StartsWith("Door")) return "Door";
            if (name.StartsWith("Spectate")) return "Spectate";
            if (name.StartsWith("Astral")) return "Astral";
            return "Player";
        }

        public static bool CanBind(InputAction action, int index, string path)
        {
            if (action == null || index < 0 || index >= action.bindings.Count ||
                action.bindings[index].isComposite || action.name == "Look" || string.IsNullOrWhiteSpace(path))
                return false;
            var candidate = InputSystem.FindControl(path);
            if (candidate is not ButtonControl || (candidate.device is not Keyboard && candidate.device is not Mouse))
                return false;
            if (candidate == Keyboard.current?.escapeKey && action.name != "Pause") return false;
            string group = Context(action.name);
            foreach (var other in action.actionMap)
            {
                string otherGroup = Context(other.name);
                if (otherGroup != group && otherGroup != "Global" && group != "Global") continue;
                foreach (var binding in other.bindings)
                    if (!binding.isComposite && binding.id != action.bindings[index].id &&
                        InputSystem.FindControl(binding.effectivePath) == candidate) return false;
            }
            return true;
        }

        public bool TryRebind(InputActionAsset controls, string actionName, int index, string path)
        {
            var action = controls.FindAction(actionName);
            if (!CanBind(action, index, path)) return false;
            action.ApplyBindingOverride(index, path);
            overrides = controls.SaveBindingOverridesAsJson();
            Save();
            return true;
        }

        public void Commit(InputActionAsset draft, InputActionAsset live)
        {
            overrides = draft.SaveBindingOverridesAsJson();
            Save();
            Current = this;
            if (live != null) Apply(live);
        }

        public static void RestoreDefaults(InputActionAsset controls)
        {
            Current = new LocalPlayerSettings();
            Current.Apply(controls);
            Current.Save();
        }
    }
}
