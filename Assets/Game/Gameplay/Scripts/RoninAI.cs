using System.Collections;
using UnityEngine;

/// Masked swordsman: quick and restless. Cuts in combos with an uneven beat, leaps in with the blade over his head,
/// strikes upwards at a jumping player, hops away from the blade, feints and jumps over the player to the other side.
public class RoninAI : GroundEnemyAI
{
    [Header("Ronin")]
    [SerializeField] private float reach = 2.3f;            // Starts a combo this close
    [SerializeField] private float leapFrom = 3.5f, leapTo = 7.5f;
    [SerializeField] private float recovery = 0.4f;
    [SerializeField] private Blow cut = new Blow("attack1", SlashKind.Sweep, new Vector2(1.35f, 0.94f), new Vector2(2.7f, 1.86f), 0.14f, 0.28f, 5f);
    [SerializeField] private Blow chop = new Blow("attack2", SlashKind.Overhead, new Vector2(1.38f, 1.32f), new Vector2(2.8f, 2.6f), 0.14f, 0.28f, 7f);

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
            if (distance < 2.6f && to.y > 1.8f && to.y < 4.8f && CanSeePlayer && TryAttack(RisingCut()))
                return;
            if (wantsLeap && distance > leapFrom && distance < leapTo && Mathf.Abs(to.y) < 4f && CanLeap(LeapSpot, 2f) && TryAttack(LeapCut()))
                return;
        }
        if (!InFlight && Time.time > nextTrick && OnPlayerFloor && distance < 5f && TryTrick())
            return;

        MoveTo(Footwork(distance), RunSpeed * Pace(distance));
    }

    // Where to stand: at sword's length when ready to strike, else just out of reach and moving
    private Vector2 Footwork(float distance)
    {
        int side = -SideOfPlayer;
        float gap;
        if (Role == SquadRole.Wait)
            gap = 5.8f + 1.4f * Mathf.Sin(Time.time * 1.3f + sway);
        else if (AttackReady)
            gap = 1.5f;
        else
            gap = 3.4f + 1.1f * Mathf.Sin(Time.time * 2.1f + sway);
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
        anim.Do(cut.Windup, 0.28f);
        yield return Recover(0.28f);
        IEnumerator back = HopBack(3f);
        if (back != null)
            yield return back;
    }

    protected override IEnumerator Dodge() { return IsGrounded ? HopBack(4f) : null; }

    // Sideways, then overhead, and so on. Each blade starts where the last one ended.
    private IEnumerator Combo()
    {
        Face(ToPlayer.x);
        yield return Swing(cut, windup);
        comboHit |= landed;

        // The next cut comes on an uneven beat
        Blow next = chop;
        for (float chance = 0.55f + 0.35f * Skill; !comboHit && Chance(chance) && Mathf.Abs(ToPlayer.x) < 4.5f; chance *= 0.45f)
        {
            Face(ToPlayer.x);
            yield return Swing(next, Random.Range(0.36f, 0.62f));
            comboHit |= landed;
            next = next == chop ? cut : chop;
        }
        yield return Settle(recovery);
    }

    private Vector2 LeapSpot { get { return InFrontOfPlayer(1f); } }

    private IEnumerator LeapCut()
    {
        Face(ToPlayer.x);
        yield return Telegraph(windup, chop.Windup);
        if (TryLeap(LeapSpot, 2f, out float time) || TryLeap(squad.LandingSpot, 3.2f, out time))
            yield return CutInAir(time - chop.seconds);
        else
            yield return Strike(chop);
        yield return Settle(recovery + 0.1f);
    }

    // The answer to a player who jumps around right above
    private IEnumerator RisingCut()
    {
        Face(ToPlayer.x);
        yield return Telegraph(windup, chop.Windup);
        rb.linearVelocity = new Vector2(Mathf.Clamp(ToPlayer.x * 2f, -5f, 5f), 21f);
        yield return CutInAir(0.1f);
        yield return Settle(recovery + 0.15f);
    }

    // Holds the blade over his head until the moment has come
    private IEnumerator CutInAir(float delay)
    {
        unstoppable = true;
        for (float t = 0f; t < delay; t += Time.fixedDeltaTime)
            yield return null;
        yield return Strike(chop);
        yield return UntilLanded(0.8f);
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
    }
}
