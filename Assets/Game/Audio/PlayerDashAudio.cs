using UnityEngine;

// Plays a whoosh every time the player dashes, whether or not the dash hits an enemy.
// Uses its own AudioSource, because PlayerCombat swaps the clip on the one the player already has.
public class PlayerDashAudio : MonoBehaviour
{
    [SerializeField] private AudioClip[] clips;
    [SerializeField, Range(0f, 1f)] private float volume = 0.2f;
    [SerializeField, Range(0f, 0.2f)] private float pitchVariation = 0.04f;

    private AudioSource source;
    private int lastIndex = -1;

    private void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
    }

    private void OnEnable()
    {
        CharacterController2D.Dashed += PlayDash;
    }

    private void OnDisable()
    {
        CharacterController2D.Dashed -= PlayDash;
    }

    private void PlayDash()
    {
        AudioClip clip = NextClip();
        if (clip == null)
            return;

        source.clip = clip;
        source.volume = volume;
        source.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        source.Play();
    }

    // Random clip that is assigned and, when there is a choice, different from the last one
    private AudioClip NextClip()
    {
        if (clips == null || clips.Length == 0)
            return null;

        int start = Random.Range(0, clips.Length);
        int fallback = -1;
        for (int i = 0; i < clips.Length; i++)
        {
            int index = (start + i) % clips.Length;
            if (clips[index] == null)
                continue;

            if (index != lastIndex)
            {
                lastIndex = index;
                return clips[index];
            }
            fallback = index;
        }

        return fallback >= 0 ? clips[fallback] : null;
    }
}
