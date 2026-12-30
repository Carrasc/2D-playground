using UnityEngine;
using UnityEngine.UI;

/// The player's health as cherry blossoms: open = a hit left, dark and hollow = lost.
public class HealthView : MonoBehaviour
{
    [SerializeField] private Image[] blossoms;          // as many as the highest MaxHealth
    [SerializeField] private Sprite full, empty, flash;
    [SerializeField] private Sprite[] bloom;            // from bud to flower
    [SerializeField] private PetalBurst petals;
    [SerializeField] private float frameTime = 0.07f;

    private enum State { Hidden, Empty, Full, Losing, Blooming }
    private State[] states;
    private float[] timers;
    private Vector2[] homes;
    private float shake, warning;

    private void Awake()
    {
        states = new State[blossoms.Length];
        timers = new float[blossoms.Length];
        homes = new Vector2[blossoms.Length];
        for (int i = 0; i < blossoms.Length; i++) { homes[i] = blossoms[i].rectTransform.anchoredPosition; blossoms[i].enabled = false; }
    }

    private void OnEnable() { GameState.PlayerHurt += OnHurt; }
    private void OnDisable() { GameState.PlayerHurt -= OnHurt; }
    private void OnHurt() { shake = 0.2f; }

    private void Update()
    {
        float dt = PixelCanvas.DeltaTime;
        shake = Mathf.Max(0f, shake - dt);
        float offset = shake > 0f ? Mathf.Round(Mathf.Sin(shake * 70f) * 2f * (shake / 0.2f)) : 0f;

        for (int i = 0; i < blossoms.Length; i++)
        {
            bool exists = i < GameState.MaxHealth, alive = i < GameState.Health;
            State s = states[i];
            if (!exists) s = State.Hidden;
            else if (alive && s != State.Full && s != State.Blooming) { timers[i] = s == State.Hidden ? -0.05f * i : 0f; s = State.Blooming; }
            else if (!alive && (s == State.Full || s == State.Blooming)) { s = State.Losing; timers[i] = 0f; }
            else if (!alive && s == State.Hidden) s = State.Empty;

            Image image = blossoms[i];
            float lift = 0f;
            timers[i] += dt;
            if (s == State.Losing)
            {
                image.sprite = flash;
                if (timers[i] > 0.09f) { s = State.Empty; petals.Spawn(homes[i], 5); }
            }
            if (s == State.Blooming)
            {
                int frame = Mathf.FloorToInt(timers[i] / frameTime);
                if (frame >= bloom.Length + 1) s = State.Full;
                else { image.sprite = frame < 0 ? empty : frame < bloom.Length ? bloom[frame] : flash; lift = frame == bloom.Length ? 1f : 0f; }
            }
            if (s == State.Empty) image.sprite = empty;
            if (s == State.Full) image.sprite = full;
            image.enabled = s != State.Hidden;
            states[i] = s;
            image.rectTransform.anchoredPosition = homes[i] + new Vector2(offset, lift);
        }

        // On the last blossom, a petal comes loose now and then
        if (GameState.Health == 1 && GameState.MaxHealth > 1 && GameState.Phase == GamePhase.Playing)
        {
            warning += dt;
            if (warning > 0.9f) { warning = 0f; petals.Spawn(homes[0], 1, 14f); shake = Mathf.Max(shake, 0.08f); }
        }
        else warning = 0f;
    }
}
