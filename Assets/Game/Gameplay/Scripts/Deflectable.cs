using System.Collections.Generic;
using UnityEngine;

/// Something flying that the player's sword can knock back (arrows, orbs, bombs). It flies at an enemy in front
/// of the player, if possible at the one who sent it.
public abstract class Deflectable : MonoBehaviour
{
    private static readonly List<Deflectable> active = new List<Deflectable>();

    [SerializeField] private float aimRange = 16f;

    /// Who shot or threw it
    public EnemyAI Sender { get; set; }

    protected virtual void OnEnable() { active.Add(this); }
    protected virtual void OnDisable() { active.Remove(this); }

    protected abstract bool CanDeflect { get; }
    protected abstract void Deflect(int direction);

    /// Knocks back everything within the circle and returns how many there were.
    public static int DeflectAll(Vector2 center, float radius, int direction)
    {
        int count = 0;
        for (int i = active.Count - 1; i >= 0; i--)
        {
            Deflectable item = active[i];
            if (!item.CanDeflect || Vector2.Distance(center, item.transform.position) > radius)
                continue;
            GameFx.HitSpark(item.transform.position);
            item.Deflect(direction);
            count++;
        }
        return count;
    }

    /// The best enemy to fly at: in front, in sight, close to the middle, and the sender above all others.
    protected EnemyAI FindTarget(int direction)
    {
        EnemyAI best = null;
        float bestScore = float.MaxValue;
        foreach (EnemyAI enemy in EnemyAI.All)
        {
            Vector2 to = (Vector2)enemy.Life.transform.position + Vector2.up * 0.6f - (Vector2)transform.position;
            bool inFront = to.x * direction > 0.5f && Mathf.Abs(to.y) < Mathf.Abs(to.x) * 1.7f;
            if (enemy.IsHidden || enemy.Life.IsDead || to.magnitude > aimRange || (!inFront && enemy != Sender))
                continue;
            float score = to.magnitude + 2f * Mathf.Abs(to.y) - (enemy == Sender ? 100f : 0f);
            if (score < bestScore && !Physics2D.Raycast(transform.position, to, to.magnitude, 1 << 8))
            {
                best = enemy;
                bestScore = score;
            }
        }
        return best;
    }

    protected static Vector2 Chest(EnemyAI enemy) { return enemy.GetComponent<Collider2D>().bounds.center; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Clear() { active.Clear(); }
}
