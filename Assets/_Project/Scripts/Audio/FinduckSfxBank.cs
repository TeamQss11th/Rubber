using UnityEngine;
using UnityEngine.Audio;

public sealed class FinduckSfxBank : ScriptableObject
{
    public AudioMixerGroup effects, ambience;
    public AudioClip[] clips;
}
