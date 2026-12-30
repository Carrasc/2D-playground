using System.Collections;
using UnityEngine;

/// Bandit: quick and restless. Slashes in combos with an uneven beat, leaps in, cuts upwards at a jumping player,
/// hops away from the blade, feints and jumps over the player's head to the other side.
public class RunnerAI : GroundEnemyAI
{
    [Header("Bandit")]
    [SerializeField] private float reach = 1.9f;            // Starts a combo this close
    [SerializeField] private float leapFrom = 3f, leapTo = 7f;
    [SerializeField] private float recovery = 0.4f;
    [SerializeField] private Vector2 hitOffset = new Vector2(0.7f, 0.7f);
    [SerializeField] private Vector2 hitSize = new Vector2(1.6f, 1.3f);

    private float nextIdea, nextTrick;
    private bool wantsLeap;
    private float pace = 1f, paceUntil;
    private float sway;             // Its own place in a waiting group
    private bool comboHit;          // Any cut of this combo has hit

    protected override void Awake()
    {
        base.Awake();
        sway = Random.value * 10f;
        nextTrick = Time.time + Random.Range(1.5f, 4f);
    }

    protected override void ActionEnded()
    {
        base.ActionEnded();
        comboHit = false;
    }

    protected override void Think()
    {
        Vector2 to = ToPlayer;
        float distance = Mathf.Abs(to.x);
        if (Time.time > nextIdea)
        {
            nextIdea = Time.time + 0.4f;
            wantsLeap = Chance(0.35f + 0.25f * Skill);
        }

        if (!InFlight && AttackReady && Role != SquadRole.Wait)
        {
            if (distance < reach && Mathf.Abs(to.y) < 1.4f && TryAttack(Combo()))
                return;
            if (distance < 2.2f && to.y > 1.8f && to.y < 4.8f && CanSeePlayer && TryAttack(RisingCut()))
                return;
            if (wantsLeap && distance > leapFrom && distance < leapTo && Mathf.Abs(to.y) < 4f && CanLeap(squad.LandingSpot, 2f) && TryAttack(LeapSlash()))
                return;
        }
        if (!InFlight && Time.time > nextTrick && OnPlayerFloor && distance < 5f && TryTrick())
            return;

        MoveTo(Footwork(distance), RunSpeed * Pace(distance));
    }

    // Where to stand: in the face of the player when ready to strike, else just out of reach and moving
    private Vector2 Footwork(float distance)
    {
        int side = -SideOfPlayer;
        float gap;
        if (Role == SquadRole.Wait)
            gap = 5.8f + 1.4f * Mathf.Sin(Time.time * 1.3f + sway);
        else if (AttackReady)
            gap = 1.1f;
        else
            gap = 3f + 1.1f * Mathf.Sin(Time.time * 2.1f + sway);
        if (Role == SquadRole.Flank && distance > 5f)
            side = -side;
        return squad.LandingSpot + new Vector2(side * gap, 0.3f);
    }

    // Creeps closer, then bursts forward
    private float Pace(float distance)
    {
        if (distance > 8f || !OnPlayerFloor)
            return 1.25f;
        if (Time.time > paceUntil)
        {
            bool creep = pace > 1f && Chance(0.5f);
            pace = creep ? 0.6f : 1.3f;
            paceUntil = Time.time + (creep ? Random.Range(0.3f, 0.6f) : Random.Range(0.5f, 1.1f));
        }
        return pace;
    }

    private bool TryTrick()
    {
        nextTrick = Time.time + Random.Range(2.5f, 5f) - 1.5f * Skill;
        IEnumerator trick = Role == SquadRole.Flank || Chance(0.35f) ? HopOver(2.6f) : Feint();
        if (trick == null)
            return false;
        Act(trick);
        return true;
    }

    // Raises the blade but there is no "!": nothing will come of it
    private IEnumerator Feint()
    {
        Face(ToPlayer.x);
        book.PlayFor("windup", 0.28f);
        for (float t = 0f; t < 0.28f; t += Step)
        {
            Accelerate(GroundAhead(Facing) ? Facing * RunSpeed * 0.7f : 0f);
            yield return null;
        }
        IEnumerator back = HopBack(3f);
        if (back != null)
            yield return back;
    }

    protected override IEnumerator Dodge() { return IsGrounded ? HopBack(4f) : null; }

    private IEnumerator Combo()
    {
        Face(ToPlayer.x);
        yield return Telegraph(windup, "windup");
        yield return Slash(8f);

        // The second cut comes on an uneven beat
        for (float chance = 0.55f + 0.35f * Skill; !comboHit && Chance(chance) && Mathf.Abs(ToPlayer.x) < 4f; chance *= 0.45f)
        {
            Face(ToPlayer.x);
            yield return Telegraph(Random.Range(0.36f, 0.62f), "windup");
            yield return Slash(12f);
        }
        yield return Recover(recovery);
    }

    private IEnumerator Slash(float speed)
    {
        book.PlayFor("swing", 0.24f);
        yield return Strike(hitOffset, hitSize, 0.16f, speed);
        comboHit |= landed;
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
    }

    private IEnumerator LeapSlash()
    {
        Face(ToPlayer.x);
        yield return Telegraph(windup, "windup");
        if (!TryLeap(squad.LandingSpot, 2f, out float time) && !TryLeap(squad.LandingSpot, 3.2f, out time))
        {
            yield return Slash(11f);
            yield return Recover(recovery);
            yield break;
        }
        yield return FlyAndCut(time);
        yield return Recover(recovery + 0.1f);
    }

    // The answer to a player who jumps around right above
    private IEnumerator RisingCut()
    {
        Face(ToPlayer.x);
        yield return Telegraph(windup, "windup");
        rb.linearVelocity = new Vector2(Mathf.Clamp(ToPlayer.x * 2f, -5f, 5f), 21f);
        yield return FlyAndCut(0.55f);
        yield return Recover(recovery + 0.15f);
    }

    private IEnumerator FlyAndCut(float time)
    {
        unstoppable = true;
        landed = false;
        book.PlayFor("swing", time);
        for (float t = 0f; t < time + 0.08f; t += Time.fixedDeltaTime)
        {
            // Dangerous from halfway on
            if (t > time * 0.4f)
                HitPlayer((Vector2)transform.position + new Vector2(0.4f * Facing, 0.8f), hitSize);
            yield return null;
        }
        unstoppable = false;
        yield return UntilLanded(0.8f);
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
    }
}
