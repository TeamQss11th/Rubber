using Rubber.World;
using UnityEngine;

namespace Rubber.Gameplay.Ducks.Traits
{
    internal sealed class FireTrait : DuckTrait
    {
        private VillaDuckBuoyancy buoyancy;
        private GameObject burning, cinder;
        private Light glow;
        private bool spent;

        protected override RubberDuckTraitExecution Setup()
        {
            buoyancy = context.Duck.GetComponent<VillaDuckBuoyancy>();
            burning = context.Transform.Find("Visual/FireDuck").gameObject;
            cinder = context.Transform.Find("Visual/CinderDuck").gameObject;
            var volume = new GameObject("Ember volume");
            volume.transform.SetParent(burning.transform, false);
            volume.transform.SetPositionAndRotation(context.Transform.TransformPoint(0, .264f, 0),
                context.Transform.rotation);
            volume.transform.localScale = Vector3.one * .58f;
            volume.AddComponent<EmberVolume>().Initialize(context.Rigidbody);
            glow = new GameObject("Ember light").AddComponent<Light>();
            glow.transform.SetParent(burning.transform, false);
            glow.transform.position = context.Transform.TransformPoint(0, .28f, .225f);
            glow.type = LightType.Point;
            glow.color = new Color(1f, .57f, .19f);
            glow.range = .66f;
            glow.shadows = LightShadows.None;
            glow.intensity = .067f;
            var sparks = DuckEffects.Create(burning.transform, DuckEffect.Flame);
            sparks.name = "Floating embers";
            sparks.transform.SetPositionAndRotation(context.Transform.TransformPoint(0, .16f, -.04f),
                context.Transform.rotation * Quaternion.Euler(-90, 0, 0));
            var main = sparks.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.19f, .46f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.35f, .82f);
            main.startSize = new ParticleSystem.MinMaxCurve(.003f, .009f);
            main.startColor = new Color(1f, .68f, .2f);
            var shape = sparks.shape;
            shape.angle = 22f;
            shape.radius = .095f;
            var rate = sparks.emission;
            rate.rateOverTime = 19;
            var noise = sparks.noise;
            noise.enabled = true;
            noise.strength = .075f;
            noise.frequency = 3f;
            noise.scrollSpeed = .46f;
            return new(false, 0f);
        }

        public override void OnInterval()
        {
            if (spent) return;
            Vector3 at = context.Transform.position;
            var pool = VillaPoolWater.FindAt(at);
            if ((buoyancy && buoyancy.IsFloating) || (pool && at.y <= pool.Height))
            {
                spent = true;
                Sfx.Stop("ember_loop", context.Transform);
                Sfx.Play("ember_hiss", at, .52f, minDistance: 4f);
                burning.SetActive(false);
                cinder.SetActive(true);
                var steam = DuckEffects.Create(context.Transform, DuckEffect.Steam);
                steam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = steam.main;
                main.loop = false;
                main.playOnAwake = false;
                main.startSpeed = new ParticleSystem.MinMaxCurve(.32f, .74f);
                main.startLifetime = new ParticleSystem.MinMaxCurve(.32f, .85f);
                var shape = steam.shape;
                shape.radius = .092f;
                shape.angle = 28;
                var emission = steam.emission;
                emission.enabled = false;
                steam.Emit(18);
                Object.Destroy(steam.gameObject, 1.2f);
                return;
            }
            glow.intensity = .048f + .041f * Mathf.PerlinNoise(Time.time * 6f, .38f);
            Sfx.Loop("ember_loop", context.Transform, context.Duck.IsHeld ? .29f : .36f);
        }
    }
}
