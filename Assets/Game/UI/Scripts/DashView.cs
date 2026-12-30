using UnityEngine;
using UnityEngine.UI;

/// The dash as a katana: the blade goes dark when it is used and light runs back along it.
/// With more than one charge, magatama beads hang beside it: the blade then means "can dash now",
/// and the next bead fills with the cooldown.
public class DashView : MonoBehaviour
{
    [System.Serializable] public class Bead { public GameObject root; public Image fill; }

    [SerializeField] private RectTransform sword;
    [SerializeField] private Image charge, ready, glint;
    [SerializeField] private Sprite[] glintFrames;
    [SerializeField] private Bead[] beads;
    [SerializeField] private int bladeStart = 32, bladeLength = 98, spriteWidth = 134;

    private Vector2 home;
    private float shown = 1f, shake, glintTime = 10f;
    private bool wasReady = true;
    private int lastCharges;

    private void Awake() { home = sword.anchoredPosition; glint.enabled = false; }
    private void OnEnable() { GameState.DashDenied += OnDenied; }
    private void OnDisable() { GameState.DashDenied -= OnDenied; }
    private void OnDenied() { shake = 0.22f; }

    private void Update()
    {
        float dt = PixelCanvas.DeltaTime;
        float refill = Mathf.Clamp01(GameState.DashReady01);
        bool several = GameState.MaxDashCharges > 1;
        int charges = Mathf.Clamp(GameState.DashCharges, 0, GameState.MaxDashCharges);
        float target = several && charges > 0 ? 1f : refill;
        bool isReady = several ? charges > 0 : target >= 1f;

        if (several && charges < lastCharges) shown = 0f;       // a flick for every dash, even with charges left
        lastCharges = charges;
        if (several && isReady) shown = Mathf.MoveTowards(shown, 1f, dt * 6f);
        else shown = target < shown ? Mathf.MoveTowards(shown, target, dt * 8f) : target;     // empties in a flick, fills with the cooldown
        bool draining = shown > target;
        ready.enabled = isReady || draining;
        charge.enabled = !ready.enabled;
        Image blade = ready.enabled ? ready : charge;
        blade.fillAmount = (bladeStart + Mathf.Round(bladeLength * shown)) / spriteWidth;

        for (int i = 0; i < beads.Length; i++)
        {
            bool exists = several && i < GameState.MaxDashCharges;
            if (beads[i].root.activeSelf != exists) beads[i].root.SetActive(exists);
            if (!exists) continue;
            float f = i < charges ? 1f : i == charges ? refill * 0.85f : 0f;     // never looks full before it is
            Rect r = beads[i].fill.rectTransform.rect;
            beads[i].fill.fillAmount = Mathf.Round(f * r.height) / r.height;
            beads[i].fill.color = i < charges ? Color.white : new Color(0.62f, 0.72f, 0.85f);
        }

        if (isReady && !wasReady) glintTime = 0f;
        wasReady = isReady;
        int frame = (int)(glintTime / 0.055f);
        glintTime += dt;
        glint.enabled = frame < glintFrames.Length;
        if (glint.enabled) glint.sprite = glintFrames[frame];

        shake = Mathf.Max(0f, shake - dt);
        sword.anchoredPosition = home + new Vector2(shake > 0f ? Mathf.Round(Mathf.Sin(shake * 85f) * 2f) : 0f, 0f);
    }
}
