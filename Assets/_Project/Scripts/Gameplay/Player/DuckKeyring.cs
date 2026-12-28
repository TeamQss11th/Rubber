using Rubber.Gameplay.Ducks;
using UnityEngine;

namespace Rubber.Gameplay.Player
{
    [DisallowMultipleComponent]
    public sealed class DuckKeyring : MonoBehaviour
    {
        [SerializeField, Min(0)] float cooldown = 3f;
        [SerializeField, Min(0)] float intensity = 1.85f;
        [SerializeField, Min(1)] float range = 6.5f;

        // Keep some green or blue in even the warmest colours for visibility.
        static readonly Color[] Palette =
        {
            new Color32(255, 104, 100, 255), new Color32(255, 161, 75, 255),
            new Color32(255, 222, 90, 255), new Color32(94, 241, 157, 255),
            new Color32(90, 226, 251, 255), new Color32(118, 152, 255, 255),
            new Color32(211, 131, 255, 255)
        };

        PlayerDuckCarrier hands;
        PlayerRest rest;
        Camera view;
        Light beam;
        KeyringView charm;
        float readyAt, progress, swing, velocity;
        static readonly int Origin = Shader.PropertyToID("_KeyringOrigin");
        static readonly int Direction = Shader.PropertyToID("_KeyringDirection");
        static readonly int Radiance = Shader.PropertyToID("_KeyringRadiance");
        Quaternion previous;
        public bool IsOut { get; private set; }
        public float Remaining => Mathf.Max(0, readyAt - Time.time);
        public float HintUntil { get; private set; }

        void Awake()
        {
            view = GetComponentInChildren<Camera>(true);
            hands = GetComponent<PlayerDuckCarrier>();
            rest = GetComponent<PlayerRest>();
        }

        void Build()
        {
            charm = new KeyringView(transform);
            beam = new GameObject("Keyring glow", typeof(Light)).GetComponent<Light>();
            beam.transform.SetParent(view.transform, false);
            beam.transform.localPosition = new Vector3(.08f, .04f, .08f);
            beam.transform.localRotation = Quaternion.Euler(8, 0, 0);
            beam.type = LightType.Spot;
            beam.shadows = LightShadows.None;
            beam.spotAngle = 84;
            beam.innerSpotAngle = 32;
            beam.range = range;
            beam.intensity = 0;
        }

        public void Toggle()
        {
            if (!isActiveAndEnabled || !view || Time.timeScale == 0) return;
            if (IsOut)
            {
                Stow();
                return;
            }
            if (Remaining > 0 || (rest && rest.IsResting)) return;
            if (hands && hands.IsHoldingDuck)
            {
                NotifyBlocked();
                return;
            }
            if (charm == null) Build();
            var color = Palette[Random.Range(0, Palette.Length)];
            charm.Show(color);
            beam.color = Color.Lerp(color, Color.white, .22f);
            previous = view.transform.rotation;
            swing = -9;
            velocity = 0;
            HintUntil = 0;
            IsOut = true;
            beam.enabled = true;
            Sfx.Play("keyring", gain: .48f, delay: .035f);
        }

        public void NotifyBlocked()
        {
            HintUntil = Time.time + 1.7f;
            Sfx.Play("grab_busy", gain: .32f, gap: .6f);
        }

        void Stow()
        {
            IsOut = false;
            readyAt = Time.time + cooldown;
            HintUntil = 0;
            Sfx.Play("ui_off", gain: .22f);
        }

        void LateUpdate()
        {
            if (charm == null || !view || Time.timeScale == 0 || !beam.enabled) return;
            if (IsOut && rest && rest.IsResting) Stow();
            float dt = Mathf.Min(Time.deltaTime, .05f);
            progress = Mathf.MoveTowards(progress, IsOut ? 1 : 0, dt / (IsOut ? .36f : .22f));
            float amount = Mathf.SmoothStep(0, 1, progress);
            beam.intensity = intensity * amount;
            if (progress == 0)
            {
                Shader.SetGlobalVector(Radiance, Vector4.zero);
                beam.enabled = false;
                charm.Hide();
                return;
            }
            // Meadow's custom lighting does not sample URP additional lights.
            var origin = beam.transform.position;
            Shader.SetGlobalVector(Origin, new Vector4(origin.x, origin.y, origin.z, 1f / (beam.range * beam.range)));
            Shader.SetGlobalVector(Direction, beam.transform.forward);
            Shader.SetGlobalVector(Radiance, beam.color.linear * beam.intensity);

            // A damped pendulum reacts to changes in view direction without moving the beam.
            var delta = Quaternion.Inverse(previous) * view.transform.rotation;
            previous = view.transform.rotation;
            velocity -= Mathf.Clamp(Mathf.DeltaAngle(0, delta.eulerAngles.y), -12, 12) * 2.8f;
            velocity += (-72 * swing - 6.5f * velocity) * dt;
            swing = Mathf.Clamp(swing + velocity * dt, -17, 17);
            float idle = Mathf.Sin(Time.time * 2.1f);
            charm.Draw(Quaternion.Euler(0, idle * 4, swing + idle * 1.4f), amount);
        }

        void OnDisable()
        {
            IsOut = false;
            progress = 0;
            Shader.SetGlobalVector(Radiance, Vector4.zero);
            charm?.Hide();
            if (beam) beam.enabled = false;
        }

        void OnDestroy()
        {
            charm?.Dispose();
            if (beam) Destroy(beam.gameObject);
        }
    }
}
