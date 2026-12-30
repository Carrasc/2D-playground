using System.Collections;
using UnityEngine;

/// Huntress: looks for a high place with a clear view, leads her throws, and leaps away when the player gets close.
/// Cornered she whirls the spear around herself. The line shows the throw; it turns red when the aim is fixed.
public class HuntressAI : GroundEnemyAI
{
    [Header("Huntress")]
    [SerializeField] private float minDistance = 4.5f;      // Leaps away when the player is closer
    [SerializeField] private float maxDistance = 13f;
    [SerializeField] private float maxHeight = 7.5f;        // Never throws from above or below the screen
    [SerializeField] private float aimLockTime = 0.28f;     // The aim is fixed this long before the throw
    [SerializeField] private float recovery = 0.45f;
    [SerializeField] private Arrow spearPrefab;
    [SerializeField] private FallingHazard fallingSpear;
    [SerializeField] private LineRenderer aimLine;
    [SerializeField] private Vector2 handOffset = new Vector2(0.6f, 1f);    // Where the spear leaves the hand
    [SerializeField] private Blow whirlUp = new Blow("attack1", SlashKind.Rising, new Vector2(0.27f, 1.41f), new Vector2(3.6f, 2.6f), 0.14f, 0.28f, 4f);
    [SerializeField] private Blow whirlDown = new Blow("attack2", SlashKind.Overhead, new Vector2(0.3f, 1.38f), new Vector2(3.5f, 2.7f), 0.14f, 0.28f, 6f);

    private Vector2 perch;          // Where she wants to stand
    private float nextPerch, nextLeap;
    private Vector2 aimed;

    public override bool IsFighter { get { return false; } }
    public override bool AttacksFromDistance { get { return true; } }

    protected override void Awake()
    {
        base.Awake();
        aimLine.enabled = false;
        perch = transform.position;
    }

    protected override void ActionEnded()
    {
        base.ActionEnded();
        aimLine.enabled = false;
    }

    // Not inside a wall she stands next to
    private Vector2 Hand
    {
        get
        {
            Vector2 hand = (Vector2)transform.position + new Vector2(handOffset.x * Facing, handOffset.y);
            return Physics2D.Linecast(Center, hand, SolidMask) ? new Vector2(transform.position.x, hand.y) : hand;
        }
    }

    protected override void Think()
    {
        float distance = ToPlayer.magnitude;
        if (!InFlight)
        {
            if (distance < 2.1f && TryAttack(Whirl()))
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
            if (AttackReady && distance > 2.5f && distance < maxDistance && Mathf.Abs(ToPlayer.y) < maxHeight
                && TryAttack(CanSeePlayer ? Throw() : Rain()))
                return;
        }

        if (Time.time > nextPerch)
        {
            nextPerch = Time.time + Random.Range(1.2f, 2f);
            FindPerch();
        }
        MoveTo(perch, RunSpeed);
    }

    // Tries a few places: a good distance, a clear view, rather high, and not next to another huntress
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
        // No use when she cannot throw from there
        if (Mathf.Abs(target.y - eye.y) > maxHeight - 0.5f || Physics2D.Linecast(eye, target, SolidMask))
            score += 8f;
        foreach (EnemyAI other in All)
            if (other != this && !other.IsFighter && Mathf.Abs(other.transform.position.x - feet.x) < 3f)
                score += 3f;
        return score;
    }

    // ---- The spear ----

    // Where the player will be when the spear arrives
    private Vector2 Lead()
    {
        float time = Vector2.Distance(Hand, squad.PlayerPosition) / spearPrefab.Speed;
        Vector2 velocity = squad.PlayerVelocity;
        velocity.y = squad.PlayerGrounded ? 0f : velocity.y * 0.25f;
        Vector2 aim = squad.PlayerPosition + velocity * time * Mathf.Lerp(0.35f, 0.9f, Skill);
        return (aim - Hand).normalized;
    }

    // Better ones throw a second and a third
    private IEnumerator Throw()
    {
        yield return Aim(windup);
        Release(aimed);
        for (float chance = 0.15f + 0.6f * Skill; Chance(chance); chance *= 0.5f)
        {
            yield return Settle(0.2f);
            yield return Aim(0.5f);
            Release(aimed);
        }
        yield return Settle(recovery);
    }

    private IEnumerator Aim(float seconds)
    {
        anim.Do("throw_windup", seconds);
        ShowWarning(true);
        aimLine.enabled = true;
        for (float t = 0f; t < seconds; t += Step)
        {
            // Follows the player, then locks so the throw can be dodged
            bool locked = t > seconds - aimLockTime;
            if (!locked)
            {
                Face(ToPlayer.x);
                aimed = Lead();
            }
            Brake();
            ShowAim(locked);
            yield return null;
        }
        ShowWarning(false);
        aimLine.enabled = false;
    }

    // The spear leaves the hand together with the picture of the throw
    private void Release(Vector2 direction)
    {
        anim.Do("throw", 0.3f);
        Arrow spear = Instantiate(spearPrefab, Hand, Quaternion.identity);
        spear.Sender = this;
        spear.Launch(direction);
    }

    // Steeply up when a wall is in the way: the marks show where they come down
    private IEnumerator Rain()
    {
        Face(ToPlayer.x);
        yield return Telegraph(windup * 0.8f, "throw_windup");
        Release(new Vector2(0.25f * Facing, 1f));
        Vector2 center = squad.LandingSpot + new Vector2(squad.PlayerVelocity.x * 0.35f, 0.3f);
        for (int i = -1; i <= 1; i++)
        {
            FallingHazard.Drop(fallingSpear, center + new Vector2(i * 2.2f * Facing, 0f), 0.8f + 0.16f * (i + 1));
            yield return Wait(0.08f);
        }
        yield return Settle(recovery);
    }

    private void ShowAim(bool locked)
    {
        RaycastHit2D wall = Physics2D.Raycast(Hand, aimed, 16f, SolidMask);
        aimLine.SetPosition(0, Hand + aimed * 0.4f);
        aimLine.SetPosition(1, Hand + aimed * (wall ? wall.distance : 16f));
        Color color = locked ? new Color(1f, 0.25f, 0.25f, 0.8f) : new Color(1f, 0.8f, 0.6f, 0.3f);
        aimLine.startColor = color;
        aimLine.endColor = new Color(color.r, color.g, color.b, 0f);
    }

    // ---- Close up ----

    // Up and over her head, back down if the player is still there, then away
    private IEnumerator Whirl()
    {
        Face(ToPlayer.x);
        yield return Swing(whirlUp, 0.42f);
        if (!landed && ToPlayer.magnitude < 3f && Chance(0.4f + 0.4f * Skill))
        {
            Face(ToPlayer.x);
            yield return Swing(whirlDown, 0.38f);
        }
        yield return Settle(0.2f);
        IEnumerator away = HopBack(6f);
        if (away != null)
            yield return away;
        yield return Settle(0.2f);
    }

    protected override IEnumerator Dodge() { return IsGrounded ? HopBack(6f) : null; }
}
