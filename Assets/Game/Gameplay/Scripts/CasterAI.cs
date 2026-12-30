using System.Collections;
using UnityEngine;

/// What the witch and the crimson witch share: raising the staff, letting bolts go from its glowing head,
/// and vanishing to another place.
public abstract class CasterAI : FloatingEnemyAI
{
    [Header("Casting")]
    [SerializeField] protected Arrow boltPrefab;
    [SerializeField] protected float boltSpeed = 9f;
    [SerializeField] private Vector2 staffHead = new Vector2(1f, 1.28f);    // The glow in the first picture of "cast", from the feet

    public override bool IsFighter { get { return false; } }
    public override bool AttacksFromDistance { get { return true; } }

    protected Vector2 StaffHead { get { return sprite.transform.TransformPoint(staffHead.x * Facing, staffHead.y, 0f); } }
    /// Nothing solid between the head of the staff and the player
    protected bool CanAim { get { return !Physics2D.Linecast(StaffHead, player.position, SolidMask); } }
    protected Vector2 Aim
    {
        get
        {
            Vector2 way = (Vector2)player.position - StaffHead;
            return (way.x * Facing > 0.5f ? way : ToPlayer).normalized;     // Closer than the staff is long: from the body
        }
    }

    /// Stops in the air and raises the staff. When this is over the staff points at the player and glows: let go now.
    protected IEnumerator RaiseStaff(float warningTime)
    {
        Face(ToPlayer.x);
        yield return Telegraph(warningTime, "cast_windup");
        Face(ToPlayer.x);
        anim.Do("cast");
    }

    /// Hangs still until the staff is back
    protected IEnumerator LowerStaff()
    {
        yield return Tired(anim.Length("cast"));
        anim.Stop();
    }

    protected void Shoot(Vector2 direction, float speed, float turnSpeed = 0f)
    {
        Arrow bolt = Instantiate(boltPrefab, StaffHead, Quaternion.identity);
        bolt.Sender = this;
        bolt.Launch(direction, speed, turnSpeed);
    }

    /// Several at once, this many degrees apart, the middle one at the player
    protected void Fan(int count, float degrees)
    {
        Vector2 aim = Aim;
        for (int i = 0; i < count; i++)
            Shoot(Quaternion.Euler(0f, 0f, (i - (count - 1) / 2f) * degrees) * aim, boltSpeed);
    }

    /// Gone, and back somewhere else around the player
    protected IEnumerator Blink(float fadeTime, float near, float far)
    {
        yield return Fade(1f, 0f, fadeTime);
        yield return Wait(0.25f);
        transform.position = FindPlace(near, far, Chance(0.5f) ? 1 : -1);
        Face(ToPlayer.x);
        yield return Fade(0f, 1f, 0.2f);
    }

    /// A place in the open with a clear view of the player, on the given side of them if possible
    protected Vector2 FindPlace(float near, float far, int side)
    {
        Vector2 origin = squad.PlayerPosition;
        for (int i = 0; i < 16; i++)
        {
            Vector2 point = InsideArena(origin + new Vector2((i < 8 ? side : -side) * Random.Range(near, far), Random.Range(1f, 3.4f)));
            if (InOpenAir(point) && !Physics2D.Linecast(point, origin, SolidMask))
                return point;
        }
        return InsideArena(origin + new Vector2(0f, 3.5f));     // In a narrow shaft
    }
}
