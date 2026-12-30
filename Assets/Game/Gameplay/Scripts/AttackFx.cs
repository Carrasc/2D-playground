using System.Collections.Generic;
using UnityEngine;

/// The shape of an enemy's blow
public enum SlashKind { Sweep, Overhead, Rising, Thrust, Bite, Claw, Tongue, Splash, Slam }

/// Shows how far an enemy's blow reaches. The effect fills exactly the box that hurts, like the Samurai's own crescent.
/// The pictures are drawn when they are first needed, at the 32 pixels per unit of the game, and then used again.
/// So keep to a few fixed sizes per enemy: every new size or colour costs memory.
public static class AttackFx
{
    private const int Ring = 100;           // Extra shape: the edge of an explosion
    private const int Ppu = 32;
    private const float StrikeTime = 0.05f, FadeTime = 0.17f, FlickerTime = 0.06f;
    // Picture 0 is the moment of the blow, 1 and 2 take turns while the box hurts, 3 to 5 fall apart
    private static readonly float[] weight = { 1f, 0.7f, 0.58f, 0.5f, 0.4f, 0.3f }, gone = { 0f, 0f, 0f, 0.3f, 0.55f, 0.78f };

    private static Stage stage;

    /// Center and size are the box that hurts. Facing 1 = to the right. Seconds = how long the box hurts.
    /// Give a parent when the box moves along with the attacker.
    public static void Slash(SlashKind kind, Vector2 center, Vector2 size, int facing, float seconds, Color tint, Transform parent = null)
    {
        Show((int)kind, center, size, facing, seconds, tint, parent);
    }

    /// The true reach of an explosion
    public static void Blast(Vector2 center, float radius, Color tint)
    {
        Show(Ring, center, Vector2.one * radius * 2f, 1, 0f, tint, null);
    }

    private static void Show(int shape, Vector2 center, Vector2 size, int facing, float seconds, Color tint, Transform parent)
    {
        if (stage == null)
            stage = new GameObject("AttackFx").AddComponent<Stage>();
        stage.Show(shape, center, size, facing, seconds, tint, parent);
    }

    /// The six pictures of one shape in one size and colour
    private class Pictures
    {
        public int shape, width, height;
        public Color tint;
        public readonly Sprite[] frames = new Sprite[weight.Length];

        public Sprite this[int frame] { get { return frames[frame] != null ? frames[frame] : frames[frame] = Draw(shape, width, height, tint, frame); } }
    }

    private class Blow
    {
        public SpriteRenderer sprite;
        public Pictures pictures;
        public Transform parent;
        public Vector3 offset;
        public float age, hold;
    }

    /// Lives in the scene, moves the pictures and tidies up after them
    private class Stage : MonoBehaviour
    {
        private readonly List<Blow> running = new List<Blow>();
        private readonly Stack<Blow> spare = new Stack<Blow>();
        private readonly Dictionary<(int, int, int, int), Pictures> drawn = new Dictionary<(int, int, int, int), Pictures>();

        public void Show(int shape, Vector2 center, Vector2 size, int facing, float seconds, Color tint, Transform parent)
        {
            int width = Mathf.Max(6, Mathf.RoundToInt(size.x * Ppu)), height = Mathf.Max(6, Mathf.RoundToInt(size.y * Ppu));
            Color32 c = tint;
            var key = (shape, width, height, c.r << 16 | c.g << 8 | c.b);
            if (!drawn.TryGetValue(key, out Pictures pictures))
                drawn[key] = pictures = new Pictures { shape = shape, width = width, height = height, tint = tint };

            Blow blow = spare.Count > 0 ? spare.Pop() : new Blow { sprite = NewSprite() };
            // The corner of the picture lies on the pixel grid
            Vector3 position = new Vector3(Snap(center.x - width / 2f / Ppu) + width / 2f / Ppu, Snap(center.y - height / 2f / Ppu) + height / 2f / Ppu, 0f);
            blow.pictures = pictures;
            blow.parent = parent;
            blow.offset = parent != null ? position - parent.position : Vector3.zero;
            blow.age = 0f;
            blow.hold = Mathf.Max(StrikeTime, seconds);
            blow.sprite.transform.position = position;
            blow.sprite.sprite = pictures[0];
            blow.sprite.flipX = facing < 0;
            blow.sprite.enabled = true;
            running.Add(blow);
        }

        private void LateUpdate()
        {
            for (int i = running.Count - 1; i >= 0; i--)
            {
                Blow blow = running[i];
                blow.age += Time.deltaTime;
                if (blow.age >= blow.hold + FadeTime)
                {
                    blow.sprite.enabled = false;
                    blow.parent = null;
                    running[i] = running[running.Count - 1];
                    running.RemoveAt(running.Count - 1);
                    spare.Push(blow);
                    continue;
                }
                int frame = blow.age < StrikeTime ? 0 : blow.age < blow.hold ? 1 + (int)(blow.age / FlickerTime) % 2 : 3 + (int)((blow.age - blow.hold) / FadeTime * 3f);
                blow.sprite.sprite = blow.pictures[Mathf.Min(frame, weight.Length - 1)];
                if (blow.parent != null)
                    blow.sprite.transform.position = blow.parent.position + blow.offset;
            }
        }

        private void OnDestroy()
        {
            foreach (Pictures pictures in drawn.Values)
                foreach (Sprite sprite in pictures.frames)
                    if (sprite != null)
                    {
                        Destroy(sprite.texture);
                        Destroy(sprite);
                    }
        }

        private SpriteRenderer NewSprite()
        {
            GameObject go = new GameObject("Blow");
            go.transform.SetParent(transform, false);
            SpriteRenderer sprite = go.AddComponent<SpriteRenderer>();
            sprite.sortingOrder = 3;        // In front of the fighters, behind what is thrown and the warnings
            return sprite;
        }
    }

    private static float Snap(float value) { return Mathf.Round(value * Ppu) / Ppu; }

    // ---- Drawing ----

    private static Sprite Draw(int shape, int width, int height, Color tint, int frame)
    {
        // Dark rim, the colour itself, hot core
        Color32[] tones = { new Color32(0, 0, 0, 0), Tone(tint * 0.4f), Tone(tint), Tone(Color.Lerp(tint, new Color(1f, 0.93f, 0.8f), 0.62f)) };
        Color32[] pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                pixels[y * width + x] = tones[Pixel(shape, x + 0.5f - width / 2f, y + 0.5f - height / 2f, width / 2f, height / 2f, frame)];
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), Ppu, 0, SpriteMeshType.FullRect);
    }

    private static Color32 Tone(Color color) { color.a = 1f; return color; }

    // 0 nothing, 1 rim, 2 colour, 3 core. X and y in pixels from the middle, w and h half the size, facing right.
    private static int Pixel(int shape, float x, float y, float w, float h, int frame)
    {
        float u = x / w, v = y / h, cut = gone[frame];
        float thick = Mathf.Clamp(Mathf.Min(w, h) * 0.34f, 4f, 12f) * weight[frame];
        switch (shape)
        {
            // Blades: a crescent along the edge of the box, swung from one tip to the other
            case (int)SlashKind.Sweep: return Crescent(u, v, w, h, thick, cut, 115f, -115f, 1f);
            case (int)SlashKind.Overhead: return Crescent(u, v, w, h, thick, cut, 165f, -62f, 1.5f);
            case (int)SlashKind.Rising: return Crescent(u, v, w, h, thick, cut, -165f, 62f, 1.5f);

            // A spear head as high as the box, with its point at the far end
            case (int)SlashKind.Thrust:
            {
                float along = (u + 1f) / 2f;
                if (along < cut)
                    return 0;
                float reach = Mathf.Min(1f, (1f - u) / 0.8f);
                float slope = u > 0.2f ? 1f / Mathf.Sqrt(1f + h * h / (0.64f * w * w)) : 1f;
                int edge = Band((reach - Mathf.Abs(v)) * h * slope, thick * 0.75f * Mathf.Clamp01(along * 1.6f));
                return edge > 0 ? edge : Mathf.Abs(y) < thick * 0.4f * Mathf.Sin(along * Mathf.PI) ? 3 : 0;
            }

            // Two rows of teeth that snap shut
            case (int)SlashKind.Bite:
            {
                float gum = Edge(u) * h - Mathf.Abs(y);
                float pitch = 2f * w / Mathf.Max(3, Mathf.RoundToInt(w / 5f));
                float tooth = 1f - Mathf.Abs(2f * Mathf.Repeat((x + w) / pitch + (y > 0f ? 0f : 0.5f), 1f) - 1f);
                float length = tooth * h * (frame == 0 ? 0.62f : 1.12f - cut * 0.5f) * (1f - 0.3f * u * u);
                if (gum < 0f || gum > Mathf.Max(length, 2f) || Noise((int)(x + w) / 3, (int)(y + h) / 3) < cut)
                    return 0;
                return gum < 1f || length - gum < 1.5f && gum > 2f ? 1 : gum < 3f ? 2 : 3;
            }

            // Three marks from the top down to the front
            case (int)SlashKind.Claw:
            {
                if ((1f - v) / 2f < cut)
                    return 0;
                float bow = 0.4f * -v + 0.12f * (1f - v * v), width = thick * 0.42f * Mathf.Sqrt(1f - v * v) + 0.6f;
                for (int k = -1; k <= 1; k++)
                {
                    float distance = Mathf.Abs(u - bow - k * 0.55f) * w;
                    if (distance < width)
                        return distance > width - 1f ? 1 : distance > width * 0.45f ? 2 : 3;
                }
                return 0;
            }

            // A whip line that cracks at its end. Short dashes show how high it hurts.
            case (int)SlashKind.Tongue:
            {
                float along = (u + 1f) / 2f, size = Mathf.Min(h, w), tipX = x - (w - size);
                float angle = Mathf.Atan2(y, tipX), distance = Mathf.Sqrt(tipX * tipX + y * y) / size;
                float spike = 0.5f + 0.5f * Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * 4f)), 3f);
                if (distance < spike && distance > cut * 1.1f)
                    return distance > spike - 0.14f ? 1 : distance > spike * 0.55f ? 2 : 3;
                if (along < cut)
                    return 0;
                float line = Mathf.Abs(y - Mathf.Sin(along * 9f) * h * 0.22f * (1f - along)), half = thick * 0.45f + 0.5f;
                if (line < half)
                    return line > half - 1f ? 1 : line > half * 0.5f ? 2 : 3;
                return frame < 3 && h - Mathf.Abs(y) < 1f && Mathf.Repeat(x + w, 14f) < 6f ? 2 : 0;
            }

            // A wave of slime with drops
            case (int)SlashKind.Splash:
            {
                float swell = 1f + 0.45f * Mathf.Sin(Mathf.Atan2(v, u) * 7f + frame);
                int wave = Crescent(u, v, w, h, thick * swell, cut, 130f, -88f, 1.2f);
                if (wave > 0)
                    return wave;
                int column = Mathf.FloorToInt((x + w) / 9f), row = Mathf.FloorToInt((y + h) / 9f);
                float chance = Noise(column, row), size = 1f + 3f * Noise(row, column + 7) * weight[frame];
                if (chance > 0.45f || chance < cut * 0.45f || Radius(u, v) > 1f || Radius(u, v) < 0.35f)
                    return 0;
                float dx = Mathf.Repeat(x + w, 9f) - 4.5f, dy = Mathf.Repeat(y + h, 9f) - 4.5f, drop = Mathf.Sqrt(dx * dx + dy * dy);
                return drop < size * 0.5f ? 3 : drop < size ? 2 : 0;
            }

            // The ground bursts open: a crest over the whole width, highest in the middle, with a few splinters
            case (int)SlashKind.Slam:
            {
                float up = y + h, pitch = 2f * w / Mathf.Max(3, Mathf.RoundToInt(w / 9f) | 1);
                int column = Mathf.FloorToInt((x + w) / pitch), middle = Mathf.FloorToInt(w / pitch);
                // Splinters lean away from the middle
                float side = Mathf.Repeat(x + w, pitch) / pitch * 2f - 1f - u * up / h * 0.35f;
                float top = 2f * h * (column == middle ? 1f : (0.9f - 0.45f * Mathf.Abs(u)) * (0.7f + 0.3f * Noise(column, 3)));
                float inside = (1f - up / top - Mathf.Abs(side)) * pitch * 0.5f, wide = 2f + 2.5f * weight[frame];
                if (up < 2f && frame < 4)
                    return up < 1f ? 1 : 3;
                if (inside < 0f || inside > wide || up < cut * top)
                    return 0;
                return inside < 1f ? 1 : inside < wide * 0.6f ? 3 : 2;
            }
            default:
            {
                float distance = Mathf.Sqrt(x * x + y * y), wide = 4f * weight[frame];
                if (distance > w || distance < w - wide || Noise(Mathf.RoundToInt(Mathf.Atan2(y, x) * 9f), 5) < cut)
                    return 0;
                return w - distance < 1f ? 2 : 3;
            }
        }
    }

    // From one angle to the other along the edge, thick where the blow is hardest (late = above 1) and pointed at both ends
    private static int Crescent(float u, float v, float w, float h, float thick, float cut, float from, float to, float late)
    {
        float along = (Mathf.Atan2(v, u) * Mathf.Rad2Deg - from) / (to - from);
        if (along <= cut || along >= 1f)
            return 0;
        // Pixels to the edge of the rounded box
        float r = Radius(u, v), gx = u * u / (r * r * w), gy = v * v / (r * r * h);
        return Band((1f - r) / Mathf.Sqrt(gx * gx + gy * gy), thick * Mathf.Sin(Mathf.PI * Mathf.Pow(along, late)));
    }

    // Rim outside, core in the middle, colour towards the inside
    private static int Band(float depth, float thick)
    {
        if (depth < 0f || depth > Mathf.Max(1f, thick))
            return 0;
        return thick > 3f && depth < 1f ? 1 : depth < thick * 0.6f ? 3 : 2;
    }

    // 1 on the edge of a box with round corners
    private static float Radius(float u, float v) { return Mathf.Pow(Mathf.Abs(u * u * u) + Mathf.Abs(v * v * v), 1f / 3f); }
    private static float Edge(float u) { return Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Abs(u * u * u)), 1f / 3f); }

    private static float Noise(int x, int y)
    {
        uint n = (uint)(x * 374761393 + y * 668265263);
        n = (n ^ n >> 13) * 1274126177;
        return ((n ^ n >> 16) & 1023) / 1023f;
    }
}
