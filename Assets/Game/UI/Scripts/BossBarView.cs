using UnityEngine;
using UnityEngine.UI;

/// One wide brush stroke at the bottom of the screen while a boss is alive.
/// Sweeps in, empties with its health, and fades when it dies or disappears.
public class BossBarView : MonoBehaviour
{
    [SerializeField] private CanvasGroup group;
    [SerializeField] private Image stroke, fill, lost;
    [SerializeField] private PixelText title;
    [SerializeField] private float sweep = 0.5f, lostDelay = 0.35f, leave = 0.5f;

    private IHealthBarTarget boss;
    private float time, leaving, lostTimer, shownLost, amount;

    private void Awake() { group.alpha = 0f; }

    private void Update()
    {
        IHealthBarTarget current = EnemyBarsView.IsAlive(GameState.Boss) ? GameState.Boss : null;
        float dt = GameState.Phase == GamePhase.Paused ? 0f : PixelCanvas.DeltaTime;

        if (current != null && current.Health > 0 && !ReferenceEquals(current, boss))
        {
            boss = current; time = 0f; leaving = 0f; amount = shownLost = 1f; lostTimer = 0f;
            title.Text = (GameState.BossName ?? "").ToUpperInvariant();
        }
        if (boss == null) return;

        bool gone = !ReferenceEquals(current, boss) || boss.Health <= 0;
        time += dt;
        float target = gone ? 0f : Mathf.Clamp01((float)boss.Health / Mathf.Max(1, boss.MaxHealth));
        if (target < amount) lostTimer = lostDelay;
        amount = target;
        lostTimer -= dt;
        if (lostTimer <= 0f) shownLost = Mathf.MoveTowards(shownLost, amount, dt * 0.8f);
        shownLost = Mathf.Max(shownLost, amount);

        float s = PixelCanvas.EaseOut(time / sweep);
        stroke.fillAmount = s;
        fill.fillAmount = Mathf.Min(amount, PixelCanvas.EaseOut((time - sweep * 0.5f) / sweep));
        lost.fillAmount = Mathf.Min(shownLost, fill.fillAmount >= amount ? 1f : fill.fillAmount);

        if (gone && shownLost <= 0f) leaving += dt;
        float hidden = GameState.Phase == GamePhase.GameOver ? 0f : 1f;     // the HUD group itself fades on game over
        group.alpha = Mathf.Min(hidden, Mathf.Clamp01(time / 0.2f), 1f - Mathf.Clamp01(leaving / leave));
        if (leaving >= leave) { boss = null; group.alpha = 0f; }
    }
}
