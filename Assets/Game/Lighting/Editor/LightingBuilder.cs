using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

/// Bakes the light maps and builds the "Lighting" object of Level.prefab. Called by LevelBuilder.Rebuild.
/// After moving lanterns, crystals or bricks by hand, run "Bamboo Leaf/Rebake Lights": it only refreshes the maps and lamp glows.
public static class LightingBuilder
{
    const string Root = "Assets/Game/Lighting", Background = "Background";
    const int W = LevelLayout.Width, H = LevelLayout.Height, AmbientRes = 4, LampRes = 8;
    const float LanternRadius = 7f, CrystalRadius = 5f, LanternHeight = 1.2f, CrystalHeight = 0.8f;
    static readonly Color Lantern = new Color(0.28f, 0.95f, 0.76f), Crystal = new Color(0.18f, 0.60f, 0.62f);
    static readonly Color OutdoorShade = new Color(0.86f, 0.86f, 0.98f), CaveShade = new Color(0.78f, 0.90f, 1.00f), WoodShade = new Color(0.84f, 0.78f, 0.84f),
        SunLight = new Color(0.34f, 0.20f, 0.04f), WindowLight = new Color(0.20f, 0.13f, 0.07f);
    static readonly Vector2 ToSun = new Vector2(-0.62f, 1f).normalized;

    struct Lamp { public Vector2 pos; public Color color; public float radius, phase; public bool lantern; }

    static bool[,] solid;
    static string[,] back;
    static List<Lamp> lamps;

    [MenuItem("Bamboo Leaf/Rebake Lights")]
    public static void RebakeMenu()
    {
        var root = PrefabUtility.LoadPrefabContents(LevelBuilder.PrefabPath);
        try
        {
            Read(root.transform);
            BakeMaps();
            var glows = root.transform.Find("Lighting/Glows");
            if (glows != null) Object.DestroyImmediate(glows.gameObject);
            var lighting = root.transform.Find("Lighting");
            if (lighting != null) Glows(lighting);
            PrefabUtility.SaveAsPrefabAsset(root, LevelBuilder.PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Debug.Log("[Lighting] Rebaked " + lamps.Count + " lamps");
    }

    public static void Build(Transform root)
    {
        Read(root);
        BakeMaps();

        Material ground = Mat("LitGround", "Bamboo/Lit World", m => { m.SetFloat("_LampGain", 1.6f); m.SetFloat("_LampColor", 0.42f); m.SetFloat("PixelSnap", 1); m.EnableKeyword("PIXELSNAP_ON"); });
        Material wall = Mat("LitBackWall", "Bamboo/Lit World", m => { m.SetFloat("_LampGain", 0.95f); m.SetFloat("_LampColor", 0.10f); m.SetFloat("_Variation", 0.10f); m.SetFloat("PixelSnap", 1); m.EnableKeyword("PIXELSNAP_ON"); });
        Material prop = Mat("LitProp", "Bamboo/Lit World", m => { m.SetFloat("_LampGain", 0.30f); m.SetFloat("_LampColor", 0.06f); m.SetFloat("_AmbientEffect", 0.8f); });
        foreach (var r in root.GetComponentsInChildren<TilemapRenderer>(true)) r.sharedMaterial = r.name == "DecorBack" ? wall : ground;
        foreach (var r in root.Find("Props").GetComponentsInChildren<SpriteRenderer>(true)) r.sharedMaterial = prop;

        var lighting = new GameObject("Lighting").transform;
        lighting.SetParent(root, false);
        var c = lighting.gameObject.AddComponent<LevelLighting>();
        c.ambientMap = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/ambient_map.png");
        c.lampMap = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/lamp_map.png");
        c.levelSize = new Vector2(W, H);
        c.Apply();

        // Between the characters (Default) and the bricks (Platforms)
        Sheet(lighting, "LightOnCharacters", Mat("LightOnCharacters", "Bamboo/Light Cast", null), new Rect(0, 0, W, H), "Platforms", -10, Color.white);
        Mists(lighting);
        Shafts(lighting);
        Glows(lighting);
        AssetDatabase.SaveAssets();
        Debug.Log("[Lighting] Built, " + lamps.Count + " lamps");
    }

    // ------------------------------------------------------------------ objects

    static void Mists(Transform lighting)
    {
        var parent = Child(lighting, "Mist");
        // Sheets between the parallax layers (they place themselves in front of the camera)
        Parallax(parent, "Mist_far", 15, new Color32(122, 110, 134, 255), 0.62f, 0.86f, new Vector4(-9, 0.5f), new Vector4(-9, -2.5f), 0.22f);
        Parallax(parent, "Mist_mid", 25, new Color32(108, 101, 128, 255), 0.62f, 0.70f, new Vector4(-9, -2f), new Vector4(-9, -4.5f), -0.3f);
        Parallax(parent, "Mist_near", 35, new Color32(96, 92, 120, 255), 0.55f, 0.52f, new Vector4(-9, -4f), new Vector4(-9, -5.5f), 0.45f);
        // Low mist on the floors, behind the characters
        Material floor = Mat("MistFloor", "Bamboo/Mist", m => { m.SetColor("_Color", Color.white); m.SetFloat("_Density", 0.42f); m.SetVector("_Scale", new Vector4(0.13f, 0.5f)); m.SetFloat("_Drift", 0.35f); });
        Color cave = new Color32(74, 98, 122, 255), open = new Color32(134, 122, 144, 190);
        foreach (var r in new[] { new Rect(3, 5, 38, 3.2f), new Rect(39, 4, 36, 4.5f), new Rect(76, 5, 50, 3.2f), new Rect(129, 6, 44, 3.2f), new Rect(175, 5, 22, 3.2f) })
            Sheet(parent, "Mist_cave", floor, r, Background, 64, cave);
        foreach (var r in new[] { new Rect(3, 20, 30, 1.8f), new Rect(80, 20, 36, 2f), new Rect(168, 22, 11, 1.8f) })
            Sheet(parent, "Mist_open", floor, r, Background, 64, open);
    }

    static void Parallax(Transform parent, string name, int order, Color color, float density, float follow, Vector4 band, Vector4 bandHigh, float drift)
    {
        Material m = Mat(name, "Bamboo/Mist", x =>
        {
            x.SetColor("_Color", color); x.SetFloat("_Density", density); x.SetFloat("_Follow", follow); x.SetFloat("_Screen", 1);
            x.SetVector("_Band", band); x.SetVector("_BandHigh", bandHigh); x.SetFloat("_Drift", drift);
        });
        Sheet(parent, name, m, new Rect(0, 0, W, H), Background, order, Color.white);
    }

    static void Shafts(Transform lighting)
    {
        var parent = Child(lighting, "Light shafts");
        Material warm = ShaftMat("ShaftWarm", new Color32(255, 196, 150, 255), 0.21f), cool = ShaftMat("ShaftCool", new Color32(150, 190, 205, 255), 0.30f),
            sun = ShaftMat("ShaftSun", new Color32(255, 206, 160, 255), 0.13f);
        // Pagoda windows (4 wide, 3 tall, walls of storeys at 22 / 32 / 42)
        foreach (var p in new[] { new Vector2(127, 26), new Vector2(153, 26), new Vector2(136, 36), new Vector2(159, 36), new Vector2(127, 46), new Vector2(153, 46) })
            Shaft(parent, warm, new Vector2(p.x + 1.2f, p.y + 0.5f), 3.2f, 7f, 46, true);
        // Cave openings to the sky
        Shaft(parent, cool, new Vector2(16.2f, 21), 4.6f, 17, 13, true);
        Shaft(parent, cool, new Vector2(27, 14), 4.5f, 10, 32, true, 0.6f);
        Shaft(parent, cool, new Vector2(42, 23), 5, 20, 20, true, 0.45f);
        Shaft(parent, cool, new Vector2(56.5f, 23), 4.5f, 19, 14, false, 0.45f);
        Shaft(parent, cool, new Vector2(87.8f, 21), 4, 16, 12, true);
        Shaft(parent, cool, new Vector2(98, 16), 6, 11, 32, true, 0.55f);
        Shaft(parent, cool, new Vector2(158.5f, 16.5f), 5, 12, 32, true, 0.6f);
        Shaft(parent, cool, new Vector2(180, 23), 4, 18, 10, true);
        // Very faint sunlight outdoors
        Shaft(parent, sun, new Vector2(90, 38), 6, 21, 32, false);
        Shaft(parent, sun, new Vector2(100, 40), 4, 22, 32, false);
        Shaft(parent, sun, new Vector2(44, 40), 6, 21, 32, false);
        Shaft(parent, sun, new Vector2(66, 59), 6, 18, 32, false);
        Shaft(parent, sun, new Vector2(174, 58), 6, 18, 32, false);
        Shaft(parent, sun, new Vector2(18, 58), 6, 19, 32, false);
    }

    static Material ShaftMat(string name, Color color, float strength)
    {
        return Mat(name, "Bamboo/Light Shape", m => { m.SetColor("_Color", color); m.SetFloat("_Shaft", 1); m.SetFloat("_Strength", strength); m.SetFloat("_Levels", 5); });
    }

    // top = middle of the upper end, angle = lean to the right in degrees
    static void Shaft(Transform parent, Material m, Vector2 top, float width, float length, float angle, bool dust, float strength = 1f)
    {
        var rot = Quaternion.Euler(0, 0, angle);
        Vector3 dir = rot * Vector3.down;
        var r = Quad(parent, "shaft", m, (Vector3)top + dir * length * 0.5f, new Vector2(width, length), Background, 66, new Color(Mathf.Repeat(top.x * 0.137f, 1f), 0, 0, strength));
        r.transform.localRotation = rot;
        if (dust) Dust(parent, (Vector3)top + dir * length * 0.55f, new Vector2(width * 0.8f, length * 0.8f), angle);
    }

    static void Dust(Transform parent, Vector3 pos, Vector2 size, float angle)
    {
        var go = new GameObject("dust");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0, 0, angle);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = 9f; main.startSpeed = 0f; main.startSize = 1f / 16f; main.maxParticles = 8; main.prewarm = true;
        main.startColor = new Color(1f, 0.93f, 0.82f, 0.55f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var e = ps.emission; e.rateOverTime = 0.8f;
        var s = ps.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = new Vector3(size.x, size.y, 0.01f);
        var v = ps.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
        v.x = new ParticleSystem.MinMaxCurve(-0.05f, 0.25f); v.y = new ParticleSystem.MinMaxCurve(-0.2f, 0.08f); v.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var f = ps.colorOverLifetime; f.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.3f), new GradientAlphaKey(1, 0.7f), new GradientAlphaKey(0, 1) });
        f.color = g;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = Mat("Dust", "Universal Render Pipeline/2D/Sprite-Unlit-Default", m => m.mainTexture = White().texture);
        r.sortingLayerName = Background; r.sortingOrder = 67;
    }

    static void Glows(Transform lighting)
    {
        var parent = Child(lighting, "Glows");
        Material teal = Mat("GlowLantern", "Bamboo/Light Shape", m => { m.SetColor("_Color", Lantern); m.SetFloat("_Strength", 0.42f); m.SetFloat("_Levels", 7); });
        Material blue = Mat("GlowCrystal", "Bamboo/Light Shape", m => { m.SetColor("_Color", Crystal); m.SetFloat("_Strength", 0.34f); m.SetFloat("_Levels", 6); });
        foreach (var l in lamps)
        {
            float size = l.lantern ? 6f : 4.5f;
            Quad(parent, "glow", l.lantern ? teal : blue, l.pos, new Vector2(size, size), Background, 55, new Color(l.phase, 0, 0, Indoors(l.pos.x, l.pos.y) ? 0.5f : 0.85f));
        }
    }

    static bool Indoors(float x, float y) { return x >= 122 && x < 168 && y >= 20 && y < 50; }   // the pagoda

    static Transform Child(Transform parent, string name) { var t = new GameObject(name).transform; t.SetParent(parent, false); return t; }

    static SpriteRenderer Sheet(Transform parent, string name, Material m, Rect r, string layer, int order, Color color)
    {
        return Quad(parent, name, m, r.center, r.size, layer, order, color);
    }

    static SpriteRenderer Quad(Transform parent, string name, Material m, Vector3 centre, Vector2 size, string layer, int order, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = centre;
        go.transform.localScale = new Vector3(size.x, size.y, 1);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = White(); r.sharedMaterial = m; r.sortingLayerName = layer; r.sortingOrder = order; r.color = color;
        return r;
    }

    // Existing materials keep whatever was tuned in the Inspector
    static Material Mat(string name, string shader, System.Action<Material> setup)
    {
        string path = Root + "/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        var s = Shader.Find(shader);
        if (s == null) throw new FileNotFoundException("Missing shader " + shader);
        m = new Material(s);
        if (setup != null) setup(m);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Sprite White()
    {
        string path = Root + "/Art/white.png";
        if (!File.Exists(path)) Save(path, 4, 4, Fill(16, Color.white), true);
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static Color[] Fill(int n, Color c) { var a = new Color[n]; for (int i = 0; i < n; i++) a[i] = c; return a; }

    static void Save(string path, int w, int h, Color[] pixels, bool sprite)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.SetPixels(pixels);
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path);
        var i = (TextureImporter)AssetImporter.GetAtPath(path);
        i.textureType = sprite ? TextureImporterType.Sprite : TextureImporterType.Default;
        i.mipmapEnabled = false;
        i.textureCompression = TextureImporterCompression.Uncompressed;
        i.wrapMode = TextureWrapMode.Clamp;
        i.filterMode = sprite ? FilterMode.Point : FilterMode.Bilinear;
        i.npotScale = TextureImporterNPOTScale.None;
        i.maxTextureSize = 4096;
        i.alphaIsTransparency = false;
        if (sprite)
        {
            i.spriteImportMode = SpriteImportMode.Single;
            i.spritePixelsPerUnit = 4;
            var s = new TextureImporterSettings(); i.ReadTextureSettings(s); s.spriteMeshType = SpriteMeshType.FullRect; i.SetTextureSettings(s);
        }
        i.SaveAndReimport();
    }

    // ------------------------------------------------------------------ baking

    static void Read(Transform root)
    {
        solid = new bool[W, H]; back = new string[W, H]; lamps = new List<Lamp>();
        var ground = root.Find("Grid/Ground").GetComponent<Tilemap>();
        var walls = root.Find("Grid/DecorBack").GetComponent<Tilemap>();
        for (int x = 0; x < W; x++)
            for (int y = 0; y < H; y++)
            {
                solid[x, y] = ground.HasTile(new Vector3Int(x, y, 0));
                var t = walls.GetTile(new Vector3Int(x, y, 0));
                back[x, y] = t == null ? "" : t.name;
            }
        foreach (Transform p in root.Find("Props"))
        {
            bool lantern = p.name == "prop_lantern";
            if (!lantern && p.name != "prop_crystal") continue;
            lamps.Add(new Lamp { pos = p.localPosition + Vector3.up * (lantern ? LanternHeight : CrystalHeight), color = lantern ? Lantern : Crystal,
                radius = lantern ? LanternRadius : CrystalRadius, lantern = lantern, phase = Mathf.Repeat(p.localPosition.x * 0.173f + p.localPosition.y * 0.311f, 1f) });
        }
    }

    static bool Solid(float x, float y) { int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y); return i < 0 || j < 0 || i >= W || j < H && solid[i, j]; }

    static void BakeMaps()
    {
        BakeAmbient();
        BakeLamps();
    }

    static void BakeAmbient()
    {
        // How far each cell is from open sky, walking around bricks
        var far = new float[W, H];
        var queue = new List<Vector2Int>();
        for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) { bool sky = !solid[x, y] && back[x, y] == ""; far[x, y] = sky ? 0 : 999; if (sky) queue.Add(new Vector2Int(x, y)); }
        for (int n = 0; n < queue.Count; n++)
        {
            var c = queue[n];
            for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++)
                {
                    int x = c.x + dx, y = c.y + dy;
                    if (x < 0 || y < 0 || x >= W || y >= H) continue;
                    float d = far[c.x, c.y] + Mathf.Sqrt(dx * dx + dy * dy) * (solid[x, y] ? 2.5f : 1f);
                    if (d < far[x, y] - 0.01f && d < 30) { far[x, y] = d; queue.Add(new Vector2Int(x, y)); }
                }
        }
        var windows = new List<Vector2>();
        for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) if (back[x, y] == "back_window" && (x == 0 || back[x - 1, y] != "back_window") && back[x, y - 1] != "back_window") windows.Add(new Vector2(x + 2, y + 1.5f));

        int w = W * AmbientRes, h = H * AmbientRes;
        var px = new Color[w * h];
        for (int i = 0; i < w; i++)
            for (int j = 0; j < h; j++)
            {
                float x = (i + .5f) / AmbientRes, y = (j + .5f) / AmbientRes;
                int cx = (int)x, cy = (int)y;
                bool indoors = Indoors(x, y);
                float open = Mathf.Exp(-Bilinear(far, x, y) / 7f);
                Color c = Color.Lerp(indoors ? WoodShade : CaveShade, OutdoorShade, open);
                if (indoors) foreach (var q in windows) { float d = Vector2.Distance(q, new Vector2(x, y)); if (d < 5.5f) { float f = 1 - d / 5.5f; c += WindowLight * f * f; } }
                c += SunLight * Sun(x, y);
                c *= 0.5f; c.a = 1;
                px[j * w + i] = c;
            }
        Save(Root + "/Art/ambient_map.png", w, h, px, false);
    }

    static float Bilinear(float[,] a, float x, float y)
    {
        x -= .5f; y -= .5f;
        int i = Mathf.Clamp(Mathf.FloorToInt(x), 0, W - 2), j = Mathf.Clamp(Mathf.FloorToInt(y), 0, H - 2);
        float u = Mathf.Clamp01(x - i), v = Mathf.Clamp01(y - j);
        return Mathf.Lerp(Mathf.Lerp(a[i, j], a[i + 1, j], u), Mathf.Lerp(a[i, j + 1], a[i + 1, j + 1], u), v);
    }

    // 0..1: how much of the low sun reaches a point. Bricks are lit up to half a unit deep, which gives them a warm edge.
    static float Sun(float x, float y)
    {
        float sum = 0;
        for (int k = -2; k <= 2; k++)
        {
            Vector2 d = Quaternion.Euler(0, 0, k * 2.5f) * ToSun;
            float inside = 0; bool free = !Solid(x, y), blocked = false;
            for (float t = .125f; t < 48; t += .2f)
            {
                float px = x + d.x * t, py = y + d.y * t;
                if (py >= H) break;
                if (Solid(px, py)) { if (free) { blocked = true; break; } inside = t; if (inside > .8f) { blocked = true; break; } }
                else free = true;
            }
            if (!blocked) sum += 1 - inside / .8f;
        }
        return sum / 5;
    }

    static void BakeLamps()
    {
        int w = W * LampRes, h = H * LampRes;
        var px = new Color[w * h];
        var strongest = new float[w * h];
        foreach (var l in lamps)
        {
            int x0 = Mathf.Max(0, (int)((l.pos.x - l.radius) * LampRes)), x1 = Mathf.Min(w, (int)((l.pos.x + l.radius) * LampRes) + 1);
            int y0 = Mathf.Max(0, (int)((l.pos.y - l.radius) * LampRes)), y1 = Mathf.Min(h, (int)((l.pos.y + l.radius) * LampRes) + 1);
            for (int i = x0; i < x1; i++)
                for (int j = y0; j < y1; j++)
                {
                    var p = new Vector2((i + .5f) / LampRes, (j + .5f) / LampRes);
                    float d = Vector2.Distance(p, l.pos);
                    if (d >= l.radius) continue;
                    float f = 1 - d / l.radius; f *= f;
                    float through = 0;
                    for (float t = 0; t < d; t += .15f) { var q = Vector2.Lerp(l.pos, p, t / d); if (Solid(q.x, q.y)) through += .15f; }
                    f *= Mathf.Exp(-through * 1.9f);
                    if (f < .004f) continue;
                    int n = j * w + i;
                    var c = px[n] + l.color * (f * 0.5f);
                    if (f > strongest[n]) { strongest[n] = f; c.a = l.phase; } else c.a = px[n].a;
                    px[n] = c;
                }
        }
        Save(Root + "/Art/lamp_map.png", w, h, px, false);
    }
}
