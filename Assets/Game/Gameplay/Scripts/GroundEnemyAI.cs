using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// One blow: its animation and the box that hurts. "<clip>_windup" is the warning that belongs to it.
[System.Serializable]
public class Blow
{
    public string clip;
    public SlashKind kind;
    public Vector2 offset, size;        // Of the box, seen from the feet, facing right
    public float seconds;               // How long the box hurts
    public float clipSeconds;           // How long the whole animation takes
    public float speed;                 // Of the step forward

    public string Windup { get { return clip + "_windup"; } }

    public Blow(string clip, SlashKind kind, Vector2 offset, Vector2 size, float seconds, float clipSeconds, float speed)
    {
        this.clip = clip;
        this.kind = kind;
        this.offset = offset;
        this.size = size;
        this.seconds = seconds;
        this.clipSeconds = clipSeconds;
        this.speed = speed;
    }
}

/// Movement for enemies that walk. It follows the routes of the NavMap: takes steps at a run, jumps gaps,
/// kicks off walls and drops through platforms. How far it still has to go is what counts as progress.
[RequireComponent(typeof(OneWayDropper))]
public abstract class GroundEnemyAI : EnemyAI
{
    [Header("Walking")]
    [SerializeField] private float jumpPause = 0f;          // Heavy ones gather themselves before a jump
    [SerializeField] private float replanTime = 0.35f;

    protected override bool OnFloor { get { return IsGrounded && rb.linearVelocity.y < 0.5f; } }
    protected bool IsGrounded { get; private set; }
    /// Jumping, falling or hanging on a wall because of the route
    protected bool InFlight { get { return flying || clinging || !IsGrounded; } }
    /// Whether the last route really ends where it wanted to go
    public bool Reachable { get; private set; } = true;
    /// How often something the map does not know held it up (tests read this)
    public int Blocked { get; private set; }

    private OneWayDropper dropper;
    private NavBody nav;
    private readonly List<NavLink> path = new List<NavLink>();
    private int at = -1;                    // Node it is at (or left from)
    private int step;                       // Next link of the path
    private int goalNode = -1;
    private float nextPlan;
    private float left, bestLeft;           // Seconds still to go, and the least so far
    private int detours;
    private Vector2 bestFor;                // Where the player was then

    private bool flying, clinging;
    private float flightTime, flightEnd, flightSpeed;
    private int flightTarget;
    private float clingTimer, pauseTimer, blockedTime;
    private float gravityScale;

    protected override void Awake()
    {
        base.Awake();
        dropper = GetComponent<OneWayDropper>();
        gravityScale = rb.gravityScale;
        // The routes for the kind of body this one fits into
        nav = body.size.y > 2.4f ? NavMap.Giant : body.size.y > 1.7f ? NavMap.Heavy : body.size.x > 1.1f ? NavMap.Cat : NavMap.Agile;
    }

    public NavBody Nav { get { return nav; } }
    protected static NavMap Map { get { return NavMap.Instance; } }
    protected Vector2 Feet { get { return (Vector2)transform.position + body.offset - new Vector2(0f, body.size.y / 2f); } }
    protected bool OnPlayerFloor { get { return Mathf.Abs(squad.LandingSpot.y - Feet.y) < 1.3f; } }

    protected override void FixedUpdate()
    {
        IsGrounded = !clinging && rb.linearVelocity.y < 0.5f && !dropper.IsDropping
            && Physics2D.OverlapBox(Feet, new Vector2(body.size.x * 0.98f, 0.12f), 0f, FloorMask);
        base.FixedUpdate();
    }

    protected override void Idle()
    {
        if (flying || clinging)
            Fly();
        else if (IsGrounded)
        {
            Accelerate(0f);
            anim.Stop();
        }
    }

    protected override void ActionEnded() { StopRoute(); }
    protected override void Brake() { if (IsGrounded) Accelerate(0f); }

    public override void PlaceAt(Vector2 point)
    {
        base.PlaceAt(point);
        StopRoute();
    }

    protected override void Knock(int direction)
    {
        StopRoute();
        base.Knock(direction);
    }

    protected void StopRoute()
    {
        path.Clear();
        step = 0;
        at = goalNode = -1;
        flying = clinging = false;
        pauseTimer = 0f;
        nextPlan = Mathf.Min(nextPlan, Time.time + 0.1f);
        rb.gravityScale = gravityScale;
    }

    protected void RestoreGravity() { rb.gravityScale = gravityScale; }

    protected void Accelerate(float targetX)
    {
        float x = Mathf.MoveTowards(rb.linearVelocity.x, targetX, acceleration * Time.fixedDeltaTime);
        rb.linearVelocity = new Vector2(x, rb.linearVelocity.y);
    }

    // Whoever dies in the air comes down first
    protected override IEnumerator DeathFall()
    {
        anim.Do("hurt");
        rb.gravityScale = 0f;
        float speed = 0f;
        for (float t = 0f; t < 1.5f; t += Time.fixedDeltaTime)
        {
            RaycastHit2D floor = Physics2D.BoxCast(Feet + Vector2.up * 0.2f, new Vector2(body.size.x * 0.9f, 0.1f), 0f, Vector2.down, 0.2f + speed * Time.fixedDeltaTime, FloorMask);
            if (floor && floor.distance > 0f)
            {
                rb.position += Vector2.down * (floor.distance - 0.15f);
                break;
            }
            speed += NavMap.Gravity * Time.fixedDeltaTime;
            rb.linearVelocity = new Vector2(0f, -speed);
            yield return new WaitForFixedUpdate();
        }
        rb.linearVelocity = Vector2.zero;
    }

    // ---- Following a route ----

    /// Goes to the place closest to the goal. True once it is there (or as close as it can get).
    protected bool MoveTo(Vector2 goal, float speed, float closeEnough = 0.4f)
    {
        if (flying || clinging)
        {
            Fly();
            return false;
        }
        if (!IsGrounded)
        {
            // Knocked into the air: come down first
            at = -1;
            anim.Stop();
            return false;
        }
        if (Map == null || !nav.ready)
        {
            WalkStraight(goal, speed);
            return false;
        }

        Plan(goal);
        if (at < 0 || goalNode < 0)
        {
            Accelerate(0f);
            return false;
        }

        // Along the floor as far as the route walks
        while (step < path.Count && path[step].move == NavMove.Walk)
        {
            float next = nav.nodes[path[step].to].position.x;
            float here = nav.nodes[at].position.x;
            if ((Feet.x - next) * Mathf.Sign(next - here) < -0.3f)
                break;
            left -= path[step].cost;
            at = path[step].to;
            step++;
        }
        MeasureProgress();

        if (step >= path.Count)
        {
            // Last bit to the exact spot, without leaving this floor
            float end = nav.nodes[at].position.x;
            float x = Reachable && at == goalNode ? Mathf.Clamp(goal.x, end - 0.5f, end + 0.5f) : end;
            float gapToEnd = x - Feet.x;
            bool there = Mathf.Abs(gapToEnd) < closeEnough;
            Walk(there ? 0f : Mathf.Sign(gapToEnd) * Mathf.Min(speed, Mathf.Abs(gapToEnd) * 12f));
            if (there && Reachable)
                Progress();
            return there;
        }

        NavLink link = path[step];
        if (link.move == NavMove.Walk)
        {
            if (Reachable && step == path.Count - 1 && Mathf.Abs(goal.x - Feet.x) < closeEnough)
            {
                Progress();
                Walk(0f);
                return true;
            }
            Walk(Mathf.Sign(nav.nodes[link.to].position.x - Feet.x) * speed);
            return false;
        }

        // At the take-off: go without stopping
        float gap = nav.nodes[at].position.x - Feet.x;
        if (Mathf.Abs(gap) > (link.move == NavMove.Drop ? 0.12f : 0.45f))   // A shaft needs a better aim than a jump
        {
            Walk(Mathf.Sign(gap) * Mathf.Min(speed, Mathf.Max(1f, Mathf.Abs(gap) * 12f)));
            return false;
        }
        if (pauseTimer < jumpPause)
        {
            pauseTimer += Step;
            Walk(0f);
            return false;
        }
        pauseTimer = 0f;
        if (link.move == NavMove.Drop)
            Drop(link);
        else
            TakeOff(link);
        return false;
    }

    // Less way to go than ever before is progress. Starts over when the player has moved on.
    private void MeasureProgress()
    {
        if ((squad.LandingSpot - bestFor).sqrMagnitude > 9f)
        {
            bestFor = squad.LandingSpot;
            bestLeft = float.MaxValue;
            detours = 0;
        }
        // Fell off its way (pushed, knocked back): the new way counts from its own start, but not again and again
        if (Reachable && left > bestLeft + 0.7f && detours < 2)
        {
            detours++;
            bestLeft = left + 0.1f;
        }
        if (!Reachable || left > bestLeft - 0.08f)
            return;
        bestLeft = left;
        Progress();
    }

    private void Plan(Vector2 goal)
    {
        if (Time.time < nextPlan)
            return;
        int here = Map.NodeAt(nav, Feet, 1.5f);
        int target = Map.NodeAt(nav, goal);
        if (here < 0 || target < 0)
            return;
        // Still on the way to the same place
        bool onRoute = at >= 0 && (here == at || Mathf.Abs(nav.nodes[at].position.x - Feet.x) < 1.6f && nav.nodes[at].surface == nav.nodes[here].surface);
        if (target == goalNode && Reachable && onRoute)
            return;
        if (!Map.MaySearch())
            return;

        nextPlan = Time.time + replanTime * Random.Range(0.8f, 1.2f);
        Reachable = Map.FindPath(nav, here, target, path);
        goalNode = Reachable ? target : path.Count > 0 ? path[path.Count - 1].to : here;
        at = here;
        step = 0;
        left = 0f;
        foreach (NavLink link in path)
            left += link.cost;
    }

    private void Walk(float velocity)
    {
        // Being pushed apart never pushes anyone off a ledge or into a wall
        float push = Mathf.Clamp(Separation(1.1f).x * 4f, -3f, 3f);
        if (Mathf.Abs(push) > 0.1f && GroundAhead((int)Mathf.Sign(push)) && !WallAhead((int)Mathf.Sign(push)))
            velocity += push;

        bool moving = Mathf.Abs(velocity) > 0.8f;
        blockedTime = moving && Mathf.Abs(rb.linearVelocity.x) < 0.3f ? blockedTime + Time.fixedDeltaTime : 0f;
        if (blockedTime > 0.25f)
        {
            // Held up by something the map does not know: hop, then look for another way
            blockedTime = 0f;
            Blocked++;
            StopRoute();
            rb.linearVelocity = new Vector2(velocity, 14f);
            return;
        }

        Accelerate(velocity);
        Face(moving ? velocity : ToPlayer.x);
        anim.Stop();
    }

    // Before the routes are ready
    private void WalkStraight(Vector2 goal, float speed)
    {
        int direction = goal.x > Feet.x ? 1 : -1;
        Walk(GroundAhead(direction) && !WallAhead(direction) ? direction * speed : 0f);
    }

    // ---- In the air ----

    private void TakeOff(NavLink link)
    {
        rb.gravityScale = gravityScale;
        rb.linearVelocity = NavMap.JumpVelocity(Feet, nav.nodes[link.to].position, link.apex, out flightEnd);
        flightSpeed = rb.linearVelocity.x;
        StartFlight(link);
        Face(flightSpeed);
    }

    private void Drop(NavLink link)
    {
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        if (!dropper.TryDrop())
        {
            StopRoute();        // Something is in the way: plan again
            return;
        }
        flightSpeed = 0f;
        flightEnd = link.cost;
        StartFlight(link);
    }

    private void StartFlight(NavLink link)
    {
        flying = true;
        flightTime = 0f;
        flightTarget = link.to;
        left -= link.cost;
        step++;
        anim.Stop();
    }

    private void Fly()
    {
        if (clinging)
        {
            // A short hold on the wall, then on to the other side
            rb.linearVelocity = Vector2.zero;
            clingTimer -= Step;
            if (clingTimer > 0f)
                return;
            clinging = false;
            at = flightTarget;
            if (step < path.Count && path[step].move == NavMove.Jump)
                TakeOff(path[step]);
            else
                StopRoute();
            return;
        }

        flightTime += Time.fixedDeltaTime;
        NavNode target = nav.nodes[flightTarget];
        if (target.wall != 0 && flightTime >= flightEnd - 0.03f)
        {
            if (Mathf.Abs(Feet.y - target.position.y) > 1f || !WallAhead(target.wall, 0.5f))
            {
                StopRoute();
                return;
            }
            clinging = true;
            flying = false;
            clingTimer = 0.09f;
            rb.gravityScale = 0f;
            rb.linearVelocity = Vector2.zero;
            Face(-target.wall);
            return;
        }

        // Keeps the planned speed, also after brushing a corner
        if (flightTime < flightEnd)
            rb.linearVelocity = new Vector2(flightSpeed, rb.linearVelocity.y);
        if (IsGrounded && flightTime > 0.12f && flightTime > flightEnd * 0.6f)
        {
            if ((Feet - target.position).sqrMagnitude > 2f)
            {
                StopRoute();    // Landed somewhere else
                return;
            }
            flying = false;
            at = flightTarget;
            // Runs on without slowing down when the route goes the same way
            if (step >= path.Count || (nav.nodes[path[step].to].position.x - Feet.x) * flightSpeed <= 0f)
                rb.linearVelocity = new Vector2(flightSpeed * 0.4f, 0f);
        }
        else if (flightTime > flightEnd + 0.6f)
            StopRoute();
    }

    // ---- Leaps that are part of an attack or a dodge ----

    protected bool CanLeap(Vector2 landing, float apex) { return IsGrounded && Map != null && Map.ArcIsFree(nav, Feet, landing, apex); }

    protected bool TryLeap(Vector2 landing, float apex, out float time)
    {
        time = 0f;
        if (!CanLeap(landing, apex))
            return false;
        rb.linearVelocity = NavMap.JumpVelocity(Feet, landing, apex, out time);
        return true;
    }

    /// Where to land so that a blow to the front meets the player. On top of them when there is no floor in front.
    protected Vector2 InFrontOfPlayer(float distance)
    {
        Vector2 spot = squad.LandingSpot;
        return FindFloor(spot + new Vector2(-SideOfPlayer * distance, 0.4f), out Vector2 near) && Mathf.Abs(near.y - spot.y) < 0.6f ? near : spot;
    }

    /// The floor under a point, where this body has room to stand
    protected bool FindFloor(Vector2 point, out Vector2 floor)
    {
        int node = Map != null ? Map.NodeAt(nav, point, 6f) : -1;
        floor = node >= 0 ? nav.nodes[node].position : point;
        return node >= 0;
    }

    /// Waits until a leap has come down again
    protected IEnumerator UntilLanded(float limit)
    {
        yield return null;
        yield return null;
        for (float t = 0f; t < limit && !IsGrounded; t += Time.fixedDeltaTime)
            yield return null;
    }

    protected IEnumerator Hop(Vector2 spot, float apex)
    {
        if (!TryLeap(spot, apex, out float time))
            yield break;
        Face(ToPlayer.x);
        anim.Stop();
        yield return UntilLanded(time + 0.3f);
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        Face(ToPlayer.x);
    }

    /// A quick hop away from the player. Null when there is no room behind.
    protected IEnumerator HopBack(float distance)
    {
        for (float d = distance; d > 1.5f; d -= 1f)
            if (FindFloor(Feet + new Vector2(-SideOfPlayer * d, 0.5f), out Vector2 spot) && Mathf.Abs(spot.y - Feet.y) < 1.2f
                && Mathf.Abs(spot.x - Feet.x) > 1.2f && CanLeap(spot, 0.7f))
                return Hop(spot, 0.7f);
        return null;
    }

    /// Over the head of the player to the other side. Null when there is no room.
    protected IEnumerator HopOver(float distance)
    {
        Vector2 point = squad.LandingSpot + new Vector2(SideOfPlayer * distance, 0.5f);
        if (FindFloor(point, out Vector2 spot) && Mathf.Abs(spot.y - Feet.y) < 2.5f && Mathf.Abs(spot.x - Feet.x) < 9f && CanLeap(spot, 3.4f))
            return Hop(spot, 3.4f);
        return null;
    }

    // Shakes its weapon and hops, or shuffles a few steps
    protected override IEnumerator Fidget()
    {
        if (!IsGrounded || flying || clinging)
            return null;
        return Chance(0.5f) ? Taunt() : Shuffle(Chance(0.5f) ? 1 : -1);
    }

    private IEnumerator Taunt()
    {
        Face(ToPlayer.x);
        anim.Stop();
        rb.linearVelocity = new Vector2(0f, 9f);
        yield return UntilLanded(0.6f);
    }

    protected IEnumerator Shuffle(int direction)
    {
        if (!GroundAhead(direction, 1f) || WallAhead(direction, 1f))
            direction = -direction;
        for (float t = 0f; t < 0.35f && GroundAhead(direction, 0.7f) && !WallAhead(direction); t += Step)
        {
            Accelerate(direction * RunSpeed * 0.55f);
            Face(ToPlayer.x);
            anim.Stop();
            yield return null;
        }
    }

    // ---- Pieces of attacks ----

    /// Runs forward and hurts whatever the box in front touches. Stops at ledges and walls.
    protected IEnumerator Strike(Vector2 offset, Vector2 size, float seconds, float speed)
    {
        unstoppable = true;
        landed = false;
        for (float t = 0f; t < seconds; t += Step)
        {
            bool room = GroundAhead(Facing, 0.6f) && !WallAhead(Facing);
            if (IsGrounded)
                rb.linearVelocity = new Vector2(room ? Facing * speed * Life.SpeedFactor : 0f, rb.linearVelocity.y);
            HitPlayer((Vector2)transform.position + new Vector2(offset.x * Facing, offset.y), size);
            yield return null;
        }
        unstoppable = false;
    }

    /// The warning and the blow
    protected IEnumerator Swing(Blow blow, float warningTime)
    {
        yield return Telegraph(warningTime, blow.Windup);
        yield return Strike(blow);
    }

    /// Picture, effect and box start in the same step. A blow in the air may take longer than usual.
    protected IEnumerator Strike(Blow blow, float seconds = 0f)
    {
        if (seconds <= 0f)
            seconds = blow.seconds;
        anim.Do(blow.clip, blow.clipSeconds * seconds / blow.seconds);
        AttackFx.Slash(blow.kind, (Vector2)transform.position + new Vector2(blow.offset.x * Facing, blow.offset.y), blow.size, Facing, seconds / Life.SpeedFactor, slashTint, transform);
        return Strike(blow.offset, blow.size, seconds, blow.speed);
    }

    /// Holds the last picture of a blow for a moment, then relaxes
    protected IEnumerator Settle(float seconds, float hold = 0.25f)
    {
        yield return Recover(Mathf.Min(seconds, hold));
        anim.Stop();
        yield return Recover(seconds - hold);
    }

    /// Standing still after a blow: the time to strike back
    protected IEnumerator Recover(float seconds)
    {
        for (float t = 0f; t < seconds; t += Step)
        {
            Brake();
            yield return null;
        }
    }

    protected bool WallAhead(int direction, float distance = 0.35f)
    {
        return Physics2D.BoxCast(Center, new Vector2(0.1f, body.size.y * 0.7f), 0f, Vector2.right * direction, body.size.x / 2f + distance, SolidMask);
    }

    protected bool GroundAhead(int direction, float distance = 0.5f)
    {
        Vector2 origin = Feet + new Vector2(direction * (body.size.x / 2f + distance), 0.3f);
        return Physics2D.Raycast(origin, Vector2.down, 1.3f, FloorMask);
    }
}
