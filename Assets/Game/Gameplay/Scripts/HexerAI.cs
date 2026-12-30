using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// Hexer: stays behind the others. Wards an ally against the next hit, calls up skeletons and sends slow orbs that
/// can be struck back. Vanishes when the player gets close, but not at once. Kill it first.
public class HexerAI : FloatingEnemyAI
{
    [Header("Hexer")]
    [SerializeField] private float minDistance = 3.5f;
    [SerializeField] private float blinkCooldown = 4f;
    [SerializeField] private float wardRange = 14f;
    [SerializeField] private int maxHusks = 3;
    [SerializeField] private float recovery = 0.8f;
    [SerializeField] private Arrow orbPrefab;
    [SerializeField] private HuskAI huskPrefab;
    [SerializeField] private Sprite wardSprite;
    [SerializeField] private LineRenderer thread;           // Shows who is about to be warded

    private readonly List<HuskAI> husks = new List<HuskAI>();
    private Vector2 perch;
    private float nextPerch, nextBlink;

    public override bool IsFighter { get { return false; } }
    public override bool AttacksFromDistance { get { return true; } }

    protected override void Awake()
    {
        base.Awake();
        thread.enabled = false;
        perch = transform.position;
        nextBlink = Time.time + 1f;
    }

    protected override void ActionEnded()
    {
        base.ActionEnded();
        thread.enabled = false;
    }

    protected override void Think()
    {
        Face(ToPlayer.x);
        book.Play("idle");
        float distance = ToPlayer.magnitude;
        if (distance < minDistance && Time.time > nextBlink)
        {
            Act(Blink());
            return;
        }
        if (AttackReady && distance < 14f && TryAttack(Cast()))
            return;

        if (Time.time > nextPerch || distance > 16f)
        {
            nextPerch = Time.time + Random.Range(2f, 3.5f);
            FindPerch();
        }
        Glide(InsideArena(perch + Bob(0.3f)), RunSpeed * (distance > 14f ? 2.2f : 1f));
    }

    private void FindPerch()
    {
        NavMap map = NavMap.Instance;
        for (int i = 0; i < 8 && map != null; i++)
            if (map.RandomNode(NavMap.Agile, squad.PlayerPosition, 6.5f, 11f, 5f, out Vector2 spot))
            {
                perch = spot + Vector2.up * 1.5f;
                return;
            }
        perch = squad.PlayerPosition + new Vector2(-SideOfPlayer * 8f, 2f);
    }

    private IEnumerator Blink()
    {
        // The moment to catch it
        nextBlink = Time.time + blinkCooldown;
        for (float t = 0f; t < 0.4f; t += Step)
        {
            rb.linearVelocity *= 0.9f;
            SetFade(1f - 0.6f * t / 0.4f);
            yield return null;
        }
        yield return Fade(0.4f, 0f, 0.1f);
        yield return Wait(0.3f);
        FindPerch();
        transform.position = perch;
        GameFx.Smoke(perch);
        yield return Fade(0f, 1f, 0.15f);
    }

    private IEnumerator Cast()
    {
        husks.RemoveAll(husk => husk == null || husk.Life.IsDead);
        EnemyAI friend = FindFriend();
        if (friend != null && Chance(0.6f))
            yield return WardFriend(friend);
        else if (husks.Count < maxHusks && Chance(0.55f))
            yield return Summon();
        else
            yield return Orbs();
        yield return Tired(recovery);
    }

    private EnemyAI FindFriend()
    {
        EnemyAI best = null;
        foreach (EnemyAI other in All)
            if (other != this && !(other is HuskAI) && !(other is HexerAI) && !other.IsBoss && !other.IsHidden && !other.Life.IsDead
                && other.GetComponent<Ward>() == null && Vector2.Distance(other.transform.position, transform.position) < wardRange
                && (best == null || other.Life.Health > best.Life.Health))
                best = other;
        return best;
    }

    private IEnumerator WardFriend(EnemyAI friend)
    {
        thread.enabled = true;
        for (IEnumerator cast = Telegraph(windup, "idle"); cast.MoveNext();)
        {
            if (friend == null || friend.Life.IsDead)
                break;
            thread.SetPosition(0, Center);
            thread.SetPosition(1, friend.transform.position + Vector3.up * 0.8f);
            yield return null;
        }
        thread.enabled = false;
        ShowWarning(false);
        if (friend != null && !friend.Life.IsDead && !friend.TryGetComponent(out Ward _))
            friend.gameObject.AddComponent<Ward>().Setup(wardSprite);
    }

    private IEnumerator Summon()
    {
        yield return Telegraph(windup, "idle");
        int count = Chance(Skill) ? 2 : 1;
        for (int i = 0; i < count; i++)
        {
            HuskAI husk = SummonHusk(huskPrefab, i == 0 ? -1 : 1);
            if (husk != null)
                husks.Add(husk);
        }
    }

    private IEnumerator Orbs()
    {
        yield return Telegraph(windup, "idle");
        int count = Chance(0.2f + 0.5f * Skill) ? 2 : 1;
        for (int i = 0; i < count; i++)
        {
            Arrow orb = Instantiate(orbPrefab, Center, Quaternion.identity);
            orb.Sender = this;
            orb.Launch(Quaternion.Euler(0f, 0f, count == 1 ? 0f : i == 0 ? 35f : -35f) * ToPlayer);
            yield return Wait(0.25f);
        }
    }
}
