using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// Shared visual effects: pooled sprite animations, explosions and a limit on blood stains.
/// Every static call is safe in scenes without GameSystems.
public class GameFx : MonoBehaviour
{
    [SerializeField] private Sprite[] hitSparkFrames;
    [SerializeField] private Sprite[] explosionFrames;
    [SerializeField] private Sprite[] portalFrames;     // First half opens, second half closes
    [SerializeField] private Sprite[] smokeFrames;
    [SerializeField] private Sprite markerSprite;       // Shows where something is about to land
    [SerializeField] private float portalHold = 0.3f;
    [SerializeField] private int maxBlood = 12;
    [SerializeField] private float bloodTime = 6f;

    private static GameFx instance;

    private readonly Stack<SpriteRenderer> pool = new Stack<SpriteRenderer>();
    private readonly Queue<GameObject> bloodStains = new Queue<GameObject>();

    /// Seconds from opening a portal until something may step out of it
    public static float PortalOpenTime { get { return 0.45f; } }

    private void Awake() { instance = this; }
    private void OnDestroy() { if (instance == this) instance = null; }

    public static void HitSpark(Vector2 position)
    {
        if (instance != null)
            instance.StartCoroutine(instance.PlayFrames(instance.hitSparkFrames, position, 24f, 0f));
    }

    public static void Portal(Vector2 position)
    {
        if (instance != null)
            instance.StartCoroutine(instance.PlayFrames(instance.portalFrames, position, 12f, instance.portalHold));
    }

    /// Plays any pictures once, for example the burst of a projectile
    public static void Burst(Sprite[] frames, Vector2 position)
    {
        if (instance != null)
            instance.StartCoroutine(instance.PlayFrames(frames, position, 20f, 0f));
    }

    /// A puff, for example where somebody vanishes
    public static void Smoke(Vector2 position)
    {
        if (instance != null)
            instance.StartCoroutine(instance.PlayFrames(instance.smokeFrames, position, 16f, 0f));
    }

    /// Blinking mark on the ground, faster and faster until the time is over
    public static void Marker(Vector2 ground, float width, float seconds)
    {
        if (instance != null)
            instance.StartCoroutine(instance.ShowMarker(ground, width, seconds));
    }

    /// Damages every enemy in the radius, and the player when hearts is above 0.
    public static void Explode(Vector2 position, float radius, int enemyDamage, int hearts, DamageSource source = DamageSource.Explosion)
    {
        if (instance != null)
            instance.StartCoroutine(instance.PlayFrames(instance.explosionFrames, position, 16f, 0f, Mathf.Max(1, Mathf.RoundToInt(radius))));
        AttackFx.Blast(position, radius, hearts > 0 ? new Color(1f, 0.42f, 0.2f) : new Color(1f, 0.76f, 0.36f));    // Red hurts the player too
        CameraShake.Shake(3.5f, 0.25f);

        foreach (Collider2D hit in Physics2D.OverlapCircleAll(position, radius, 1 << 9 | 1 << 10))
        {
            if (hit.TryGetComponent(out Enemy enemy))
                enemy.TakeDamage(enemyDamage, enemy.transform.position.x >= position.x ? 1 : -1, source);
            else if (hearts > 0 && hit.TryGetComponent(out PlayerHealth player))
                player.TakeHit(hearts, position);
        }
    }

    /// Fades a blood stain away after a while and keeps only the newest ones.
    public static void AddBlood(GameObject stain)
    {
        if (instance == null)
            return;
        instance.bloodStains.Enqueue(stain);
        while (instance.bloodStains.Count > instance.maxBlood)
        {
            GameObject oldest = instance.bloodStains.Dequeue();
            if (oldest != null)
                Destroy(oldest);
        }
        instance.StartCoroutine(instance.FadeBlood(stain));
    }

    private IEnumerator FadeBlood(GameObject stain)
    {
        yield return new WaitForSeconds(bloodTime);
        SpriteRenderer sprite = stain != null ? stain.GetComponentInChildren<SpriteRenderer>() : null;
        for (float t = 1f; t > 0f && sprite != null; t -= Time.deltaTime)
        {
            Color color = sprite.color;
            color.a = Mathf.Min(color.a, t);
            sprite.color = color;
            yield return null;
        }
        if (stain != null)
            Destroy(stain);
    }

    // Plays the frames once, holding the middle one for the given time
    private IEnumerator PlayFrames(Sprite[] frames, Vector2 position, float fps, float hold, int scale = 1)
    {
        SpriteRenderer sprite = pool.Count > 0 ? pool.Pop() : CreateRenderer();
        sprite.transform.position = position;
        sprite.transform.localScale = new Vector3(scale, scale, 1f);
        sprite.enabled = true;

        for (int i = 0; i < frames.Length; i++)
        {
            sprite.sprite = frames[i];
            yield return new WaitForSeconds(1f / fps + (i == frames.Length / 2 - 1 ? hold : 0f));
        }

        sprite.enabled = false;
        sprite.transform.localScale = Vector3.one;
        pool.Push(sprite);
    }

    private IEnumerator ShowMarker(Vector2 ground, float width, float seconds)
    {
        SpriteRenderer sprite = pool.Count > 0 ? pool.Pop() : CreateRenderer();
        sprite.sprite = markerSprite;
        sprite.transform.position = ground + Vector2.up * 0.1f;
        sprite.transform.localScale = new Vector3(width, 1f, 1f);
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            sprite.enabled = Mathf.Repeat(t * (4f + 8f * t / seconds), 1f) < 0.65f;
            yield return null;
        }
        sprite.enabled = false;
        sprite.transform.localScale = Vector3.one;
        pool.Push(sprite);
    }

    private SpriteRenderer CreateRenderer()
    {
        GameObject go = new GameObject("Effect");
        go.transform.SetParent(transform);
        SpriteRenderer sprite = go.AddComponent<SpriteRenderer>();
        sprite.sortingOrder = 5;
        return sprite;
    }
}
