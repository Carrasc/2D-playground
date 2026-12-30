using System.Collections;
using UnityEngine;

/// Boss: the warlord. Overhead blow, rising cut and low sweep on an uneven beat, slams the ground, leaps after the
/// player and storms across the arena. Below two thirds of its health it slams twice and storms, below one third rocks
/// come down. Every quarter of its health it loses its footing for a while.
public class WarlordAI : GroundEnemyAI
{
    [Header("Warlord")]
    [SerializeField] private string title = "The Hollow Warlord";
    [SerializeField] private float recovery = 0.8f;
    [SerializeField] private float brokenTime = 2f;
    [SerializeField] private Shockwave shockwave;
    [SerializeField] private FallingHazard rock;
    [Header("Blows: the box covers the white arc")]
    [SerializeField] private Blow overhead = new Blow("attack1", SlashKind.Overhead, new Vector2(2.2f, 3.35f), new Vector2(5.5f, 6.7f), 0.15f, 0.22f, 10f);
    [SerializeField] private Blow rising = new Blow("attack2", SlashKind.Rising, new Vector2(2f, 3f), new Vector2(5.8f, 6f), 0.15f, 0.22f, 10f);
    [SerializeField] private Blow sweep = new Blow("attack3", SlashKind.Sweep, new Vector2(2.1f, 1.6f), new Vector2(5.6f, 3.2f), 0.15f, 0.22f, 12f);
    [SerializeField] private Blow slam = new Blow("attack1", SlashKind.Overhead, new Vector2(2.2f, 3.35f), new Vector2(5.5f, 6.7f), 0.15f, 0.22f, 0f);
    [SerializeField] private Blow storm = new Blow("attack3", SlashKind.Sweep, new Vector2(2.1f, 1.6f), new Vector2(5.6f, 3.2f), 0.15f, 0.22f, 17f);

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
        anim.Do(overhead.Windup, 0.7f);
        CameraShake.Shake(4f, 0.6f);
        yield return Recover(1.1f);
    }

    // Each blow starts in the pose the one before it ends in
    private IEnumerator Cuts()
    {
        Face(ToPlayer.x);
        yield return Swing(overhead, windup);
        yield return Recover(0.1f);
        Face(ToPlayer.x);
        yield return Swing(rising, 0.42f);
        yield return Recover(0.1f);
        Face(ToPlayer.x);
        yield return Swing(sweep, phase == 1 ? 0.7f : Random.Range(0.4f, 0.9f));
        yield return Settle(recovery, 0.5f);
    }

    private IEnumerator Slam()
    {
        for (int i = 0; i < Mathf.Min(phase, 2); i++)
        {
            Face(ToPlayer.x);
            yield return Telegraph(i == 0 ? windup * 1.3f : 0.55f, slam.Windup);
            Quake();
            yield return Strike(slam);
            yield return Recover(0.1f);
        }
        yield return Settle(recovery + 0.2f, 0.5f);
    }

    private void Quake()
    {
        CameraShake.Shake(5f, 0.25f);
        if (IsGrounded)
            Shockwave.Both(shockwave, Feet, 1.6f);
    }

    // The sword goes up at the top of the leap and comes down with it
    private IEnumerator Crash()
    {
        Face(ToPlayer.x);
        yield return Telegraph(windup, rising.Windup);
        Vector2 spot = InFrontOfPlayer(slam.offset.x);
        if (!TryLeap(spot, LeapHeight, out float time) && !TryLeap(spot = squad.LandingSpot, LeapHeight, out time))
            yield break;
        Face(spot.x - Feet.x);
        GameFx.Marker(spot + new Vector2(slam.offset.x * Facing, 0f), slam.size.x, time);       // Where the sword comes down
        anim.Stop();
        yield return Wait(time * 0.5f);
        anim.Do(slam.Windup, time * 0.45f);
        yield return UntilLanded(time * 0.5f + 0.4f);
        rb.linearVelocity = Vector2.zero;
        Quake();
        yield return Strike(slam);
        yield return Settle(recovery + 0.2f, 0.5f);
    }

    // Straight at the player, a low sweep on the way past, and on. A wall stops and dazes it.
    private IEnumerator Charge()
    {
        Face(ToPlayer.x);
        yield return Telegraph(windup * 1.3f, storm.Windup);
        anim.Stop();
        bool swept = false;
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
            if (!swept && ToPlayer.x * Facing < 5f)
            {
                swept = true;
                yield return Strike(storm);
                anim.Stop();
                continue;
            }
            rb.linearVelocity = new Vector2(Facing * storm.speed * Life.SpeedFactor, rb.linearVelocity.y);
            yield return null;
        }
        yield return Settle(recovery + 0.3f, 0.5f);
    }

    // Strikes the ground, and rocks follow the player one after another
    private IEnumerator RockFall()
    {
        Face(ToPlayer.x);
        yield return Telegraph(windup, slam.Windup);
        CameraShake.Shake(4f, 0.4f);
        yield return Strike(slam);
        for (int i = 0; i < 6; i++)
        {
            float ahead = i % 2 == 0 ? squad.PlayerVelocity.x * 0.35f : Random.Range(-5f, 5f);
            FallingHazard.Drop(rock, squad.LandingSpot + new Vector2(ahead, 0.3f), 0.85f);
            yield return Recover(0.24f);
        }
        yield return Settle(recovery, 0.5f);
    }
}
