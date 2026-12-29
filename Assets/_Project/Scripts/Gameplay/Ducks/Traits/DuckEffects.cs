using UnityEngine;

namespace Rubber.Gameplay.Ducks.Traits
{
    internal sealed class SteamTrait : DuckTrait
    {
        protected override RubberDuckTraitExecution Setup()
        {
            DuckEffects.Create(context.Transform, DuckEffect.Steam);
            return new(false, -1f);
        }
    }

    internal enum DuckEffect { Steam, Flame }

    internal static class DuckEffects
    {
        // Reuse one world-space emitter so an earlier splash stays behind the sinking duck.
        public static void Impact(ref ParticleSystem burst, Transform owner, Vector3 point,
            Vector3 normal, float strength, bool water)
        {
            if (!burst)
            {
                var node = new GameObject("Steel impact");
                node.transform.SetParent(owner, false);
                burst = node.AddComponent<ParticleSystem>();
                burst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = burst.main;
                main.playOnAwake = false;
                main.loop = false;
                main.duration = .8f;
                main.maxParticles = 48;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.gravityModifier = .92f;
                var emission = burst.emission;
                emission.enabled = false;
                var shape = burst.shape;
                shape.enabled = false;
                var size = burst.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0));
                node.GetComponent<ParticleSystemRenderer>().sharedMaterial = Resources.Load<Material>("DuckParticles");
            }

            if (!burst.isPlaying) burst.Play();
            int count = Mathf.RoundToInt(water ? 12 + 17 * strength : 4 + 6 * strength);
            var frame = Quaternion.FromToRotation(Vector3.up, normal);
            var color = water ? new Color(.67f, .93f, 1f, .86f) : new Color(1f, .79f, .52f, .81f);
            for (int i = 0; i < count; i++)
            {
                float angle = i * 2.39996f;
                var radial = frame * new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                float lift = (water ? 1.65f : .82f) * (1 + .8f * strength) * Random.Range(.55f, 1f);
                burst.Emit(new ParticleSystem.EmitParams
                {
                    position = point + normal * .016f + radial * (water ? .126f : .01f),
                    velocity = normal * lift + radial * Random.Range(.37f, 1.28f),
                    startLifetime = (water ? .22f : .13f) * lift,
                    startSize = Random.Range(.023f, .059f) * (water ? 1.6f : 1),
                    startColor = color
                }, 1);
            }
        }

        public static ParticleSystem Create(Transform parent, DuckEffect effect)
        {
            bool steam = effect == DuckEffect.Steam;
            bool flame = effect == DuckEffect.Flame;
            var emitter = new GameObject(effect.ToString());
            emitter.transform.SetParent(parent, false);
            emitter.transform.localPosition = steam ? new Vector3(0, .17f, -.055f) : Vector3.zero;
            emitter.transform.localRotation = Quaternion.Euler(flame ? 90 : -90, 0, 0);
            var particles = emitter.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.startLifetime = flame ? .26f : 1f;
            main.startSpeed = flame ? .8f : .28f;
            main.startSize = steam ? .15f : .085f;
            main.simulationSpace = steam ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.maxParticles = 90;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = steam ? .03f : .045f;
            shape.radiusThickness = 1f;
            shape.angle = steam ? 15 : 5;
            var emission = particles.emission;
            emission.rateOverTime = steam ? 10 : 90;
            var colors = particles.colorOverLifetime;
            colors.enabled = true;
            var gradient = new Gradient();
            Color end = steam ? Color.white : new Color(1,.2f,.01f);
            gradient.SetKeys(new[] { new GradientColorKey(Color.white,0), new GradientColorKey(end,.55f) },
                new[] { new GradientAlphaKey(0,0), new GradientAlphaKey(steam ? .24f : 1,.18f),
                        new GradientAlphaKey(0,1) });
            colors.color = gradient;
            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0,steam ? .3f : 1,1,steam ? 1.4f : .25f));
            emitter.GetComponent<ParticleSystemRenderer>().sharedMaterial = Resources.Load<Material>("DuckParticles");
            particles.Play();
            return particles;
        }

        public static ParticleSystem HoverPlume(Transform parent, bool core)
        {
            var plume = Create(parent, DuckEffect.Flame);
            plume.name = core ? "Hover core" : "Hover flare";
            plume.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = plume.main;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.13f, .19f);
            main.startSize = core ? .066f : .123f;
            var shape = plume.shape;
            shape.radius = core ? .015f : .046f;
            shape.angle = core ? 3f : 10f;
            var emission = plume.emission;
            emission.rateOverTime = core ? 165 : 120;
            var colors = plume.colorOverLifetime;
            var tint = new Gradient();
            tint.SetKeys(new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(core ? new Color(.56f, .94f, 1f) : new Color(1f, .68f, .12f), .31f),
                new GradientColorKey(core ? new Color(.08f, .47f, 1f) : new Color(1f, .17f, .015f), .8f)
            }, new[]
            {
                new GradientAlphaKey(.45f, 0f),
                new GradientAlphaKey(core ? 1f : .62f, .24f),
                new GradientAlphaKey(0f, 1f)
            });
            colors.color = tint;
            var renderer = plume.GetComponent<ParticleSystemRenderer>();
            renderer.sortingOrder = core ? 1 : 0;
            var properties = new MaterialPropertyBlock();
            properties.SetFloat("_ThrusterGlow", core ? 2.1f : .65f);
            renderer.SetPropertyBlock(properties);
            return plume;
        }

        public static ParticleSystem HoverSparks(Transform parent)
        {
            var sparks = Create(parent, DuckEffect.Flame);
            sparks.name = "Hover sparks";
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = sparks.main;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.09f, .15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.45f, 2.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(.009f, .018f);
            main.maxParticles = 12;
            var shape = sparks.shape;
            shape.radius = .05f;
            shape.angle = 24f;
            var renderer = sparks.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 1.4f;
            renderer.velocityScale = .01f;
            return sparks;
        }
    }
}
