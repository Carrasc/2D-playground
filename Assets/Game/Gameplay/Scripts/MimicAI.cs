using System.Collections;
using UnityEngine;

/// Mimic: arrives as a closed chest and springs open when the player comes near, or after a while by itself.
/// Open it hobbles along, snaps with its tongue from afar and bites close up. It folds back into the chest to hide from
/// the blade: a closed chest lets nothing through from the front. Hit it from behind or above, or dash into it.
public class MimicAI : GroundEnemyAI
{
    [Header("Mimic")]
    [SerializeField] private float wakeDistance = 4f;
    [SerializeField] private float lurkTime = 3f;           // Longest time it plays the treasure
    [SerializeField] private float guardTime = 1.3f;
    [SerializeField] private float brokenTime = 1.3f;
    [SerializeField] private float recovery = 0.7f;
    [SerializeField] private float biteWindup = 0.7f;
    [SerializeField] private Blow bite = new Blow("bite", SlashKind.Bite, new Vector2(1.1f, 0.55f), new Vector2(1.5f, 1.1f), 0.16f, 0.2f, 7f);
    [SerializeField] private Blow tongue = new Blow("tongue", SlashKind.Tongue, new Vector2(1.9f, 0.5f), new Vector2(2.2f, 0.7f), 0.12f, 0.36f, 0f);

    private bool closed;
    private int blocks;
    private bool wantsRevenge;

    protected override void Awake()
    {
        base.Awake();
        Life.Guards.Insert(0, Block);
        Act(Lurk());
    }

    protected override void ActionEnded()
    {
        base.ActionEnded();
        closed = false;
    }

    private int Block(int damage, int direction, DamageSource source)
    {
        if (!closed || source == DamageSource.Effect)
            return damage;
        if (source == DamageSource.Dash || source == DamageSource.DeflectedBomb)
        {
            // Breaks it open
            CameraShake.Shake(2.5f, 0.15f);
            Daze(brokenTime);
            return damage;
        }
        bool front = source == DamageSource.Sword ? ToPlayer.x * Facing > 0f : direction != Facing;
        if (!front || ToPlayer.y > 1.3f)
            return damage;

        GameFx.HitSpark(Center + new Vector2(Facing * 0.6f, 0.1f));
        blocks++;
        rb.linearVelocity = new Vector2(-Facing * 2f, rb.linearVelocity.y);
        return 0;
    }

    protected override void Think()
    {
        Vector2 to = ToPlayer;
        float distance = Mathf.Abs(to.x);
        if (!InFlight && AttackReady && Mathf.Abs(to.y) < 1.2f)
        {
            if (distance < 1.9f && TryAttack(Bite(wantsRevenge ? 0.4f : biteWindup)))
            {
                wantsRevenge = false;
                return;
            }
            if (distance > 1.6f && distance < 3f && CanSeePlayer && TryAttack(Lick()))
                return;
        }
        float gap = AttackReady ? (wantsRevenge ? 1.3f : 2.4f) : 3f + 0.8f * Mathf.Sin(Time.time * 2f);
        MoveTo(squad.LandingSpot + new Vector2(-SideOfPlayer * gap, 0.3f), RunSpeed * (distance > 7f ? 1.4f : 1f));
    }

    // ---- The chest ----

    private IEnumerator Lurk()
    {
        yield return Close(lurkTime, wakeDistance);
        yield return Open(0.35f);
    }

    private IEnumerator Guard()
    {
        yield return Play("fold", 0.2f);
        closed = true;
        yield return Play("closing", 0.12f);
        yield return Close(guardTime * Random.Range(0.7f, 1.2f), 0f);
        wantsRevenge = blocks > 0;
        yield return Open(0.22f);
    }

    // Until the time is over, somebody comes close, or it has been hit often enough
    private IEnumerator Close(float seconds, float wake)
    {
        closed = true;
        blocks = 0;
        anim.Do("closed");
        for (float t = 0f; !IsGrounded || t < seconds && blocks < 2 && ToPlayer.magnitude > wake; t += Step)
        {
            Brake();
            Progress();
            yield return null;
        }
        closed = false;
    }

    private IEnumerator Open(float seconds)
    {
        yield return Play("opening", seconds);
        Face(ToPlayer.x);
        yield return Play("transform", seconds);
    }

    private IEnumerator Play(string clip, float seconds)
    {
        anim.Do(clip, seconds);
        yield return Recover(seconds);
    }

    protected override IEnumerator Dodge() { return IsGrounded ? Guard() : null; }

    // ---- Attacks ----

    private IEnumerator Bite(float warningTime)
    {
        Face(ToPlayer.x);
        yield return Swing(bite, warningTime);
        yield return Settle(recovery);
    }

    // Turns round and whips the tongue out. If that was too short, the teeth follow
    private IEnumerator Lick()
    {
        Face(ToPlayer.x);
        yield return Swing(tongue, windup);
        if (!landed && Mathf.Abs(ToPlayer.x) < 2.5f && Chance(0.35f + 0.4f * Skill))
        {
            yield return Settle(0.24f);
            Face(ToPlayer.x);
            yield return Swing(bite, 0.5f);
        }
        yield return Settle(recovery);
    }
}
