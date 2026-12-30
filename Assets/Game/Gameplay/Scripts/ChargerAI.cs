using System.Collections;
using UnityEngine;

/// Hell cat: pounces in arcs, again and again if it misses, springs off walls at the player, and storms along the
/// ground. Running into a wall leaves it stunned.
public class ChargerAI : GroundEnemyAI
{
    [Header("Pounce")]
    [SerializeField] private float pounceDistance = 8f;
    [SerializeField] private float overshoot = 1.2f;
    [Header("Charge")]
    [SerializeField] private float chargeDistance = 11f;    // Starts when the player is this close on the same floor
    [SerializeField] private float chargeSpeed = 19f;
    [SerializeField] private float chargeTime = 0.95f;
    [SerializeField] private float stunTime = 1.7f;
    [Header("Both")]
    [SerializeField] private float recovery = 0.45f;
    [SerializeField] private Vector2 hitSize = new Vector2(2f, 1.1f);

    private float nextIdea;
    private int idea;

    protected override void Think()
    {
        Vector2 to = ToPlayer;
        float distance = Mathf.Abs(to.x);
        if (Time.time > nextIdea)
        {
            nextIdea = Time.time + 0.5f;
            idea = Random.Range(0, 3);
        }

        if (!InFlight && AttackReady && distance > 1.5f)
        {
            if (idea == 0 && distance > 3.5f && distance < chargeDistance && Mathf.Abs(to.y) < 1.6f && OnPlayerFloor && CanSeePlayer && TryAttack(Charge()))
                return;
            if (idea == 1 && distance < 9f && to.y > -2f && FindWall(out Vector2 hold, out int wall) && TryAttack(WallPounce(hold, wall)))
                return;
            if (distance < pounceDistance && Mathf.Abs(to.y) < 4f && CanLeap(PounceSpot(), 2f) && TryAttack(Pounces()))
                return;
        }

        // Prowls around the player at pouncing distance
        float gap = AttackReady ? 3f : 5.5f + 1.5f * Mathf.Sin(Time.time * 1.7f);
        int side = Role == SquadRole.Flank ? SideOfPlayer : -SideOfPlayer;
        MoveTo(squad.LandingSpot + new Vector2(side * gap, 0.3f), RunSpeed * (distance > 9f ? 1.35f : 1f));
    }

    private Vector2 PounceSpot()
    {
        // A little past the player, as long as there is floor
        Vector2 spot = squad.LandingSpot;
        return FindFloor(spot + new Vector2(SideOfPlayer * overshoot, 0.4f), out Vector2 past) && Mathf.Abs(past.y - spot.y) < 0.6f ? past : spot;
    }

    private IEnumerator Pounces()
    {
        int count = 1 + (Chance(0.3f + 0.6f * Skill) ? 1 : 0) + (Chance(0.5f * Skill) ? 1 : 0);
        for (int i = 0; i < count; i++)
        {
            Face(ToPlayer.x);
            yield return Telegraph(i == 0 ? windup : windup * 0.75f, "windup");
            if (!TryLeap(PounceSpot(), 2f, out float time))
                break;
            book.Play("leap", true);
            yield return Airborne(time);
            if (landed)
                break;
        }
        yield return Recover(recovery + 0.15f * count);
    }

    private IEnumerator Airborne(float time)
    {
        unstoppable = true;
        landed = false;
        for (float t = 0f; t < time + 0.7f; t += Time.fixedDeltaTime)
        {
            HitPlayer(Center, hitSize * 0.8f);
            yield return null;
            if (t > 0.1f && IsGrounded)
                break;
        }
        unstoppable = false;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x * 0.3f, rb.linearVelocity.y);
        book.Play("idle");
    }

    // ---- Off the wall ----

    private bool FindWall(out Vector2 hold, out int direction)
    {
        direction = Chance(0.5f) ? 1 : -1;
        hold = default;
        for (int i = 0; i < 2; i++)
        {
            RaycastHit2D wall = Physics2D.Raycast(Feet + Vector2.up * 3.2f, Vector2.right * direction, 6f, SolidMask);
            if (wall && wall.distance > 2f)
            {
                hold = new Vector2(wall.point.x - direction * (body.size.x / 2f + 0.06f), Feet.y + 2.7f);
                if (CanLeap(hold, 2.9f))
                    return true;
            }
            direction = -direction;
        }
        return false;
    }

    private IEnumerator WallPounce(Vector2 hold, int wall)
    {
        Face(wall);
        yield return Telegraph(0.36f, "windup");
        if (!TryLeap(hold, 2.9f, out float time))
            yield break;
        book.Play("leap", true);
        for (float t = 0f; t < time; t += Time.fixedDeltaTime)
            yield return null;

        // Clings for a moment, then straight at the player
        rb.gravityScale = 0f;
        rb.linearVelocity = Vector2.zero;
        Face(ToPlayer.x);
        yield return Telegraph(0.4f, "windup");
        RestoreGravity();
        Vector2 way = squad.PlayerPosition - Center;
        rb.linearVelocity = way.normalized * 21f;
        Face(way.x);
        book.Play("leap", true);
        yield return Airborne(way.magnitude / 21f);
        yield return Recover(recovery + 0.3f);
    }

    // ---- Along the ground ----

    private IEnumerator Charge()
    {
        Face(ToPlayer.x);
        // Trembles while it gathers itself
        for (IEnumerator telegraph = Telegraph(windup * 1.4f, "windup"); telegraph.MoveNext();)
        {
            sprite.transform.localPosition = new Vector3(Mathf.Round(Mathf.Sin(Time.time * 60f)) / 32f, 0f, 0f);
            yield return null;
        }
        sprite.transform.localPosition = Vector3.zero;

        book.Play("charge", true);
        unstoppable = true;
        landed = false;
        bool crashed = false;
        for (float t = 0f; t < chargeTime && !crashed; t += Step)
        {
            rb.linearVelocity = new Vector2(Facing * chargeSpeed * Life.SpeedFactor, rb.linearVelocity.y);
            HitPlayer(Center, hitSize);
            yield return null;
            crashed = WallAhead(Facing, 0.45f);
            if (!crashed && IsGrounded && !GroundAhead(Facing, 0.7f))
                break;
        }
        unstoppable = false;
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        if (!crashed)
        {
            book.Play("idle");
            yield return Recover(recovery + 0.2f);
            yield break;
        }

        // Bounces off the wall, dazed and open to attack
        CameraShake.Shake(2.5f, 0.2f);
        GameFx.HitSpark(Center + Vector2.right * Facing * hitSize.x / 2f);
        rb.linearVelocity = new Vector2(-Facing * 5f, 8f);
        yield return Stunned(stunTime, "stun");
    }

    protected override void ActionEnded()
    {
        base.ActionEnded();
        sprite.transform.localPosition = Vector3.zero;
    }

    protected override IEnumerator Dodge() { return IsGrounded ? HopOver(4f) ?? HopBack(5f) : null; }
}
