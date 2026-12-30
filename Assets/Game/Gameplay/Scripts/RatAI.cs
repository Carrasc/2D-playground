using System.Collections;
using UnityEngine;

/// Rat: weak alone, a nuisance in a pack. Darts around the player, pounces low with its teeth first, again and again
/// if it misses, and scurries off to the other side afterwards.
public class RatAI : GroundEnemyAI
{
    [Header("Rat")]
    [SerializeField] private float pounceFrom = 1.8f, pounceTo = 5.5f;
    [SerializeField] private float pounceHeight = 0.75f;
    [SerializeField] private float overshoot = 1f;          // Lands this far past the player
    [SerializeField] private float recovery = 0.35f;
    [SerializeField] private Blow bite = new Blow("bite", SlashKind.Bite, new Vector2(0.75f, 0.4f), new Vector2(1.1f, 0.8f), 0.18f, 0.36f, 7f);

    private float scurryUntil;
    private int scurrySide = 1;
    private float sway;

    protected override void Awake()
    {
        base.Awake();
        sway = Random.value * 10f;
    }

    protected override void Think()
    {
        Vector2 to = ToPlayer;
        float distance = Mathf.Abs(to.x);
        if (!InFlight && AttackReady && Role != SquadRole.Wait)
        {
            if (distance < 1.5f && Mathf.Abs(to.y) < 1.1f && TryAttack(Nip()))
                return;
            if (distance > pounceFrom && distance < pounceTo && Mathf.Abs(to.y) < 2.5f && CanLeap(PounceSpot(), pounceHeight) && TryAttack(Pounces()))
                return;
        }

        // Runs through to the other side after a bite, else prowls at pouncing distance
        if (Time.time < scurryUntil)
        {
            MoveTo(squad.LandingSpot + new Vector2(scurrySide * 5f, 0.3f), RunSpeed * 1.2f);
            return;
        }
        float gap = AttackReady && Role != SquadRole.Wait ? 2.6f : 4.6f + 1.4f * Mathf.Sin(Time.time * 1.9f + sway);
        int side = Role == SquadRole.Flank ? SideOfPlayer : -SideOfPlayer;
        MoveTo(squad.LandingSpot + new Vector2(side * gap, 0.3f), RunSpeed * (distance > 9f ? 1.25f : 1f));
    }

    private Vector2 PounceSpot()
    {
        // A little past the player, as long as there is floor
        Vector2 spot = squad.LandingSpot;
        return FindFloor(spot + new Vector2(SideOfPlayer * overshoot, 0.4f), out Vector2 past) && Mathf.Abs(past.y - spot.y) < 0.6f ? past : spot;
    }

    private void Scurry()
    {
        scurryUntil = Time.time + 0.7f;
        scurrySide = Chance(0.6f) ? SideOfPlayer : -SideOfPlayer;
    }

    private IEnumerator Nip()
    {
        Face(ToPlayer.x);
        yield return Swing(bite, windup);
        yield return Settle(recovery);
        Scurry();
    }

    private IEnumerator Pounces()
    {
        int count = 1 + (Chance(0.15f + 0.6f * Skill) ? 1 : 0);
        for (int i = 0; i < count; i++)
        {
            Face(ToPlayer.x);
            yield return Telegraph(i == 0 ? windup : windup * 0.8f, bite.Windup);
            if (!TryLeap(PounceSpot(), pounceHeight, out float time))
                break;
            yield return Airborne(time);
            if (landed)
                break;
        }
        yield return Settle(recovery);
        Scurry();
    }

    // Rears up, then the teeth come forward and stay dangerous until it lands
    private IEnumerator Airborne(float time)
    {
        unstoppable = true;
        float rise = time * 0.3f;
        for (float t = 0f; t < rise; t += Time.fixedDeltaTime)
            yield return null;
        yield return Strike(bite, time - rise);
        yield return UntilLanded(0.6f);
        rb.linearVelocity = new Vector2(rb.linearVelocity.x * 0.3f, rb.linearVelocity.y);
    }

    protected override IEnumerator Dodge() { return IsGrounded ? HopBack(4f) ?? HopOver(3f) : null; }
}
