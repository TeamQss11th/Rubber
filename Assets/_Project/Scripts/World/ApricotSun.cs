using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Rubber.World
{
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Light))]
    public sealed class ApricotSun : MonoBehaviour
    {
        [Tooltip("0 = late afternoon (1), 1 = clear midday (2). Disable this component for manual lighting.")]
        [SerializeField, Range(0, 1)] private float daylight;
        [SerializeField] private ReflectionProbe courtyard;
        [SerializeField] private Cubemap afternoonReflection;
        [SerializeField] private Cubemap middayReflection;

        private float applied;

        private void OnEnable() => applied = -1;

        private void Update()
        {
            // RenderSettings belongs to the active scene, including during additive editing.
            if (gameObject.scene != SceneManager.GetActiveScene())
            {
                applied = -1;
                return;
            }

            if (Application.IsPlaying(gameObject) && Keyboard.current is Keyboard keyboard)
            {
                if (keyboard.digit1Key.wasPressedThisFrame) daylight = 0;
                if (keyboard.digit2Key.wasPressedThisFrame) daylight = 1;
            }

            if (applied == daylight) return;
            applied = daylight;

            // Use the nearest baked lighting state without rendering six new views at runtime.
            var reflection = daylight < .5f ? afternoonReflection : middayReflection;
            if (courtyard && reflection && courtyard.customBakedTexture != reflection)
                courtyard.customBakedTexture = reflection;

            var sun = GetComponent<Light>();
            transform.rotation = Quaternion.Euler(Mathf.Lerp(26, 55, daylight), Mathf.Lerp(101, 119, daylight), 0);
            sun.color = Color.Lerp(new Color(1, .766f, .675f), new Color(1, .945f, .865f), daylight);
            sun.intensity = Mathf.Lerp(2.35f, 1.95f, daylight);
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(.51f, .411f, .47f), new Color(.57f, .65f, .75f), daylight);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(.46f, .28f, .29f), new Color(.53f, .46f, .46f), daylight);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(.42f, .25f, .2f), new Color(.52f, .395f, .31f), daylight);
            RenderSettings.fogColor = Color.Lerp(new Color(.93f, .79f, .71f), new Color(.72f, .87f, .95f), daylight);
        }
    }
}
