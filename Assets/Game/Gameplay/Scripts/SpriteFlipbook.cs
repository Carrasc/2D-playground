using System;
using UnityEngine;

/// Small sprite animator: plays named lists of frames on a SpriteRenderer.
public class SpriteFlipbook : MonoBehaviour
{
    [Serializable]
    public class Clip
    {
        public string name;
        public Sprite[] frames;
        public float fps = 10f;
        public bool loop = true;
    }

    [SerializeField] private SpriteRenderer target;
    public Clip[] clips;

    public float Speed { get; set; } = 1f;  // For the whole character, e.g. while it is slowed
    public string Current { get { return current != null ? current.name : null; } }
    public bool Finished { get { return current == null || (!current.loop && time * current.fps >= current.frames.Length); } }

    private Clip current;
    private float time;
    private float rate = 1f;                // For the clip that is playing

    private void Awake()
    {
        if (target == null)
            target = GetComponentInChildren<SpriteRenderer>();
        if (current == null && clips != null && clips.Length > 0)
            Play(clips[0].name);
    }

    /// Plays a clip by name. A clip that is already playing goes on unless restart is true.
    public void Play(string clipName, bool restart = false, float speed = 1f)
    {
        rate = speed;
        if (!restart && current != null && current.name == clipName)
            return;

        foreach (Clip clip in clips)
        {
            if (clip.name != clipName || clip.frames.Length == 0)
                continue;
            current = clip;
            time = 0f;
            Show();
            return;
        }
    }

    /// Plays a clip once so that it takes exactly this long.
    public void PlayFor(string clipName, float seconds)
    {
        Play(clipName, true);
        if (current != null && current.name == clipName)
            rate = current.frames.Length / current.fps / Mathf.Max(0.05f, seconds);
    }

    private void Update()
    {
        if (current == null)
            return;
        time += Time.deltaTime * Speed * rate;
        Show();
    }

    private void Show()
    {
        int frame = (int)(time * current.fps);
        frame = current.loop ? frame % current.frames.Length : Mathf.Min(frame, current.frames.Length - 1);
        if (target != null)
            target.sprite = current.frames[frame];
    }
}
