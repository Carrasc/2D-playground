using UnityEngine;

/// Flies straight (arrow) or follows the player a little (orb). Hurts the player, or enemies once it was struck back.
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

    private Vector2 velocity;
    private bool friendly;
    private float age;
    private EnemyAI target;

    public float Speed { get { return speed; } }

    public void Launch(Vector2 direction)
    {
        velocity = direction.normalized * speed;
        Turn();
    }

    protected override bool CanDeflect { get { return !friendly; } }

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

        if (hit || age > lifetime)
        {
            GameFx.HitSpark(transform.position);
            Destroy(gameObject);
            return;
        }
        transform.position += (Vector3)(velocity * Time.fixedDeltaTime);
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
