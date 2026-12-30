using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerCombat : MonoBehaviour
{
    /// A sword swing begins (the blade lands about 0.15 s later)
    public static event Action Swung;

    public Animator anim;
    public Transform attackPoint;
    [SerializeField] private Transform wallCheck;   // A position marking where to check if the player is touching a wall

    public float attackRange = 1f;
    public int attackDamage = 40;
    public int dashDamage = 100;
    public float attackRate = 2f; // How many attacks per second
    [SerializeField] private float dashCutBeyond = 1f;   // The cut reaches this far past the place where the player stops
    [SerializeField] private float dashCutHeight = 1.3f;

    [Header("Extra moves")]
    [Range(0f, 1f)] public float dashKillRefund = 0.5f;  // Part of the dash cooldown given back per enemy killed by a dash
    public float pogoSpeed = 20f;                        // Bounce after hitting something below with Down + Attack in the air
    [SerializeField] private Vector2 pogoOffset = new Vector2(0f, -1.1f);

    bool isAttacking = false;
    float nextAttackTime = 0f;
    bool downStrike;

    public LayerMask enemyLayers;

    private AudioSource source;
    public AudioClip swordSound;
    public AudioClip swordHitSound;
    public AudioClip dashSound;

    private CharacterController2D controller;
    private InputAction attackAction;
    private InputAction moveAction;
    private readonly HashSet<Enemy> struck = new HashSet<Enemy>();
    private PlayerPowers powers;        // Upgrade effects. Null in old test scenes.
    private float baseAttackRate;
    private static readonly int AttackState = Animator.StringToHash("Samurai_Attack_1");
    private static readonly int RunState = Animator.StringToHash("Samurai_Run");

    /// When the last swing began, and whether it is a downward strike
    public float LastSwingTime { get; private set; } = -10f;
    public bool IsDownStrike { get { return downStrike; } }
    public Vector2 StrikeCenter { get { return downStrike ? (Vector2)transform.position + pogoOffset : (Vector2)attackPoint.position; } }
    private float AttackRate { get { return attackRate * (powers != null ? powers.AttackSpeed : 1f); } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Swung = null; }

    void Start()
    {
        attackAction = InputSystem.actions.FindAction("Player/Attack", true);
        moveAction = InputSystem.actions.FindAction("Player/Move", true);
        source = GetComponent<AudioSource>();
        controller = GetComponent<CharacterController2D>();
        powers = GetComponent<PlayerPowers>();
        baseAttackRate = attackRate;
    }


    // Update is called once per frame
    void Update()
    {
        if (Time.time >= nextAttackTime)
        {
            if (attackAction.WasPressedThisFrame())
            {
                isAttacking = true;
                anim.SetBool("isAttacking", isAttacking);
                nextAttackTime = Time.time + 1f / AttackRate;

                // Down + Attack in the air strikes below the player
                downStrike = !controller.IsGrounded && moveAction.ReadValue<Vector2>().y < -0.5f;
                LastSwingTime = Time.time;
                Swung?.Invoke();
            }
        }

        // The animations keep up with the upgrades. Without upgrades the speed is always 1.
        int state = anim.GetCurrentAnimatorStateInfo(0).shortNameHash;
        anim.speed = state == AttackState ? Mathf.Max(1f, AttackRate / baseAttackRate)
            : state == RunState ? Mathf.Sqrt(controller.speedMultiplier) : 1f;
    }

    private void OnDisable() { anim.speed = 1f; }

    // This function is called as an event by the animation, at the moment of the actual attack frame
    void Attack()
    {
        int direction = CharacterController2D.facingDirection;
        Vector2 center = StrikeCenter;
        if (powers != null)
            powers.OnSwing(center, direction, downStrike);

        // Detect enemies in range of attack
        struck.Clear();
        foreach (Collider2D hit in Physics2D.OverlapCircleAll(center, attackRange, enemyLayers))
        {
            Enemy enemy = hit.GetComponentInParent<Enemy>();
            if (enemy != null && !enemy.IsDead)
                struck.Add(enemy);
        }

        // Arrows and bombs in reach are knocked back at the enemies
        int deflected = Deflectable.DeflectAll(center, attackRange + 0.3f, direction);

        bool hitSomething = struck.Count > 0 || deflected > 0;
        PlaySound(hitSomething ? swordHitSound : swordSound);

        // Apply damage to enemies in range
        bool first = true;
        foreach (Enemy enemy in struck)
        {
            GameFx.HitSpark(Vector2.Lerp(center, enemy.transform.position, 0.6f));
            Strike(enemy, attackDamage, direction, DamageSource.Sword, first);
            first = false;
        }

        if (hitSomething)
        {
            GameFlow.HitStop(0.045f);
            CameraShake.Shake(1.5f, 0.1f);
            if (downStrike)
            {
                controller.Bounce(pogoSpeed);
                if (powers != null)
                    powers.OnPogo(center, struck);
            }
        }
    }

    // One hit of the sword or the dash, with everything the upgrades add to it
    private void Strike(Enemy enemy, int damage, int direction, DamageSource source, bool canChain)
    {
        if (powers != null)
            powers.Strike(enemy, damage, direction, source, canChain);
        else
            enemy.TakeDamage(damage, direction, source);
    }

    /// Damages every enemy on the path of a dash. A wall that stopped the dash also stops the cut.
    public void DashAttack(Vector2 from, Vector2 to, int direction, bool blocked)
    {
        struck.Clear();
        Vector2 path = to - from;
        path.x += direction * (blocked ? 0.4f : dashCutBeyond);
        foreach (RaycastHit2D hit in Physics2D.BoxCastAll(from + Vector2.up * 0.1f, new Vector2(0.1f, dashCutHeight), 0f, path, path.magnitude, enemyLayers))
        {
            Enemy enemy = hit.collider.GetComponentInParent<Enemy>();
            if (enemy != null && !enemy.IsDead)
                struck.Add(enemy);
        }

        if (struck.Count == 0)
            return;

        PlaySound(dashSound);

        // Apply damage to enemies in range
        bool first = true;
        foreach (Enemy enemy in struck)
        {
            GameFx.HitSpark(enemy.transform.position + Vector3.up * 0.5f);
            Strike(enemy, dashDamage, direction, DamageSource.Dash, first);
            first = false;
            if (enemy.IsDead)
                controller.RefundDash(dashKillRefund);
        }
        GameFlow.HitStop(0.07f);
    }

    /// A clash of steel for blocked and parried hits
    public void PlayClash() { source.PlayOneShot(swordHitSound); }

    private void PlaySound(AudioClip clip)
    {
        source.clip = clip;
        source.Play();
    }

    // This function is called as an event by the animation, when the last frame is done
    private void AttackFinished()
    {
        isAttacking = false;
        anim.SetBool("isAttacking", isAttacking);
    }

    void OnDrawGizmos()
    {
        if (attackPoint == null)
            return;

        Gizmos.DrawWireSphere(attackPoint.position, attackRange);
    }
}
