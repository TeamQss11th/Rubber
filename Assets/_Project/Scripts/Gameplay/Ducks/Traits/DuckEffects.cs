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
    }
}
