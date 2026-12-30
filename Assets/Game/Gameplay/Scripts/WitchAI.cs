using System.Collections;
using UnityEngine;

/// Witch: floats at a distance and never comes close. Sends a purple bolt from her staff, later three in a fan or a
/// slow one that follows. All of them can be struck back. When a blade comes near she vanishes to another place.
public class WitchAI : CasterAI
{
    [Header("Witch")]
    [SerializeField] private float near = 5f, far = 7.5f;       // Keeps this far away
    [SerializeField] private float castDistance = 11f;
    [SerializeField] private float tooClose = 2.6f;             // Vanishes when the player gets this near
    [SerializeField] private float blinkCooldown = 4f;
    [SerializeField] private float recovery = 0.7f;

    private Vector2 offset;         // Where she floats, seen from the player
    private float nextPlace, nextBlink;

    protected override void Awake()
    {
        base.Awake();
        nextBlink = Time.time + 1f;
    }

    protected override void Think()
    {
        Face(ToPlayer.x);
        float distance = ToPlayer.magnitude;
        if (distance < tooClose && Time.time > nextBlink)
        {
            Act(Vanish(0.35f));     // Not at once: the moment to catch her
            return;
        }
        if (AttackReady && distance < castDistance && CanAim && TryAttack(Spell()))
            return;

        if (Time.time > nextPlace)
        {
            nextPlace = Time.time + Random.Range(2f, 3.5f);
            offset = FindPlace(near, far, Chance(0.7f) ? -SideOfPlayer : SideOfPlayer) - squad.PlayerPosition;
        }
        Vector2 target = squad.PlayerPosition + offset + Bob(0.35f) + Separation(2.5f) * 2.5f;
        Glide(InsideArena(target), RunSpeed * (distance > 12f ? 2f : 1f));
    }

    private IEnumerator Spell()
    {
        float pick = Random.value;
        if (pick < 0.45f * Skill)
        {
            yield return RaiseStaff(windup * 1.25f);
            Fan(3, 16f);
        }
        else if (pick < 0.75f * Skill)
        {
            yield return RaiseStaff(windup * 1.25f);
            Shoot(Aim, boltSpeed * 0.6f, 70f);
        }
        else
        {
            yield return RaiseStaff(windup);
            Fan(1, 0f);
        }
        yield return LowerStaff();
        yield return Tired(recovery, 0.8f);
    }

    protected override IEnumerator Dodge() { return Time.time > nextBlink ? Vanish(0.15f) : null; }

    private IEnumerator Vanish(float fadeTime)
    {
        nextBlink = Time.time + blinkCooldown;
        nextPlace = 0f;
        yield return Blink(fadeTime, near, far);
    }
}
