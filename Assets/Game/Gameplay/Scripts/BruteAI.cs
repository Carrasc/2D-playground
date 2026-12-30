using System.Collections;
using UnityEngine;

/// Heavy bandit in armour. The armour halves sword hits and lets nothing interrupt him until it breaks, which leaves
/// him dazed. Slams the ground (jump the shockwave), sweeps to both sides, and crashes down on a player who stays above.
public class BruteAI : GroundEnemyAI
{
    [Header("Brute")]
    [SerializeField] private int armor = 110;
    [SerializeField, Range(0f, 1f)] private float armorDamage = 0.5f;       // Part of a sword hit that gets through
    [SerializeField] private Color armorTint = new Color(0.72f, 0.78f, 0.95f);
    [SerializeField] private float brokenTime = 1.5f;
    [SerializeField] private float recovery = 0.75f;
    [SerializeField] private Vector2 slamOffset = new Vector2(1.3f, 1.2f), slamSize = new Vector2(2.8f, 2.6f);
    [SerializeField] private Vector2 sweepOffset = new Vector2(1.6f, 1f), sweepSize = new Vector2(3.4f, 1.6f);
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
                if ((above || distance > 4.5f) && CanLeap(squad.LandingSpot, LeapHeight) && TryAttack(Crash()))
                    return;
            }
        }
        MoveTo(squad.LandingSpot + new Vector2(-SideOfPlayer * (AttackReady ? 1.6f : 2.6f), 0.3f), RunSpeed * (distance > 9f ? 1.7f : 1f));
    }

    private float LeapHeight { get { return Mathf.Max(3f, squad.LandingSpot.y - Feet.y + 1.4f); } }

    private IEnumerator Slam()
    {
        Face(ToPlayer.x);
        yield return Telegraph(windup, "windup");
        book.PlayFor("swing", 0.28f);
        yield return Strike(slamOffset, slamSize, 0.18f, 4f);
        Quake();
        yield return Recover(recovery);
    }

    private void Quake()
    {
        CameraShake.Shake(3.5f, 0.2f);
        if (IsGrounded)
            Shockwave.Both(shockwave, Feet, 1.2f);
    }

    // Low and wide. If the player slips behind, the backswing follows.
    private IEnumerator Sweep()
    {
        Face(ToPlayer.x);
        yield return Telegraph(windup * 0.75f, "windup");
        book.PlayFor("swing", 0.24f);
        yield return Strike(sweepOffset, sweepSize, 0.2f, 9f);
        if (Chance(0.4f + 0.5f * Skill))
        {
            Face(ToPlayer.x);
            yield return Telegraph(windup * 0.6f, "windup");
            book.PlayFor("swing", 0.24f);
            yield return Strike(sweepOffset, sweepSize, 0.2f, 9f);
        }
        yield return Recover(recovery);
    }

    private IEnumerator Crash()
    {
        Face(ToPlayer.x);
        yield return Telegraph(windup * 0.85f, "crouch");
        Vector2 spot = squad.LandingSpot;
        if (!TryLeap(spot, LeapHeight, out float time))
        {
            yield return Recover(0.2f);
            yield break;
        }
        GameFx.Marker(spot, 2.4f, time);
        unstoppable = true;
        book.Play("jump", true);
        yield return UntilLanded(time + 0.4f);
        rb.linearVelocity = Vector2.zero;
        landed = false;
        HitPlayer(Feet + Vector2.up * 0.7f, new Vector2(2.6f, 1.4f));
        Quake();
        book.PlayFor("swing", 0.3f);
        unstoppable = false;
        yield return Recover(recovery + 0.25f);
    }
}
