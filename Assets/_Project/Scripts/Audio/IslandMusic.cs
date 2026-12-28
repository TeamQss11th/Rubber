using Rubber.World;
using UnityEngine;

// One scene-local source, independent of the positional effects voice pool.
internal sealed class IslandMusic
{
    const float Gain = .24f;
    const float IntroSeconds = 5f;
    const float TransitionSeconds = 2f;
    readonly IslandDayCycle clock;
    readonly FinduckSfxBank bank;
    readonly PlayerAudio player;
    readonly AudioSource source;
    float fade;
    bool paused;
    bool intro = true;

    public IslandMusic(GameObject owner, FinduckSfxBank audioBank, PlayerAudio listener)
    {
        bank = audioBank;
        player = listener;
        clock = Object.FindAnyObjectByType<IslandDayCycle>();
        source = owner.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.loop = true;
        source.priority = 16;
        source.volume = 0f;
        source.outputAudioMixerGroup = bank.music;
    }

    public void Tick(float dt, float worldVolume)
    {
        float hour = clock ? clock.hour : 12f;
        var next = hour >= 5f && hour < 16f ? bank.daylight : bank.dusk;
        bool silent = LoadingScreenUI.IsLoading || (player && player.InCave);

        // Fade to silence before replacing a clip. Keep the playhead on pause or in the cave.
        if (silent || (source.clip && source.clip != next))
            fade = Mathf.MoveTowards(fade, 0f, dt / TransitionSeconds);
        if (worldVolume == 0f || (silent && fade == 0f))
        {
            source.volume = 0f;
            if (!paused && source.clip)
            {
                source.Pause();
                paused = true;
            }
            return;
        }

        if (!silent && source.clip != next && fade == 0f)
        {
            source.Stop();
            source.volume = 0f;
            source.clip = next;
            source.Play();
            paused = false;
            return;
        }
        if (paused)
        {
            source.UnPause();
            paused = false;
        }

        if (!silent && source.clip == next && Time.timeScale > 0f)
        {
            fade = Mathf.MoveTowards(fade, 1f, dt / (intro ? IntroSeconds : TransitionSeconds));
            if (fade == 1f) intro = false;
        }
        source.volume = Gain * Mathf.SmoothStep(0f, 1f, fade) * worldVolume;
    }
}
