using System.Collections.Generic;
using Rubber.Gameplay.Ducks;
using Rubber.Gameplay.Player;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// One scene-local pool. Effects follow world time, while menu and score cues survive pause.
public sealed class Sfx : MonoBehaviour
{
    sealed class Cue
    {
        public readonly List<AudioClip> clips = new();
        public int last = -1;
        public double next;
    }

    sealed class Voice
    {
        public AudioSource source;
        public Transform owner;
        public float gain, target, expires;
        public bool paused, ambient;
        public string id;
    }

    static Sfx instance;
    readonly Dictionary<string, Cue> cues = new();
    readonly List<Voice> voices = new();
    readonly System.Random random = new();
    FinduckSfxBank bank;
    Transform listener;
    IslandMusic music;
    float pauseFade = 1f;
    float worldVolume = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
        SceneManager.sceneLoaded -= Setup;
        SceneManager.sceneLoaded += Setup;
    }

    static void Setup(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "MainMenu" && scene.name != "GameplayScene") return;
        if (instance) return;
        var bank = Resources.Load<FinduckSfxBank>("FinduckSfxBank");
        if (!bank) { Debug.LogError("Missing FinduckSfxBank"); return; }
        instance = new GameObject("Island Audio").AddComponent<Sfx>();
        instance.bank = bank;
        foreach (var clip in bank.clips)
        {
            if (!clip) continue;
            string id = clip.name;
            int i = id.LastIndexOf('_');
            if (i > 0 && i == id.Length - 3 && char.IsDigit(id[i+1]) && char.IsDigit(id[i+2]))
                id = id.Substring(0, i);
            if (!instance.cues.TryGetValue(id, out var cue)) instance.cues[id] = cue = new Cue();
            cue.clips.Add(clip);
        }

        foreach (var ears in FindObjectsByType<AudioListener>())
            if (ears.isActiveAndEnabled) { instance.listener = ears.transform; break; }
        foreach (var control in FindObjectsByType<Selectable>(FindObjectsInactive.Include))
            if (control is Button || control is Slider || control is TMPro.TMP_Dropdown)
                control.gameObject.AddComponent<ControlAudio>();
        if (scene.name != "GameplayScene") return;
        PlayerAudio listenerAudio = null;
        foreach (var player in FindObjectsByType<PlayerMovement>())
        {
            var audio = player.gameObject.AddComponent<PlayerAudio>();
            if (!listenerAudio || (instance.listener && instance.listener.IsChildOf(player.transform)))
                listenerAudio = audio;
        }
        if (bank.music && bank.daylight && bank.dusk)
            instance.music = new IslandMusic(instance.gameObject, bank, listenerAudio);
        else
            Debug.LogError("Missing island music or BGM mixer group in FinduckSfxBank.", bank);
        foreach (var duck in FindObjectsByType<RubberDuckInteractable>())
            duck.gameObject.AddComponent<DuckAudio>();
    }

    public static bool Near(Vector3 point, float radius = 24f) =>
        instance && (!instance.listener || (instance.listener.position - point).sqrMagnitude < radius * radius);

    public static void PlayDuck(int duckId)
    {
        string cue = "duck_" + duckId;
        if (instance && !instance.cues.ContainsKey(cue)) cue = "duck_2001";
        Play(cue, gain: .69f, delay: .16f);
    }

    public static void Play(string id, Vector3? point = null, float gain = .65f,
        float gap = .07f, float delay = 0, bool ui = false, Transform owner = null, bool ambient = false,
        float minDistance = 2f)
    {
        if (!instance || (!ui && Time.timeScale == 0) || (point.HasValue && !Near(point.Value))) return;
        if (!instance.cues.TryGetValue(id, out var cue) || AudioSettings.dspTime < cue.next) return;
        var voice = instance.Begin(id, cue, point, gain, ui ? 32 : point.HasValue ? 130 : 80);
        if (voice == null) return;
        cue.next = AudioSettings.dspTime + gap;
        voice.owner = owner;
        if (ambient)
        {
            voice.source.outputAudioMixerGroup = instance.bank.ambience;
            // Vary isolated drops, lapping waves and distant calls without detuning the loops.
            voice.source.pitch = .94f + .1f * (float)instance.random.NextDouble();
        }
        voice.source.minDistance = minDistance;
        voice.source.ignoreListenerPause = ui;
        voice.source.volume = ui ? gain : gain * instance.worldVolume;
        voice.source.PlayDelayed(delay);
    }

    public static void UI(string id, float gain = .48f, float delay = 0) =>
        Play(id, gain: gain, delay: delay, ui: true);

    // The caller refreshes only while movement or contact continues. Destroyed owners fade out too.
    public static void Loop(string id, Transform owner, float gain, bool local = false, bool ambient = false,
        bool syncToWorld = false)
    {
        if (!instance || !owner || gain < .005f || (!local && !Near(owner.position))
            || !instance.cues.TryGetValue(id, out var cue)) return;
        Voice voice = null;
        foreach (var v in instance.voices)
            if (v.owner == owner && v.id == id) { voice = v; break; }
        if (voice == null)
        {
            voice = instance.Begin(id, cue, local ? null : owner.position, 0, ambient ? 160 : 145);
            if (voice == null) return;
            voice.owner = owner;
            voice.ambient = ambient;
            if (ambient) voice.source.outputAudioMixerGroup = instance.bank.ambience;
            voice.source.loop = true;
            // Re-entering a field should not start the same gust from the beginning.
            if (syncToWorld)
                voice.source.time = (float)(Time.timeAsDouble % voice.source.clip.length);
            voice.source.Play();
        }
        voice.target = gain;
        voice.expires = Time.time + (ambient ? .5f : .09f);
    }

    public static void Stop(string id, Transform owner = null)
    {
        if (!instance) return;
        foreach (var v in instance.voices)
            if (v.id == id && v.owner == owner) Release(v);
    }

    static void Release(Voice v)
    {
        v.source.Stop();
        v.owner = null;
        v.id = null;
        v.paused = false;
        v.ambient = false;
    }

    Voice Begin(string id, Cue cue, Vector3? position, float gain, int priority)
    {
        Voice voice = null;
        foreach (var v in voices)
        {
            if (!v.paused && !v.source.isPlaying) { voice = v; break; }
            if (v.source.priority > priority && (voice == null || voice.source.priority < v.source.priority))
                voice = v;
        }
        if ((voice == null || voice.source.isPlaying || voice.paused) && voices.Count < 32)
        {
            var node = new GameObject("Voice " + voices.Count);
            node.transform.SetParent(transform, false);
            voice = new Voice { source = node.AddComponent<AudioSource>() };
            voices.Add(voice);
        }
        if (voice == null) return null;
        Release(voice);
        var source = voice.source;
        int n = cue.clips.Count;
        int index = cue.last < 0 || n == 1 ? random.Next(n) : (cue.last + 1 + random.Next(n-1)) % n;
        cue.last = index;
        voice.id = id;
        source.clip = cue.clips[index];
        source.outputAudioMixerGroup = bank.effects;
        source.playOnAwake = source.loop = source.ignoreListenerPause = false;
        source.transform.position = position ?? Vector3.zero;
        source.spatialBlend = position.HasValue ? 1 : 0;
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.minDistance = 2;
        source.maxDistance = 25;
        source.dopplerLevel = 0;
        source.pitch = 1;
        voice.gain = gain;
        source.volume = 0f;
        source.priority = priority;
        return voice;
    }

    void LateUpdate()
    {
        bool paused = Time.timeScale == 0;
        float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
        pauseFade = Mathf.MoveTowards(pauseFade, paused ? 0f : 1f, dt / (paused ? 1.2f : 2f));
        worldVolume = Mathf.SmoothStep(0f, 1f, pauseFade);
        music?.Tick(dt, worldVolume);

        foreach (var v in voices)
        {
            if (v.id == null) continue;
            var source = v.source;
            if (!source.isPlaying && !v.paused) { Release(v); continue; }
            if (source.ignoreListenerPause) continue;
            if (source.loop && !paused)
            {
                if (v.owner && source.spatialBlend > 0) source.transform.position = v.owner.position;
                float target = !v.owner || Time.time > v.expires ? 0 : v.target;
                v.gain = Mathf.MoveTowards(v.gain, target, Time.deltaTime * (v.ambient ? .32f : 7f));
                if (v.gain == 0 && target == 0) { Release(v); continue; }
            }
            source.volume = v.gain * worldVolume;
            bool silent = worldVolume == 0f;
            if (silent && !v.paused) source.Pause();
            if (!silent && v.paused) source.UnPause();
            v.paused = silent;
        }
    }
}
