using System.Collections;
using UnityEngine;

namespace Rubber.Gameplay.Ducks.Traits
{
    internal abstract class DuckTrait : IRubberDuckTrait
    {
        protected RubberDuckTraitContext context;
        public RubberDuckTraitExecution Init(RubberDuckTraitContext value)
        {
            context = value;
            return Setup();
        }

        protected abstract RubberDuckTraitExecution Setup();
        public virtual void OnInterval() { }
        public virtual TraitInteractionResult OnInteract(GameObject player) => TraitInteractionResult.Continue;

        protected Transform FindPart(string name)
        {
            foreach (var renderer in context.Renderers)
                if (renderer.name == name) return renderer.transform;
            Debug.LogWarning($"Missing duck part: {name}", context.Duck);
            return null;
        }
    }

    internal sealed class KnifeTrait : DuckTrait
    {
        private Transform knife;
        private Vector3 rest;
        private bool stabbing;

        protected override RubberDuckTraitExecution Setup()
        {
            knife = FindPart("Knife_Moving");
            if (knife) rest = knife.localPosition;
            return new(knife != null, -1f);
        }

        public override TraitInteractionResult OnInteract(GameObject player)
        {
            if (!stabbing) context.Duck.StartCoroutine(Stab());
            return TraitInteractionResult.Consumed;
        }

        private IEnumerator Stab()
        {
            stabbing = true;
            Sfx.Play("knife_out");
            Vector3 thrust = knife.parent.InverseTransformVector(context.Transform.forward * .18f);
            for (float t = 0; t < 1f && context.Duck.IsHeld; t += Time.deltaTime / .32f)
            {
                knife.localPosition = rest + thrust * Mathf.Sin(t * Mathf.PI);
                yield return null;
            }
            knife.localPosition = rest;
            Sfx.Play("knife_back");
            stabbing = false;
        }
    }

    internal sealed class GunTrait : DuckTrait
    {
        private Transform template;
        private float nextShot;

        protected override RubberDuckTraitExecution Setup()
        {
            template = FindPart("Projectile_Template");
            if (template) template.gameObject.SetActive(false);
            return new(template != null, -1f);
        }

        public override TraitInteractionResult OnInteract(GameObject player)
        {
            if (Time.time < nextShot) return TraitInteractionResult.Consumed;
            var camera = player.GetComponentInChildren<Camera>();
            if (!camera) return TraitInteractionResult.Continue;
            nextShot = Time.time + .22f;
            Sfx.Play("toy_launch");
            Vector3 origin = template.position;
            Vector3 direction = camera.transform.forward;
            var shot = Object.Instantiate(template, origin,
                Quaternion.FromToRotation(context.Transform.forward, direction) * template.rotation);
            shot.localScale = template.lossyScale * 1.5f;
            shot.gameObject.SetActive(true);
            Object.Destroy(shot.gameObject, 2f);
            context.Duck.StartCoroutine(Fly(shot, direction));
            return TraitInteractionResult.Consumed;
        }

        private static IEnumerator Fly(Transform shot, Vector3 direction)
        {
            while (shot)
            {
                float distance = 10f * Time.deltaTime;
                if (Physics.Raycast(shot.position, direction, out var hit, distance, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore))
                {
                    Sfx.Play("toy_hit", hit.point);
                    Object.Destroy(shot.gameObject);
                    yield break;
                }
                shot.position += direction * distance;
                yield return null;
            }
        }
    }

    internal sealed class ChickenTrait : DuckTrait, System.IDisposable
    {
        private AudioSource source;
        private AudioClip squeak;

        protected override RubberDuckTraitExecution Setup()
        {
            source = context.Duck.gameObject.AddComponent<AudioSource>();
            source.spatialBlend = 1f;
            source.playOnAwake = false;
            source.clip = context.Duck.Data.UniqueSound;
            if (!source.clip)
            {
                squeak = MakeSqueak();
                source.clip = squeak;
            }
            return new(true, -1f);
        }

        private static AudioClip MakeSqueak()
        {
            const int rate = 24000;
            var samples = new float[rate * 3 / 4];
            float phase = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / samples.Length;
                float pitch = 380 + 480 * Mathf.Exp(-5 * t) + 85 * Mathf.Sin(22 * t) + 25 * Mathf.Sin(117 * t);
                phase += 2 * Mathf.PI * pitch / rate;
                float envelope = Mathf.Clamp01(t * 45) * Mathf.Clamp01((1 - t) * 6);
                samples[i] = envelope * (.34f * Mathf.Sin(phase) + .19f * Mathf.Sin(2 * phase)
                    + .12f * Mathf.Sin(3 * phase) + .07f * Mathf.Sin(5 * phase));
            }
            var clip = AudioClip.Create("Rubber chicken squeak", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public override TraitInteractionResult OnInteract(GameObject player)
        {
            if (Sfx.Near(context.Transform.position))
            {
                Sfx.Play("chicken", context.Transform.position);
                return TraitInteractionResult.Consumed;
            }
            source.volume = GameSettingsUI.SfxVolume;
            source.Play();
            return TraitInteractionResult.Consumed;
        }

        public void Dispose()
        {
            if (squeak) Object.Destroy(squeak);
        }
    }
}
