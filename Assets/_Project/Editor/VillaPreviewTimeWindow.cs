using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Rubber.World;

namespace Rubber.EditorTools
{
    public sealed class VillaPreviewTimeWindow : EditorWindow
    {
        private int hours = 12;
        private int minutes;

        [MenuItem("Rubber/Villa/Preview Time")]
        private static void Open() => GetWindow<VillaPreviewTimeWindow>("Villa Preview Time");

        private void OnInspectorUpdate() => Repaint();

        private void OnGUI()
        {
            var scene = SceneManager.GetActiveScene();
            if (!EditorApplication.isPlaying ||
                scene.path != "Assets/_Project/Scenes/Test/ModernVillaShadingPreview.unity")
            {
                EditorGUILayout.HelpBox("Open ModernVillaShadingPreview and enter Play Mode.", MessageType.Info);
                return;
            }

            var clock = Object.FindAnyObjectByType<VillaTimeOfDay>();
            if (!clock || clock.gameObject.scene != scene)
                return;

            int current = Mathf.FloorToInt(Mathf.Repeat(clock.hour, 24f) * 60f);
            EditorGUILayout.LabelField("Current time", $"{current / 60:00}:{current % 60:00}");
            hours = Mathf.Clamp(EditorGUILayout.IntField("Hour (0–23)", hours), 0, 23);
            minutes = Mathf.Clamp(EditorGUILayout.IntField("Minute (0–59)", minutes), 0, 59);
            if (GUILayout.Button("Set time and pause clock"))
            {
                clock.running = false;
                clock.SetHour(hours + minutes / 60f);
            }

            clock.running = EditorGUILayout.Toggle("Run day/night cycle", clock.running);
        }
    }
}
