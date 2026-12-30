using UnityEngine;

/// Flies straight (spear) or follows the player a little (bolt). Hurts the player, or enemies once it was struck back.
public class Arrow : Deflectable
{
    [SerializeField] private float speed = 15f;
    [SerializeField] private float lifetime = 4f;
    [SerializeField] private float radius = 0.15f;
    [SerializeField] private float turnSpeed = 0f;          // Degrees per second it turns towards the player
    [SerializeField] private bool pointsForward = true;
    [SerializeField] private int hearts = 1;
    [SerializeField] private int enemyDamage = 110;
    [SerializeField] private float returnSpeed = 26f;
    [SerializeField] private LayerMask solidLayers = 1 << 8;
    [SerializeField] private LayerMask playerLayers = 1 << 10;
    [SerializeField] private LayerMask enemyLayers = 1 << 9;

    [Header("Looks")]
    [SerializeField] private Sprite[] impact;               // Played where it bursts. Empty = a spark.
    [SerializeField] private float stickTime = 0f;          // Seconds it stays in a wall
    [SerializeField] private SpriteRenderer sprite;
    [SerializeField] private GameObject trail;              // Gone once it sticks

    private Vector2 velocity;
    private bool stuck;
    private bool friendly;
    private float age;
    private EnemyAI target;

    public float Speed { get { return speed; } }

    public void Launch(Vector2 direction)
    {
        velocity = direction.normalized * speed;
        Turn();
    }

    /// The same with its own speed, and how sharply it follows the player (degrees per second)
    public void Launch(Vector2 direction, float newSpeed, float newTurnSpeed)
    {
        speed = newSpeed;
        turnSpeed = newTurnSpeed;
        Launch(direction);
    }

    protected override bool CanDeflect { get { return !friendly && !stuck; } }

    protected override void Deflect(int direction)
    {
        friendly = true;
        age = 0f;
        target = FindTarget(direction);
        Vector2 way = target != null ? Chest(target) - (Vector2)transform.position : new Vector2(direction, 0f);
        velocity = way.normalized * returnSpeed;
        Turn();
    }

    private void Turn()
    {
        if (pointsForward)
            transform.right = velocity;
    }

    private void FixedUpdate()
    {
        age += Time.fixedDeltaTime;
        if (stuck)
        {
            Quiver();
            return;
        }
        Steer();
        float step = velocity.magnitude * Time.fixedDeltaTime;
        LayerMask mask = solidLayers | (friendly ? enemyLayers : playerLayers);
        RaycastHit2D hit = Physics2D.CircleCast(transform.position, friendly ? radius * 1.8f : radius, velocity, step, mask);

        if (hit)
        {
            if (hit.collider.TryGetComponent(out PlayerHealth player))
            {
                // An invulnerable player (dashing, blinking) lets it pass
                if (!player.TakeHit(hearts, (Vector2)transform.position - velocity))
                    hit = default;
            }
            else if (hit.collider.TryGetComponent(out Enemy enemy))
            {
                enemy.TakeDamage(enemyDamage, velocity.x > 0f ? 1 : -1, DamageSource.Projectile);
            }
        }

        if (hit && stickTime > 0f && (1 << hit.collider.gameObject.layer & solidLayers) != 0)
        {
            Stick(hit.distance);
            return;
        }
        if (hit || age > lifetime)
        {
            if (impact.Length > 0)
                GameFx.Burst(impact, transform.position);
            else
                GameFx.HitSpark(transform.position);
            Destroy(gameObject);
            return;
        }
        transform.position += (Vector3)(velocity * Time.fixedDeltaTime);
    }

    // Harmless from now on
    private void Stick(float distance)
    {
        transform.position += (Vector3)(velocity.normalized * distance);
        GameFx.HitSpark(transform.position);
        stuck = true;
        age = 0f;
        trail.SetActive(false);
        if (TryGetComponent(out SpriteFlipbook book))
            book.enabled = false;
    }

    // Trembles for a moment, blinks at the end
    private void Quiver()
    {
        Turn();
        transform.Rotate(0f, 0f, Mathf.Sin(age * 75f) * 5f * Mathf.Clamp01(1f - age / 0.25f));
        sprite.enabled = stickTime - age > 0.3f || Mathf.Repeat(age, 0.1f) < 0.05f;
        if (age > stickTime)
            Destroy(gameObject);
    }

    private void Steer()
    {
        Vector2 goal;
        float turn;
        if (friendly && target != null && !target.Life.IsDead && !target.IsHidden)
        {
            goal = Chest(target);
            turn = 360f;
        }
        else if (!friendly && turnSpeed > 0f && EnemySquad.Instance != null)
        {
            goal = EnemySquad.Instance.PlayerPosition;
            turn = turnSpeed;
        }
        else
            return;
        velocity = Vector3.RotateTowards(velocity, goal - (Vector2)transform.position, turn * Mathf.Deg2Rad * Time.fixedDeltaTime, 0f);
        Turn();
    }
}
