using System.Collections;
using UnityEngine;

namespace Rubber.Gameplay.Ducks.Traits
{
    internal sealed class SingerTrait : DuckTrait, System.IDisposable
    {
        // Mozart K. 265, opening theme, upper voice without repeats.
        // Mozarts Werke XXI/6, Breitkopf & Härtel, Leipzig 1878, plate W.A.M. 265.
        // Each beat is a semitone offset from C, with -1 for a held beat.
        private static readonly int[] Theme =
        {
            0, 0, 7, 7, 9, 9, 7, -1, 5, 5, 4, 4, 2, 2, 0, -1,
            7, 7, 5, 5, 4, 4, 2, -1, 7, 7, 5, 5, 4, 4, 2, -1,
            0, 0, 7, 7, 9, 9, 7, -1, 5, 5, 4, 4, 2, 2, 0
        };

        private AudioSource voice;
        private AudioClip quack;
        private Coroutine song;

        protected override RubberDuckTraitExecution Setup()
        {
            // duck_2001_02 has two calls. Isolate its steady, roughly 1050 Hz opening quack.
            var clip = context.Duck.Data.UniqueSound;
            if (!clip || !clip.LoadAudioData()) return new(false, -1f);
            int frames = Mathf.Min(clip.samples, Mathf.RoundToInt(.09f * clip.frequency));
            var samples = new float[frames * clip.channels];
            if (!clip.GetData(samples, 0)) return new(false, -1f);
            int fade = samples.Length / 10;
            for (int i = 0; i < fade; i++)
                samples[samples.Length - 1 - i] *= (float)i / fade;
            quack = AudioClip.Create("Singer quack", frames, clip.channels, clip.frequency, false);
            quack.SetData(samples, 0);
            voice = context.Duck.gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.clip = quack;
            var bank = Resources.Load<FinduckSfxBank>("FinduckSfxBank");
            if (bank) voice.outputAudioMixerGroup = bank.effects;
            return new(true, -1f);
        }

        public override TraitInteractionResult OnInteract(GameObject player)
        {
            if (!context.Duck.IsHeld) return TraitInteractionResult.Continue;
            if (song == null)
                song = context.Duck.StartCoroutine(Sing());
            else
            {
                context.Duck.StopCoroutine(song);
                voice.Stop();
                song = null;
            }
            return TraitInteractionResult.Consumed;
        }

        private IEnumerator Sing()
        {
            float start = Time.time;
            int lastBeat = -1;
            bool paused = false;
            while (context.Duck.IsHeld)
            {
                if (paused != (Time.timeScale == 0f))
                {
                    paused = !paused;
                    if (paused) voice.Pause();
                    else voice.UnPause();
                }
                int beat = Mathf.FloorToInt((Time.time - start) / .34f);
                if (beat >= Theme.Length) break;
                if (!paused && beat != lastBeat && Theme[beat] >= 0)
                {
                    voice.pitch = .5f * Mathf.Pow(2f, Theme[beat] / 12f);
                    voice.volume = voice.outputAudioMixerGroup ? .8f : .8f * GameSettingsUI.SfxVolume;
                    voice.Play();
                    lastBeat = beat;
                }
                yield return null;
            }
            voice.Stop();
            song = null;
        }

        public void Dispose()
        {
            if (quack) Object.Destroy(quack);
        }
    }
}
