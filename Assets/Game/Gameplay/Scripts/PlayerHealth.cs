using System;
using UnityEngine;

/// Hearts of the player: damage, knockback, invulnerability, falling out of the arena and death.
public class PlayerHealth : MonoBehaviour
{
    public int maxHearts = 5;

    [Header("Getting hit")]
    public float invulnerableTime = 1f;
    public float dashInvulnerableTime = 0.35f;              // Dashing through danger is a real dodge
    [SerializeField] private Vector2 knockback = new Vector2(11f, 11f);
    [SerializeField] private float knockbackTime = 0.18f;   // Time without horizontal control
    [SerializeField] private float blinkRate = 14f;
    [SerializeField] private AudioClip hurtSound;

    [Header("Falling out of the arena")]
    [SerializeField] private float fallDistance = 40f;      // Used when the scene has no ArenaInfo

    [Header("Sprites shown over the normal animation (optional)")]
    [SerializeField] private Sprite[] hurtFrames;
    [SerializeField] private Sprite[] deathFrames;
    [SerializeField] private float overlayFps = 12f;

    public event Action Died;
    /// A dash carried the player through an attack that would have hit
    public event Action Dodged;

    public int Hearts { get; private set; }
    public bool IsDead { get; private set; }
    public bool IsInvulnerable { get { return IsDead || Time.time < invulnerableUntil || Time.time < dashUntil; } }

    /// Height of the floor the player is on, or was on before jumping. Enemies use it to choose a floor.
    public float FloorY { get; private set; }
    public Vector2 SafePosition { get { return safePosition; } }

    private PlayerPowers powers;        // Upgrade effects. Null in old test scenes.
    private CharacterController2D controller;
    private Rigidbody2D rb;
    private SpriteRenderer sprite;
    private float invulnerableUntil;
    private float dashUntil;
    private float overlayTime;
    private float safeTimer;
    private Vector2 safePosition;
    private float lastGroundY;

    private const int GroundMask = 1 << 8;
    private const float FeetOffset = 0.72f;     // From the pivot down to the feet

    private void Awake()
    {
        controller = GetComponent<CharacterController2D>();
        powers = GetComponent<PlayerPowers>();
        rb = GetComponent<Rigidbody2D>();
        sprite = GetComponent<SpriteRenderer>();
        Hearts = maxHearts;
        Publish();
        safePosition = transform.position;
        FloorY = lastGroundY = transform.position.y - FeetOffset;
    }

    private void OnEnable() { CharacterController2D.Dashed += OnDashed; }
    private void OnDisable() { CharacterController2D.Dashed -= OnDashed; }
    private void OnDashed() { dashUntil = Time.time + dashInvulnerableTime; }

    /// Takes hearts away. Returns false when the player could not be hurt.
    public bool TakeHit(int hearts, Vector2 from)
    {
        if (IsInvulnerable)
        {
            if (!IsDead && Time.time < dashUntil && Time.time >= invulnerableUntil)
                Dodged?.Invoke();
            return false;
        }
        if (powers != null && powers.StopsHit(from))
            return false;

        float away = transform.position.x >= from.x ? 1f : -1f;
        controller.Knockback(new Vector2(knockback.x * away, knockback.y), knockbackTime);
        LoseHearts(hearts);
        if (powers != null)
            powers.OnHurt();
        return true;
    }

    public void Heal(int hearts)
    {
        if (IsDead || Hearts >= maxHearts)
            return;
        Hearts = Mathf.Min(maxHearts, Hearts + hearts);
        Publish();
        GameState.RaisePlayerHealed();
    }

    public void AddMaxHeart(int heal = 1)
    {
        maxHearts++;
        Hearts = Mathf.Min(maxHearts, Hearts + heal);
        Publish();
        GameState.RaisePlayerHealed();
    }

    private void Publish()
    {
        GameState.Health = Hearts;
        GameState.MaxHealth = maxHearts;
    }

    public void MakeInvulnerable(float seconds)
    {
        invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + seconds);
    }

    private void LoseHearts(int hearts)
    {
        Hearts = Mathf.Max(0, Hearts - hearts);
        MakeInvulnerable(invulnerableTime);
        overlayTime = 0f;

        GameFx.HitSpark(transform.position);
        GameFlow.HitStop(0.08f);
        CameraShake.Shake(4f, 0.2f);
        if (hurtSound != null && TryGetComponent(out AudioSource source))
            source.PlayOneShot(hurtSound);

        // Rebirth: once per run the last blossom grows back
        bool reborn = Hearts == 0 && powers != null && powers.UseSecondLife();
        if (reborn)
        {
            Hearts = Mathf.Max(1, (maxHearts + 1) / 2);
            MakeInvulnerable(2.5f);
        }

        Publish();
        GameState.RaisePlayerHurt();
        if (Hearts == 0)
            Die();
    }

    private void Die()
    {
        IsDead = true;
        SetControl(false);
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        SetAlpha(1f);
        Died?.Invoke();

        // Without the game loop in the scene (old test scenes) the player simply gets up again
        if (GameFlow.Instance == null)
            Invoke(nameof(Revive), 1.5f);
    }

    private void Revive()
    {
        IsDead = false;
        Hearts = maxHearts;
        overlayTime = float.MaxValue;
        MakeInvulnerable(2f);
        SetControl(true);
        Publish();
    }

    private void SetControl(bool on)
    {
        controller.enabled = on;
        if (TryGetComponent(out PlayerCombat combat))
            combat.enabled = on;
    }

    private void FixedUpdate()
    {
        float feet = transform.position.y - FeetOffset;
        if (controller.IsGrounded)
            lastGroundY = feet;
        FloorY = Mathf.Min(feet, lastGroundY);

        if (IsDead)
        {
            // Slide to a stop
            rb.linearVelocity = new Vector2(Mathf.MoveTowards(rb.linearVelocity.x, 0f, 60f * Time.fixedDeltaTime), rb.linearVelocity.y);
            if (IsOutside())
            {
                rb.linearVelocity = Vector2.zero;
                rb.simulated = GameFlow.Instance == null;
                transform.position = safePosition;
            }
            return;
        }

        RememberSafeGround();
        if (IsOutside())
            FallOut();
    }

    // Remembers the last place with solid ground on both sides, away from any edge
    private void RememberSafeGround()
    {
        safeTimer = controller.IsGrounded && controller.IsOnSolidGround ? safeTimer + Time.fixedDeltaTime : 0f;
        if (safeTimer < 0.15f)
            return;

        Vector2 position = transform.position;
        bool left = Physics2D.Raycast(position + Vector2.left * 1.2f, Vector2.down, FeetOffset + 0.4f, GroundMask);
        bool right = Physics2D.Raycast(position + Vector2.right * 1.2f, Vector2.down, FeetOffset + 0.4f, GroundMask);
        if (left && right)
            safePosition = position;
    }

    private bool IsOutside()
    {
        Vector2 position = transform.position;
        if (ArenaInfo.Instance == null)
            return position.y < safePosition.y - fallDistance;

        Bounds bounds = ArenaInfo.Instance.bounds;
        return position.y < bounds.min.y || position.x < bounds.min.x || position.x > bounds.max.x;
    }

    private void FallOut()
    {
        transform.position = safePosition;
        rb.linearVelocity = Vector2.zero;
        LoseHearts(1);
        MakeInvulnerable(1.5f);
    }

    // Runs after the Animator, so it can blink and show hurt frames without touching the animation states
    private void LateUpdate()
    {
        overlayTime += Time.deltaTime;

        Sprite[] frames = IsDead ? deathFrames : hurtFrames;
        if (frames != null && frames.Length > 0)
        {
            int frame = (int)Mathf.Min(overlayTime * overlayFps, 1000f);
            if (IsDead)
                sprite.sprite = frames[Mathf.Min(frame, frames.Length - 1)];
            else if (Hearts < maxHearts && frame < frames.Length)
                sprite.sprite = frames[frame];
        }

        if (!IsDead)
        {
            bool blinkOff = Time.time < invulnerableUntil && Mathf.Repeat(Time.time * blinkRate, 1f) > 0.5f;
            SetAlpha(blinkOff ? 0.4f : 1f);
        }
    }

    private void SetAlpha(float alpha)
    {
        Color color = sprite.color;
        color.a = alpha;
        sprite.color = color;
    }
}
