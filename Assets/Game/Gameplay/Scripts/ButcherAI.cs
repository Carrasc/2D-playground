using System.Collections;
using UnityEngine;

/// Butcher with a huge blade. His hardened body halves sword hits and lets nothing interrupt him until it gives way,
/// which leaves him dazed. Brings the blade down (jump the shockwave), rips it up again, sweeps low, and crashes down
/// on a player who stays above or far away.
public class ButcherAI : GroundEnemyAI
{
    [Header("Butcher")]
    [SerializeField] private int armor = 110;
    [SerializeField, Range(0f, 1f)] private float armorDamage = 0.5f;       // Part of a sword hit that gets through
    [SerializeField] private Color armorTint = new Color(0.72f, 0.78f, 0.95f);
    [SerializeField] private float brokenTime = 1.5f;
    [SerializeField] private float recovery = 0.75f;
    [SerializeField] private Blow slam = new Blow("attack1", SlashKind.Overhead, new Vector2(1.12f, 1.98f), new Vector2(3.7f, 3.95f), 0.18f, 0.27f, 3f);
    [SerializeField] private Blow rip = new Blow("attack2", SlashKind.Rising, new Vector2(0.43f, 1.85f), new Vector2(5f, 3.6f), 0.16f, 0.27f, 4f);
    [SerializeField] private Blow sweep = new Blow("attack3", SlashKind.Sweep, new Vector2(1.2f, 0.95f), new Vector2(3.5f, 1.9f), 0.16f, 0.27f, 7f);
    [SerializeField] private Shockwave shockwave;

    private float nextLeapCheck;
    private bool wantsSweep;

    protected override void Awake()
    {
        base.Awake();
        if (armor > 0)
            SetTint(armorTint);
        Life.Guards.Insert(0, Armor);
    }

    private int Armor(int damage, int direction, DamageSource source)
    {
        if (armor <= 0 || source == DamageSource.Effect)
            return damage;
        // A dash or something knocked back dents it much more
        armor -= source == DamageSource.Sword ? damage : damage * 2;
        if (armor > 0)
            return Mathf.Max(1, Mathf.RoundToInt(damage * armorDamage));
        GameFx.Smoke(Center);
        CameraShake.Shake(3f, 0.2f);
        SetTint(Color.white);
        Daze(brokenTime);
        return damage;
    }

    // Nothing but a broken armour interrupts him while it lasts
    protected override bool ShrugsOffHits { get { return armor > 0; } }

    protected override void Think()
    {
        Vector2 to = ToPlayer;
        float distance = Mathf.Abs(to.x);
        if (!InFlight && AttackReady)
        {
            if (distance < 3f && Mathf.Abs(to.y) < 2.2f)
            {
                if (TryAttack(wantsSweep ? Sweep() : Slam()))
                {
                    wantsSweep = !wantsSweep || Chance(0.3f);
                    return;
                }
            }
            else if (Time.time > nextLeapCheck)
            {
                nextLeapCheck = Time.time + 0.4f;
                bool above = squad.LandingSpot.y - Feet.y > 1.5f;
                if ((above || distance > 4.5f) && CanLeap(LeapSpot, LeapHeight) && TryAttack(Crash()))
                    return;
            }
        }
        MoveTo(squad.LandingSpot + new Vector2(-SideOfPlayer * (AttackReady ? 1.6f : 2.6f), 0.3f), RunSpeed * (distance > 9f ? 1.7f : 1f));
    }

    private float LeapHeight { get { return Mathf.Max(3f, squad.LandingSpot.y - Feet.y + 1.4f); } }
    private Vector2 LeapSpot { get { return InFrontOfPlayer(1.4f); } }

    // Down with a shockwave. Good ones rip the blade up again from where it lies, which also reaches behind him.
    private IEnumerator Slam()
    {
        Face(ToPlayer.x);
        yield return Swing(slam, windup);
        Quake();
        if (Chance(0.2f + 0.6f * Skill))
        {
            yield return Swing(rip, windup * 0.6f);
            if (!landed && Chance(0.5f * Skill))
            {
                Face(ToPlayer.x);
                yield return Swing(sweep, windup * 0.7f);
            }
        }
        yield return Settle(recovery);
    }

    private void Quake()
    {
        CameraShake.Shake(3.5f, 0.2f);
        if (IsGrounded)
            Shockwave.Both(shockwave, Feet, 1.2f);
    }

    // Low and wide. If the player slips behind, a second one follows.
    private IEnumerator Sweep()
    {
        Face(ToPlayer.x);
        yield return Swing(sweep, windup * 0.75f);
        if (Chance(0.4f + 0.5f * Skill))
        {
            Face(ToPlayer.x);
            yield return Swing(sweep, windup * 0.6f);
        }
        yield return Settle(recovery);
    }

    private IEnumerator Crash()
    {
        Face(ToPlayer.x);
        yield return Telegraph(windup * 0.85f, rip.Windup);
        Vector2 spot = LeapSpot;
        if (!TryLeap(spot, LeapHeight, out float time))
        {
            yield return Settle(0.2f);
            yield break;
        }
        GameFx.Marker(spot, 3f, time);
        unstoppable = true;
        anim.Stop();
        yield return UntilLanded(time + 0.4f);
        rb.linearVelocity = Vector2.zero;
        Quake();
        yield return Strike(slam);
        yield return Settle(recovery + 0.25f);
    }
}
