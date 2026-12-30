using System.Collections;
using UnityEngine;

/// Shield bearer: nothing gets through from the front. Get behind it, bounce on its head, dash into it to break the
/// guard, or wait for its attack: then the shield is down. It turns slowly and strikes back when hit on the shield.
public class ShieldAI : GroundEnemyAI
{
    [Header("Shield")]
    [SerializeField] private float turnTime = 0.5f;         // Seconds until it notices that the player is behind
    [SerializeField] private float brokenTime = 1.3f;
    [SerializeField] private float reach = 2f;
    [SerializeField] private float recovery = 0.75f;
    [SerializeField] private Vector2 hitOffset = new Vector2(0.8f, 0.7f), hitSize = new Vector2(1.6f, 1.4f);
    [SerializeField] private SpriteRenderer shield;
    [SerializeField] private Vector2 shieldUp = new Vector2(0.5f, 0.6f), shieldDown = new Vector2(0.1f, 0.35f);

    private bool guarding = true;
    private int guardSide = 1;
    private float behindTime;
    private int blocks;
    private bool wantsRevenge;

    protected override void Awake()
    {
        base.Awake();
        Life.Guards.Insert(0, Block);
    }

    private int Block(int damage, int direction, DamageSource source)
    {
        if (!guarding || source == DamageSource.Effect)
            return damage;
        if (source == DamageSource.Dash || source == DamageSource.DeflectedBomb)
        {
            // Too strong for the shield
            CameraShake.Shake(2.5f, 0.15f);
            Daze(brokenTime);
            return damage;
        }
        bool front = source == DamageSource.Sword ? ToPlayer.x * guardSide > 0f : direction != guardSide;
        if (!front || ToPlayer.y > 1.3f)
            return damage;

        GameFx.HitSpark(Center + new Vector2(guardSide * 0.6f, 0.1f));
        Progress();
        blocks++;
        wantsRevenge = blocks >= 2 || Chance(0.4f * Skill);
        rb.linearVelocity = new Vector2(-guardSide * 3f, rb.linearVelocity.y);
        return 0;
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        shield.enabled = !IsHidden && !Life.IsDead;
        if (Life.IsDead || squad == null)
            return;
        guarding = !IsBusy;

        // The shield follows late when the player changes sides
        if (guarding && !InFlight)
        {
            behindTime = SideOfPlayer == guardSide ? 0f : behindTime + Step;
            if (behindTime > turnTime)
                guardSide = SideOfPlayer;
            Face(guardSide);
        }
        else
            guardSide = Facing;
        Vector2 place = guarding ? shieldUp : shieldDown;
        shield.transform.localPosition = new Vector3(place.x * guardSide, place.y);
        shield.flipX = guardSide < 0;
        shield.color = guarding ? Color.white : new Color(0.6f, 0.6f, 0.7f);
    }

    protected override void Think()
    {
        Vector2 to = ToPlayer;
        if (!InFlight && SideOfPlayer == guardSide && Mathf.Abs(to.x) < reach && Mathf.Abs(to.y) < 1.6f
            && TryAttack(Bash(wantsRevenge ? 0.4f : windup)))
        {
            wantsRevenge = false;
            blocks = 0;
            return;
        }
        // Walks steadily at the player, behind the shield
        float gap = AttackReady ? 1.3f : 2f + 0.8f * Mathf.Sin(Time.time * 2f);
        MoveTo(squad.LandingSpot + new Vector2(-SideOfPlayer * gap, 0.3f), RunSpeed * (Mathf.Abs(to.x) > 7f ? 1.6f : 1f));
    }

    // Shoves with the shield, then a cut. The guard is down until it has recovered.
    private IEnumerator Bash(float warningTime)
    {
        Face(ToPlayer.x);
        yield return Telegraph(warningTime, "windup");
        book.PlayFor("swing", 0.25f);
        yield return Strike(hitOffset, hitSize, 0.24f, 11f);
        if (!landed && Chance(0.35f + 0.4f * Skill))
        {
            Face(ToPlayer.x);
            yield return Telegraph(0.45f, "windup");
            book.PlayFor("swing", 0.22f);
            yield return Strike(hitOffset, hitSize, 0.18f, 7f);
        }
        yield return Recover(recovery);
    }
}
