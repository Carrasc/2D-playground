using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// What the upgrades do in a fight. PlayerUpgrades sets the levels (0 = not taken), PlayerCombat and
/// PlayerHealth ask here, PlayerFx shows it. It sits on the player, so a restart starts clean.
public class PlayerPowers : MonoBehaviour
{
    // Levels, one per upgrade
    [NonSerialized] public int crit, execute, momentum, swordWave, berserk, burn, frost, chain, thorns, petalGuard, pogo, shadow, magnet;
    [NonSerialized] public int reach;
    [NonSerialized] public bool parry, secondLife;

    // Numbers per level. The texts of the upgrades read them too.
    public static readonly float[] CritChance = { 0f, 0.2f, 0.35f, 0.5f };
    public const float CritDamage = 2.5f;
    public static readonly float[] ExecuteBelow = { 0f, 0.2f, 0.3f, 0.4f };
    private const float ExecuteBossBelow = 0.1f;
    public static readonly float[] MomentumPerKill = { 0f, 0.08f, 0.12f };
    public const int MomentumSteps = 10;
    public static readonly float[] BurnShare = { 0f, 0.6f, 1f, 1.5f };
    public const float BurnTime = 3f;
    public static readonly float[] FrostSlow = { 0f, 0.35f, 0.5f, 0.65f };
    public const float FrostTime = 2.5f;
    public const float ChainShare = 0.6f;
    private const float ChainRange = 5.5f;
    public static readonly int[] ThornDamage = { 0, 100, 200, 300 };
    private const float ThornRadius = 4f;
    public static readonly float[] GuardTime = { 0f, 20f, 14f, 9f };
    public static readonly int[] PogoDamage = { 0, 80, 160 };
    private const float PogoRadius = 2.6f;
    public const int BerserkHearts = 2;
    public static readonly float[] MagnetRange = { 1f, 3f, 5f };
    public static readonly float[] MagnetDrops = { 0f, 0.05f, 0.1f };   // Extra chance per kill
    private const float ParryWindow = 0.2f;
    private const float ShadowDelay = 0.35f;

    /// An enemy whose hit was parried
    public event Action<Enemy> Parried;

    private class Burning { public Enemy enemy; public float perTick, left, tick; }
    private struct Shadow { public float time; public Vector2 from, to; public int direction; public bool blocked; }

    private readonly List<Burning> burning = new List<Burning>();
    private readonly List<Shadow> shadows = new List<Shadow>();
    private readonly List<Enemy> targets = new List<Enemy>();
    private readonly List<Enemy> chained = new List<Enemy>();
    private PlayerCombat combat;
    private PlayerHealth health;
    private CharacterController2D controller;
    private PlayerFx fx;
    private int swings;
    private float guardTimer;

    private const int EnemyMask = 1 << 9, SolidMask = 1 << 8;

    public bool IsBerserk { get { return berserk > 0 && health.Hearts <= BerserkHearts && !health.IsDead; } }
    public float AttackSpeed { get { return IsBerserk ? 1.5f : 1f; } }
    public float ExtraHeartDrops { get { return MagnetDrops[magnet]; } }     // The WaveDirector drops them
    public float PickupRange { get { return MagnetRange[magnet]; } }
    public int MomentumLevel { get { return momentum > 0 ? Mathf.Min(GameState.Combo, MomentumSteps) : 0; } }
    public bool GuardReady { get { return petalGuard > 0 && guardTimer <= 0f; } }

    /// Everything that multiplies sword and dash damage right now
    public float DamageScale
    {
        get { return (1f + MomentumPerKill[momentum] * MomentumLevel) * (IsBerserk ? 2f : 1f); }
    }

    private void Awake()
    {
        combat = GetComponent<PlayerCombat>();
        health = GetComponent<PlayerHealth>();
        controller = GetComponent<CharacterController2D>();
        if (!TryGetComponent(out fx))
            fx = gameObject.AddComponent<PlayerFx>();
    }

    private void OnEnable()
    {
        controller.DashDone += OnDash;
    }

    private void OnDisable()
    {
        controller.DashDone -= OnDash;
    }

    private void Update()
    {
        if (guardTimer > 0f && !health.IsDead)
        {
            guardTimer -= Time.deltaTime;
            if (guardTimer <= 0f)
                fx.GuardGrown();
        }
        UpdateBurning();
        for (int i = shadows.Count - 1; i >= 0; i--)
            if (Time.time >= shadows[i].time)
            {
                Shadow cut = shadows[i];
                shadows.RemoveAt(i);
                fx.ShadowCut(cut.from, cut.to);
                combat.DashAttack(cut.from, cut.to, cut.direction, cut.blocked);
            }
    }

    // ---- Hitting ----

    /// A hit of the sword, the dash or the wind blade, with all upgrades. False when the enemy was not hurt.
    public bool Strike(Enemy enemy, int damage, int direction, DamageSource source, bool canChain)
    {
        if (enemy == null || enemy.IsDead)
            return false;

        Vector2 center = CenterOf(enemy);
        bool isCrit = Random.value < CritChance[crit];
        int amount = Mathf.RoundToInt(damage * DamageScale * (isCrit ? CritDamage : 1f));
        int before = enemy.Health;
        enemy.TakeDamage(amount, direction, source);
        if (!enemy.IsDead && enemy.Health >= before)
            return false;   // Blocked

        if (isCrit)
        {
            fx.Crit(center);
            CameraShake.Shake(3f, 0.12f);
        }

        if (execute > 0 && !enemy.IsDead)
        {
            bool isBoss = GameState.Boss != null && ReferenceEquals(GameState.Boss, enemy);
            if (enemy.Health <= enemy.MaxHealth * (isBoss ? ExecuteBossBelow : ExecuteBelow[execute]))
            {
                enemy.TakeDamage(enemy.Health, direction, source);
                if (enemy.IsDead)
                    fx.Execute(center);
            }
        }

        if (!enemy.IsDead)
        {
            if (burn > 0)
                Ignite(enemy, amount * BurnShare[burn]);
            if (frost > 0)
            {
                enemy.Slow(1f - FrostSlow[frost], FrostTime);
                fx.Frost(enemy, FrostTime);
            }
        }

        if (chain > 0 && canChain)
            Lightning(enemy, center, Mathf.RoundToInt(amount * ChainShare), direction);
        return true;
    }

    // Jumps from enemy to enemy, never twice to the same one and never through walls
    private void Lightning(Enemy start, Vector2 from, int damage, int direction)
    {
        chained.Clear();
        chained.Add(start);
        for (int jump = 0; jump < chain; jump++)
        {
            Enemy next = null;
            float nearest = ChainRange;
            FindEnemies(from, ChainRange);
            foreach (Enemy enemy in targets)
            {
                float distance = Vector2.Distance(from, CenterOf(enemy));
                if (distance >= nearest || chained.Contains(enemy) || Physics2D.Linecast(from, CenterOf(enemy), SolidMask))
                    continue;
                next = enemy;
                nearest = distance;
            }
            if (next == null)
                return;
            chained.Add(next);
            Vector2 to = CenterOf(next);
            fx.Bolt(from, to);
            next.TakeDamage(damage, direction, DamageSource.Effect);
            from = to;
        }
    }

    private void Ignite(Enemy enemy, float total)
    {
        Burning fire = burning.Find(b => b.enemy == enemy);
        if (fire == null)
        {
            fire = new Burning { enemy = enemy, tick = 0.5f };
            burning.Add(fire);
        }
        fire.perTick = Mathf.Max(fire.perTick, total / (BurnTime / 0.5f));
        fire.left = BurnTime;
        fx.Burn(enemy, BurnTime);
    }

    private void UpdateBurning()
    {
        for (int i = burning.Count - 1; i >= 0; i--)
        {
            Burning fire = burning[i];
            if (fire.enemy == null || fire.enemy.IsDead)
            {
                burning.RemoveAt(i);
                continue;
            }
            fire.left -= Time.deltaTime;
            fire.tick -= Time.deltaTime;
            bool over = fire.left <= 0f;
            if (over)
                burning.RemoveAt(i);    // First, because the damage may kill and call back
            if (fire.tick <= 0f || over)
            {
                fire.tick += 0.5f;
                fire.enemy.TakeDamage(Mathf.Max(1, Mathf.RoundToInt(fire.perTick)), 0, DamageSource.Effect);
            }
        }
    }

    private void Blast(Vector2 center, float radius, int damage)
    {
        FindEnemies(center, radius);
        for (int i = targets.Count - 1; i >= 0; i--)
        {
            Enemy enemy = targets[i];
            if (enemy != null && !enemy.IsDead)
                enemy.TakeDamage(damage, CenterOf(enemy).x >= center.x ? 1 : -1, DamageSource.Explosion);
        }
        targets.Clear();
    }

    private void FindEnemies(Vector2 center, float radius)
    {
        targets.Clear();
        foreach (Collider2D hit in Physics2D.OverlapCircleAll(center, radius, EnemyMask))
        {
            Enemy enemy = hit.GetComponentInParent<Enemy>();
            if (enemy != null && !enemy.IsDead && !targets.Contains(enemy))
                targets.Add(enemy);
        }
    }

    public static Vector2 CenterOf(Enemy enemy)
    {
        return enemy.TryGetComponent(out Collider2D shape) && shape.enabled ? (Vector2)shape.bounds.center : (Vector2)enemy.transform.position + Vector2.up * 0.8f;
    }

    // ---- Moments of the player ----

    /// The blade of a swing lands
    public void OnSwing(Vector2 center, int direction, bool down)
    {
        if (reach > 0)
            fx.Slash(center, combat.attackRange, down);

        if (swordWave > 0 && ++swings % 3 == 0)
            fx.Wave(this, center, down ? Vector2.down : Vector2.right * direction, Mathf.RoundToInt(combat.attackDamage));
    }

    /// A downward strike hit something and the player bounces
    public void OnPogo(Vector2 center, ICollection<Enemy> hit)
    {
        if (pogo == 0)
            return;
        fx.Shockwave(center + Vector2.down * 0.4f, PogoRadius);
        CameraShake.Shake(3f, 0.15f);
        Blast(center, PogoRadius, Mathf.RoundToInt(PogoDamage[pogo] * DamageScale));
    }

    private void OnDash(Vector2 from, Vector2 to, int direction, bool blocked)
    {
        if (shadow == 0)
            return;
        shadows.Add(new Shadow { time = Time.time + ShadowDelay, from = from, to = to, direction = direction, blocked = blocked });
        fx.ShadowWaits(from, ShadowDelay);
    }

    /// Asked before the player loses blossoms: a parry or the petals can stop the hit.
    public bool StopsHit(Vector2 from)
    {
        float side = from.x - transform.position.x;
        bool inFront = Mathf.Abs(side) < 0.5f || side * CharacterController2D.facingDirection > 0f;
        if (parry && inFront && Time.time - combat.LastSwingTime <= ParryWindow)
        {
            Parry(from);
            return true;
        }

        if (GuardReady)
        {
            guardTimer = GuardTime[petalGuard];
            health.MakeInvulnerable(0.8f);
            fx.GuardBroken();
            combat.PlayClash();
            CameraShake.Shake(2.5f, 0.15f);
            OnHurt();
            return true;
        }
        return false;
    }

    private void Parry(Vector2 from)
    {
        health.MakeInvulnerable(0.5f);
        combat.PlayClash();
        GameFlow.HitStop(0.1f);
        CameraShake.Shake(3f, 0.15f);
        fx.Parry(combat.StrikeCenter);
        Deflectable.DeflectAll(transform.position, 2.5f, CharacterController2D.facingDirection);

        FindEnemies(from, 2.5f);
        Enemy attacker = null;
        float nearest = float.MaxValue;
        foreach (Enemy enemy in targets)
        {
            float distance = Vector2.Distance(from, CenterOf(enemy));
            if (distance < nearest)
            {
                attacker = enemy;
                nearest = distance;
            }
        }
        if (attacker == null)
            return;
        Parried?.Invoke(attacker);
        attacker.Slow(0.3f, 1.5f);
        attacker.TakeDamage(Mathf.RoundToInt(combat.attackDamage * 0.5f), CharacterController2D.facingDirection, DamageSource.Sword);
    }

    /// The player was hurt (or the petals took the hit)
    public void OnHurt()
    {
        if (thorns == 0)
            return;
        fx.Thorns(ThornRadius);
        Blast(health.transform.position, ThornRadius, ThornDamage[thorns]);
    }

    public bool UseSecondLife()
    {
        if (!secondLife)
            return false;
        secondLife = false;
        fx.Rebirth();
        GameFlow.HitStop(0.2f);
        CameraShake.Shake(6f, 0.4f);
        Blast(transform.position, 6f, 200);
        return true;
    }
}
