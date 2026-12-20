using ThereIsNoGhostHere.Input;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ThereIsNoGhostHere.Networking
{
    // Owned by the existing client menu. Never modify a shared project pipeline asset.
    internal sealed class ClientPresentation
    {
        private readonly AudioMixer mixer = Resources.Load<AudioMixer>("GameAudio");
        internal static AudioMixerGroup VoiceGroup { get; private set; }
        private RenderPipelineAsset original;
        private UniversalRenderPipelineAsset runtime;
        private readonly int initialSync = QualitySettings.vSyncCount;
        private readonly int initialFps = Application.targetFrameRate;
        private GameObject localPlayer;

        internal static void NormalizeDisplay(LocalPlayerSettings profile)
        {
            profile.Validate();
            if (!System.Array.Exists(Screen.resolutions, r => r.width == profile.width && r.height == profile.height))
            {
                profile.width = Screen.width;
                profile.height = Screen.height;
                profile.mode = Screen.fullScreenMode;
            }
        }

        internal void Initialize()
        {
            var profile = LocalPlayerSettings.Current;
            NormalizeDisplay(profile);
            VoiceGroup = mixer.FindMatchingGroups("Master/Voice")[0];
            Apply(profile);
            if (!Application.isEditor && (profile.width != Screen.width || profile.height != Screen.height ||
                profile.mode != Screen.fullScreenMode))
                Screen.SetResolution(profile.width, profile.height, profile.mode);
        }

        private void Volume(string name, float level)
        {
            mixer.SetFloat(name + "Volume", level <= .0001f ? -80 : 20 * Mathf.Log10(level));
        }

        internal void Apply(LocalPlayerSettings profile)
        {
            Volume("Master", profile.master);
            Volume("Music", profile.music);
            Volume("SFX", profile.sfx);
            Volume("Ambience", profile.ambience);
            Volume("Voice", profile.voiceVolume);

            if (runtime == null)
            {
                original = QualitySettings.renderPipeline;
                if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline)
                {
                    runtime = Object.Instantiate(pipeline);
                    runtime.hideFlags = HideFlags.DontSave;
                    QualitySettings.renderPipeline = runtime;
                }
            }
            if (runtime != null)
            {
                runtime.renderScale = profile.scale;
                runtime.mainLightShadowmapResolution = 512 << profile.shadows;
            }
            QualitySettings.vSyncCount = profile.vsync ? 1 : 0;
            Application.targetFrameRate = profile.vsync || profile.fps == 0 ? -1 : profile.fps;
            UpdateCamera(localPlayer, true);
        }

        internal void UpdateCamera(GameObject player, bool force = false)
        {
            if (!force && player == localPlayer) return;
            localPlayer = player;
            if (player == null) return;
            var camera = player.GetComponentInChildren<Camera>(true);
            if (camera == null) return;
            var settings = LocalPlayerSettings.Current;
            camera.fieldOfView = settings.fov;
            if (camera.TryGetComponent<UniversalAdditionalCameraData>(out var data))
            {
                data.antialiasing = (AntialiasingMode)settings.aa;
                data.renderPostProcessing = settings.aa != 0;
            }
        }

        private void RestorePipeline()
        {
            if (runtime == null) return;
            QualitySettings.renderPipeline = original;
            Object.Destroy(runtime);
            runtime = null;
        }

        internal void Dispose()
        {
            RestorePipeline();
            QualitySettings.vSyncCount = initialSync;
            Application.targetFrameRate = initialFps;
            VoiceGroup = null;
        }
    }
}
