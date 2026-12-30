using System;
using System.Collections.Generic;
using UnityEngine;

public enum GamePhase { Playing, ChoosingUpgrade, Paused, GameOver }

/// What the UI shows for one upgrade choice.
public enum UpgradeRarity { Common, Rare, Legendary }

public class UpgradeInfo
{
    public string id;           // stable key, e.g. "damage"; the UI may use it to pick an icon
    public string title;
    public string description;
    public Sprite icon;         // optional
    public UpgradeRarity rarity;
    public int level = 1;       // the level this pick would give
    public int maxLevel = 1;    // 1 = can be taken once
}

/// A rewarded moment: "TRIPLE KILL", "RETURN TO SENDER"...
public struct Feat
{
    public string id;           // stable key, e.g. "multi", "deflect_arrow"
    public string title;        // what the UI shows
    public int count;           // 4 for a 4x kill, 0 when there is nothing to count
    public int points;          // bonus score
    public int tier;            // 1 nice, 2 great, 3 outstanding: how big the feedback is
    public Vector3 position;    // where it happened in the world
}

/// Anything that can show a small health bar above it. Enemies register while alive.
public interface IHealthBarTarget
{
    Transform BarAnchor { get; }    // the bar floats above this point
    int Health { get; }
    int MaxHealth { get; }
}

/// The only link between gameplay and UI. Gameplay writes the state and raises the events;
/// the UI reads the state, listens, and sends the player's menu choices back through the requests.
public static class GameState
{
    // State, written by gameplay
    public static GamePhase Phase = GamePhase.Playing;
    public static int Health, MaxHealth;
    public static float DashReady01 = 1f;       // 0 just used, 1 ready
    public static int DashCharges = 1, MaxDashCharges = 1;  // DashReady01 is the charge now refilling
    public static IHealthBarTarget Boss;    // null when there is none; the UI draws one wide bar
    public static string BossName;
    public static int Wave, EnemiesLeft, Score, Combo, BestScore, BestWave;
    public static bool IsNewBest;
    public static readonly List<IHealthBarTarget> HealthBarTargets = new List<IHealthBarTarget>();
    public static readonly List<UpgradeInfo> Offer = new List<UpgradeInfo>();   // current upgrade choices

    // Events, raised by gameplay
    public static event Action<int> WaveStarted, WaveCleared;
    public static event Action<Feat> FeatDone;
    public static void RaiseFeat(Feat feat) => FeatDone?.Invoke(feat);
    public static event Action PlayerHurt, PlayerHealed, DashDenied, PhaseChanged;
    public static void RaiseWaveStarted(int wave) => WaveStarted?.Invoke(wave);
    public static void RaiseWaveCleared(int wave) => WaveCleared?.Invoke(wave);
    public static void RaisePlayerHurt() => PlayerHurt?.Invoke();
    public static void RaisePlayerHealed() => PlayerHealed?.Invoke();
    public static void RaiseDashDenied() => DashDenied?.Invoke();       // dash pressed while on cooldown
    public static void SetPhase(GamePhase phase) { if (Phase == phase) return; Phase = phase; PhaseChanged?.Invoke(); }

    // Requests, raised by the UI and handled by gameplay (which also owns Time.timeScale)
    public static event Action<int> UpgradeChosen;
    public static event Action PauseRequested, ResumeRequested, RestartRequested, QuitRequested;
    public static void ChooseUpgrade(int index) => UpgradeChosen?.Invoke(index);
    public static void RequestPause() => PauseRequested?.Invoke();
    public static void RequestResume() => ResumeRequested?.Invoke();
    public static void RequestRestart() => RestartRequested?.Invoke();
    public static void RequestQuit() => QuitRequested?.Invoke();

    /// Gameplay calls this at the start of every run. Subscribers stay; values go back to their defaults.
    public static void ResetRun()
    {
        Phase = GamePhase.Playing; Health = MaxHealth = 0; DashReady01 = 1f;
        DashCharges = MaxDashCharges = 1; Boss = null; BossName = null;
        Wave = EnemiesLeft = Score = Combo = 0; IsNewBest = false;
        HealthBarTargets.Clear(); Offer.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetAll()
    {
        ResetRun(); BestScore = BestWave = 0;
        WaveStarted = WaveCleared = UpgradeChosen = null;
        FeatDone = null;
        PlayerHurt = PlayerHealed = DashDenied = PhaseChanged = null;
        PauseRequested = ResumeRequested = RestartRequested = QuitRequested = null;
    }
}
