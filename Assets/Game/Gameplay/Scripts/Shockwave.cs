using UnityEngine;

/// Runs along the ground from a heavy blow and ends at a wall or a ledge. Jump over it.
public class Shockwave : MonoBehaviour
{
    [SerializeField] private float speed = 11f;
    [SerializeField] private float range = 9f;
    [SerializeField] private int hearts = 1;
    [SerializeField] private Vector2 hitSize = new Vector2(0.7f, 0.8f);
    [SerializeField] private SpriteRenderer sprite;

    private const int SolidMask = 1 << 8, FloorMask = 1 << 8 | 1 << 11;
    private int direction;
    private float travelled;

    /// Sends one to each side from a point on the ground
    public static void Both(Shockwave prefab, Vector2 ground, float offset)
    {
        for (int side = -1; side <= 1; side += 2)
            Instantiate(prefab, ground + new Vector2(offset * side, 0f), Quaternion.identity).direction = side;
    }

    private void Start() { sprite.flipX = direction < 0; }

    private void FixedUpdate()
    {
        float step = speed * Time.fixedDeltaTime;
        Vector2 position = transform.position;
        Vector2 center = position + Vector2.up * hitSize.y / 2f;
        travelled += step;

        bool wall = Physics2D.Raycast(center, Vector2.right * direction, step + 0.2f, SolidMask);
        bool floor = Physics2D.Raycast(position + new Vector2(direction * 0.2f, 0.3f), Vector2.down, 0.8f, FloorMask);
        if (wall || !floor || travelled > range)
        {
            Destroy(gameObject);
            return;
        }
        transform.position = position + Vector2.right * (direction * step);
        sprite.color = new Color(1f, 1f, 1f, Mathf.Clamp01((range - travelled) / 2f));

        Collider2D hit = Physics2D.OverlapBox(center, hitSize, 0f, 1 << 10);
        if (hit != null && hit.TryGetComponent(out PlayerHealth player))
            player.TakeHit(hearts, position);
    }
}
