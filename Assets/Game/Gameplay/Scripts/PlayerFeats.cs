using System.Collections.Generic;
using UnityEngine;

/// Notices skilful kills and rewards them: a short text (shown by the UI), points, a little weight, and some dash back.
/// Only one feat at a time: the most impressive one of the moment wins.
public class PlayerFeats : MonoBehaviour
{
    [SerializeField] private float multiKillWindow = 0.35f;     // Each kill has to follow the last one within this time
    [SerializeField] private float afterMoment = 1.5f;          // A dodge or a parry must lead to a kill within this time
    [SerializeField] private float holdTime = 1f;               // A lesser feat does not replace a better one this soon

    private GameObject player;
    private PlayerHealth health;
    private PlayerCombat combat;
    private PlayerPowers powers;
    private CharacterController2D controller;

    private readonly Dictionary<string, float> quietUntil = new Dictionary<string, float>();
    private bool hasBest;
    private Feat best;                  // The best one of this frame
    private Feat shown;
    private float shownTime = -10f;
    private int multiPoints;            // Already paid for the multi-kill that is still growing
    private int group;                  // Kills in the current moment
    private int groupShown;
    private float lastKill = -10f;
    private float dodgeTime = -10f, parryTime = -10f;
    private Enemy parried;
    private bool waveClean = true;
    private float flawlessAt = -1f;
    private float nextSlowMotion;

    public void Setup(GameObject target)
    {
        player = target;
        health = player.GetComponent<PlayerHealth>();
        combat = player.GetComponent<PlayerCombat>();
        powers = player.GetComponent<PlayerPowers>();
        controller = player.GetComponent<CharacterController2D>();
        health.Dodged += OnDodged;
        powers.Parried += OnParried;
    }

    private void OnEnable()
    {
        Enemy.Killed += OnKilled;
        GameState.PlayerHurt += OnHurt;
        GameState.WaveStarted += OnWaveStarted;
        GameState.WaveCleared += OnWaveCleared;
    }

    private void OnDisable()
    {
        Enemy.Killed -= OnKilled;
        GameState.PlayerHurt -= OnHurt;
        GameState.WaveStarted -= OnWaveStarted;
        GameState.WaveCleared -= OnWaveCleared;
        if (health != null)
            health.Dodged -= OnDodged;
        if (powers != null)
            powers.Parried -= OnParried;
    }

    private void OnDodged() { dodgeTime = Time.time; }
    private void OnParried(Enemy enemy) { parried = enemy; parryTime = Time.time; }
    private void OnHurt() { waveClean = false; }
    private void OnWaveStarted(int wave) { waveClean = true; }

    private void OnWaveCleared(int wave)
    {
        if (waveClean)
            flawlessAt = Time.time + 0.2f;      // Early enough to be read before the upgrade cards open
    }

    private void OnKilled(Enemy enemy, DamageSource source)
    {
        if (player == null || health.IsDead)
            return;
        Vector3 position = enemy.transform.position + Vector3.up;

        group = Time.time - lastKill <= multiKillWindow ? group + 1 : 1;
        if (group == 1)
        {
            groupShown = 0;
            multiPoints = 0;
        }
        lastKill = Time.time;

        if (group >= 2)
            Propose("multi", group == 2 ? "DOUBLE KILL" : group == 3 ? "TRIPLE KILL" : group == 4 ? "QUAD KILL" : "BLOSSOM STORM", group,
                group == 2 ? 100 : group == 3 ? 250 : group == 4 ? 500 : 800 + 150 * (group - 5), Mathf.Min(group - 1, 3), position);

        if (source == DamageSource.Projectile)
            Propose("deflect_arrow", "RETURN TO SENDER", 0, 150, 2, position);
        else if (source == DamageSource.DeflectedBomb)
            Propose("deflect_bomb", "SPECIAL DELIVERY", 0, 200, 2, position);

        if (source == DamageSource.Sword || source == DamageSource.Dash)
        {
            if (enemy == parried && Time.time - parryTime < afterMoment)
            {
                Propose("parry", "PARRY KILL", 0, 200, 2, position);
                parried = null;
            }
            if (Time.time - dodgeTime < afterMoment)
            {
                Propose("dodge", "GHOST STEP", 0, 150, 2, position);
                dodgeTime = -10f;
            }
            if (source == DamageSource.Dash && controller.LastDashInAir)
                Propose("air_dash", "SKY CUTTER", 0, 75, 1, position);
            if (source == DamageSource.Sword && combat.IsDownStrike)
                Propose("pogo", "FALLING BLADE", 0, 75, 1, position);
            if (health.Hearts == 1 && health.maxHearts > 1)
                Propose("last_stand", "LAST STAND", 0, 100, 1, position);
        }

        // GameFlow counts the combo; it may hear about this kill before or after this script
        int streak = ++killsInRow;
        if (streak == 5)
            Propose("streak", "BLADE STREAK", 5, 100, 1, position);
        else if (streak == 10)
            Propose("streak", "STORM STREAK", 10, 300, 2, position);
        else if (streak >= 20 && streak % 10 == 0)
            Propose("streak", "TYPHOON STREAK", streak, 600, 3, position);
    }

    private int killsInRow;

    // How long a feat stays silent after it was shown, so it stays special
    private static float RestTime(string id)
    {
        return id == "last_stand" ? 20f : id == "air_dash" || id == "pogo" ? 8f : 0f;
    }

    private void Propose(string id, string title, int count, int points, int tier, Vector3 position)
    {
        if (quietUntil.TryGetValue(id, out float until) && Time.time < until)
            return;
        if (hasBest && !(id == best.id ? count > best.count : tier > best.tier || (tier == best.tier && points > best.points)))
            return;
        best = new Feat { id = id, title = title, count = count, points = points, tier = tier, position = position };
        hasBest = true;
    }

    // After all kills of this frame are known
    private void LateUpdate()
    {
        if (GameState.Combo == 0)
            killsInRow = 0;

        if (flawlessAt > 0f && Time.time >= flawlessAt && GameState.Phase == GamePhase.Playing)
        {
            flawlessAt = -1f;
            if (health != null && !health.IsDead)
                Propose("flawless", "FLAWLESS WAVE", 0, 300, 2, player.transform.position + Vector3.up * 1.5f);
        }

        if (!hasBest)
            return;
        hasBest = false;

        // A better one that is still on show stays, but a growing multi-kill always goes on
        bool grows = best.id == "multi" && groupShown > 0 && shown.id == "multi";
        if (!grows && best.id != "flawless" && Time.time - shownTime < holdTime && best.tier <= shown.tier)
            return;
        Show(best);
    }

    private void Show(Feat feat)
    {
        GameState.Score += feat.points - (feat.id == "multi" ? multiPoints : 0);
        if (feat.id == "multi")
        {
            multiPoints = feat.points;
            groupShown = feat.count;
        }
        shown = feat;
        shownTime = Time.time;
        quietUntil[feat.id] = Time.time + RestTime(feat.id);

        if (feat.tier >= 2 && feat.id != "flawless")
        {
            GameFlow.HitStop(0.06f);
            CameraShake.Shake(feat.tier == 2 ? 2.5f : 4.5f, feat.tier == 2 ? 0.15f : 0.25f);
            controller.RefundDash(feat.tier == 2 ? 0.25f : 0.5f);
            if (feat.tier == 3 && Time.unscaledTime >= nextSlowMotion)
            {
                nextSlowMotion = Time.unscaledTime + 5f;
                GameFlow.SlowMotion(0.6f, 0.3f);
            }
        }
        GameState.RaiseFeat(feat);
    }
}
