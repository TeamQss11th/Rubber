#if UNITY_EDITOR
using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Rubber.Gameplay.Ducks
{
    // Draw directly in the existing player's Game view, without changing the scene.
    internal sealed class DuckLocationGuide
    {
        private static readonly Color Ink = new(.035f, .09f, .13f, .91f);
        private static readonly Color Gold = new(1f, .81f, .27f);
        private static readonly Color Mint = new(.49f, 1f, .92f);
        private RubberDuckInteractable[] ducks = Array.Empty<RubberDuckInteractable>();
        private int selected = -1;
        private GUIStyle label;
        public bool Visible { get; private set; }

        private static bool Available(RubberDuckInteractable d) =>
            d && d.isActiveAndEnabled && !d.IsHeld && !d.IsReturned;

        public void Update(Transform player)
        {
            var keys = Keyboard.current;
            if (keys != null && keys.hKey.wasPressedThisFrame)
            {
                if (!Visible || !keys.shiftKey.isPressed) Toggle(player);
                else Nearest(player.position);
            }
            if (!Visible) return;

            if (selected < 0 || !Available(ducks[selected])) Nearest(player.position);
            if (selected < 0 || keys == null) return;
            if (keys.commaKey.wasPressedThisFrame) Step(-1);
            if (keys.periodKey.wasPressedThisFrame) Step(1);
        }

        private void Toggle(Transform player)
        {
            Visible = !Visible;
            if (!Visible)
            {
                ducks = Array.Empty<RubberDuckInteractable>();
                selected = -1;
                return;
            }

            ducks = Array.FindAll(UnityEngine.Object.FindObjectsByType<RubberDuckInteractable>(),
                d => d.gameObject.scene == player.gameObject.scene);
            // Scene names contain the placement numbers, independent of inventory IDs.
            Array.Sort(ducks, (a, b) => string.CompareOrdinal(a.name, b.name));
            Nearest(player.position);
        }

        private void Nearest(Vector3 origin)
        {
            selected = -1;
            float best = float.PositiveInfinity;
            for (int i = 0; i < ducks.Length; ++i)
            {
                if (!Available(ducks[i])) continue;
                float distance = (ducks[i].transform.position - origin).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                selected = i;
            }
        }

        private void Step(int direction)
        {
            for (int n = 1; n <= ducks.Length; ++n)
            {
                int i = (selected + n * direction + ducks.Length) % ducks.Length;
                if (!Available(ducks[i])) continue;
                selected = i;
                return;
            }
        }

        public void Draw(Camera camera, Vector3 player)
        {
            if (!camera) return;
            label ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold,
                padding = new RectOffset(), normal = { textColor = Color.white }
            };
            Color old = GUI.color;
            int depth = GUI.depth;
            Matrix4x4 matrix = GUI.matrix;
            GUI.depth = -100;
            float scale = Mathf.Min(Screen.width / 480f, Mathf.Max(1f, Screen.height / 900f));
            GUI.matrix = matrix * Matrix4x4.Scale(new Vector3(scale, scale, 1));
            Vector2 screenSize = new Vector2(Screen.width, Screen.height) / scale;
            Vector2 center = screenSize * .5f;
            float width = 440;
            var anchor = new Vector2(center.x, screenSize.y - 122);
            var panel = new Rect(center.x - width * .5f, anchor.y, width, 62);
            Vector2 limit = new(Mathf.Max(1, center.x - 32), Mathf.Max(1, center.y - 149));
            Vector2 target = default;
            bool onScreen = false;
            int remaining = 0;
            for (int i = 0; i < ducks.Length; ++i)
            {
                var duck = ducks[i];
                if (!Available(duck)) continue;
                remaining++;
                var point = duck.TryGetComponent(out Rigidbody body)
                    ? body.worldCenterOfMass : duck.transform.position;
                var screen = camera.WorldToScreenPoint(point);
                Vector2 pos = new Vector2(screen.x, Screen.height - screen.y) / scale;
                if (i != selected)
                {
                    if (screen.z > 0 && pos.x >= 14 && pos.x < screenSize.x - 14 &&
                        pos.y >= 30 && pos.y < anchor.y && (pos - center).sqrMagnitude > 600)
                    {
                        Line(pos, pos + Vector2.down * 11, 2, Mint);
                        Badge(new Rect(pos.x - 12, pos.y - 29, 24, 18), $"{i + 1:00}", Mint, 12);
                    }
                    continue;
                }

                var offset = pos - center;
                onScreen = screen.z > 0 && Mathf.Abs(offset.x) < limit.x && pos.y > 38 && pos.y < anchor.y - 24;
                if (onScreen) target = pos;
                else
                {
                    // A point behind the camera projects to the opposite side of the screen.
                    if (screen.z <= 0)
                    {
                        var local = camera.transform.InverseTransformPoint(point);
                        offset = new Vector2(local.x, Mathf.Abs(local.z) * .35f - local.y);
                    }
                    if (offset.sqrMagnitude < .001f) offset = Vector2.up;
                    float vertical = offset.y < 0 ? Mathf.Max(1, center.y - 38) : limit.y;
                    target = center + offset / Mathf.Max(Mathf.Abs(offset.x) / limit.x, Mathf.Abs(offset.y) / vertical);
                }
            }

            string title = "추적할 오리 없음";
            if (selected >= 0 && Available(ducks[selected]))
            {
                var d = ducks[selected];
                var delta = d.transform.position - player;
                var name = d.Data ? d.Data.DisplayName : d.name;
                string height = Mathf.Abs(delta.y) < 1.2f ? "같은 높이" :
                    $"{Mathf.Abs(delta.y):0.0} m {(delta.y > 0 ? "위" : "아래")}";
                title = $"{selected + 1:00}  {name}    {delta.magnitude:0.0} m    {height}";
                var dir = (target - anchor).normalized;
                Line(anchor, target - dir * 11, 4, new Color(0, .04f, .06f, .65f));
                Line(anchor, target - dir * 11, 2, Gold);
                if (!onScreen)
                {
                    dir = (target - center).normalized;
                    var side = new Vector2(-dir.y, dir.x);
                    Line(target + dir * 13, target + side * 8, 4, Gold);
                    Line(target + dir * 13, target - side * 8, 4, Gold);
                }
                else
                {
                    for (int j = 0; j < 4; j++)
                    {
                        Vector2 corner = new(j < 2 ? -1 : 1, j % 2 == 0 ? -1 : 1);
                        var start = target + corner * 10;
                        Line(start, start - Vector2.right * corner.x * 7, 3, Gold);
                        Line(start, start - Vector2.up * corner.y * 7, 3, Gold);
                    }
                }
            }
            Badge(new Rect(panel.x, panel.y, width, 34), title, Gold, 16);
            Badge(new Rect(panel.x, panel.y + 34, width, 28),
                $"추적 가능 {remaining}     ,  .  이전 / 다음     Shift+H  가장 가까운 오리     H  끄기", Mint, 12);
            GUI.color = old;
            GUI.depth = depth;
            GUI.matrix = matrix;
        }

        private void Badge(Rect rect, string text, Color color, int size)
        {
            GUI.color = Ink;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = color;
            label.fontSize = size;
            GUI.Label(rect, text, label);
        }

        private static void Line(Vector2 a, Vector2 b, float width, Color color)
        {
            var delta = b - a;
            var matrix = GUI.matrix;
            GUI.color = color;
            var angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            GUI.matrix = matrix * Matrix4x4.TRS(a, Quaternion.Euler(0, 0, angle), Vector3.one);
            GUI.DrawTexture(new Rect(0, -width * .5f, delta.magnitude, width), Texture2D.whiteTexture);
            GUI.matrix = matrix;
        }
    }
}
#endif
