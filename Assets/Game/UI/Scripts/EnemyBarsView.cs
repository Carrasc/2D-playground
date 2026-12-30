using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// Thin health bars over enemies that survived a hit. They leave shortly after the last damage.
[DefaultExecutionOrder(1000)]   // after the camera has moved
public class EnemyBarsView : MonoBehaviour
{
    [System.Serializable]
    public class Bar
    {
        public CanvasGroup group;
        public RectTransform root;
        public Image fill, lost;
        [System.NonSerialized] public IHealthBarTarget owner;
    }

    private class Track { public IHealthBarTarget target; public int health; public float timer, lost; public Bar bar; public bool seen; }

    [SerializeField] private Bar[] bars;
    [SerializeField] private float holdTime = 2f;
    [SerializeField] private int gapAbove = 4;
    [Tooltip("Enemies whose MaxHealth is not above this never get a bar. 0 = anyone who survives its first damage.")]
    [SerializeField] private int minMaxHealth = 0;

    private readonly List<Track> tracks = new List<Track>();
    private readonly Stack<Track> spare = new Stack<Track>();
    private Camera cam;

    private void Awake() { foreach (Bar b in bars) b.group.alpha = 0f; }

    /// Enemies can be destroyed without leaving the list.
    public static bool IsAlive(IHealthBarTarget t) => t != null && !(t is Object o && o == null) && t.BarAnchor != null;

    private void LateUpdate()
    {
        if (cam == null) { cam = Camera.main; if (cam == null) return; }
        float dt = GameState.Phase == GamePhase.Paused ? 0f : PixelCanvas.DeltaTime;
        foreach (Track t in tracks) t.seen = false;

        List<IHealthBarTarget> targets = GameState.HealthBarTargets;
        for (int i = 0; i < targets.Count; i++)
        {
            IHealthBarTarget target = targets[i];
            if (!IsAlive(target) || ReferenceEquals(target, GameState.Boss)) continue;     // the boss has its own bar
            Track t = Find(target);
            t.seen = true;
            int health = target.Health;
            if (health < t.health && health > 0 && target.MaxHealth > minMaxHealth)
            {
                if (t.bar == null) { t.bar = FreeBar(); if (t.bar != null) { t.bar.owner = target; t.lost = (float)t.health / target.MaxHealth; } }
                t.timer = holdTime;
            }
            t.health = health;
            if (t.bar == null) continue;

            t.timer -= dt;
            float amount = Mathf.Clamp01((float)health / Mathf.Max(1, target.MaxHealth));
            t.lost = t.timer < holdTime - 0.25f ? Mathf.MoveTowards(t.lost, amount, dt * 2f) : Mathf.Max(t.lost, amount);
            Vector3 p = cam.WorldToScreenPoint(target.BarAnchor.position);
            bool visible = p.z > 0f && p.x > 0f && p.x < Screen.width && p.y > 0f && p.y < Screen.height;
            float alpha = t.timer > 0f && health > 0 ? 1f : 0f;
            t.bar.group.alpha = visible ? Mathf.MoveTowards(t.bar.group.alpha, alpha, Mathf.Max(dt, 0.001f) * (alpha > 0f ? 12f : 5f)) : 0f;
            t.bar.root.anchoredPosition = PixelCanvas.Snap(new Vector2(p.x, p.y) / PixelCanvas.Scale + new Vector2(0f, gapAbove));
            t.bar.fill.fillAmount = amount;
            t.bar.lost.fillAmount = t.lost;
            if (t.timer <= 0f && t.bar.group.alpha <= 0f) Release(t);
        }

        for (int i = tracks.Count - 1; i >= 0; i--)
            if (!tracks[i].seen) { Release(tracks[i]); tracks[i].target = null; spare.Push(tracks[i]); tracks.RemoveAt(i); }
    }

    private Track Find(IHealthBarTarget target)
    {
        foreach (Track t in tracks) if (ReferenceEquals(t.target, target)) return t;
        Track n = spare.Count > 0 ? spare.Pop() : new Track();
        n.target = target; n.timer = 0f; n.bar = null;
        n.health = target.MaxHealth;        // so damage taken on the very first frame still counts
        tracks.Add(n);
        return n;
    }

    private Bar FreeBar() { foreach (Bar b in bars) if (b.owner == null) return b; return null; }
    private static void Release(Track t) { if (t.bar == null) return; t.bar.group.alpha = 0f; t.bar.owner = null; t.bar = null; }
}
