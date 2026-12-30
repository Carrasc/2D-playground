using System.Collections;
using UnityEngine;

/// Ghost: fades away and comes back behind or above the player, sometimes only to fade again, then swoops through
/// in a curve. Right after a swoop it hangs in the air, out of breath.
public class FlyerAI : FloatingEnemyAI
{
    [Header("Ghost")]
    [SerializeField] private Vector2 hoverOffset = new Vector2(5f, 3.2f);
    [SerializeField] private float swoopDistance = 8.5f;    // Starts attacking when this close
    [SerializeField] private float swoopSpeed = 15f;
    [SerializeField] private float recovery = 1f;
    [SerializeField] private Vector2 hitSize = new Vector2(0.9f, 1.3f);

    private float nextSide;
    private int side = 1;

    protected override void Think()
    {
        Face(ToPlayer.x);
        book.Play("idle");
        if (AttackReady && ToPlayer.magnitude < swoopDistance && TryAttack(Chance(0.45f + 0.4f * Skill) ? Haunt() : SwoopFrom()))
            return;

        // Drifts from one side to the other
        if (Time.time > nextSide)
        {
            nextSide = Time.time + Random.Range(1.5f, 3f);
            side = Role == SquadRole.Flank ? SideOfPlayer : Chance(0.5f) ? 1 : -1;
        }
        Vector2 target = squad.PlayerPosition + new Vector2(hoverOffset.x * side, hoverOffset.y) + Bob(0.6f);
        Glide(InsideArena(target + Separation(2.5f) * 2.5f), RunSpeed * (ToPlayer.magnitude > 12f ? 1.8f : 1f));
    }

    private IEnumerator SwoopFrom()
    {
        yield return Swoop(windup, swoopSpeed, hitSize);
        yield return Tired(recovery, 0.8f);
    }

    private IEnumerator Haunt()
    {
        // Every now and then it only pretends
        int feints = Chance(0.35f * Skill + 0.1f) ? 1 : 0;
        for (int i = 0; i <= feints; i++)
        {
            yield return Fade(1f, 0f, 0.28f);
            yield return Wait(0.3f);
            transform.position = Ambush();
            Face(ToPlayer.x);
            yield return Fade(0f, 1f, 0.28f);
            if (i < feints)
                yield return Wait(0.15f);
        }
        yield return Swoop(windup * 0.8f, swoopSpeed, hitSize);
        yield return Tired(recovery * 1.15f, 0.8f);
    }

    protected override IEnumerator Dodge() { return Vanish(); }

    private IEnumerator Vanish()
    {
        yield return Fade(1f, 0f, 0.15f);
        transform.position = Ambush();
        yield return Fade(0f, 1f, 0.3f);
    }
}
