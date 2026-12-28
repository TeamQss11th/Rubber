using UnityEngine;
using UnityEngine.UI;

namespace Rubber.Core
{
    // A small enamel pin behind the game's existing duck icon.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class HomecomingBadge : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            float scale = Mathf.Min(rect.width, rect.height) * .5f;
            void Fan(Vector2 center, float radius, Color32 tint, int steps = 48)
            {
                int first = mesh.currentVertCount;
                void Point(Vector2 p) => mesh.AddVert(rect.center + scale * p, tint, Vector2.zero);
                Point(center);
                for (int i = 0; i < steps; i++)
                {
                    float angle = -i * (2 * Mathf.PI / steps);
                    float r = steps == 8 && i % 2 == 1 ? radius * .34f : radius;
                    Point(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r);
                    mesh.AddTriangle(first, first + 1 + i, first + 1 + (i + 1) % steps);
                }
            }
            var gold = new Color32(255, 202, 89, 255);
            Fan(new Vector2(0, -.04f), .96f, new Color32(97, 67, 36, 255));
            Fan(Vector2.zero, .96f, gold);
            Fan(Vector2.zero, .85f, new Color32(26, 85, 88, 255));
            Fan(new Vector2(.69f, .69f), .31f, gold, 8);
            Fan(new Vector2(-.57f, .42f), .16f, gold, 8);
            Fan(new Vector2(.96f, .26f), .13f, new Color32(255, 248, 210, 255), 8);
        }
    }
}
