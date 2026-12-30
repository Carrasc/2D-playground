using System.Collections;
using UnityEngine;

/// Boss: the warlord. Slashes three times on an uneven beat, slams the ground, leaps after the player and storms
/// across the arena. Below two thirds of its health it slams twice and charges, below one third rocks come down.
/// Every quarter of its health it loses its footing for a while.
public class OniAI : GroundEnemyAI
{
    [Header("Warlord")]
    [SerializeField] private string title = "The Hollow Warlord";
    [SerializeField] private float recovery = 0.8f;
    [SerializeField] private float brokenTime = 2f;
    [SerializeField] private float chargeSpeed = 17f;
    [SerializeField] private Vector2 cutOffset = new Vector2(2.2f, 1.6f), cutSize = new Vector2(4f, 3f);
    [SerializeField] private Shockwave shockwave;
    [SerializeField] private FallingHazard rock;

    private int phase = 1, lastMove = -1;
    private int footing;                    // Damage until it is dazed again
    private float nextLeapCheck;

    protected override void Awake()
    {
        base.Awake();
        IsBoss = true;
        Life.Struck += OnHurt;
    }

    private void Start()
    {
        footing = Life.MaxHealth / 4;
        BossTitle.Show(Life, title);
    }

    private void OnHurt(int damage, int direction, DamageSource source)
    {
        footing -= damage;
        if (footing > 0)
            return;
        footing = Life.MaxHealth / 4;
        CameraShake.Shake(4f, 0.3f);
        Daze(brokenTime);
    }

    protected override void OnDied()
    {
        BossTitle.Hide(Life);
        base.OnDied();
    }

    private void OnDestroy() { BossTitle.Hide(Life); }

    protected override void Think()
    {
        int nextPhase = Life.Health * 3 > Life.MaxHealth * 2 ? 1 : Life.Health * 3 > Life.MaxHealth ? 2 : 3;
        if (nextPhase > phase && !InFlight)
        {
            phase = nextPhase;
            WaveDirector.Instance?.CallHelpers(phase);
            Act(Roar());
            return;
        }

        float distance = Mathf.Abs(ToPlayer.x);
        bool level = OnPlayerFloor && Mathf.Abs(ToPlayer.y) < 4.5f;
        if (!InFlight && AttackReady)
        {
            if (level && distance < 4.5f)
            {
                if (TryAttack(Pick(phase >= 3 ? 3 : 2) switch { 0 => Cuts(), 1 => Slam(), _ => RockFall() }))
                    return;
            }
            else if (level && phase >= 2 && distance < 15f && CanSeePlayer && Chance(0.03f) && TryAttack(Charge()))
                return;
            if (Time.time > nextLeapCheck)
            {
                nextLeapCheck = Time.time + 0.5f;
                if ((distance > 4f || !level) && CanLeap(squad.LandingSpot, LeapHeight) && TryAttack(Crash()))
                    return;
                // Also the answer to a player who stays where it cannot go
                if (Chance(level ? 0.3f : 0.45f) && (phase >= 3 || !level) && TryAttack(RockFall()))
                    return;
            }
        }
        MoveTo(squad.LandingSpot + new Vector2(-SideOfPlayer * 2f, 0.3f), RunSpeed * (distance > 10f ? 1.7f : 1f));
    }

    // Never the same twice in a row
    private int Pick(int count)
    {
        int move = Random.Range(0, count);
        if (move == lastMove)
            move = (move + 1) % count;
        lastMove = move;
        return move;
    }

    private float LeapHeight { get { return Mathf.Max(3.6f, squad.LandingSpot.y - Feet.y + 1.5f); } }

    private IEnumerator Roar()
    {
        Face(ToPlayer.x);
        book.PlayFor("crouch", 0.5f);
        yield return Recover(0.5f);
        book.PlayFor("windup", 0.5f);
        CameraShake.Shake(4f, 0.6f);
        yield return Recover(0.7f);
    }

    private IEnumerator Cuts()
    {
        float[] beats = { windup, 0.42f, phase == 1 ? 0.75f : Random.Range(0.4f, 0.95f) };
        foreach (float beat in beats)
        {
            Face(ToPlayer.x);
            yield return Telegraph(beat, "windup");
            book.PlayFor("swing", 0.26f);
            yield return Strike(cutOffset, cutSize, 0.2f, 10f);
        }
        yield return Recover(recovery);
    }

    private IEnumerator Slam()
    {
        for (int i = 0; i < Mathf.Min(phase, 2); i++)
        {
            Face(ToPlayer.x);
            yield return Telegraph(i == 0 ? windup * 1.3f : 0.55f, "windup");
            book.PlayFor("swing", 0.28f);
            yield return Strike(cutOffset, cutSize, 0.18f, 3f);
            Quake();
        }
        yield return Recover(recovery + 0.2f);
    }

    private void Quake()
    {
        CameraShake.Shake(5f, 0.25f);
        if (IsGrounded)
            Shockwave.Both(shockwave, Feet, 1.6f);
    }

    private IEnumerator Crash()
    {
        Face(ToPlayer.x);
        yield return Telegraph(windup, "crouch");
        Vector2 spot = squad.LandingSpot;
        if (!TryLeap(spot, LeapHeight, out float time))
            yield break;
        GameFx.Marker(spot, 3.4f, time);
        book.Play("jump", true);
        yield return UntilLanded(time + 0.4f);
        rb.linearVelocity = Vector2.zero;
        landed = false;
        HitPlayer(Feet + Vector2.up * 0.9f, new Vector2(3.6f, 1.8f));
        Quake();
        book.PlayFor("swing", 0.3f);
        yield return Recover(recovery + 0.2f);
    }

    // Straight through the arena. A wall stops and dazes it.
    private IEnumerator Charge()
    {
        Face(ToPlayer.x);
        yield return Telegraph(windup * 1.3f, "crouch");
        book.Play("run", true, 1.8f);
        landed = false;
        for (float t = 0f; t < 1.3f; t += Step)
        {
            if (WallAhead(Facing, 0.5f))
            {
                CameraShake.Shake(5f, 0.3f);
                yield return Stunned(brokenTime, "hurt");
                yield break;
            }
            if (!GroundAhead(Facing, 0.8f))
                break;
            rb.linearVelocity = new Vector2(Facing * chargeSpeed * Life.SpeedFactor, rb.linearVelocity.y);
            HitPlayer(Center, new Vector2(2.2f, 2.6f));
            yield return null;
        }
        yield return Recover(recovery + 0.3f);
    }

    // Stamps, and rocks follow the player one after another
    private IEnumerator RockFall()
    {
        yield return Telegraph(windup, "crouch");
        CameraShake.Shake(4f, 0.4f);
        for (int i = 0; i < 6; i++)
        {
            float ahead = i % 2 == 0 ? squad.PlayerVelocity.x * 0.35f : Random.Range(-5f, 5f);
            FallingHazard.Drop(rock, squad.LandingSpot + new Vector2(ahead, 0.3f), 0.85f);
            yield return Recover(0.24f);
        }
        yield return Recover(recovery);
    }
}
