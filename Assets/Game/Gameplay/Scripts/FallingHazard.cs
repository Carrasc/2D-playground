using System.Collections;
using UnityEngine;

/// Falls from above onto a marked spot: spears, rocks, witch fire. The mark shows where, well before it lands.
public class FallingHazard : MonoBehaviour
{
    [SerializeField] private float fallTime = 0.35f;
    [SerializeField] private float height = 10f;
    [SerializeField] private float radius = 0.6f;
    [SerializeField] private int hearts = 1;
    [SerializeField] private float shake = 0f;
    [SerializeField] private float stickTime = 0f;          // Seconds it stays in the ground, harmless
    [SerializeField] private Sprite[] impact;               // Played where it lands. Empty = a spark.
    [SerializeField] private SpriteRenderer sprite;

    /// Lands on the floor below the point after the delay (which includes the fall).
    public static void Drop(FallingHazard prefab, Vector2 point, float delay)
    {
        RaycastHit2D floor = Physics2D.Raycast(point + Vector2.up * 0.4f, Vector2.down, 14f, 1 << 8 | 1 << 11);
        if (!floor)
            return;
        FallingHazard item = Instantiate(prefab, floor.point, Quaternion.identity);
        item.StartCoroutine(item.Fall(floor.point, Mathf.Max(delay, item.fallTime + 0.25f)));
    }

    private IEnumerator Fall(Vector2 ground, float delay)
    {
        sprite.enabled = false;
        GameFx.Marker(ground, radius * 2f, delay);
        // Never through a ceiling
        RaycastHit2D ceiling = Physics2D.Raycast(ground + Vector2.up * 0.5f, Vector2.up, height, 1 << 8);
        float from = ceiling ? ceiling.distance + 0.3f : height;
        yield return new WaitForSeconds(delay - fallTime);

        sprite.enabled = true;
        for (float t = 0f; t < fallTime; t += Time.fixedDeltaTime)
        {
            float part = t / fallTime;
            transform.position = ground + Vector2.up * Mathf.Lerp(from, 0.3f, part * part);
            if (Hit(transform.position))
                break;
            yield return new WaitForFixedUpdate();
        }
        Hit(ground + Vector2.up * 0.4f);
        if (impact.Length > 0)
            GameFx.Burst(impact, transform.position);
        else
            GameFx.HitSpark(transform.position);
        if (shake > 0f)
            CameraShake.Shake(shake, 0.12f);
        for (float t = 0f; t < stickTime; t += Time.deltaTime)
        {
            sprite.enabled = stickTime - t > 0.3f || Mathf.Repeat(t, 0.1f) < 0.05f;
            yield return null;
        }
        Destroy(gameObject);
    }

    private bool Hit(Vector2 center)
    {
        Collider2D hit = Physics2D.OverlapCircle(center, radius * 0.8f, 1 << 10);
        return hit != null && hit.TryGetComponent(out PlayerHealth player) && player.TakeHit(hearts, center);
    }
}
