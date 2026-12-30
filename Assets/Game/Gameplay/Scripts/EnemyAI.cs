using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// Base of every wave enemy. It thinks until it starts an action (attack, dodge, stagger); an action is a small
/// script of steps that runs in physics time. Subclasses only describe what they decide and what their moves look like.
[RequireComponent(typeof(Enemy), typeof(Rigidbody2D), typeof(CharacterAnimator))]
public abstract class EnemyAI : MonoBehaviour
{
    /// Every wave enemy that exists (also those still inside a portal)
    public static readonly List<EnemyAI> All = new List<EnemyAI>();

    [Header("Common")]
    [SerializeField] protected float moveSpeed = 7f;
    [SerializeField] protected float acceleration = 60f;
    [SerializeField] protected int hearts = 1;                  // Damage to the player
    [SerializeField] protected float windup = 0.45f;            // Telegraph time before an attack
    [SerializeField] protected float attackCooldown = 1.2f;
    [SerializeField] private bool artFacesRight = false;
    [SerializeField] protected SpriteRenderer sprite;
    [SerializeField] protected GameObject warning;              // "!" above the head during a telegraph
    [SerializeField] protected Color warningTint = new Color(1f, 0.65f, 0.55f);
    [SerializeField] private Color bodyTint = Color.white;      // Tells variants of the same sprite apart

    [SerializeField] protected Color slashTint = Color.white;    // Of the effect that shows its blows
    [SerializeField] private float strideSpeed = 6f;            // Speed at which the feet of the run animation do not slide

    [Header("Taking hits")]
    [SerializeField] private int staggerLimit = 1;              // Hits in a row that interrupt it, after that it keeps going
    [SerializeField] private float staggerTime = 0.24f;
    [SerializeField] private float steadyTime = 1.6f;           // Seconds until one of those hits is forgotten
    [SerializeField] protected float dodgeCooldown = 3f;        // Seconds between dodges (0 = never dodges)

    [Header("Never stuck")]
    [SerializeField] private float rescueTime = 2.8f;           // Seconds without any progress before a portal helps
    [SerializeField] private float restlessTime = 0.8f;         // Seconds it may stand still before it does something

    private const float MinimumWindup = 0.36f;                  // Every attack can be seen coming

    public Enemy Life { get; private set; }
    public bool IsAttacking { get; private set; }
    public bool IsBusy { get { return action.Count > 0; } }
    public bool IsHidden { get; private set; }
    public bool IsBoss { get; protected set; }
    public int Facing { get; private set; } = 1;
    public SquadRole Role { get; set; }
    [System.NonSerialized] public bool roleGiven;               // Used by the squad while it hands out roles
    /// Fights close up and takes part in pressing and flanking
    public virtual bool IsFighter { get { return true; } }
    public virtual bool AttacksFromDistance { get { return false; } }
    /// A blow of this enemy has just hurt the player
    public event System.Action LandedHit;

    protected const int SolidMask = 1 << 8;
    protected const int FloorMask = 1 << 8 | 1 << 11;

    protected Rigidbody2D rb;
    protected BoxCollider2D body;
    protected CharacterAnimator anim;
    protected Transform player;
    protected PlayerHealth playerHealth;
    protected EnemySquad squad;
    protected float speedScale = 1f;
    protected bool unstoppable;             // In the middle of a blow: light hits do not interrupt it
    protected bool landed;                  // The current attack has hit the player

    private readonly Stack<IEnumerator> action = new Stack<IEnumerator>();
    private int actionVersion;              // Changes when the running action is replaced
    private float cooldownScale = 1f, windupScale = 1f;
    private float nextAttack, nextDodge;
    private float staggerCount;
    private float lastProgress, stillTime;
    private int seenSwings;
    private bool isWarning, isStunned;
    private float fade = 1f;

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        body = GetComponent<BoxCollider2D>();
        anim = GetComponent<CharacterAnimator>();
        Life = GetComponent<Enemy>();
        Life.HandlesKnockback = true;
        Life.Guards.Add((damage, direction, source) => IsHidden ? 0 : damage);
        Life.Struck += OnStruck;
        Life.Died += OnDied;
        if (warning != null)
            warning.SetActive(false);

        GameObject target = GameObject.FindWithTag("Player");
        if (target != null)
        {
            player = target.transform;
            playerHealth = target.GetComponent<PlayerHealth>();
        }
        squad = EnemySquad.Instance;
        seenSwings = squad != null ? squad.SwingCount : 0;
        nextAttack = Time.time + Random.Range(0.2f, 0.7f);
        lastProgress = Time.time;
        ShowColor();
    }

    private void OnEnable() { All.Add(this); }
    private void OnDisable() { All.Remove(this); }

    /// Makes the enemy tougher and more eager. Called right after it is created. Scales multiply.
    public void Configure(float health, float speed, float cooldown, float telegraph = 1f)
    {
        Life.ScaleHealth(health);
        speedScale *= speed;
        cooldownScale *= cooldown;
        windupScale *= telegraph;
    }

    /// Its own blows cost the player one blossom more. Arrows and bombs stay the same.
    public void HitHarder() { hearts++; }

    // ---- Behaviour ----

    /// Decides what to do. Runs every physics step while no action is running.
    protected abstract void Think();
    /// Runs instead of Think when there is nobody to fight.
    protected abstract void Idle();
    /// Cleans up after an action that finished or was interrupted.
    protected virtual void ActionEnded() { }
    /// Light hits do not interrupt it at all
    protected virtual bool ShrugsOffHits { get { return IsBoss; } }
    /// Something visible to do when it has been standing around. Null when there is nothing.
    protected virtual IEnumerator Fidget() { return null; }

    protected bool PlayerAlive { get { return playerHealth != null && !playerHealth.IsDead && squad != null; } }
    protected Vector2 Center { get { return (Vector2)transform.position + body.offset; } }
    protected Vector2 ToPlayer { get { return (Vector2)player.position - Center; } }
    protected int SideOfPlayer { get { return ToPlayer.x > 0f ? 1 : -1; } }
    protected bool CanSeePlayer { get { return !Physics2D.Linecast(Center, player.position, SolidMask); } }
    protected float Skill { get { return squad != null ? squad.skill : 0f; } }
    /// Seconds per physics step for this enemy (less while it is slowed)
    protected float Step { get { return Time.fixedDeltaTime * Life.SpeedFactor; } }
    protected float RunSpeed { get { return moveSpeed * speedScale * Life.SpeedFactor; } }
    protected static bool Chance(float probability) { return Random.value < probability; }

    protected virtual void FixedUpdate()
    {
        if (Life.IsDead || IsHidden || squad == null)
            return;
        Decide();
        Vector2 velocity = rb.linearVelocity;
        anim.Move(velocity.x, velocity.y, OnFloor, Mathf.Clamp(Mathf.Abs(velocity.x) / strideSpeed, 0.5f, 1.8f));
    }

    /// Shows the jump and fall animations while this is false
    protected virtual bool OnFloor { get { return true; } }

    private void Decide()
    {
        anim.Speed = Life.SpeedFactor;
        staggerCount = Mathf.Max(0f, staggerCount - Time.fixedDeltaTime / steadyTime);

        CheckLost();
        if (IsHidden)
            return;
        if (action.Count > 0)
        {
            stillTime = 0f;
            RunAction();
            return;
        }
        if (!PlayerAlive)
        {
            Idle();
            return;
        }
        if (TryToDodge() || TryToFidget())
            return;
        Think();
    }

    // ---- Actions ----

    /// Starts an attack when the cooldown is over and the squad agrees.
    protected bool TryAttack(IEnumerator routine)
    {
        if (!AttackReady || action.Count > 0 || !squad.MayAttack(this, AttacksFromDistance))
            return false;
        landed = false;
        IsAttacking = true;
        action.Push(routine);
        return true;
    }

    protected bool AttackReady { get { return Time.time >= nextAttack; } }

    /// Starts something that is not an attack (a dodge, a blink, a feint). It replaces whatever is running.
    protected void Act(IEnumerator routine)
    {
        EndAction();
        action.Push(routine);
    }

    // Steps may contain other steps: "yield return Telegraph(...)" runs that one to its end first
    private void RunAction()
    {
        while (action.Count > 0)
        {
            IEnumerator current = action.Peek();
            int version = actionVersion;
            bool more = current.MoveNext();
            if (version != actionVersion)
                return;         // Replaced from inside, for example by a counter hit
            if (!more)
            {
                action.Pop();
                continue;
            }
            if (!(current.Current is IEnumerator inner))
                return;
            action.Push(inner);
        }
        EndAction();
    }

    private void EndAction()
    {
        action.Clear();
        actionVersion++;
        if (IsAttacking)
        {
            nextAttack = Time.time + attackCooldown * cooldownScale * Random.Range(0.75f, 1.3f);
            Progress();
        }
        IsAttacking = false;
        unstoppable = false;
        isStunned = false;
        ShowWarning(false);
        if (!Life.IsDead)
            anim.Stop();
        ActionEnded();
    }

    protected IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds; t += Step)
            yield return null;
    }

    /// The warning before every attack: "!" above the head and a clip that takes exactly this long.
    protected IEnumerator Telegraph(float seconds, string clip)
    {
        seconds = Mathf.Max(MinimumWindup, seconds * windupScale);
        anim.Do(clip, seconds);
        ShowWarning(true);
        for (float t = 0f; t < seconds; t += Step)
        {
            Brake();
            yield return null;
        }
        ShowWarning(false);
    }

    /// Dazed and open to attack
    protected IEnumerator Stunned(float seconds, string clip)
    {
        isStunned = true;
        ShowColor();
        anim.Do(clip, seconds);
        for (float t = 0f; t < seconds; t += Step)
        {
            Brake();
            yield return null;
        }
        isStunned = false;
        ShowColor();
    }

    protected virtual void Brake() { rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, Vector2.zero, 60f * Time.fixedDeltaTime); }

    protected void SetTint(Color color)
    {
        bodyTint = color;
        ShowColor();
    }

    protected void ShowWarning(bool on)
    {
        isWarning = on;
        if (warning != null)
            warning.SetActive(on);
        ShowColor();
    }

    /// 1 fully visible, 0 invisible
    protected void SetFade(float alpha)
    {
        fade = alpha;
        ShowColor();
    }

    private void ShowColor()
    {
        Color color = bodyTint * (isWarning ? warningTint : isStunned ? new Color(0.65f, 0.75f, 1f) : Color.white);
        color.a = fade;
        sprite.color = color;
    }

    /// Hurts the player if the box touches them. Once per attack.
    protected bool HitPlayer(Vector2 center, Vector2 size)
    {
        if (landed || !Physics2D.OverlapBox(center, size, 0f, 1 << 10) || !playerHealth.TakeHit(hearts, Center))
            return false;
        landed = true;
        LandedHit?.Invoke();
        return true;
    }

    // ---- Reacting to the player ----

    /// What this enemy does to get away from a blade. Null when it does nothing.
    protected virtual IEnumerator Dodge() { return null; }

    // Reacts once to every sword swing close by. Better enemies react more often.
    private bool TryToDodge()
    {
        if (seenSwings == squad.SwingCount)
            return false;
        seenSwings = squad.SwingCount;
        Vector2 to = ToPlayer;
        bool inDanger = Mathf.Abs(to.x) < 3f && Mathf.Abs(to.y) < 2f && Time.time - squad.LastSwing < 0.15f
            && -to.x * CharacterController2D.facingDirection > -0.3f;
        if (dodgeCooldown <= 0f || !inDanger || Time.time < nextDodge || !Chance(0.25f + 0.5f * Skill))
            return false;
        return TryDodgeNow();
    }

    private bool TryDodgeNow()
    {
        IEnumerator routine = Dodge();
        if (routine == null)
            return false;
        nextDodge = Time.time + dodgeCooldown * Random.Range(0.8f, 1.3f);
        Act(routine);
        return true;
    }

    // Hits interrupt it, but not for ever: after a few in a row it stands firm and gets out or strikes back
    private void OnStruck(int damage, int direction, DamageSource source)
    {
        Progress();
        if (source == DamageSource.Effect)
            return;
        bool heavy = source != DamageSource.Sword;
        bool holds = !heavy && (unstoppable || staggerCount >= staggerLimit);
        if (isStunned || ShrugsOffHits)
            return;
        if (holds)
        {
            if (!IsAttacking && dodgeCooldown > 0f && Time.time >= nextDodge)
                TryDodgeNow();
            return;
        }
        staggerCount++;
        Knock(direction);
        Act(Stagger(heavy ? staggerTime * 1.4f : staggerTime));
    }

    /// Thrown back by a hit
    protected virtual void Knock(int direction)
    {
        rb.linearVelocity = new Vector2(Life.hitKnockback.x * direction, Life.hitKnockback.y);
    }

    private IEnumerator Stagger(float seconds)
    {
        anim.Do("hurt", seconds);
        yield return Wait(seconds);
    }

    /// Stops whatever it is doing and leaves it open for a while (guard or armour broken)
    protected void Daze(float seconds)
    {
        Act(Stunned(seconds, "hurt"));
        isStunned = true;       // From now on, so the hit that caused it does not turn it into a short stagger
    }

    /// The player turned its blow aside
    public void Parried()
    {
        if (!Life.IsDead && !IsHidden)
            Daze(IsBoss ? 0.6f : 1f);
    }

    protected virtual void OnDied()
    {
        EndAction();
        StopAllCoroutines();
        SetFade(1f);
        anim.Speed = 1f;
        StartCoroutine(Perish());
    }

    /// Gets the body to the floor before it plays its death
    protected virtual IEnumerator DeathFall() { yield break; }

    private IEnumerator Perish()
    {
        yield return DeathFall();
        anim.Do("death");
        yield return new WaitForSeconds(anim.Length("death") + (IsBoss ? 0.8f : 0.3f));
        for (float t = 0.3f; t > 0f; t -= Time.deltaTime)
        {
            SetFade(t / 0.3f);
            yield return null;
        }
        Destroy(gameObject);
    }

    // ---- Never stuck ----

    /// Called whenever it really gets somewhere: further along its way, in place to fight, or attacking.
    /// Being close to the player or seeing them does not count.
    protected void Progress() { lastProgress = Time.time; }

    /// Seconds without getting anywhere
    public float Lost { get { return Time.time - lastProgress; } }
    /// Seconds it has been standing still without doing anything
    public float Still { get { return stillTime; } }

    private bool TryToFidget()
    {
        stillTime = rb.linearVelocity.sqrMagnitude > 0.5f ? 0f : stillTime + Time.fixedDeltaTime;
        if (stillTime < restlessTime)
            return false;
        IEnumerator routine = Fidget();
        if (routine == null)
            return false;
        stillTime = 0f;
        Act(routine);
        return true;
    }

    // A portal helps whoever cannot get to the player, no matter how close it is
    private void CheckLost()
    {
        if (!PlayerAlive || IsAttacking)
            Progress();
        ArenaInfo arena = ArenaInfo.Instance;
        bool outside = arena != null && !arena.bounds.Contains(new Vector3(transform.position.x, transform.position.y, arena.bounds.center.z));
        if ((!outside && Lost < rescueTime) || WaveDirector.Instance == null)
            return;
        Progress();
        EndAction();
        WaveDirector.Instance.Relocate(this);
    }

    /// Hidden enemies do nothing, cannot be hit and wait inside a portal.
    public void SetHidden(bool hidden)
    {
        IsHidden = hidden;
        Life.ClearSlow();
        sprite.enabled = !hidden;
        body.enabled = !hidden;
        rb.simulated = !hidden;
        Life.ShowHealthBar(!hidden);
        if (hidden)
            return;
        rb.linearVelocity = Vector2.zero;
        Progress();
    }

    /// Places the enemy so that it stands on (or floats at) the given point.
    public virtual void PlaceAt(Vector2 point)
    {
        transform.position = point;
        if (player != null)
            Face(player.position.x - point.x);
    }

    // ---- Helpers ----

    protected void Face(float direction)
    {
        if (Mathf.Abs(direction) < 0.05f)
            return;
        Facing = direction > 0f ? 1 : -1;
        sprite.flipX = (Facing > 0) != artFacesRight;
    }

    /// Direction away from enemies standing on the same spot, so groups spread out.
    protected Vector2 Separation(float radius)
    {
        Vector2 push = Vector2.zero;
        Vector2 center = Center;
        foreach (EnemyAI other in All)
        {
            if (other == this || other.IsHidden || other.Life.IsDead)
                continue;
            Vector2 offset = center - other.Center;
            float distance = offset.magnitude;
            if (distance >= radius)
                continue;
            // Exactly on top of each other: split by age so both choose different sides
            if (distance < 0.05f)
                offset = new Vector2(GetHashCode() > other.GetHashCode() ? 1f : -1f, 0f);
            push += offset.normalized * (1f - distance / radius);
        }
        return push;
    }
}
