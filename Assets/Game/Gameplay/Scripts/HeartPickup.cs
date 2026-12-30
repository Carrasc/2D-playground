using UnityEngine;

/// Heals one heart. Falls to the ground and flies to the player when near.
[RequireComponent(typeof(Rigidbody2D))]
public class HeartPickup : MonoBehaviour
{
    [SerializeField] private float lifetime = 20f;
    [SerializeField] private float magnetRadius = 3.5f;
    [SerializeField] private float magnetSpeed = 14f;
    [SerializeField] private float pickupRadius = 0.9f;
    [SerializeField] private SpriteRenderer sprite;

    private Rigidbody2D body;
    private PlayerHealth player;
    private PlayerPowers powers;
    private Collider2D shape;
    private float age;

    private void Start()
    {
        body = GetComponent<Rigidbody2D>();
        body.linearVelocity = new Vector2(Random.Range(-3f, 3f), 9f);
        GameObject target = GameObject.FindWithTag("Player");
        shape = GetComponent<Collider2D>();
        if (target != null)
        {
            player = target.GetComponent<PlayerHealth>();
            powers = target.GetComponent<PlayerPowers>();
        }
    }

    private void FixedUpdate()
    {
        age += Time.fixedDeltaTime;
        sprite.enabled = age < lifetime - 3f || Mathf.Repeat(age * 8f, 1f) < 0.6f;
        if (age > lifetime)
        {
            Destroy(gameObject);
            return;
        }

        // Left on the ground while the player is at full health
        if (player == null || player.IsDead || age < 0.4f || player.Hearts >= player.maxHearts)
        {
            if (shape != null && !shape.enabled)
                body.linearVelocity = Vector2.zero;     // Called through a wall, but not needed any more: wait in the air
            return;
        }

        Vector2 toPlayer = player.transform.position - transform.position;
        if (toPlayer.magnitude < pickupRadius)
        {
            player.Heal(1);
            GameFx.HitSpark(transform.position);
            Destroy(gameObject);
        }
        else if (toPlayer.magnitude < magnetRadius * (powers != null ? powers.PickupRange : 1f))
        {
            // Called from further away it flies through walls
            if (toPlayer.magnitude > magnetRadius && shape != null)
            {
                shape.enabled = false;
                body.gravityScale = 0f;
            }
            body.linearVelocity = toPlayer.normalized * Mathf.Max(magnetSpeed, toPlayer.magnitude * 2f);
        }
    }
}
