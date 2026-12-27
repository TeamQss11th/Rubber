using Rubber.Gameplay.Ducks;
using UnityEngine;
using UnityEngine.UI;

namespace Rubber.Gameplay.Interaction
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Canvas))]
    public sealed class InteractionReticle : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float size = 6f;
        [SerializeField] private Color color = Color.white;
        [SerializeField] private PlayerDuckCarrier carrier;
        private Image fill, pulse;
        private Sprite ring, thickRing;
        private float fullSince = float.NegativeInfinity;

        private void Awake()
        {
            Canvas canvas = GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            if (!carrier) carrier = FindFirstObjectByType<PlayerDuckCarrier>();
            CreateImage("Interaction Center Dot", size, color);
            if (!carrier) return;

            ring = CreateRing(41f, 4f);
            thickRing = CreateRing(41f, 6f);
            float diameter = Mathf.Max(42f, size * 7f);
            fill = CreateImage("Throw Charge", diameter, Color.white);
            fill.sprite = ring;
            pulse = CreateImage("Full Charge Pulse", diameter, Color.white);
            pulse.sprite = thickRing;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Radial360;
            fill.fillOrigin = (int)Image.Origin360.Top;
            fill.fillClockwise = true;
            pulse.enabled = fill.enabled = false;
        }

        private Image CreateImage(string label, float diameter, Color tint)
        {
            var dot = new GameObject(label, typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image));
            dot.transform.SetParent(transform, false);
            var rect = (RectTransform)dot.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.one * diameter;
            var image = dot.GetComponent<Image>();
            image.color = tint;
            image.raycastTarget = false;
            return image;
        }

        private static Sprite CreateRing(float centerRadius, float halfWidth)
        {
            const int width = 96;
            var texture = new Texture2D(width, width, TextureFormat.RGBA32, false)
                { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < width; y++)
            for (int x = 0; x < width; x++)
            {
                float radius = new Vector2(x - 47.5f, y - 47.5f).magnitude;
                float alpha = Mathf.Clamp01(.5f + (halfWidth - Mathf.Abs(radius - centerRadius)) * .5f);
                texture.SetPixel(x, y, new Color(1, 1, 1, alpha));
            }
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, width, width), Vector2.one * .5f,
                100f, 0, SpriteMeshType.FullRect);
        }

        private void LateUpdate()
        {
            if (!fill) return;
            fill.enabled = carrier && carrier.IsCharging;
            if (!fill.enabled || carrier.Charge < 1f)
            {
                fullSince = float.NegativeInfinity;
                pulse.enabled = false;
                if (fill.enabled) fill.fillAmount = carrier.Charge;
                return;
            }
            fill.fillAmount = carrier.Charge;
            if (float.IsNegativeInfinity(fullSince)) fullSince = Time.time;
            float progress = (Time.time - fullSince) / .22f;
            pulse.enabled = progress < 1f;
            if (pulse.enabled)
                pulse.color = new Color(1f, 1f, 1f, Mathf.Sin(progress * Mathf.PI));
        }

        private void OnDestroy()
        {
            ReleaseRing(ring);
            ReleaseRing(thickRing);
        }

        private static void ReleaseRing(Sprite sprite)
        {
            if (!sprite) return;
            Destroy(sprite.texture);
            Destroy(sprite);
        }
    }
}
