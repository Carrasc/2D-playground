using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

/// Generates Assets/Game/Level/Level.prefab from LevelLayout.cs.
/// WARNING: "Rebuild Level" replaces the whole prefab, including anything painted or moved by hand.
/// To edit by hand, open Level.prefab, use the Tile Palette, and simply do not run the rebuild afterwards.
public static class LevelBuilder
{
    public const string PrefabPath = Root + "/Level.prefab";
    const string Root = "Assets/Game/Level";
    const string Tiles = "Assets/Game/Art/Tiles/Assets/ground_";
    const string Art = "Assets/Game/Art/";
    const int GroundLayer = 8, OneWayLayer = 11, IgnoreRaycast = 2;

    static Material tileMaterial;

    [MenuItem("Bamboo Leaf/Rebuild Level")]
    public static void RebuildMenu()
    {
        if (!EditorUtility.DisplayDialog("Rebuild Level",
            "This regenerates Level.prefab from LevelLayout.cs and OVERWRITES everything edited by hand in it.", "Overwrite", "Cancel")) return;
        Rebuild();
    }

    public static void Rebuild()
    {
        LevelLayout.Make();
        tileMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/FixGaps.mat");
        EnsureLocalArt();

        var root = new GameObject("Level");
        try
        {
            BuildTilemaps(root.transform);
            BuildProps(root.transform);
            BuildParallax(root.transform);
            BuildGameplay(root.transform);
            LightingBuilder.Build(root.transform);   // light maps, lamp glows, shafts, mist and the lit materials
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally { Object.DestroyImmediate(root); }
        AssetDatabase.SaveAssets();
        Debug.Log("[Level] Rebuilt " + PrefabPath);
        ValidateMenu();
    }

    // ------------------------------------------------------------------ tiles

    static bool Solid(int x, int y)
    {
        return LevelLayout.solid[Mathf.Clamp(x, 0, LevelLayout.Width - 1), Mathf.Clamp(y, 0, LevelLayout.Height - 1)];
    }

    static int Mask(int x, int y)
    {
        return (Solid(x, y + 1) ? 1 : 0) | (Solid(x + 1, y) ? 2 : 0) | (Solid(x, y - 1) ? 4 : 0) | (Solid(x - 1, y) ? 8 : 0);
    }

    static int TileIndex(int x, int y)
    {
        int mask = Mask(x, y), h = LevelLayout.Hash(x, y) % 100;
        if (mask == 15)
        {
            if (!Solid(x + 1, y + 1)) return 16;
            if (!Solid(x - 1, y + 1)) return 17;
            if (!Solid(x + 1, y - 1)) return 18;
            if (!Solid(x - 1, y - 1)) return 19;
            return h < 66 ? 15 : h < 77 ? 20 : h < 88 ? 21 : h < 97 ? 23 : 22;
        }
        if (mask == 14) return h < 34 ? 14 : h < 67 ? 28 : 29;
        if (mask == 7) return h < 65 ? 7 : 30;
        if (mask == 13) return h < 65 ? 13 : 31;
        return mask;
    }

    static TileBase Tile(int index)
    {
        var tile = AssetDatabase.LoadAssetAtPath<TileBase>(Tiles + index.ToString("00") + ".asset");
        if (tile == null) throw new FileNotFoundException("Missing tile " + index);
        return tile;
    }

    static Tilemap NewMap(Transform grid, string name, int layer, string sortingLayer, int order)
    {
        var go = new GameObject(name) { layer = layer };
        go.transform.SetParent(grid, false);
        var map = go.AddComponent<Tilemap>();
        var r = go.AddComponent<TilemapRenderer>();
        r.sortingLayerName = sortingLayer;
        r.sortingOrder = order;
        r.sharedMaterial = tileMaterial;
        return map;
    }

    static void BuildTilemaps(Transform root)
    {
        var grid = new GameObject("Grid").AddComponent<Grid>().transform;
        grid.SetParent(root, false);

        Tilemap ground = NewMap(grid, "Ground", GroundLayer, "Platforms", 0);
        Tilemap oneWay = NewMap(grid, "OneWay", OneWayLayer, "Platforms", -1);
        Tilemap decorBack = NewMap(grid, "DecorBack", 0, "Background", 40);
        NewMap(grid, "DecorFront", 0, "Details and Foreground", 0);   // empty, for painting details by hand
        var backTiles = new Dictionary<LevelLayout.Back, TileBase>();
        foreach (var pair in new Dictionary<LevelLayout.Back, string> { { LevelLayout.Back.Cave, "back_cave" }, { LevelLayout.Back.Niche, "back_niche" },
            { LevelLayout.Back.Wood, "back_wood" }, { LevelLayout.Back.Beam, "back_beam" }, { LevelLayout.Back.Window, "back_window" } })
            backTiles[pair.Key] = AssetDatabase.LoadAssetAtPath<TileBase>(Root + "/Art/" + pair.Value + ".asset");

        for (int x = 0; x < LevelLayout.Width; x++)
            for (int y = 0; y < LevelLayout.Height; y++)
            {
                var cell = new Vector3Int(x, y, 0);
                if (Solid(x, y)) ground.SetTile(cell, Tile(TileIndex(x, y)));
                else if (LevelLayout.oneWay[x, y])
                {
                    bool l = x > 0 && LevelLayout.oneWay[x - 1, y], r = LevelLayout.oneWay[x + 1, y];
                    oneWay.SetTile(cell, Tile(l && r ? 25 : r ? 24 : l ? 26 : 27));
                }
                if (LevelLayout.back[x, y] != LevelLayout.Back.None && (Mask(x, y) != 15 || !Solid(x, y)))
                    decorBack.SetTile(cell, LevelLayout.back[x, y] == LevelLayout.Back.Cave ? CaveTile(OpenSides(x, y)) : backTiles[LevelLayout.back[x, y]]);
            }

        var material = SlickMaterial();
        AddCollider(ground.gameObject, material);
        CompositeCollider2D platform = AddCollider(oneWay.gameObject, material);
        platform.usedByEffector = true;
        var effector = oneWay.gameObject.AddComponent<PlatformEffector2D>();
        effector.useOneWay = true;
        effector.useOneWayGrouping = true;
        effector.surfaceArc = 160f;
        effector.useSideFriction = false;
        effector.useSideBounce = false;
    }

    static CompositeCollider2D AddCollider(GameObject go, PhysicsMaterial2D material)
    {
        var body = go.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Static;
        body.sharedMaterial = material;
        var tiles = go.AddComponent<TilemapCollider2D>();
        var composite = go.AddComponent<CompositeCollider2D>();
        tiles.compositeOperation = Collider2D.CompositeOperation.Merge;
        composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
        composite.generationType = CompositeCollider2D.GenerationType.Synchronous;
        composite.sharedMaterial = material;
        return composite;
    }

    // Sides of a cave wall cell where the wall ends and the sky begins, same bits as the ground mask
    static int OpenSides(int x, int y)
    {
        System.Func<int, int, bool> open = (a, b) => LevelLayout.back[Mathf.Clamp(a, 0, LevelLayout.Width - 1), Mathf.Clamp(b, 0, LevelLayout.Height - 1)] == LevelLayout.Back.None;
        return (open(x, y + 1) ? 1 : 0) | (open(x + 1, y) ? 2 : 0) | (open(x, y - 1) ? 4 : 0) | (open(x - 1, y) ? 8 : 0);
    }

    static TileBase CaveTile(int sides)
    {
        return AssetDatabase.LoadAssetAtPath<TileBase>(Root + "/Art/back_cave" + (sides == 0 ? "" : "_" + sides.ToString("00")) + ".asset");
    }

    static PhysicsMaterial2D SlickMaterial()
    {
        string path = Root + "/LevelSlick.physicsMaterial2D";
        var m = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(path);
        if (m == null)
        {
            m = new PhysicsMaterial2D("LevelSlick") { friction = 0f, bounciness = 0f };
            AssetDatabase.CreateAsset(m, path);
        }
        return m;
    }

    // ------------------------------------------------------------------ props

    static Sprite Sprite(string path)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (s == null) throw new FileNotFoundException("Missing sprite " + path);
        return s;
    }

    static SpriteRenderer NewSprite(Transform parent, string name, Sprite sprite, Vector3 pos, string layer, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite;
        r.sortingLayerName = layer;
        r.sortingOrder = order;
        return r;
    }

    static void BuildProps(Transform root)
    {
        var parent = new GameObject("Props").transform;
        parent.SetParent(root, false);
        foreach (var p in LevelLayout.props)
        {
            bool big = p.name.Contains("tree") || p.name.Contains("torii");
            int order = big ? 50 : 60;
            var pos = new Vector3(p.x, p.y, 0);
            var r = NewSprite(parent, p.name, Sprite(Art + "Props/" + p.name + ".png"), pos,
                p.front ? "Details and Foreground" : "Background", order);
            r.flipX = p.flip;
            if (p.name == "prop_tree_a") Petals(parent, pos + Vector3.up * 4f);
        }
    }

    static void Petals(Transform parent, Vector3 pos)
    {
        var go = new GameObject("petals");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = 7f;
        main.startSpeed = 0f;
        main.startSize = 0.25f;          // 8 pixels, native size
        main.maxParticles = 30;
        main.prewarm = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = ps.emission;
        emission.rateOverTime = 3f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(6f, 2f, 0.01f);
        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.x = new ParticleSystem.MinMaxCurve(-1.4f, -0.3f);
        velocity.y = new ParticleSystem.MinMaxCurve(-0.9f, -0.4f);
        velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.1f), new GradientAlphaKey(1, 0.8f), new GradientAlphaKey(0, 1) });
        fade.color = g;
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.numTilesX = 4;
        sheet.numTilesY = 1;
        sheet.cycleCount = 5;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = PetalMaterial();
        r.sortingLayerName = "Background";
        r.sortingOrder = 70;
    }

    static Material PetalMaterial()
    {
        string path = Root + "/Art/petal.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
            m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "FX/petal.png");
            AssetDatabase.CreateAsset(m, path);
        }
        return m;
    }

    // ------------------------------------------------------------------ parallax

    static void BuildParallax(Transform root)
    {
        var parent = new GameObject("Parallax").transform;
        parent.SetParent(root, false);
        // The view is 16.9 tall. The sky (20 tall) is locked to the camera, placed so that only one sun is ever in view, even at 21:9.
        // The strips are 16 tall and always kept low enough to cover the bottom edge.
        Layer(parent, "bg_0_sky", 0, 1f, 0f, 0f, 15f, "Background");
        Layer(parent, "bg_1_far", 10, 0.9f, -0.9f, -2.6f, 0f, "Background");
        Layer(parent, "bg_2_mid", 20, 0.78f, -1f, -4.6f, 9f, "Background");
        Layer(parent, "bg_3_near", 30, 0.6f, -1.2f, -7.5f, 17f, "Background");
        // Foreground silhouettes only peek over the bottom edge down in the undercroft, never over the play space
        Layer(parent, "fg_0", 50, -0.25f, -5.7f, -53f, 5f, "Details and Foreground");
    }

    static void Layer(Transform parent, string name, int order, float follow, float bottom, float top, float phase, string sorting)
    {
        var sprite = Sprite(Art + "Backgrounds/" + name + ".png");
        var r = NewSprite(parent, name, sprite, Vector3.zero, sorting, order);
        r.drawMode = SpriteDrawMode.Tiled;
        r.size = new Vector2(sprite.rect.width / sprite.pixelsPerUnit * 5f, sprite.rect.height / sprite.pixelsPerUnit);
        var p = r.gameObject.AddComponent<ParallaxLayer>();
        p.follow = follow;
        p.offsetAtBottom = bottom;
        p.offsetAtTop = top;
        p.phase = phase;
        p.Place(new Vector3(LevelLayout.StartX, LevelLayout.StartY + 3f, 0));
    }

    // ------------------------------------------------------------------ gameplay objects

    static void BuildGameplay(Transform root)
    {
        float w = LevelLayout.Width, h = LevelLayout.Height;

        var arena = new GameObject("ArenaInfo").AddComponent<ArenaInfo>();
        arena.transform.SetParent(root, false);
        arena.bounds = new Bounds(new Vector3(w / 2, h / 2, 0), new Vector3(w, h, 10));
        var start = new GameObject("PlayerStart").transform;
        start.SetParent(arena.transform, false);
        start.localPosition = new Vector3(LevelLayout.StartX, LevelLayout.StartY + 0.75f, 0);
        arena.playerStart = start;

        var spawns = new GameObject("SpawnPoints").transform;
        spawns.SetParent(root, false);
        int i = 0;
        foreach (var s in LevelLayout.spawns)
        {
            var p = new GameObject((s.air ? "Air_" : "Ground_") + (i++).ToString("00")).AddComponent<EnemySpawnPoint>();
            p.transform.SetParent(spawns, false);
            p.transform.localPosition = new Vector3(s.x, s.y, 0);
            p.kind = s.air ? SpawnKind.Air : SpawnKind.Ground;
        }

        var cam = new GameObject("CameraBounds") { layer = IgnoreRaycast };
        cam.transform.SetParent(root, false);
        var poly = cam.AddComponent<PolygonCollider2D>();
        poly.isTrigger = true;
        poly.points = new[] { new Vector2(0, 0), new Vector2(w, 0), new Vector2(w, h), new Vector2(0, h) };

        // Invisible lid: walls can be climbed, so the sky has to be closed too
        var lid = new GameObject("SkyLid") { layer = GroundLayer };
        lid.transform.SetParent(root, false);
        var box = lid.AddComponent<BoxCollider2D>();
        box.offset = new Vector2(w / 2, h + 1f);
        box.size = new Vector2(w, 2f);
        box.sharedMaterial = SlickMaterial();
    }

    // ------------------------------------------------------------------ small textures owned by the level

    static void EnsureLocalArt()
    {
        if (!AssetDatabase.IsValidFolder(Root + "/Art")) AssetDatabase.CreateFolder(Root, "Art");
        BackTile("back_cave", CavePixel);
        for (int i = 1; i < 16; i++) { int sides = i; BackTile("back_cave_" + i.ToString("00"), (x, y) => BrokenCavePixel(x, y, sides)); }
        BackTile("back_niche", (x, y) => { Color c = CavePixel(x, y) * 0.86f; c.a = 1f; return c; });
        BackTile("back_wood", (x, y) => WoodPixel(x, y));
        BackTile("back_beam", BeamPixel);
        BackTile("back_window", WindowPixel);
    }

    static void BackTile(string name, System.Func<int, int, Color> pixel)
    {
        string png = Root + "/Art/" + name + ".png", asset = Root + "/Art/" + name + ".asset";
        if (!File.Exists(png)) SavePng(png, 32, pixel);
        if (AssetDatabase.LoadAssetAtPath<Tile>(asset) != null) return;
        var t = ScriptableObject.CreateInstance<Tile>();
        t.sprite = Sprite(png);
        t.colliderType = UnityEngine.Tilemaps.Tile.ColliderType.None;
        AssetDatabase.CreateAsset(t, asset);
    }

    // Muted slate stones of uneven size: quiet enough to stay behind the characters, the lamps bring out the detail
    static readonly int[] CaveRow = { 0, 9, 20, 32 };
    static readonly int[][] CaveSeam = { new[] { 3, 14, 24 }, new[] { 9, 21 }, new[] { 0, 11, 26 } };

    static Color CavePixel(int x, int y)
    {
        int row = y < 9 ? 0 : y < 20 ? 1 : 2, up = y - CaveRow[row], down = CaveRow[row + 1] - 1 - y, left = 99, right = 99;
        foreach (int s in CaveSeam[row]) { left = Mathf.Min(left, (x - s + 32) % 32); right = Mathf.Min(right, (s - x + 31) % 32); }
        bool corner = Mathf.Min(left, right + 1) + Mathf.Min(up, down + 1) < 3;
        if (left == 0 || up == 0 || corner) return new Color32(45, 52, 73, 255);
        if (down == 0 || right == 0 && up > 3) return new Color32(58, 67, 90, 255);
        return LevelLayout.Hash(x / 3, y / 2) % 19 == 0 ? new Color32(48, 55, 78, 255) : new Color32(53, 61, 84, 255);
    }
    // The cave wall with crumbled, softly lit edges on the open sides
    static Color BrokenCavePixel(int x, int y, int sides)
    {
        int margin = 99;
        if ((sides & 1) != 0) margin = Mathf.Min(margin, 31 - y - Crumble(x, 1));
        if ((sides & 2) != 0) margin = Mathf.Min(margin, 31 - x - Crumble(y, 2));
        if ((sides & 4) != 0) margin = Mathf.Min(margin, y - Crumble(x, 3));
        if ((sides & 8) != 0) margin = Mathf.Min(margin, x - Crumble(y, 4));
        if (margin < 0) return Color.clear;
        if (margin < 2) return new Color32(96, 102, 130, 255);
        return margin < 4 ? (Color)new Color32(70, 78, 104, 255) : CavePixel(x, y);
    }

    static int Crumble(int along, int side) { return LevelLayout.Hash(along / 5, side * 31) % 4 * 3; }

    static Color WoodPixel(int x, int y)
    {
        // Greyed plum planks
        if (x % 16 == 0) return new Color32(57, 49, 65, 255);
        return LevelLayout.Hash(x, y / 7) % 11 == 0 ? new Color32(67, 58, 75, 255) : new Color32(72, 63, 80, 255);
    }

    static Color BeamPixel(int x, int y)
    {
        if (y < 4 || y > 29) return WoodPixel(x, y);
        if (y == 29) return new Color32(92, 80, 98, 255);
        if (y == 4) return new Color32(46, 40, 54, 255);
        return (x == 4 || x == 5) && y > 14 && y < 19 ? new Color32(88, 76, 92, 255) : new Color32(61, 53, 69, 255);
    }

    static Color WindowPixel(int x, int y)
    {
        // Lattice window: the sky shows through
        if (x % 16 < 2 || y % 16 < 2) return new Color32(54, 46, 62, 255);
        return new Color(0.46f, 0.39f, 0.43f, 0.68f);   // hazy evening light
    }

    static void SavePng(string path, int size, System.Func<int, int, Color> pixel)
    {
        var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int x = 0; x < size; x++) for (int y = 0; y < size; y++) t.SetPixel(x, y, pixel(x, y));
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 32;
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        var s = new TextureImporterSettings();
        importer.ReadTextureSettings(s);
        s.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(s);
        importer.SaveAndReimport();
    }

    // ------------------------------------------------------------------ validation (reads the prefab, so it also checks hand edits)

    [MenuItem("Bamboo Leaf/Validate Level")]
    public static void ValidateMenu()
    {
        var problems = Validate(out string summary);
        if (problems.Count == 0) Debug.Log("[Level] VALID. " + summary);
        else Debug.LogWarning("[Level] " + problems.Count + " problems. " + summary + "\n" + string.Join("\n", problems));
    }

    public static List<string> Validate(out string summary)
    {
        var bad = new List<string>();
        var level = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        var ground = level.transform.Find("Grid/Ground").GetComponent<Tilemap>();
        var oneWay = level.transform.Find("Grid/OneWay").GetComponent<Tilemap>();
        int w = LevelLayout.Width, h = LevelLayout.Height;
        System.Func<int, int, bool> solid = (x, y) => ground.HasTile(new Vector3Int(Mathf.Clamp(x, 0, w - 1), Mathf.Clamp(y, 0, h - 1), 0));
        System.Func<int, int, bool> platform = (x, y) => oneWay.HasTile(new Vector3Int(x, y, 0));

        if (ground.gameObject.layer != GroundLayer) bad.Add("Ground is on the wrong layer");
        if (oneWay.gameObject.layer != OneWayLayer) bad.Add("OneWay is on the wrong layer");
        for (int y = 0; y < h; y++)
            for (int i = 0; i < 3; i++)
                if (!solid(i, y) || !solid(w - 1 - i, y)) { bad.Add("Open side border at height " + y); break; }
        for (int x = 0; x < w; x++) if (!solid(x, 0) || !solid(x, 1)) bad.Add("Open floor at x " + x);

        int cells = 0;
        for (int x = 0; x < w; x++)
            for (int y = 0; y < h; y++)
            {
                if (!solid(x, y)) continue;
                cells++;
                bool n = solid(x, y + 1), e = solid(x + 1, y), s = solid(x, y - 1), o = solid(x - 1, y);
                int corners = 0;
                if (n && e && !solid(x + 1, y + 1)) corners++;
                if (n && o && !solid(x - 1, y + 1)) corners++;
                if (s && e && !solid(x + 1, y - 1)) corners++;
                if (s && o && !solid(x - 1, y - 1)) corners++;
                if (!n && !s || !e && !o) bad.Add("Solid thinner than 2 at " + x + "," + y);
                else if (corners > (n && e && s && o ? 1 : 0)) bad.Add("Corner shape without a tile at " + x + "," + y);
            }

        // Standing places: a surface with 2 free cells above it
        var stand = new List<Vector2>();
        for (int x = 3; x < w - 3; x++)
            for (int y = 1; y < h - 2; y++)
                if ((solid(x, y - 1) || platform(x, y - 1)) && !solid(x, y) && !solid(x, y + 1)) stand.Add(new Vector2(x + .5f, y));

        var points = level.GetComponentsInChildren<EnemySpawnPoint>(true);
        int air = 0;
        foreach (var p in points)
        {
            Vector2 q = p.transform.position;
            if (p.kind == SpawnKind.Air)
            {
                air++;
                for (int dx = -2; dx < 2; dx++) for (int dy = -2; dy < 2; dy++)
                        if (solid(Mathf.FloorToInt(q.x) + dx, Mathf.FloorToInt(q.y) + dy)) { bad.Add(p.name + " is too close to a wall"); dx = 2; break; }
                continue;
            }
            int y = Mathf.RoundToInt(q.y);
            for (int dx = -1; dx <= 0; dx++)
            {
                int x = Mathf.RoundToInt(q.x) + dx;
                if (!solid(x, y - 1)) bad.Add(p.name + " has no floor at " + x + "," + y);
                for (int k = 0; k < 3; k++) if (solid(x, y + k)) bad.Add(p.name + " has no headroom at " + x + "," + (y + k));
            }
        }
        int fewest = int.MaxValue; Vector2 worst = Vector2.zero;
        foreach (var s in stand)
        {
            int c = 0;
            foreach (var p in points) { float d = Vector2.Distance(s, p.transform.position); if (d >= 8 && d <= 24) c++; }
            if (c < fewest) { fewest = c; worst = s; }
        }
        if (fewest < 3) bad.Add("Some places have only " + fewest + " spawn points 8-24 units away, e.g. " + worst);
        summary = cells + " solid tiles, " + (points.Length - air) + " ground + " + air + " air spawn points, at least " + fewest + " of them 8-24 units from any standing place";
        return bad;
    }
}
