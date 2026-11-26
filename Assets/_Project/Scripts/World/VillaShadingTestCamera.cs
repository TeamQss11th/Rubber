using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Rubber.World
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class VillaShadingTestCamera : MonoBehaviour
    {
        [SerializeField] private Light showroomSun;
        [SerializeField, Min(0.1f)] private float moveSpeed = 4f;
        [SerializeField, Min(0.01f)] private float lookSensitivity = 0.15f;
        [SerializeField] private SurfaceComparison[] surfaceComparisons = Array.Empty<SurfaceComparison>();

        [Header("Clear Daylight")]
        [SerializeField, Range(0f, 90f)] private float daySunElevation = 57f;
        [SerializeField, Range(1000f, 20000f)] private float daySunTemperature = 5900f;
        [SerializeField, Min(0f)] private float daySunIntensity = 1.45f;
        [SerializeField, Range(0f, 1f)] private float daySunShadowStrength = 0.85f;
        [SerializeField] private Color daySkyFill = new Color(0.62f, 0.71f, 0.82f);
        [SerializeField] private Color dayHorizonFill = new Color(0.44f, 0.53f, 0.62f);
        [SerializeField] private Color dayGroundFill = new Color(0.38f, 0.35f, 0.31f);

        [Header("Late Afternoon Sunlight")]
        [SerializeField, Range(0f, 90f)] private float warmSunElevation = 34f;
        [SerializeField, Range(1000f, 20000f)] private float warmSunTemperature = 4900f;
        [SerializeField, Min(0f)] private float warmSunIntensity = 1.25f;
        [SerializeField, Range(0f, 1f)] private float warmSunShadowStrength = 0.85f;
        [SerializeField] private Color warmSunSkyFill = new Color(0.47f, 0.56f, 0.68f);
        [SerializeField] private Color warmSunHorizonFill = new Color(0.32f, 0.37f, 0.44f);
        [SerializeField] private Color warmSunGroundFill = new Color(0.29f, 0.24f, 0.19f);

        private enum LightingMode { Daylight, WarmSunlight, CoolPointLight, SpotLight, ShowroomBaseline }

        [Serializable]
        private struct SurfaceComparison
        {
            public Material original;
            public Material graded;
        }

        private readonly List<(Renderer renderer, Material[] original, Material[] graded)> previewRenderers = new();
        private bool showGradedSurfaces;
        private LightingMode mode;
        private Light testLight;
        private Vector3 startPosition;
        private Quaternion startRotation;
        private Quaternion sunRotation;
        private Color sunColor;
        private float sunIntensity;
        private float sunTemperature;
        private float sunShadowStrength;
        private LightShadows sunShadows;
        private bool sunUsesTemperature;
        private bool sunWasEnabled;
        private bool hasAmbientOverride;
        private AmbientMode ambientMode;
        private Color ambientSky;
        private Color ambientHorizon;
        private Color ambientGround;

        private void Awake()
        {
            transform.GetPositionAndRotation(out startPosition, out startRotation);
            if (showroomSun != null)
            {
                sunRotation = showroomSun.transform.rotation;
                sunColor = showroomSun.color;
                sunIntensity = showroomSun.intensity;
                sunTemperature = showroomSun.colorTemperature;
                sunShadowStrength = showroomSun.shadowStrength;
                sunShadows = showroomSun.shadows;
                sunUsesTemperature = showroomSun.useColorTemperature;
                sunWasEnabled = showroomSun.enabled;
            }

            var lightObject = new GameObject("Shading Test Light");
            lightObject.transform.SetParent(transform, false);
            testLight = lightObject.AddComponent<Light>();
            testLight.range = 24f;
            testLight.spotAngle = 48f;
            testLight.enabled = false;
            CacheSurfaceComparisons();
        }

        private void OnEnable()
        {
            SetLighting(LightingMode.Daylight);
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            if (keyboard.digit1Key.wasPressedThisFrame) SetLighting(LightingMode.Daylight);
            if (keyboard.digit2Key.wasPressedThisFrame) SetLighting(LightingMode.WarmSunlight);
            if (keyboard.digit3Key.wasPressedThisFrame) SetLighting(LightingMode.CoolPointLight);
            if (keyboard.digit4Key.wasPressedThisFrame) SetLighting(LightingMode.SpotLight);
            if (keyboard.digit5Key.wasPressedThisFrame) SetLighting(LightingMode.ShowroomBaseline);
            if (keyboard.tabKey.wasPressedThisFrame)
                SetSurfacePreview(!showGradedSurfaces);
            if (keyboard.rKey.wasPressedThisFrame)
                transform.SetPositionAndRotation(startPosition, startRotation);

            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue() * lookSensitivity;
                Vector3 angles = transform.eulerAngles;
                float pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, angles.x) - delta.y, -85f, 85f);
                transform.rotation = Quaternion.Euler(pitch, angles.y + delta.x, 0f);
            }

            float sideways = Axis(keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed,
                keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed);
            float forward = Axis(keyboard.sKey.isPressed, keyboard.wKey.isPressed);
            float vertical = Axis(keyboard.qKey.isPressed, keyboard.eKey.isPressed);
            Vector3 horizontal = Quaternion.Euler(0f, transform.eulerAngles.y, 0f) *
                new Vector3(sideways, 0f, forward);
            Vector3 movement = Vector3.ClampMagnitude(horizontal + Vector3.up * vertical, 1f);
            transform.position += movement * (moveSpeed * Time.unscaledDeltaTime);
        }

        private static float Axis(bool negative, bool positive)
        {
            return (positive ? 1f : 0f) - (negative ? 1f : 0f);
        }

        private void CacheSurfaceComparisons()
        {
            var gradedByOriginal = new Dictionary<Material, Material>();
            foreach (var comparison in surfaceComparisons)
            {
                if (comparison.original != null && comparison.graded != null)
                    gradedByOriginal[comparison.original] = comparison.graded;
            }

            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var original = renderer.sharedMaterials;
                    Material[] graded = null;
                    for (int slot = 0; slot < original.Length; slot++)
                    {
                        var material = original[slot];
                        if (material == null || !gradedByOriginal.TryGetValue(material, out var replacement))
                            continue;

                        graded ??= (Material[])original.Clone();
                        graded[slot] = replacement;
                    }

                    if (graded != null)
                        previewRenderers.Add((renderer, original, graded));
                }
            }
        }

        private void SetSurfacePreview(bool graded)
        {
            showGradedSurfaces = graded;
            foreach (var (renderer, original, replacement) in previewRenderers)
            {
                if (renderer != null)
                    renderer.sharedMaterials = graded ? replacement : original;
            }
        }

        private void OnDestroy()
        {
            if (showGradedSurfaces)
                SetSurfacePreview(false);
        }

        private void OnDisable()
        {
            ApplyAmbientSettings(LightingMode.ShowroomBaseline);
            if (showroomSun != null)
            {
                ApplySunSettings(LightingMode.ShowroomBaseline);
                showroomSun.enabled = sunWasEnabled;
            }
            if (testLight != null)
                testLight.enabled = false;
            mode = LightingMode.Daylight;
        }

        private void ApplySunSettings(LightingMode lighting)
        {
            bool day = lighting == LightingMode.Daylight;
            bool warm = lighting == LightingMode.WarmSunlight;
            bool usePreset = day || warm;
            Vector3 daylightAngles = sunRotation.eulerAngles;
            showroomSun.transform.rotation = usePreset
                ? Quaternion.Euler(day ? daySunElevation : warmSunElevation, daylightAngles.y, daylightAngles.z)
                : sunRotation;
            showroomSun.color = usePreset ? Color.white : sunColor;
            showroomSun.useColorTemperature = usePreset || sunUsesTemperature;
            showroomSun.colorTemperature = day ? daySunTemperature : warm ? warmSunTemperature : sunTemperature;
            showroomSun.intensity = day ? daySunIntensity : warm ? warmSunIntensity : sunIntensity;
            showroomSun.shadowStrength = day ? daySunShadowStrength : warm ? warmSunShadowStrength : sunShadowStrength;
            showroomSun.shadows = usePreset ? LightShadows.Soft : sunShadows;
        }

        private void ApplyAmbientSettings(LightingMode lighting)
        {
            // RenderSettings apply to the active scene.
            bool day = lighting == LightingMode.Daylight;
            bool usePreset = day || lighting == LightingMode.WarmSunlight;
            if (SceneManager.GetActiveScene() != gameObject.scene || (!usePreset && !hasAmbientOverride))
                return;

            if (!hasAmbientOverride)
            {
                ambientMode = RenderSettings.ambientMode;
                ambientSky = RenderSettings.ambientSkyColor;
                ambientHorizon = RenderSettings.ambientEquatorColor;
                ambientGround = RenderSettings.ambientGroundColor;
            }

            RenderSettings.ambientSkyColor = usePreset ? (day ? daySkyFill : warmSunSkyFill) : ambientSky;
            RenderSettings.ambientEquatorColor = usePreset ? (day ? dayHorizonFill : warmSunHorizonFill) : ambientHorizon;
            RenderSettings.ambientGroundColor = usePreset ? (day ? dayGroundFill : warmSunGroundFill) : ambientGround;
            RenderSettings.ambientMode = usePreset ? AmbientMode.Trilight : ambientMode;
            hasAmbientOverride = usePreset;
        }

        private void SetLighting(LightingMode nextMode)
        {
            mode = nextMode;
            bool spot = mode == LightingMode.SpotLight;
            bool point = mode == LightingMode.CoolPointLight;
            if (showroomSun != null)
            {
                showroomSun.enabled = mode == LightingMode.ShowroomBaseline ? sunWasEnabled : !point && !spot;
                ApplySunSettings(mode);
            }
            ApplyAmbientSettings(mode);

            testLight.enabled = point || spot;
            testLight.type = spot ? LightType.Spot : LightType.Point;
            testLight.transform.localPosition = spot ? Vector3.zero : new Vector3(1.5f, 1f, 2f);
            testLight.color = spot ? Color.white : new Color(0.55f, 0.75f, 1f);
            testLight.intensity = spot ? 12f : 8f;
            testLight.shadows = spot ? LightShadows.Soft : LightShadows.None;
        }

        private void OnGUI()
        {
            string activeLight = mode switch
            {
                LightingMode.WarmSunlight => "Late afternoon",
                LightingMode.CoolPointLight => "Cool point light",
                LightingMode.SpotLight => "Camera spotlight",
                LightingMode.ShowroomBaseline => "Showroom daylight",
                _ => "Clear daylight"
            };

            GUILayout.BeginArea(new Rect(12f, 12f, 480f, 130f), GUI.skin.box);
            GUILayout.Label("Villa Shading Test | " + activeLight);
            GUILayout.Label("A / D or arrows: strafe   W / S: forward / back   Q / E: down / up");
            GUILayout.Label("Hold right mouse: look   R: reset view");
            GUILayout.Label("1: clear day   2: late afternoon   3: cool point   4: spot   5: original");
            string surfaces = showGradedSurfaces ? "Rubber Surface Lit" : "Original materials";
            GUILayout.Label($"Tab: compare surfaces   |   {surfaces} ({previewRenderers.Count} renderers)");
            GUILayout.EndArea();
        }
    }
}
