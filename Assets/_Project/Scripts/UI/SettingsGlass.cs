using UnityEngine;
using UnityEngine.UI;

namespace Rubber.UI
{
    // Capture the scene only when the settings drawer opens. A paused camera
    // does not need a full-screen blur pass every frame.
    [RequireComponent(typeof(RawImage))]
    internal sealed class SettingsGlass : MonoBehaviour
    {
        RawImage pane;
        Material glass;
        RenderTexture backdrop;

        void Awake()
        {
            pane = GetComponent<RawImage>();
            glass = new Material(Resources.Load<Shader>("PoolSettings/Glass"));
            pane.material = glass;
        }

        void OnEnable()
        {
            OnRectTransformDimensionsChange();
            var camera = Camera.main;
            pane.texture = Texture2D.blackTexture;
            if (!camera) return;

            var descriptor = new RenderTextureDescriptor(Mathf.Max(Screen.width / 5, 16),
                Mathf.Max(Screen.height / 5, 16), RenderTextureFormat.ARGB32, 24)
            {
                useMipMap = true, autoGenerateMips = false
            };
            backdrop = RenderTexture.GetTemporary(descriptor);
            backdrop.filterMode = FilterMode.Bilinear;
            backdrop.wrapMode = TextureWrapMode.Clamp;
            var original = camera.targetTexture;
            var active = RenderTexture.active;
            try
            {
                camera.targetTexture = backdrop;
                camera.Render();
                backdrop.GenerateMips();
                pane.texture = backdrop;
            }
            finally
            {
                camera.targetTexture = original;
                RenderTexture.active = active;
            }
        }

        void OnRectTransformDimensionsChange()
        {
            if (!glass) return;
            var size = pane.rectTransform.rect.size;
            glass.SetVector("_Size", new Vector4(size.x, size.y, 0, 0));
        }

        void OnDisable()
        {
            if (!backdrop) return;
            pane.texture = null;
            RenderTexture.ReleaseTemporary(backdrop);
            backdrop = null;
        }

        void OnDestroy()
        {
            if (glass) Destroy(glass);
        }
    }
}
