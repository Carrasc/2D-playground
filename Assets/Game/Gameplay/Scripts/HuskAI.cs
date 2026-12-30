using System.Collections;
using UnityEngine;

/// Skeleton called up by a hexer or a boss: crawls out of the ground, runs at the player and claws once. One hit ends it.
public class HuskAI : GroundEnemyAI
{
    [Header("Husk")]
    [SerializeField] private float riseTime = 0.9f;
    [SerializeField] private float reach = 1.5f;
    [SerializeField] private Vector2 hitOffset = new Vector2(0.6f, 0.8f);
    [SerializeField] private Vector2 hitSize = new Vector2(1.3f, 1.3f);

    private void Start() { Act(Rise()); }

    private IEnumerator Rise()
    {
        book.PlayFor("rise", riseTime);
        yield return Wait(riseTime);
    }

    protected override void Think()
    {
        Vector2 to = ToPlayer;
        if (!InFlight && Mathf.Abs(to.x) < reach && Mathf.Abs(to.y) < 1.4f && TryAttack(Claw()))
            return;
        MoveTo(squad.LandingSpot + new Vector2(-SideOfPlayer * (AttackReady ? 0.9f : 2.4f), 0.3f), RunSpeed);
    }

    private IEnumerator Claw()
    {
        Face(ToPlayer.x);
        yield return Telegraph(windup, "windup");
        book.PlayFor("swing", 0.2f);
        yield return Strike(hitOffset, hitSize, 0.15f, 7f);
        yield return Recover(0.6f);
    }
}
