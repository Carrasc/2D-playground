using System.Collections;
using UnityEngine;

/// Skeleton archer: looks for a high place with a clear view, leads its shots, and leaps away when the player
/// gets close. Cornered it kicks. The line shows the shot; it turns red when the aim is fixed.
public class ArcherAI : GroundEnemyAI
{
    [Header("Archer")]
    [SerializeField] private float minDistance = 4.5f;      // Leaps away when the player is closer
    [SerializeField] private float maxDistance = 13f;
    [SerializeField] private float maxHeight = 7.5f;        // Never shoots from above or below the screen
    [SerializeField] private float aimLockTime = 0.28f;     // The aim is fixed this long before the shot
    [SerializeField] private float spreadAngle = 13f;
    [SerializeField] private float recovery = 0.45f;
    [SerializeField] private Arrow arrowPrefab;
    [SerializeField] private FallingHazard fallingArrow;
    [SerializeField] private Transform nockedArrow;         // Arrow shown while aiming
    [SerializeField] private LineRenderer aimLine;
    [SerializeField] private float handHeight = 0.7f;

    private Vector2 perch;          // Where it wants to stand
    private float nextPerch, nextLeap;
    private Vector2 aimed;

    public override bool IsFighter { get { return false; } }
    public override bool AttacksFromDistance { get { return true; } }

    protected override void Awake()
    {
        base.Awake();
        HideAim();
        perch = transform.position;
    }

    protected override void ActionEnded()
    {
        base.ActionEnded();
        HideAim();
    }

    private void HideAim()
    {
        nockedArrow.gameObject.SetActive(false);
        aimLine.enabled = false;
    }

    private Vector2 Hand { get { return (Vector2)transform.position + new Vector2(0.35f * Facing, handHeight); } }

    protected override void Think()
    {
        float distance = ToPlayer.magnitude;
        if (!InFlight)
        {
            if (distance < 1.7f && TryAttack(Kick()))
                return;
            if (distance < minDistance && Time.time > nextLeap)
            {
                nextLeap = Time.time + Random.Range(1.6f, 2.6f);
                IEnumerator away = HopBack(6.5f) ?? HopOver(4.5f);
                if (away != null)
                {
                    Act(away);
                    return;
                }
            }
            if (AttackReady && distance > 2.5f && distance < maxDistance && Mathf.Abs(ToPlayer.y) < maxHeight)
            {
                bool sees = CanSeePlayer;
                if (sees && TryAttack(distance < 8f && Chance(0.25f + 0.3f * Skill) ? Spread() : Shoot()))
                    return;
                if (!sees && TryAttack(Volley()))
                    return;
            }
        }

        if (Time.time > nextPerch)
        {
            nextPerch = Time.time + Random.Range(1.2f, 2f);
            FindPerch();
        }
        MoveTo(perch, RunSpeed);
    }

    // Tries a few places: a good distance, a clear view, rather high, and not next to another archer
    private void FindPerch()
    {
        Vector2 target = squad.PlayerPosition;
        float bestScore = Rate(Feet, target) - 1.5f;
        perch = Feet;
        for (int i = 0; i < 10 && Map != null; i++)
        {
            if (!Map.RandomNode(Nav, target, 4f, 11f, 6f, out Vector2 spot))
                continue;
            float score = Rate(spot, target) + 0.12f * Vector2.Distance(spot, Feet);
            if (score >= bestScore)
                continue;
            bestScore = score;
            perch = spot;
        }
    }

    // Lower is better
    private float Rate(Vector2 feet, Vector2 target)
    {
        Vector2 eye = feet + Vector2.up * 0.9f;
        float score = Mathf.Abs(Vector2.Distance(eye, target) - 8f) - 0.6f * Mathf.Clamp(feet.y - target.y, -2f, 4f);
        if (Physics2D.Linecast(eye, target, SolidMask))
            score += 8f;
        foreach (EnemyAI other in All)
            if (other != this && !other.IsFighter && Mathf.Abs(other.transform.position.x - feet.x) < 3f)
                score += 3f;
        return score;
    }

    // Where the player will be when the arrow arrives
    private Vector2 Lead()
    {
        float time = Vector2.Distance(Hand, squad.PlayerPosition) / arrowPrefab.Speed;
        Vector2 velocity = squad.PlayerVelocity;
        velocity.y = squad.PlayerGrounded ? 0f : velocity.y * 0.25f;
        Vector2 aim = squad.PlayerPosition + velocity * time * Mathf.Lerp(0.35f, 0.9f, Skill);
        return (aim - Hand).normalized;
    }

    private IEnumerator Aim(float seconds, bool spread)
    {
        book.PlayFor("aim", seconds);
        ShowWarning(true);
        nockedArrow.gameObject.SetActive(true);
        aimLine.enabled = true;
        aimed = Vector2.right * Facing;
        for (float t = 0f; t < seconds; t += Step)
        {
            // Follows the player, then locks so the shot can be dodged
            bool locked = t > seconds - aimLockTime;
            if (!locked)
            {
                Face(ToPlayer.x);
                aimed = Lead();
            }
            Brake();
            ShowAim(aimed, locked, spread);
            yield return null;
        }
        ShowWarning(false);
        HideAim();
    }

    private IEnumerator Shoot()
    {
        yield return Aim(windup, false);
        Fire(aimed);
        if (Chance(0.55f * Skill))
        {
            // A quick second one
            yield return Wait(0.15f);
            yield return Aim(0.5f, false);
            Fire(aimed);
        }
        yield return Recover(recovery);
    }

    private IEnumerator Spread()
    {
        yield return Aim(windup * 1.1f, true);
        for (int i = -1; i <= 1; i++)
            Fire(Quaternion.Euler(0f, 0f, i * spreadAngle) * aimed);
        yield return Recover(recovery + 0.2f);
    }

    // Straight up when a wall is in the way: the marks show where the arrows come down
    private IEnumerator Volley()
    {
        Face(ToPlayer.x);
        nockedArrow.gameObject.SetActive(true);
        nockedArrow.position = Hand;
        nockedArrow.right = Vector2.up;
        yield return Telegraph(windup * 0.8f, "aim");
        HideAim();
        Vector2 center = squad.LandingSpot + new Vector2(squad.PlayerVelocity.x * 0.35f, 0.3f);
        for (int i = -1; i <= 1; i++)
        {
            FallingHazard.Drop(fallingArrow, center + new Vector2(i * 2.2f * Facing, 0f), 0.8f + 0.16f * (i + 1));
            yield return Wait(0.08f);
        }
        yield return Recover(recovery);
    }

    private IEnumerator Kick()
    {
        Face(ToPlayer.x);
        yield return Telegraph(0.38f, "kick");
        yield return Strike(new Vector2(0.6f, 0.7f), new Vector2(1.3f, 1.2f), 0.14f, 9f);
        IEnumerator away = HopBack(6f);
        if (away != null)
            yield return away;
        yield return Recover(0.3f);
    }

    private void Fire(Vector2 direction)
    {
        Arrow arrow = Instantiate(arrowPrefab, Hand, Quaternion.identity);
        arrow.Sender = this;
        arrow.Launch(direction);
    }

    private void ShowAim(Vector2 direction, bool locked, bool spread)
    {
        nockedArrow.position = Hand;
        nockedArrow.right = direction;
        // One line, or three drawn in a single stroke
        aimLine.positionCount = spread ? 6 : 2;
        for (int i = 0; i < aimLine.positionCount / 2; i++)
        {
            Vector2 way = spread ? (Vector2)(Quaternion.Euler(0f, 0f, (i - 1) * spreadAngle) * direction) : direction;
            RaycastHit2D wall = Physics2D.Raycast(Hand, way, 16f, SolidMask);
            aimLine.SetPosition(2 * i, Hand + direction * 0.4f);
            aimLine.SetPosition(2 * i + 1, Hand + way * (wall ? wall.distance : 16f));
        }
        Color color = locked ? new Color(1f, 0.25f, 0.25f, 0.8f) : new Color(1f, 0.8f, 0.6f, 0.3f);
        aimLine.startColor = color;
        aimLine.endColor = spread ? color : new Color(color.r, color.g, color.b, 0f);
    }

    protected override IEnumerator Dodge() { return IsGrounded ? HopBack(6f) : null; }
}
