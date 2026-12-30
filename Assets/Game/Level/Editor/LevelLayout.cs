using System.Collections.Generic;
using UnityEngine;

/// The readable description of the whole map. Everything is in tiles (1 tile = 1 unit) and
/// cell (0,0) is the bottom-left corner of the world. Change numbers here, then run
/// "Bamboo Leaf/Rebuild Level". WARNING: a rebuild overwrites anything painted by hand in Level.prefab.
///
/// Rules that keep the art and the movement working:
///  - solid parts are at least 3 wide and 2 tall (the tileset has no shapes for thinner ones);
///  - the player jumps 3.8 up, so steps and platforms are at most 3 apart vertically;
///  - wall-jump shafts are 6-7 wide and their walls start at most 4 above the floor below;
///  - gaps meant to be dashed (7 units) or jumped are at most 6 wide;
///  - passages are at least 4 tall.
public static class LevelLayout
{
    public const int Width = 200, Height = 60;
    public const float StartX = 100, StartY = 21;

    public enum Back { None, Cave, Niche, Wood, Beam, Window }
    public struct Prop { public string name; public float x, y; public bool flip, front; }
    public struct Spawn { public float x, y; public bool air; }

    public static bool[,] solid;
    public static bool[,] oneWay;
    public static Back[,] back;
    public static List<Prop> props;
    public static List<Spawn> spawns;

    // Solid / carve: x0,y0 (inclusive) to x1,y1 (exclusive)
    static void S(int x0, int y0, int x1, int y1) { Set(x0, y0, x1, y1, true); }
    static void C(int x0, int y0, int x1, int y1) { Set(x0, y0, x1, y1, false); }
    static void Set(int x0, int y0, int x1, int y1, bool v)
    {
        for (int x = x0; x < x1; x++) for (int y = y0; y < y1; y++) solid[x, y] = v;
    }
    // One-way platform from x0 to x1 whose walking surface is at height "top"
    static void P(int x0, int x1, int top) { for (int x = x0; x < x1; x++) oneWay[x, top - 1] = true; }
    static void B(Back b, int x0, int y0, int x1, int y1)
    {
        for (int x = x0; x < x1; x++) for (int y = y0; y < y1; y++) back[x, y] = b;
    }
    static void D(string name, float x, float y, bool flip = false, bool front = false)
    {
        props.Add(new Prop { name = "prop_" + name, x = x, y = y, flip = flip, front = front });
    }
    static void Ground(float y, params float[] xs) { foreach (float x in xs) spawns.Add(new Spawn { x = x, y = y }); }
    static void Air(float x, float y) { spawns.Add(new Spawn { x = x, y = y, air = true }); }

    public static void Make()
    {
        solid = new bool[Width, Height];
        oneWay = new bool[Width, Height];
        back = new Back[Width, Height];
        props = new List<Prop>();
        spawns = new List<Spawn>();

        // ---- Earth and closed borders ----
        S(0, 0, 200, 20);
        S(0, 0, 4, 60);
        S(196, 0, 200, 60);

        // ---- 1. UNDERCROFT (floor 4-8) : one long cave made of rooms, 5 ways up ----
        C(4, 5, 40, 15);                       // west grotto
        S(24, 5, 34, 7);
        C(14, 15, 20, 20);                     // hole up to the cherry tower
        P(16, 20, 8); P(14, 17, 11); P(17, 20, 14); P(14, 17, 17);

        C(40, 4, 74, 20);                      // chasm under the bridge
        S(50, 4, 58, 6); S(66, 4, 69, 6); S(69, 4, 74, 8);
        C(74, 8, 78, 12);
        C(78, 5, 124, 15);                     // main hall
        S(78, 5, 82, 6); S(96, 5, 106, 7);
        S(109, 12, 113, 15);
        C(86, 15, 91, 20);                     // well up to the courtyard, closed by a one-way lid
        P(84, 87, 8); P(88, 91, 11); P(86, 89, 14); P(88, 91, 17); P(86, 91, 20);
        P(107, 112, 8); P(115, 120, 9);
        C(124, 6, 130, 11);
        C(130, 6, 172, 16);                    // pagoda cellar
        S(138, 6, 146, 8);
        C(172, 6, 176, 11);
        C(176, 5, 196, 12);                    // east deep
        S(188, 5, 193, 7);
        P(178, 181, 8); P(181, 184, 11);

        // ---- 2. BROKEN BRIDGE (x 34-81, floor 22) : gaps of 6, nothing but the cave below ----
        S(31, 20, 34, 21); S(34, 20, 40, 22);
        S(46, 20, 54, 22); S(48, 16, 52, 20);
        S(60, 11, 68, 22);                     // big pier; the gap 68-74 is a wall-jump shaft
        S(74, 20, 78, 22); S(78, 20, 81, 21);
        P(43, 46, 7); P(40, 43, 10); P(43, 46, 13); P(40, 43, 16); P(43, 46, 19);

        // ---- 3. SHRINE COURTYARD (x 81-118, floor 20) : start, wide open fight ----
        S(94, 20, 106, 21);
        S(114, 20, 118, 21);
        P(88, 92, 23); P(83, 87, 26); P(88, 92, 29); P(97, 102, 29);

        // ---- 4. CHERRY TOWER (x 4-34) : one-way platforms from the ground to the roofs ----
        P(8, 13, 23); P(14, 19, 26); P(17, 22, 29);
        S(4, 30, 14, 32); S(24, 30, 38, 32);
        P(16, 21, 35); P(11, 16, 38); P(15, 21, 41);
        S(4, 42, 12, 44);

        // ---- second storey, floor 32 : from the tower to the pagoda ----
        S(30, 32, 38, 33); S(44, 30, 54, 32); S(58, 30, 72, 33);
        P(56, 60, 25); P(54, 58, 28); P(54, 58, 31);
        S(76, 30, 86, 32);
        S(106, 30, 116, 32);

        // ---- 5. PAGODA (x 122-168, floors 22 / 32 / 42, roof 50-54) ----
        S(118, 20, 178, 22);
        C(150, 16, 156, 22);                   // stairs to the cellar
        P(148, 151, 9); P(153, 156, 12); P(150, 153, 15); P(153, 156, 18); P(150, 153, 20);
        S(122, 26, 125, 32); S(122, 36, 125, 42); S(122, 46, 125, 50);
        S(165, 26, 168, 32); S(165, 36, 168, 42); S(165, 46, 168, 50);
        S(122, 30, 168, 32); S(122, 40, 168, 42);
        S(119, 48, 171, 50); S(136, 50, 158, 52); S(142, 52, 152, 54);
        C(125, 30, 131, 32); S(131, 26, 134, 32);             // inner wall-jump shaft
        C(146, 30, 151, 32);                                  // hatch
        P(142, 145, 24); P(145, 148, 27); P(148, 151, 29); P(146, 151, 32);
        C(155, 40, 161, 42); P(151, 154, 35); P(157, 160, 38); P(155, 158, 41);
        C(127, 48, 133, 50); P(126, 129, 45); P(130, 133, 48);

        // wall-jump shaft x 116-122 between courtyard and pagoda, from the ground to the roofs
        S(113, 25, 116, 32); S(113, 36, 116, 42); P(117, 120, 34);

        // ---- 6. ROOFTOP RUN (floor 42-45) ----
        S(22, 42, 40, 44); S(27, 44, 36, 45);
        S(45, 43, 62, 45); S(50, 45, 58, 46); S(59, 36, 62, 45);
        S(68, 41, 88, 43); S(68, 36, 71, 43); S(72, 43, 80, 45);   // shaft x 62-68
        P(88, 92, 35); P(91, 95, 38); P(88, 91, 41);
        P(91, 95, 44); P(97, 101, 44);
        S(103, 40, 116, 42);

        // ---- 7. EAST BELL TOWER (x 168-196) ----
        S(184, 20, 196, 22); C(178, 12, 184, 22);             // deep shaft down to the cave
        S(168, 30, 176, 32); S(168, 40, 174, 42);
        P(172, 176, 25); P(176, 179, 28); P(177, 180, 31);
        S(181, 30, 189, 32); S(186, 26, 189, 32); S(186, 36, 189, 44); S(180, 42, 189, 44); S(194, 22, 196, 60);   // shaft x 189-194
        P(174, 178, 47);

        // ---- Back walls (purely visual) ----
        B(Back.Cave, 2, 2, 198, 20);
        for (int x = 40; x < 74; x++)                          // the chasm is open: broken walls crumble down to a few ruins
        {
            int edge = Mathf.Min(x - 40, 73 - x) / 2;
            int top = Mathf.Max(5 + Hash(x / 2, 7) % 3, 17 - edge * 3 + Hash(x / 2, 3) % 3);
            B(Back.None, x, Mathf.Min(top, 20), x + 1, 20);
        }
        Breach(101, 11, 7, 4); Breach(27, 11, 5, 3); Breach(161, 12, 6, 3); Breach(186, 9, 5, 2);
        foreach (int x in new[] { 6, 36, 79, 90, 112, 119, 131, 144, 169, 192 })      // dark alcoves
            { B(Back.Niche, x, 5, x + 3, 11); B(Back.Niche, x + 1, 11, x + 2, 12); }
        B(Back.Wood, 122, 20, 168, 50);
        foreach (int y in new[] { 26, 36, 46 }) B(Back.Beam, 122, y, 168, y + 1);
        foreach (int x in new[] { 127, 136, 153, 159 }) for (int y = 23; y < 44; y += 10) B(Back.Window, x, y, x + 4, y + 3);

        Dress();
        Spawns();
    }

    // Ragged hole in the back wall that shows the sky
    static void Breach(int cx, int cy, int rx, int ry)
    {
        for (int x = cx - rx; x <= cx + rx; x++)
            for (int y = cy - ry; y <= cy + ry; y++)
            {
                float dx = (x - cx) / (rx + .5f), dy = (y - cy) / (ry + .5f);
                if (dx * dx + dy * dy < 0.8f + Hash(x, y) % 30 * 0.01f) back[x, y] = Back.None;
            }
    }

    static void Dress()
    {
        // Courtyard
        D("torii", 100, 21); D("lantern", 95, 21); D("lantern", 105, 21, true);
        D("tree_b", 84, 20); D("tree_a", 110, 20, true); D("rock", 91, 20);
        // Tower and its foot
        D("tree_a", 25, 20); D("tree_b", 8, 20, true); D("tree_b", 8, 32); D("tree_a", 34, 33, true);
        D("lantern", 26, 32); D("tree_b", 7, 44); D("bush", 12, 20); D("bush", 28, 32);
        // Bridge
        D("lantern", 35, 22); D("lantern", 53, 22, true); D("lantern", 61, 22); D("torii", 64, 22); D("lantern", 77, 22, true);
        // Second storey
        D("tree_b", 48, 32); D("torii", 65, 33); D("bush", 70, 33); D("tree_b", 80, 32, true); D("lantern", 85, 32, true);
        D("lantern", 107, 32); D("bush", 110, 32);
        // Pagoda
        D("lantern", 136, 22); D("lantern", 162, 22, true); D("lantern", 138, 32); D("lantern", 160, 32, true);
        D("lantern", 137, 42); D("lantern", 163, 42, true); D("crystal", 147, 42);
        D("banner", 139, 30); D("banner", 142, 30); D("banner", 155, 30); D("banner", 158, 30);
        D("banner", 135, 40); D("banner", 143, 40); D("banner", 150, 40);
        D("banner", 137, 48); D("banner", 146, 48); D("banner", 155, 48);
        D("torii", 147, 54); D("tree_b", 162, 50); D("lantern", 122, 50); D("lantern", 169, 50, true);
        // Roofs
        D("tree_a", 32, 45); D("lantern", 39, 44, true); D("lantern", 46, 45); D("tree_b", 54, 46, true);
        D("torii", 76, 45); D("lantern", 86, 43, true); D("tree_b", 109, 42); D("lantern", 104, 42);
        // Bell tower
        D("tree_b", 171, 22, true); D("tree_a", 191, 22); D("torii", 184, 44); D("lantern", 182, 32); D("lantern", 169.5f, 32);
        // Undercroft
        D("crystal", 6, 5); D("crystal", 30, 7); D("rock", 11, 5); D("crystal", 54, 6); D("rock", 63, 4);
        D("crystal", 80, 6); D("torii", 101, 7); D("crystal", 98, 7); D("crystal", 104, 7, true);
        D("rock", 92, 5); D("crystal", 121, 5); D("crystal", 133, 6); D("rock", 142, 8); D("crystal", 160, 6); D("rock", 167, 6);
        D("crystal", 190.5f, 7); D("crystal", 195, 5, true);
        D("vines", 9, 15); D("vines", 23, 15); D("chain", 28, 15); D("vines", 37, 15);
        D("chain", 47, 20); D("chain", 53, 20); D("vines", 64, 11); D("vines", 82, 15); D("chain", 94, 15); D("vines", 106, 15);
        D("chain", 118, 15); D("chain", 135, 16); D("vines", 146, 16); D("chain", 164, 16); D("vines", 192, 12); D("vines", 187, 12);
        D("vines", 7, 30); D("vines", 34, 30); D("chain", 46, 30); D("vines", 52, 30); D("chain", 70, 30); D("vines", 78, 30);
        D("vines", 27, 42); D("vines", 37, 42); D("chain", 49, 43); D("vines", 84, 41); D("vines", 106, 40); D("banner", 109, 30);
        D("chain", 172, 40); D("vines", 173, 30); D("chain", 183, 42);

        // Grass and flowers on open-air floors (small, may be in front of characters)
        for (int x = 5; x < 195; x++)
            for (int y = 19; y < Height - 1; y++)
            {
                if (!solid[x, y] || solid[x, y + 1] || !solid[x - 1, y] || !solid[x + 1, y] || solid[x - 1, y + 1] || solid[x + 1, y + 1]) continue;
                if (back[x, y + 1] == Back.Wood) continue;
                int h = Hash(x, y);
                if (h % 100 < 34) D("grass", x + .5f, y + 1, h % 2 == 0, true);
                else if (h % 100 < 41) D("flower", x + .5f, y + 1, h % 2 == 0);
            }
    }

    static void Spawns()
    {
        Ground(5, 9, 38, 92, 118); Ground(7, 26); Ground(5, 21); Ground(6, 53, 134, 163); Ground(8, 71);
        Ground(20, 7, 26, 83, 112); Ground(22, 37, 50, 64, 138, 160, 174, 192);
        Ground(33, 34, 65); Ground(32, 8, 27, 48, 81, 109, 139, 158, 172, 184);
        Ground(44, 7, 24, 184); Ground(45, 32); Ground(46, 54); Ground(43, 84); Ground(42, 108, 137, 151, 163);
        Ground(50, 125, 162); Ground(5, 180); Ground(5, 186); Ground(6, 153);
        Air(20, 11); Air(63, 7); Air(101, 12); Air(150, 12); Air(28, 26); Air(50, 27); Air(76, 26); Air(100, 26);
        Air(145, 27); Air(174, 37); Air(13, 48); Air(41, 38); Air(66, 48); Air(96, 40); Air(116, 47); Air(147, 37); Air(180, 50); Air(180, 14); Air(174, 9);
        Air(191.5f, 32); Air(130, 54);
    }

    public static int Hash(int x, int y)
    {
        unchecked { uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ (h >> 13)) * 1274126177u; return (int)((h ^ (h >> 16)) & 0x7fffffff); }
    }
}
