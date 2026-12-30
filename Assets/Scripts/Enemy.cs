using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Projectile: an arrow or orb the player struck back. DeflectedBomb: the explosion of a bomb the player knocked away.
// Effect: burning, chain lightning and the like; it never interrupts an enemy.
public enum DamageSource { Sword, Dash, Explosion, Projectile, Effect, DeflectedBomb }

// Health of an enemy: takes damage, flashes, bleeds and dies.
// Used by the old bandits (with EnemyFollower) and by every wave enemy (with an EnemyAI).
public class Enemy : MonoBehaviour, IHealthBarTarget
{
    // Raised for every enemy killed (score, drops and upgrades listen to this)
    public static event Action<Enemy, DamageSource> Killed;
    // Raised after damage that did not kill
    public static event Action<Enemy, int, DamageSource> Hurt;

    public Animator anim;
    public GameObject effect;
    public GameObject blood;

    private Rigidbody2D rb;

    public int maxHealth = 100;
    int currentHealth;

    [Header("Wave enemies")]
    public int scoreValue = 100;
    public Vector2 hitKnockback = new Vector2(5f, 10f);
    [SerializeField] private SpriteRenderer flashRenderer;   // Flashes white when hit (optional)
    [SerializeField] private Material flashMaterial;
    [SerializeField] private float flashTime = 0.08f;

    // Raised with the direction the hit came from
    public event Action<int> Damaged;
    public event Action Died;
    // The same as Damaged with all details: damage, direction, source
    public event Action<int, int, DamageSource> Struck;

    // Shields and armour: each may lower the damage (to 0 when it blocks). Arguments: damage, direction, source
    public readonly List<Func<int, int, DamageSource, int>> Guards = new List<Func<int, int, DamageSource, int>>();
    // True when the AI decides itself how far a hit throws it
    public bool HandlesKnockback { get; set; }

    // 1 normal, 0.5 half speed. The strongest slow that is running counts.
    public float SpeedFactor { get { return Time.time < slowUntil ? slowFactor : 1f; } }
    private float slowFactor = 1f, slowUntil;

    public bool IsDead { get; private set; }

    // Health bar shown by the UI
    [SerializeField] private float barHeight = 0.35f;        // Space between the head and the bar
    public Transform BarAnchor { get; private set; }
    public int Health { get { return Mathf.Max(0, currentHealth); } }
    public int MaxHealth { get { return maxHealth; } }

    private Material normalMaterial;

    void Awake()
    {
        currentHealth = maxHealth;
        rb = GetComponent<Rigidbody2D>();
        if (flashRenderer != null)
            normalMaterial = flashRenderer.sharedMaterial;

        // Child just above the top of the collider
        BarAnchor = new GameObject("BarAnchor").transform;
        BarAnchor.SetParent(transform, false);
        Bounds bounds = GetComponent<Collider2D>().bounds;
        BarAnchor.position = new Vector3(bounds.center.x, bounds.max.y + barHeight, 0f);
    }

    void OnEnable() { ShowHealthBar(true); }
    void OnDisable() { ShowHealthBar(false); }

    // Enemies are registered for the UI while they are alive and visible
    public void ShowHealthBar(bool show)
    {
        GameState.HealthBarTargets.Remove(this);
        if (show && !IsDead)
            GameState.HealthBarTargets.Add(this);
    }

    // Later waves are tougher
    public void ScaleHealth(float multiplier)
    {
        maxHealth = Mathf.RoundToInt(maxHealth * multiplier);
        currentHealth = maxHealth;
    }

    // Slows the enemy down for a while (0.4 = 40% of its speed)
    public void Slow(float factor, float seconds)
    {
        factor = Mathf.Clamp(factor, 0.1f, 1f);
        if (Time.time < slowUntil && factor > slowFactor)
            return;
        slowFactor = factor;
        slowUntil = Mathf.Max(slowUntil, Time.time + seconds);
    }

    public void ClearSlow() { slowUntil = 0f; }

    public void Heal(int amount)
    {
        if (!IsDead)
            currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
    }

    public SpriteRenderer Body { get { return flashRenderer; } }

    // Changes the look, for example to a coloured outline
    public void SetMaterial(Material material)
    {
        normalMaterial = material;
        flashRenderer.sharedMaterial = material;
    }

    public void TakeDamage(int damage, int damageDirection)
    {
        TakeDamage(damage, damageDirection, DamageSource.Sword);
    }

    public void TakeDamage(int damage, int damageDirection, DamageSource source)
    {
        if (IsDead)
            return;

        foreach (Func<int, int, DamageSource, int> guard in Guards.ToArray())
        {
            damage = guard(damage, damageDirection, source);
            if (damage <= 0 || IsDead)
                return;
        }

        currentHealth -= damage;
        if (anim != null)
            anim.SetTrigger("Hurt");

        if (currentHealth > 0)
        {
            if (!HandlesKnockback && source != DamageSource.Effect)
                rb.AddForce(new Vector2(hitKnockback.x * damageDirection, hitKnockback.y), ForceMode2D.Impulse);

            if (flashRenderer != null && flashMaterial != null)
            {
                StopAllCoroutines();
                StartCoroutine(Flash());
            }
            Damaged?.Invoke(damageDirection);
            Struck?.Invoke(damage, damageDirection, source);
            Hurt?.Invoke(this, damage, source);
        }
        else
        {
            Die(source);
        }
    }

    private IEnumerator Flash()
    {
        flashRenderer.sharedMaterial = flashMaterial;
        yield return new WaitForSeconds(flashTime);
        flashRenderer.sharedMaterial = normalMaterial;
    }

    void Die(DamageSource source)
    {
        IsDead = true;
        StopAllCoroutines();
        if (flashRenderer != null)
            flashRenderer.sharedMaterial = normalMaterial;

        // Die animation
        if (anim != null)
            anim.SetBool("isDead", true);
        if (effect != null)
            Instantiate(effect, transform.position, Quaternion.identity);
        if (blood != null)
            GameFx.AddBlood(Instantiate(blood, transform.position, Quaternion.identity));

        // Disable the enemy
        GetComponent<Collider2D>().enabled = false;
        rb.gravityScale = 0;
        rb.linearVelocity = Vector2.zero;
        if (TryGetComponent(out EnemyFollower follower))
            follower.enabled = false;

        Died?.Invoke();
        Killed?.Invoke(this, source);
        this.enabled = false;
    }
}
