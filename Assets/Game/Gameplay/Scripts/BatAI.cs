using System.Collections;
using UnityEngine;

/// Bat: flutters back and forth above the player, folds its wings and swoops through in a curve, claws first.
/// Weak alone, so it comes in twos and threes. Right after a swoop it is slow for a moment.
public class BatAI : FloatingEnemyAI
{
    [Header("Bat")]
    [SerializeField] private Vector2 flutter = new Vector2(4.8f, 3.1f);     // Width and height of its way above the player
    [SerializeField] private float swoopDistance = 8.5f;
    [SerializeField] private float swoopSpeed = 15f;
    [SerializeField] private float recovery = 0.8f;
    [SerializeField] private Vector2 clawOffset = new Vector2(0.75f, 0.1f), clawSize = new Vector2(1.1f, 1.2f);
    [SerializeField] private float clawTime = 0.14f;
    [SerializeField] private float plungeFeet = 0.6f;       // From the middle down to the head in the falling pictures

    // The wings never stop, and beat faster when it is fast
    protected override void Animate(float speed) { anim.Move(5f, 0f, true, Mathf.Clamp(speed / 6f, 0.8f, 1.6f)); }

    protected override void Think()
    {
        float distance = ToPlayer.magnitude;
        if (AttackReady && distance < swoopDistance && ToPlayer.y < -0.8f && CanSeePlayer && TryAttack(Hunt()))
            return;

        float time = Time.time * 1.2f + phase;
        Vector2 target = squad.PlayerPosition + new Vector2(Mathf.Cos(time) * flutter.x, flutter.y + Mathf.Sin(time * 2f) * 0.7f);
        Glide(InsideArena(target + Separation(2f) * 2f), RunSpeed * (distance > 12f ? 1.8f : 1f));
        if (Mathf.Abs(rb.linearVelocity.x) > 1.5f)
            Face(rb.linearVelocity.x);
    }

    // Good ones turn round and come again
    private IEnumerator Hunt()
    {
        yield return Swoop(windup);
        if (Chance(0.5f * Skill) && CanSeePlayer)
        {
            yield return Tired(0.15f);
            yield return Swoop(windup * 0.8f);
        }
        yield return Tired(recovery, 0.6f);
    }

    /// Down through the player and up again on the other side
    private IEnumerator Swoop(float warningTime)
    {
        Face(ToPlayer.x);
        rb.linearVelocity = -ToPlayer.normalized * 4f;      // Leans back first
        yield return Telegraph(warningTime, "claw_windup");

        Vector2 start = transform.position;
        Vector2 through = squad.PlayerPosition + squad.PlayerVelocity * 0.12f + Vector2.up * 0.2f;
        Vector2 way = new Vector2(Mathf.Sign(through.x - start.x) * 3.5f, Mathf.Max(1.5f, (start.y - through.y) * 0.8f));
        RaycastHit2D wall = Physics2D.Raycast(through, way, way.magnitude + 0.6f, SolidMask);
        Vector2 end = through + (wall ? way.normalized * Mathf.Max(0f, wall.distance - 0.6f) : way);
        // The control point that makes the curve pass exactly through the player's position halfway
        Vector2 control = 2f * through - 0.5f * (start + end);
        float time = Mathf.Max(0.4f, ((through - start).magnitude + (end - through).magnitude) / swoopSpeed);
        Face(way.x);
        anim.Do("dive", time * 0.4f);       // Wings folded until the claws come out

        landed = false;
        unstoppable = true;
        float claw = -1f;       // Seconds since the claws came out
        for (float t = 0f; t < time; t += Step)
        {
            float next = Mathf.Min(1f, (t + Step) / time);
            Vector2 point = (1f - next) * (1f - next) * start + 2f * (1f - next) * next * control + next * next * end;
            rb.linearVelocity = (point - rb.position) / Time.fixedDeltaTime;
            Vector2 center = rb.position + new Vector2(clawOffset.x * Facing, clawOffset.y);
            if (claw < 0f && (next > 0.45f || (through - rb.position).magnitude < 1.8f))
            {
                claw = 0f;
                anim.Do("claw");
                AttackFx.Slash(SlashKind.Claw, center, clawSize, Facing, clawTime, slashTint, transform);
            }
            if (claw >= 0f)
            {
                if (claw < clawTime)
                    HitPlayer(center, clawSize);
                else if (claw > anim.Length("claw"))
                    anim.Stop();
                claw += Step;
            }
            yield return null;
        }
        unstoppable = false;
        anim.Stop();
        rb.linearVelocity = Vector2.ClampMagnitude(rb.linearVelocity, 6f);
    }

    // Tumbles, plunges head first and spreads out on the ground
    protected override IEnumerator DeathFall()
    {
        anim.Do("tumble");
        yield return new WaitForSeconds(anim.Length("tumble"));
        anim.Do("plunge");
        yield return FallDown(plungeFeet, 40f);
        transform.position += Vector3.down * (plungeFeet - feet);       // Its death is drawn at another height
    }
}
