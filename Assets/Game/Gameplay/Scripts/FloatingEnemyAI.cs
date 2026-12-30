using System.Collections;
using UnityEngine;

/// Movement shared by enemies that float. They ignore walls and glide towards a point, so they are never stuck.
/// Their position is the middle of the body, not the feet.
public abstract class FloatingEnemyAI : EnemyAI
{
    [Header("Floating")]
    [SerializeField] protected float feet = 0.84f;      // From the middle down to the feet

    protected float phase;      // So a group does not bob in step
    private bool gliding;

    protected override void Awake()
    {
        base.Awake();
        phase = Random.value * 10f;
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        if (!Life.IsDead && !IsHidden)
            Animate(rb.linearVelocity.magnitude);
    }

    /// Hovering or gliding also counts up and down. Two limits, so the pose does not flicker between them.
    protected virtual void Animate(float speed)
    {
        gliding = speed > (gliding ? 1.5f : 3f);
        anim.Move(gliding ? speed : 0f, rb.linearVelocity.y, true, 1f);
    }

    protected override void Idle()
    {
        Glide(Center + new Vector2(0f, Mathf.Sin(Time.time * 2f + phase)), 1.5f);
        anim.Stop();
    }

    protected override void ActionEnded()
    {
        SetFade(1f);
        body.enabled = !Life.IsDead && !IsHidden;
    }

    /// Never with the feet in the floor
    public override void PlaceAt(Vector2 point)
    {
        RaycastHit2D floor = Physics2D.Raycast(point + Vector2.up * 0.5f, Vector2.down, 0.5f + feet, FloorMask);
        base.PlaceAt(floor ? floor.point + Vector2.up * (feet + 0.3f) : point);
    }

    // Hangs in the air for the blow, then sinks to the ground
    protected override IEnumerator DeathFall()
    {
        anim.Do("hurt");
        yield return new WaitForSeconds(anim.Length("hurt"));
        anim.Stop();
        yield return FallDown(feet, 16f);
    }

    /// Falls to the floor below. Depth: how far the lowest point of the picture is below the middle.
    protected IEnumerator FallDown(float depth, float gravity)
    {
        // It can die inside a wall: then it comes out at the closest open place
        Vector2 from = transform.position, open = from;
        for (int i = 0; i < 32 && Physics2D.OverlapPoint(open, FloorMask); i++)
            open = from + (Vector2)(Quaternion.Euler(0f, 0f, 45f * i) * Vector2.up) * (1 + i / 8);
        RaycastHit2D floor = Physics2D.Raycast(open, Vector2.down, 80f, FloorMask);
        Vector2 to = floor.point + Vector2.up * depth;
        if (!floor || (to - from).sqrMagnitude < 0.01f)
            yield break;

        anim.Move(0f, -1f, true, 1f);
        rb.simulated = false;
        // From very high up it falls faster, nobody waits for that
        float time = Mathf.Clamp(Mathf.Sqrt(2f * Mathf.Abs(from.y - to.y) / gravity), 0.1f, 1.1f);
        for (float t = Time.deltaTime; t < time; t += Time.deltaTime)
        {
            float part = t / time;
            transform.position = new Vector2(Mathf.Lerp(from.x, to.x, part), Mathf.Lerp(from.y, to.y, part * part));
            yield return null;
        }
        transform.position = to;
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

    /// Keeps a point inside the arena
    protected static Vector2 InsideArena(Vector2 point)
    {
        if (ArenaInfo.Instance == null)
            return point;
        Bounds bounds = ArenaInfo.Instance.bounds;
        return new Vector2(Mathf.Clamp(point.x, bounds.min.x + 1.5f, bounds.max.x - 1.5f), Mathf.Clamp(point.y, bounds.min.y + 1.5f, bounds.max.y - 1.5f));
    }
}
