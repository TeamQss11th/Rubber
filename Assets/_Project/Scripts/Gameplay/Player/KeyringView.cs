using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Rubber.Gameplay.Player
{
    // Render only the accessory into a small, transparent, depth-tested surface.
    // The main camera's TAA has no valid world motion vectors for a screen-space prop.
    internal sealed class KeyringView : System.IDisposable
    {
        readonly struct Part
        {
            public readonly Mesh mesh;
            public readonly Material[] materials;
            public readonly Matrix4x4 local;

            public Part(MeshFilter filter)
            {
                mesh = filter.sharedMesh;
                materials = filter.GetComponent<MeshRenderer>().sharedMaterials;
                var t = filter.transform;
                local = Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale);
            }
        }

        readonly Part[] parts;
        readonly RawImage image;
        readonly Canvas overlay;
        readonly MaterialPropertyBlock tint = new();
        readonly CommandBuffer commands = new() { name = "Duck keyring" };
        RenderTexture target;

        public KeyringView(Transform owner)
        {
            var prefab = Resources.Load<GameObject>("DuckKeyring");
            parts = System.Array.ConvertAll(prefab.GetComponentsInChildren<MeshFilter>(), filter => new Part(filter));

            overlay = new GameObject("Keyring overlay", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            overlay.transform.SetParent(owner, false);
            overlay.renderMode = RenderMode.ScreenSpaceOverlay;
            overlay.sortingOrder = -1;
            image = new GameObject("Pendant", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            image.raycastTarget = false;
            var rect = image.rectTransform;
            rect.SetParent(overlay.transform, false);
            rect.anchorMin = rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(.5f, 1);
        }

        public void Show(Color color)
        {
            tint.SetColor("_Tint", color);
            overlay.gameObject.SetActive(true);
        }

        public void Draw(Quaternion rotation, float amount)
        {
            float h = Screen.height;
            var rect = image.rectTransform;
            rect.sizeDelta = Vector2.one * (.25f * h);
            rect.anchoredPosition = new Vector2(-.155f * h, (1 - amount) * .23f * h);

            int size = Mathf.Clamp(Mathf.CeilToInt(h * .25f), 192, 640);
            if (!target || target.width != size)
            {
                ReleaseTarget();
                var descriptor = new RenderTextureDescriptor(size, size, RenderTextureFormat.ARGB32, 24)
                    { msaaSamples = 4 };
                descriptor.msaaSamples = SystemInfo.GetRenderTextureSupportedMSAASampleCount(descriptor);
                target = RenderTexture.GetTemporary(descriptor);
                target.wrapMode = TextureWrapMode.Clamp;
                target.filterMode = FilterMode.Bilinear;
                image.texture = target;
            }

            commands.Clear();
            commands.SetRenderTarget(target);
            commands.ClearRenderTarget(true, true, Color.clear);
            var pose = Matrix4x4.Rotate(rotation);
            foreach (var part in parts)
            {
                var model = pose * part.local;
                for (int i = 0; i < part.materials.Length; i++)
                    commands.DrawMesh(part.mesh, model, part.materials[i], i, 0, tint);
            }
            Graphics.ExecuteCommandBuffer(commands);
        }

        public void Hide()
        {
            if (overlay) overlay.gameObject.SetActive(false);
            ReleaseTarget();
        }

        void ReleaseTarget()
        {
            if (!target) return;
            if (image) image.texture = null;
            RenderTexture.ReleaseTemporary(target);
            target = null;
        }

        public void Dispose()
        {
            ReleaseTarget();
            commands.Release();
            if (overlay) Object.Destroy(overlay.gameObject);
        }
    }
}
