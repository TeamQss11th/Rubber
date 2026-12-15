using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Rubber.World
{
    [DisallowMultipleComponent]
    public sealed class VillaShadingMaterialPreview : MonoBehaviour
    {
        [Serializable]
        private struct MaterialPair
        {
            public Material original;
            public Material graded;
        }

        [Serializable]
        private struct ReflectionOverride
        {
            public Material original;
            [Range(0f, 1f)] public float smoothness;
        }

        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int EnvironmentReflectionsId = Shader.PropertyToID("_EnvironmentReflections");
        private static readonly int SpecularHighlightsId = Shader.PropertyToID("_SpecularHighlights");
        private static readonly int GlossinessId = Shader.PropertyToID("_Glossiness");
        private static readonly int SubsurfaceToggleId = Shader.PropertyToID("_SubsurfaceKwToggle");
        private static readonly int SubsurfaceColorId = Shader.PropertyToID("_SubsurfaceColor");

        [SerializeField] private MaterialPair[] comparisons = Array.Empty<MaterialPair>();
        [SerializeField] private Shader reflectiveLitShader;
        [SerializeField] private ReflectionOverride[] reflectionOverrides = Array.Empty<ReflectionOverride>();

        private readonly List<(Renderer renderer, Material[] original, Material[] graded)> surfaces = new();
        private readonly List<Material> runtimeMaterials = new();
        private bool showGraded;
        internal bool ShowGraded => showGraded;

        private void Awake()
        {
            var replacements = new Dictionary<Material, Material>();
            foreach (var pair in comparisons)
            {
                if (pair.original && pair.graded)
                    replacements[pair.original] = pair.graded;
            }

            var smoothnessOverrides = new Dictionary<Material, float>();
            foreach (var reflection in reflectionOverrides)
            {
                if (reflection.original &&
                    reflection.original.HasProperty(SmoothnessId) &&
                    reflection.original.HasProperty(EnvironmentReflectionsId) &&
                    reflection.original.HasProperty(SpecularHighlightsId))
                    smoothnessOverrides[reflection.original] = reflection.smoothness;
            }

            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer is not MeshRenderer && renderer is not SkinnedMeshRenderer)
                        continue;

                    Material[] original = renderer.sharedMaterials;
                    Material[] graded = null;
                    for (int slot = 0; slot < original.Length; slot++)
                    {
                        Material material = original[slot];
                        if (!material)
                            continue;

                        if (!replacements.TryGetValue(material, out Material replacement))
                        {
                            replacement = CreateReflectiveMaterial(material,
                                smoothnessOverrides.TryGetValue(material, out float smoothness) ? smoothness : null);
                            replacements.Add(material, replacement);
                            if (replacement)
                                runtimeMaterials.Add(replacement);
                        }

                        if (!replacement)
                            continue;

                        graded ??= (Material[])original.Clone();
                        graded[slot] = replacement;
                    }

                    if (graded != null)
                        surfaces.Add((renderer, original, graded));
                }
            }
        }

        private Material CreateReflectiveMaterial(Material original, float? smoothness)
        {
            if (!original.shader)
                return null;

            bool isLit = original.shader.name == "Universal Render Pipeline/Lit";
            bool hasLeafTransmission = original.HasProperty(SubsurfaceToggleId) &&
                original.HasProperty(SubsurfaceColorId) && original.HasProperty(GlossinessId) &&
                original.shader.keywordSpace.FindKeyword("EFFECT_SUBSURFACE").isValid;
            if (!isLit && !hasLeafTransmission)
                return null;

            var material = new Material(original)
            {
                name = $"{original.name} (Shading Preview)",
                hideFlags = HideFlags.DontSave
            };
            if (hasLeafTransmission)
            {
                material.SetFloat(GlossinessId, Mathf.Max(0.45f, original.GetFloat(GlossinessId)));
                material.SetFloat(SubsurfaceToggleId, 1f);
                material.SetColor(SubsurfaceColorId, new Color(0.26f, 0.36f, 0.15f));
                material.EnableKeyword("EFFECT_SUBSURFACE");
                return material;
            }

            if (reflectiveLitShader && reflectiveLitShader.isSupported)
            {
                material.shader = reflectiveLitShader;
                foreach (var originalKeyword in original.enabledKeywords)
                {
                    var keyword = reflectiveLitShader.keywordSpace.FindKeyword(originalKeyword.name);
                    if (keyword.isValid)
                        material.EnableKeyword(keyword);
                }
                material.renderQueue = original.renderQueue;
            }

            float baseSmoothness = smoothness ?? Mathf.Max(0.36f, original.GetFloat(SmoothnessId));
            material.SetFloat(SmoothnessId, Mathf.Lerp(Mathf.Clamp01(baseSmoothness), 1f, 0.2f));
            material.SetFloat(EnvironmentReflectionsId, 1f);
            material.SetFloat(SpecularHighlightsId, 1f);
            material.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            material.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
            return material;
        }

        private void OnEnable() => SetPreview(true);

        private void OnDisable() => SetPreview(false);

        private void OnDestroy()
        {
            foreach (var material in runtimeMaterials)
                Destroy(material);
        }

        private void Update()
        {
            if (Keyboard.current?.f7Key.wasPressedThisFrame != true)
                return;
            if (TryGetComponent(out VillaRenderPerformancePreview preview) && preview.BenchmarkRunning)
                return;
            SetPreview(!showGraded);
        }

        private void SetPreview(bool graded)
        {
            showGraded = graded;
            foreach (var surface in surfaces)
            {
                if (surface.renderer)
                    surface.renderer.sharedMaterials = graded ? surface.graded : surface.original;
            }
        }

        private void OnGUI()
        {
            if (VillaRenderPerformancePreview.PreviewUiHidden)
                return;

            string mode = showGraded ? "Shading preview" : "Original materials";
            GUI.Box(new Rect(12f, 12f, 340f, 26f), $"F7: {mode} ({surfaces.Count} renderers)");
        }
    }
}
