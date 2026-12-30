using UnityEngine;

/// Thrown in an arc, comes to rest on the ground and explodes when the fuse is over. The explosion hurts the player
/// and enemies alike. Knocked away by the sword it flies at an enemy, explodes on touch and spares the player.
[RequireComponent(typeof(Rigidbody2D))]
public class Bomb : Deflectable
{
    [SerializeField] private float fuse = 1.7f;
    [SerializeField] private float explosionRadius = 1.9f;
    [SerializeField] private int hearts = 1;
    [SerializeField] private int enemyDamage = 90;
    [SerializeField] private float knockedDamage = 1.6f;    // Times the damage once the player has knocked it away
    [SerializeField] private float returnTime = 0.42f;      // Flight time back to an enemy
    [SerializeField] private Vector2 knockAway = new Vector2(16f, 7f);
    [SerializeField] private SpriteFlipbook book;

    private Rigidbody2D body;
    private float age;
    private bool knocked;
    private float knockedAge;

    public float GravityScale { get { return body.gravityScale; } }

    private void Awake() { body = GetComponent<Rigidbody2D>(); }

    public void Launch(Vector2 velocity, float fuseTime = 0f)
    {
        body.linearVelocity = velocity;
        if (fuseTime > 0f)
            fuse = fuseTime;
    }

    /// Start velocity of an arc from the bomb to a point
    public Vector2 Arc(Vector2 point, float time)
    {
        Vector2 way = point - (Vector2)transform.position;
        return new Vector2(way.x / time, way.y / time - 0.5f * Physics2D.gravity.y * body.gravityScale * time);
    }

    protected override bool CanDeflect { get { return !knocked || age > knockedAge + 0.35f; } }

    protected override void Deflect(int direction)
    {
        knocked = true;
        EnemyAI target = FindTarget(direction);
        if (target != null)
        {
            float time = Mathf.Max(returnTime, Vector2.Distance(transform.position, Chest(target)) / 24f);
            body.linearVelocity = Arc(Chest(target) + target.GetComponent<Rigidbody2D>().linearVelocity * time * 0.6f, time);
        }
        else
            body.linearVelocity = new Vector2(knockAway.x * direction, knockAway.y);
        age = Mathf.Min(age, fuse - 0.9f);      // Always leaves time to fly away
        knockedAge = age;
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (book != null)
            book.Speed = 1f + 3f * age / fuse;  // Blinks faster and faster
        if (age >= fuse)
            Explode();
    }

    private void FixedUpdate()
    {
        if (knocked && Physics2D.OverlapCircle(transform.position, 0.45f, 1 << 9))
            Explode();
    }

    private void Explode()
    {
        if (!enabled)
            return;
        enabled = false;
        if (knocked)
            GameFx.Explode(transform.position, explosionRadius * 1.2f, Mathf.RoundToInt(enemyDamage * knockedDamage), 0, DamageSource.DeflectedBomb);
        else
            GameFx.Explode(transform.position, explosionRadius, enemyDamage, hearts);
        Destroy(gameObject);
    }
}
