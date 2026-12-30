using System.Collections;
using UnityEngine;

/// Movement and moves shared by enemies that float. They ignore walls and glide towards a point, so they are never stuck.
public abstract class FloatingEnemyAI : EnemyAI
{
    protected float phase;      // So a group does not bob in step

    protected override void Awake()
    {
        base.Awake();
        phase = Random.value * 10f;
    }

    protected override void Idle()
    {
        Glide(Center + new Vector2(0f, Mathf.Sin(Time.time * 2f + phase)), 1.5f);
        book.Play("idle");
    }

    protected override void ActionEnded()
    {
        SetFade(1f);
        body.enabled = !Life.IsDead && !IsHidden;
    }

    protected void Glide(Vector2 target, float speed)
    {
        Progress();
        Vector2 wanted = Vector2.ClampMagnitude((target - Center) * 2.5f, speed);
        rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, wanted, acceleration * Time.fixedDeltaTime);
    }

    protected Vector2 Bob(float height) { return new Vector2(0f, Mathf.Sin(Time.time * 2.5f + phase) * height); }
    protected static bool InOpenAir(Vector2 point) { return !Physics2D.OverlapCircle(point, 0.6f, SolidMask); }

    /// Hanging in the air, out of breath: the time to strike back
    protected IEnumerator Tired(float seconds, float sink = 0f)
    {
        for (float t = 0f; t < seconds; t += Step)
        {
            rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, new Vector2(0f, -sink), 90f * Time.fixedDeltaTime);
            yield return null;
        }
    }

    /// Becomes invisible or visible. It cannot be touched while it is gone.
    protected IEnumerator Fade(float from, float to, float seconds)
    {
        body.enabled = false;
        if (from > to)
            GameFx.Smoke(transform.position);
        for (float t = 0f; t < seconds; t += Step)
        {
            rb.linearVelocity *= 0.85f;
            SetFade(Mathf.Lerp(from, to, t / seconds));
            yield return null;
        }
        SetFade(to);
        body.enabled = to > 0.5f;
    }

    /// Behind the player or above, wherever there is open air
    protected Vector2 Ambush()
    {
        Vector2 origin = squad.PlayerPosition;
        int behind = -CharacterController2D.facingDirection;
        Vector2 back = new Vector2(behind * 4.2f, 1.8f), above = new Vector2(behind * 1.5f, 4.2f), front = new Vector2(-behind * 4.2f, 1.8f);
        bool preferAbove = Chance(0.4f);
        Vector2 first = origin + (preferAbove ? above : back), second = origin + (preferAbove ? back : above);
        return InsideArena(InOpenAir(first) ? first : InOpenAir(second) ? second : origin + front);
    }

    /// Down through the player and up again on the other side
    protected IEnumerator Swoop(float warningTime, float speed, Vector2 size)
    {
        Face(ToPlayer.x);
        rb.linearVelocity = -ToPlayer.normalized * 2.5f;
        yield return Telegraph(warningTime, "idle");

        Vector2 start = transform.position;
        Vector2 through = squad.PlayerPosition + squad.PlayerVelocity * 0.12f;
        Vector2 end = through + new Vector2(Mathf.Sign(through.x - start.x) * 3.5f, Mathf.Max(1f, (start.y - through.y) * 0.7f));
        // The control point that makes the curve pass exactly through the player's position halfway
        Vector2 control = 2f * through - 0.5f * (start + end);
        float time = Mathf.Max(0.35f, ((through - start).magnitude + (end - through).magnitude) / speed);
        Face(end.x - start.x);
        landed = false;
        unstoppable = true;
        for (float t = 0f; t < time; t += Step)
        {
            float next = Mathf.Min(1f, (t + Step) / time);
            Vector2 point = (1f - next) * (1f - next) * start + 2f * (1f - next) * next * control + next * next * end;
            rb.linearVelocity = (point - rb.position) / Time.fixedDeltaTime;
            HitPlayer(rb.position, size);
            yield return null;
        }
        unstoppable = false;
        rb.linearVelocity = Vector2.ClampMagnitude(rb.linearVelocity, 6f);
    }

    /// Calls a skeleton out of the ground on one side of the player. Null when there is no floor.
    protected HuskAI SummonHusk(HuskAI prefab, int side)
    {
        Vector2 point = squad.LandingSpot + new Vector2(side * Random.Range(3.5f, 5.5f), 0.5f);
        int node = NavMap.Instance != null ? NavMap.Instance.NodeAt(NavMap.Agile, point, 6f) : -1;
        if (node < 0)
            return null;
        HuskAI husk = Instantiate(prefab);
        husk.PlaceAt(NavMap.Agile.nodes[node].position);
        return husk;
    }

    /// Keeps a point inside the arena
    protected static Vector2 InsideArena(Vector2 point)
    {
        if (ArenaInfo.Instance == null)
            return point;
        Bounds bounds = ArenaInfo.Instance.bounds;
        return new Vector2(Mathf.Clamp(point.x, bounds.min.x + 1.5f, bounds.max.x - 1.5f), Mathf.Clamp(point.y, bounds.min.y + 1.5f, bounds.max.y - 1.5f));
    }
}
