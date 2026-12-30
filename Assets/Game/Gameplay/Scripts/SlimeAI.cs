using System.Collections;
using UnityEngine;

/// Slime: slow and hard to put down. Creeps up, draws itself together and pours forward over a long stretch of floor.
/// While it is stretched out it can be hit along its whole length.
public class SlimeAI : GroundEnemyAI
{
    [Header("Slime")]
    [SerializeField] private float riseTime = 0.7f;
    [SerializeField] private float reach = 2.7f;
    [SerializeField] private float recovery = 0.7f;
    [SerializeField] private float stretch = 1.6f;          // How much longer the body gets
    [SerializeField] private Blow lunge = new Blow("lunge", SlashKind.Splash, new Vector2(1.2f, 0.6f), new Vector2(2.5f, 1.2f), 0.3f, 0.7f, 0f);

    private Vector2 restOffset, restSize;

    protected override void Awake()
    {
        base.Awake();
        restOffset = body.offset;
        restSize = body.size;
        Act(Rise());
    }

    protected override void ActionEnded()
    {
        base.ActionEnded();
        Stretch(0f);
    }

    // The body grows forwards, together with the picture
    private void Stretch(float amount)
    {
        body.size = restSize + new Vector2(stretch * amount, 0f);
        body.offset = restOffset + new Vector2(Facing * stretch * amount * 0.5f, 0f);
    }

    // Gathers itself out of a puddle
    private IEnumerator Rise()
    {
        anim.Do("rise", riseTime);
        yield return Recover(riseTime);
    }

    private bool HasRoom(int direction) { return !WallAhead(direction, stretch + 0.1f) && GroundAhead(direction, stretch); }

    protected override void Think()
    {
        Vector2 to = ToPlayer;
        float distance = Mathf.Abs(to.x);
        bool level = Mathf.Abs(to.y) < 1.5f;
        if (!InFlight && distance < reach && level && HasRoom(SideOfPlayer) && TryAttack(Lunge()))
            return;
        // Keeps its distance next to a wall, where it needs room to pour out
        float gap = AttackReady ? (level && distance < reach ? 2.2f : 1.4f) : 2.8f;
        MoveTo(squad.LandingSpot + new Vector2(-SideOfPlayer * gap, 0.3f), RunSpeed * (distance > 6f ? 1.6f : 1f));
    }

    private IEnumerator Lunge()
    {
        int count = Chance(0.6f * Skill) ? 2 : 1;
        for (int i = 0; i < count && (i == 0 || !landed && HasRoom(SideOfPlayer)); i++)
        {
            Face(ToPlayer.x);
            yield return Telegraph(i == 0 ? windup : windup * 0.8f, lunge.Windup);
            Stretch(1f);
            yield return Strike(lunge);
            // Pulls itself together again
            for (float t = lunge.seconds; t < lunge.clipSeconds; t += Step)
            {
                Brake();
                Stretch(Mathf.Clamp01((lunge.clipSeconds - t) / 0.12f));
                yield return null;
            }
        }
        yield return Settle(recovery, 0f);
    }
}
