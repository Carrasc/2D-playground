using UnityEngine;

public enum SquadRole { Press, Flank, Wait, Support }

/// The enemies as a team. It watches the player for everybody, decides who presses, who goes round behind and
/// who waits, and sets the rhythm: attacks start one after another instead of all at once.
public class EnemySquad : MonoBehaviour
{
    public static EnemySquad Instance { get; private set; }

    [Header("Set by the WaveDirector for every wave")]
    public int maxAttackers = 2;            // Attacks running at the same time
    public int maxShooters = 1;             // How many of those may be from a distance
    public float rhythm = 0.7f;             // Seconds between the start of two attacks
    [Range(0f, 1f)] public float skill;     // 0 plain, 1 combos, feints and dodges all the time

    [Header("Roles")]
    [SerializeField] private float roleTime = 0.6f;         // How often the roles are handed out again
    [SerializeField] private float mercyTime = 0.55f;       // Nobody starts an attack this long after the player was hit

    // What everybody knows about the player
    public Transform Player { get; private set; }
    public PlayerHealth Health { get; private set; }
    public Vector2 PlayerPosition { get { return Player.position; } }
    public Vector2 PlayerVelocity { get { return playerBody.linearVelocity; } }
    public bool PlayerGrounded { get { return controller.IsGrounded; } }
    /// Where the player stands, or will land
    public Vector2 LandingSpot { get; private set; }
    /// True for a moment after a sword swing or dash: the time to strike
    public bool PlayerIsOpen { get { return Time.time < openUntil; } }
    /// Counts sword swings, so every enemy can react once to each
    public int SwingCount { get; private set; }
    public float LastSwing { get; private set; } = -10f;

    private const int SolidMask = 1 << 8, FloorMask = 1 << 8 | 1 << 11;

    private Rigidbody2D playerBody;
    private CharacterController2D controller;
    private Camera view;
    private float openUntil, lastHurt = -10f, nextAttack, nextRoles, nextLanding;

    private void Awake()
    {
        Instance = this;
        GameObject target = GameObject.FindWithTag("Player");
        if (target == null)
        {
            enabled = false;
            return;
        }
        Player = target.transform;
        playerBody = target.GetComponent<Rigidbody2D>();
        controller = target.GetComponent<CharacterController2D>();
        LandingSpot = PlayerPosition;
    }

    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void OnEnable()
    {
        PlayerCombat.Swung += OnSwung;
        CharacterController2D.Dashed += OnDashed;
        GameState.PlayerHurt += OnPlayerHurt;
    }

    private void OnDisable()
    {
        PlayerCombat.Swung -= OnSwung;
        CharacterController2D.Dashed -= OnDashed;
        GameState.PlayerHurt -= OnPlayerHurt;
    }

    // They are added when the game starts, after this script
    private void FindPlayerParts()
    {
        Health = Player.GetComponent<PlayerHealth>();
        if (Player.TryGetComponent(out PlayerPowers powers))
            powers.Parried += OnParried;
    }

    private static void OnParried(Enemy enemy)
    {
        if (enemy.TryGetComponent(out EnemyAI brain))
            brain.Parried();
    }

    private void OnSwung()
    {
        SwingCount++;
        LastSwing = Time.time;
        openUntil = Time.time + 0.45f;
    }

    private void OnDashed() { openUntil = Time.time + 0.7f; }
    private void OnPlayerHurt() { lastHurt = Time.time; }

    private void FixedUpdate()
    {
        if (Health == null && !Player.TryGetComponent(out PlayerHealth _))
            return;
        if (Health == null)
            FindPlayerParts();

        if (Time.time >= nextLanding)
        {
            nextLanding = Time.time + 0.08f;
            LandingSpot = PredictLanding();
        }
        if (Time.time >= nextRoles)
        {
            nextRoles = Time.time + roleTime;
            HandOutRoles();
        }
    }

    // Follows the fall of the player for a moment
    private Vector2 PredictLanding()
    {
        Vector2 point = PlayerPosition;
        if (!PlayerGrounded)
        {
            Vector2 velocity = PlayerVelocity;
            float gravity = 9.81f * playerBody.gravityScale * 2.5f;
            const float step = 0.07f;
            for (int i = 0; i < 10; i++)
            {
                Vector2 next = point + velocity * step;
                velocity.y -= gravity * step;
                RaycastHit2D hit = Physics2D.Linecast(point, next, velocity.y < 0f ? FloorMask : SolidMask);
                if (hit && hit.distance > 0f)
                {
                    if (hit.normal.y > 0.5f)
                        return hit.point;
                    velocity.x = 0f;
                    next = hit.point + hit.normal * 0.3f;
                }
                point = next;
            }
        }
        RaycastHit2D floor = Physics2D.Raycast(point, Vector2.down, 40f, FloorMask);
        return floor ? floor.point : point;
    }

    // ---- Roles ----

    // The closest fighters: one or two press, the next one goes round, the others wait for their turn
    private void HandOutRoles()
    {
        int side = 0;
        int taken = 0;
        int fighters = 0;
        foreach (EnemyAI enemy in EnemyAI.All)
        {
            enemy.roleGiven = !enemy.IsFighter;
            if (enemy.IsFighter)
                fighters++;
            else
                enemy.Role = SquadRole.Support;
        }

        for (; taken < fighters; taken++)
        {
            EnemyAI next = null;
            float best = float.MaxValue;
            foreach (EnemyAI enemy in EnemyAI.All)
            {
                if (enemy.roleGiven)
                    continue;
                // Whoever already fights keeps the place, so roles do not flicker
                float distance = Vector2.Distance(enemy.transform.position, PlayerPosition) - (enemy.Role == SquadRole.Press ? 2.5f : 0f);
                if (distance < best)
                {
                    best = distance;
                    next = enemy;
                }
            }
            next.roleGiven = true;
            int nextSide = next.transform.position.x > PlayerPosition.x ? 1 : -1;
            if (taken == 0)
            {
                next.Role = SquadRole.Press;
                side = nextSide;
            }
            else if (taken == 1)
                next.Role = nextSide == side ? SquadRole.Flank : SquadRole.Press;
            else
                next.Role = taken < maxAttackers + 1 ? SquadRole.Press : SquadRole.Wait;
        }
    }

    // ---- Rhythm ----

    public bool IsOnScreen(Vector2 point, float margin = 0.5f)
    {
        if (view == null)
            view = Camera.main;
        if (view == null)
            return true;
        Vector2 offset = point - (Vector2)view.transform.position;
        float height = view.orthographicSize - margin;
        return Mathf.Abs(offset.y) < height && Mathf.Abs(offset.x) < view.orthographicSize * view.aspect - margin;
    }

    /// Asks for permission to attack. Never from outside the screen, never all at once.
    public bool MayAttack(EnemyAI enemy, bool fromDistance)
    {
        if (Health == null || Health.IsDead || !IsOnScreen(enemy.transform.position))
            return false;
        if (enemy.IsBoss)
            return true;
        // An opening of the player lets the next one in earlier
        if (Time.time < nextAttack - (PlayerIsOpen ? rhythm * 0.5f : 0f) || Time.time < lastHurt + mercyTime)
            return false;

        int attackers = 0, shooters = 0;
        foreach (EnemyAI other in EnemyAI.All)
        {
            if (!other.IsAttacking)
                continue;
            attackers++;
            if (other.AttacksFromDistance)
                shooters++;
        }
        if (attackers >= maxAttackers || (fromDistance && shooters >= maxShooters))
            return false;
        nextAttack = Time.time + rhythm * Random.Range(0.75f, 1.35f);
        return true;
    }
}
