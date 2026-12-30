using System.Collections;
using UnityEngine;

/// Octopus: stays above the player and throws bombs ahead of them, in clusters, or flies over and drops a whole line.
/// Flees when the player comes close. Its bombs can be knocked back.
public class BomberAI : FloatingEnemyAI
{
    [Header("Bomber")]
    [SerializeField] private float hoverHeight = 3.9f;
    [SerializeField] private float hoverSide = 3.5f;
    [SerializeField] private float throwDistance = 9f;
    [SerializeField] private float flightTime = 0.75f;      // Time the bomb needs to reach the target
    [SerializeField] private float recovery = 1f;
    [SerializeField] private Bomb bombPrefab;
    [SerializeField] private GameObject heldBomb;           // Shown while it is about to throw

    private Vector2 hoverPoint;
    private float nextHoverCheck, nextFlight;

    public override bool IsFighter { get { return false; } }
    public override bool AttacksFromDistance { get { return true; } }

    protected override void Awake()
    {
        base.Awake();
        heldBomb.SetActive(false);
    }

    protected override void ActionEnded()
    {
        base.ActionEnded();
        heldBomb.SetActive(false);
    }

    protected override void Think()
    {
        Face(ToPlayer.x);
        book.Play("idle");
        float distance = ToPlayer.magnitude;

        if (distance < 2.8f && Time.time > nextFlight)
        {
            nextFlight = Time.time + Random.Range(2.5f, 3.5f);
            Act(Flee());
            return;
        }
        if (AttackReady && ToPlayer.y < -1.2f && distance < throwDistance && CanSeePlayer)
        {
            float pick = Random.value;
            if (TryAttack(pick < 0.3f + 0.15f * Skill ? Carpet() : pick < 0.65f ? Cluster() : Single()))
                return;
        }

        if (Time.time >= nextHoverCheck)
        {
            nextHoverCheck = Time.time + 0.4f;
            hoverPoint = FindHoverPoint();
        }
        Glide(InsideArena(hoverPoint + Bob(0.4f) + Separation(2.5f) * 2.5f), RunSpeed * (distance > 12f ? 1.8f : 1f));
    }

    // A free place above the player, below any ceiling
    private Vector2 FindHoverPoint()
    {
        Vector2 origin = squad.PlayerPosition;
        float side = -SideOfPlayer;
        Vector2 best = origin + new Vector2(0f, 2f);
        for (int i = 1; i >= -1; i--)
        {
            Vector2 way = new Vector2(hoverSide * side * i, hoverHeight);
            RaycastHit2D hit = Physics2D.CircleCast(origin, 0.3f, way, way.magnitude, SolidMask);
            if (!hit)
                return origin + way;
            Vector2 point = origin + way.normalized * Mathf.Max(0f, hit.distance - 0.5f);
            if (point.y > best.y)
                best = point;
        }
        return best;
    }

    private IEnumerator Prepare(float seconds)
    {
        heldBomb.SetActive(true);
        yield return Telegraph(seconds, "idle");
        heldBomb.SetActive(false);
    }

    private void Throw(Vector2 target, float time, float fuse)
    {
        Bomb bomb = Instantiate(bombPrefab, heldBomb.transform.position, Quaternion.identity);
        bomb.Sender = this;
        bomb.Launch(bomb.Arc(target, time), fuse);
    }

    private Vector2 Ahead { get { return squad.PlayerPosition + new Vector2(squad.PlayerVelocity.x * flightTime * Mathf.Lerp(0.3f, 0.8f, Skill), 0f); } }

    private IEnumerator Single()
    {
        yield return Prepare(windup);
        Throw(Ahead, flightTime, 1.3f);
        yield return Tired(recovery, 1.3f);
    }

    // Three at once: stay between them or get out
    private IEnumerator Cluster()
    {
        yield return Prepare(windup * 1.25f);
        Vector2 center = Ahead;
        for (int i = -1; i <= 1; i++)
        {
            Throw(center + new Vector2(i * 3.2f, 0f), flightTime + 0.08f * i, 1.4f + 0.12f * (i + 1));
            yield return Wait(0.06f);
        }
        yield return Tired(recovery * 1.2f, 1.3f);
    }

    // Flies across and drops a line
    private IEnumerator Carpet()
    {
        yield return Prepare(windup);
        int direction = SideOfPlayer;
        for (int i = 0; i < 4; i++)
        {
            Throw(Center + new Vector2(direction * 0.5f, -4f), 0.6f, 1.1f);
            for (float t = 0f; t < 0.26f; t += Step)
            {
                rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, new Vector2(direction * 9f, 0f), 80f * Time.fixedDeltaTime);
                yield return null;
            }
        }
        yield return Tired(recovery, 1.3f);
    }

    private IEnumerator Flee()
    {
        Vector2 away = new Vector2(-SideOfPlayer, 0.7f).normalized;
        if (!InOpenAir(Center + away * 3f))
            away.x = -away.x;
        for (float t = 0f; t < 0.45f; t += Step)
        {
            rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, away * 11f, 90f * Time.fixedDeltaTime);
            yield return null;
        }
    }

    protected override IEnumerator Dodge() { return Flee(); }
}
