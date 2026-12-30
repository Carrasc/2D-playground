using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

/// What a kind of body can do. Enemies with the same body share one set of routes.
public class NavBody
{
    public string name;
    public float width, height;
    public float jumpHeight = 4.8f;     // Highest point of a jump above the take-off
    public float jumpSpeed = 13f;       // Fastest horizontal speed in the air
    public float runSpeed = 7.5f;       // Only used to compare walking with jumping
    public bool wallJump;               // Can kick off walls

    // The routes: places to be (nodes) and ways between them (links)
    public readonly List<NavNode> nodes = new List<NavNode>();
    public readonly List<NavLink> links = new List<NavLink>();
    public List<int>[] columns;         // Nodes of every tile column
    public bool ready;

    // Working memory of the search
    public float[] cost;
    public int[] cameFrom, cameBy, stamp;
    public int search;
}

public struct NavNode
{
    public Vector2 position;            // Where the feet are
    public int surface;                 // Nodes with the same number are connected by walking
    public int wall;                    // -1 or 1: hangs on a wall on that side. 0: stands on a floor
    public bool dropThrough;            // Stands on a one-way platform only
    public int firstLink, linkCount;
}

public enum NavMove { Walk, Jump, Drop }

public struct NavLink
{
    public int to;
    public NavMove move;
    public float cost;                  // Seconds
    public float apex;                  // Top of the jump above the take-off
}

/// Reads the walls and platforms of the level when the scene starts and works out every way to get around:
/// walking, stepping up, jumping gaps, dropping down and kicking off walls. It only looks at colliders,
/// so it also works for a map that was changed by hand.
public class NavMap : MonoBehaviour
{
    public static NavMap Instance { get; private set; }

    public static readonly NavBody Agile = new NavBody { name = "Agile", width = 0.8f, height = 1.5f, wallJump = true };
    public static readonly NavBody Cat = new NavBody { name = "Cat", width = 1.6f, height = 1.1f, wallJump = true, runSpeed = 8f };
    public static readonly NavBody Heavy = new NavBody { name = "Heavy", width = 1.2f, height = 2.2f, runSpeed = 4f, jumpSpeed = 11f };
    public static readonly NavBody Giant = new NavBody { name = "Giant", width = 1.7f, height = 3.2f, runSpeed = 5f };
    public static readonly NavBody[] Bodies = { Agile, Cat, Heavy, Giant };

    public const float Gravity = 58.86f;        // Walking enemies fall with gravity scale 6

    [SerializeField] private float millisecondsPerFrame = 4f;   // Time spent per frame while preparing the routes

    private const int SolidMask = 1 << 8, OneWayMask = 1 << 11;
    private const byte Solid = 1, OneWay = 2;
    private const int Reach = 7, DropReach = 16;    // Tiles sideways and down that a jump may cover

    private int width, height;
    private Vector2 origin;
    private byte[] cells;
    private int lastSearchStep = -1;

    private void Awake() { Instance = this; }
    private void OnDestroy() { if (Instance == this) Instance = null; }
    private void Start() { StartCoroutine(Build()); }

    // ---- Reading the level ----

    private byte Cell(int x, int y) { return x < 0 || y < 0 || x >= width || y >= height ? Solid : cells[y * width + x]; }

    private byte Below(float worldX, int y) { return Cell(Mathf.FloorToInt(worldX - origin.x), y - 1); }

    private bool HeadInPlatform(NavBody body, Vector2 feet)
    {
        float half = body.width / 2f + 0.15f;
        int top = Mathf.FloorToInt(feet.y + body.height + 0.1f - origin.y);
        for (int y = Mathf.FloorToInt(feet.y + 0.5f - origin.y); y <= top; y++)
            for (int x = Mathf.FloorToInt(feet.x - half - origin.x); x <= Mathf.FloorToInt(feet.x + half - origin.x); x++)
                if (Cell(x, y) == OneWay)
                    return true;
        return false;
    }

    private IEnumerator Build()
    {
        foreach (NavBody body in Bodies)
            body.ready = false;
        yield return new WaitForFixedUpdate();      // Colliders are in place now

        Bounds bounds = ArenaInfo.Instance != null ? ArenaInfo.Instance.bounds : new Bounds(transform.position, new Vector3(200f, 80f));
        // Use the tile grid of the level, wherever it is
        Grid grid = FindAnyObjectByType<Grid>();
        Vector2 offset = grid != null ? (Vector2)grid.transform.position : Vector2.zero;
        origin = new Vector2(Mathf.Floor(bounds.min.x - offset.x) + offset.x, Mathf.Floor(bounds.min.y - offset.y) + offset.y);
        width = Mathf.CeilToInt(bounds.max.x - origin.x);
        height = Mathf.CeilToInt(bounds.max.y - origin.y);
        cells = new byte[width * height];

        Stopwatch watch = Stopwatch.StartNew();
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                Vector2 center = origin + new Vector2(x + 0.5f, y + 0.5f);
                if (Physics2D.OverlapBox(center, new Vector2(0.5f, 0.7f), 0f, SolidMask))
                    cells[y * width + x] = Solid;
                else if (Physics2D.OverlapBox(center, new Vector2(0.5f, 0.9f), 0f, OneWayMask))
                    cells[y * width + x] = OneWay;
            }
            if (watch.ElapsedMilliseconds >= millisecondsPerFrame)
            {
                yield return null;
                watch.Restart();
            }
        }

        foreach (NavBody body in Bodies)
        {
            FindNodes(body);
            yield return null;
            watch.Restart();
            for (int i = 0; i < body.nodes.Count; i++)
            {
                FindLinks(body, i);
                if (watch.Elapsed.TotalMilliseconds < millisecondsPerFrame)
                    continue;
                yield return null;
                watch.Restart();
            }
            body.cost = new float[body.nodes.Count];
            body.cameFrom = new int[body.nodes.Count];
            body.cameBy = new int[body.nodes.Count];
            body.stamp = new int[body.nodes.Count];
            body.search = 0;
            body.ready = true;
        }
    }

    /// Whether a box (in world space) touches no solid tile
    public bool IsFree(float minX, float minY, float maxX, float maxY)
    {
        int x1 = Mathf.FloorToInt(maxX - origin.x), y1 = Mathf.FloorToInt(maxY - origin.y);
        for (int y = Mathf.FloorToInt(minY - origin.y); y <= y1; y++)
            for (int x = Mathf.FloorToInt(minX - origin.x); x <= x1; x++)
                if (Cell(x, y) == Solid)
                    return false;
        return true;
    }

    private bool Fits(NavBody body, Vector2 feet, float margin)
    {
        float half = body.width / 2f + margin;
        return IsFree(feet.x - half, feet.y + 0.06f, feet.x + half, feet.y + body.height);
    }

    // Every place where this body can stand, and for climbers every place where it can hang on a wall
    private void FindNodes(NavBody body)
    {
        body.nodes.Clear();
        body.links.Clear();
        body.columns = new List<int>[width];
        for (int x = 0; x < width; x++)
            body.columns[x] = new List<int>();

        int surface = 0;
        for (int y = 0; y < height; y++)
        {
            int previous = -1;      // Node directly to the left on the same floor
            for (int x = 0; x < width; x++)
            {
                byte below = Cell(x, y - 1);
                if (y == 0 || Cell(x, y) == Solid || below == 0)
                {
                    previous = -1;
                    continue;
                }

                // Exact height of the floor (also right for tiles that are not full)
                Vector2 feet = origin + new Vector2(x + 0.5f, y);
                RaycastHit2D floor = Physics2D.Raycast(feet + Vector2.up * 0.4f, Vector2.down, 1.2f, below == Solid ? SolidMask : OneWayMask);
                if (floor && floor.distance > 0f)
                    feet.y = floor.point.y;
                // All one-way platforms are one collider: while the head is inside one of them, none of them carries the body
                if (below == OneWay && HeadInPlatform(body, feet) || !Fits(body, feet, -0.04f))
                {
                    previous = -1;
                    continue;
                }

                bool connected = previous >= 0 && Mathf.Abs(body.nodes[previous].position.y - feet.y) < 0.3f;
                if (!connected)
                    surface++;
                previous = AddNode(body, x, new NavNode { position = feet, surface = surface, dropThrough = below == OneWay });
            }
        }

        if (!body.wallJump)
            return;
        for (int x = 1; x < width - 1; x++)
            for (int side = -1; side <= 1; side += 2)
                for (int y = 1; y < height - 2; y++)
                {
                    // A wall that is at least three tiles tall, and air next to it
                    if (Cell(x, y) == Solid || Cell(x, y - 1) != 0 || Cell(x + side, y - 1) != Solid || Cell(x + side, y) != Solid || Cell(x + side, y + 1) != Solid)
                        continue;
                    float wall = origin.x + x + (side > 0 ? 1f : 0f);
                    Vector2 feet = new Vector2(wall - side * (body.width / 2f + 0.02f), origin.y + y);
                    if (Fits(body, feet, -0.05f))
                        AddNode(body, x, new NavNode { position = feet, surface = ++surface, wall = side });
                }
    }

    private static int AddNode(NavBody body, int column, NavNode node)
    {
        body.nodes.Add(node);
        body.columns[column].Add(body.nodes.Count - 1);
        return body.nodes.Count - 1;
    }

    // ---- Ways between places ----

    private readonly Dictionary<int, NavLink> best = new Dictionary<int, NavLink>();

    private void FindLinks(NavBody body, int index)
    {
        NavNode from = body.nodes[index];
        from.firstLink = body.links.Count;
        int column = Mathf.FloorToInt(from.position.x - origin.x);
        best.Clear();

        for (int x = Mathf.Max(0, column - Reach); x <= Mathf.Min(width - 1, column + Reach); x++)
            foreach (int to in body.columns[x])
            {
                NavNode target = body.nodes[to];
                Vector2 way = target.position - from.position;
                if (to == index || way.y > body.jumpHeight || way.y < -DropReach)
                    continue;

                if (target.surface == from.surface)
                {
                    if (Mathf.Abs(way.x) < 1.2f)
                        body.links.Add(new NavLink { to = to, move = NavMove.Walk, cost = Mathf.Abs(way.x) / body.runSpeed });
                    continue;
                }
                if (from.wall != 0 && way.x * from.wall > -0.5f)
                    continue;       // From a wall only away from it
                if (target.wall != 0 && (way.y < -1f || way.x * target.wall < 0.5f))
                    continue;       // Walls are for going up, and are reached from the other side
                TryJumps(body, from, target, to, way);
            }

        if (from.dropThrough)
            AddDrop(body, from, column);

        foreach (NavLink link in best.Values)
            body.links.Add(link);
        from.linkCount = body.links.Count - from.firstLink;
        body.nodes[index] = from;
    }

    // Keeps the fastest jump to every other surface
    private void TryJumps(NavBody body, NavNode from, NavNode target, int to, Vector2 way)
    {
        for (int i = 0; i < 3; i++)
        {
            float apex = Mathf.Max(0f, way.y) + (i == 0 ? 0.45f : i == 1 ? 1.2f : 2.6f);
            if (apex > body.jumpHeight)
                return;
            float time = JumpTime(apex, way.y);
            float price = time + 0.06f + (target.wall != 0 ? 0.12f : 0f);
            if (Mathf.Abs(way.x) / time > body.jumpSpeed)
                continue;
            if (best.TryGetValue(target.surface, out NavLink known) && known.cost <= price)
                return;
            if (!ArcIsFree(body, from.position, target.position, apex))
                continue;
            best[target.surface] = new NavLink { to = to, move = NavMove.Jump, cost = price, apex = apex };
            return;
        }
    }

    private void AddDrop(NavBody body, NavNode from, int column)
    {
        // The first floor straight below
        int below = -1;
        foreach (int i in body.columns[column])
            if (body.nodes[i].wall == 0 && body.nodes[i].position.y < from.position.y - 0.5f
                && (below < 0 || body.nodes[i].position.y > body.nodes[below].position.y))
                below = i;
        if (below < 0)
            return;
        float half = body.width / 2f;
        float depth = from.position.y - body.nodes[below].position.y;
        if (IsFree(from.position.x - half, from.position.y - depth + 0.1f, from.position.x + half, from.position.y))
            body.links.Add(new NavLink { to = below, move = NavMove.Drop, cost = 0.12f + Mathf.Sqrt(2f * depth / Gravity) });
    }

    public static float JumpTime(float apex, float climb)
    {
        return Mathf.Sqrt(2f * apex / Gravity) + Mathf.Sqrt(2f * Mathf.Max(0f, apex - climb) / Gravity);
    }

    /// Start velocity of a jump that ends on the target
    public static Vector2 JumpVelocity(Vector2 from, Vector2 to, float apex, out float time)
    {
        apex = Mathf.Max(apex, to.y - from.y + 0.25f, 0.05f);
        time = JumpTime(apex, to.y - from.y);
        // The last part makes up for physics moving in steps
        return new Vector2((to.x - from.x) / time, Mathf.Sqrt(2f * apex * Gravity) + 0.5f * Gravity * Time.fixedDeltaTime);
    }

    /// Whether the body can fly this arc without touching a wall or landing on something else on the way
    public bool ArcIsFree(NavBody body, Vector2 from, Vector2 to, float apex)
    {
        apex = Mathf.Max(apex, to.y - from.y + 0.25f, 0.05f);
        float time = JumpTime(apex, to.y - from.y);
        float up = Mathf.Sqrt(2f * apex * Gravity);
        int steps = Mathf.CeilToInt(time / 0.03f);
        float half = body.width / 2f;
        float lastY = from.y;
        bool ontoPlatform = Below(to.x, Mathf.RoundToInt(to.y - origin.y)) == OneWay;
        for (int i = 1; i < steps; i++)
        {
            float t = time * i / steps;
            Vector2 feet = new Vector2(Mathf.Lerp(from.x, to.x, (float)i / steps), from.y + up * t - 0.5f * Gravity * t * t);
            // Less margin next to the start and the end, which may be close to a wall
            float side = half + (i < 3 || i > steps - 3 ? -0.05f : 0.06f);
            if (!IsFree(feet.x - side, feet.y + 0.02f, feet.x + side, feet.y + body.height + 0.03f))
                return false;
            if (ontoPlatform && i > steps - 4 && HeadInPlatform(body, feet))
                return false;

            // Coming down, a one-way platform would catch the body
            int row = Mathf.CeilToInt(lastY - origin.y) - 1;
            if (feet.y < lastY && row >= 0 && feet.y - origin.y < row + 1 && Mathf.Abs(origin.y + row + 1 - to.y) > 0.4f)
                for (float x = feet.x - half; x <= feet.x + half + 0.01f; x += half)
                    if (Cell(Mathf.FloorToInt(x - origin.x), row) == OneWay)
                        return false;
            lastY = feet.y;
        }
        return true;
    }

    // ---- Questions ----

    /// The place to stand closest to a point: straight below it, else a little to the side. -1 when there is none.
    public int NodeAt(NavBody body, Vector2 point, float maxDrop = 60f)
    {
        if (!body.ready)
            return -1;
        int column = Mathf.FloorToInt(point.x - origin.x);
        int found = -1;
        float bestScore = float.MaxValue;
        for (int side = -3; side <= 3; side++)
        {
            int x = column + side;
            if (x < 0 || x >= width)
                continue;
            foreach (int i in body.columns[x])
            {
                NavNode node = body.nodes[i];
                float drop = point.y + 0.6f - node.position.y;
                if (node.wall != 0 || drop < 0f || drop > maxDrop)
                    continue;
                float score = drop + 1.5f * Mathf.Abs(node.position.x - point.x);
                if (score < bestScore)
                {
                    bestScore = score;
                    found = i;
                }
            }
        }
        return found;
    }

    /// A random place to stand near a point. False when the picked column has none.
    public bool RandomNode(NavBody body, Vector2 center, float minX, float maxX, float maxY, out Vector2 position)
    {
        position = default;
        if (!body.ready)
            return false;
        float side = Random.value < 0.5f ? -1f : 1f;
        int x = Mathf.FloorToInt(center.x + side * Random.Range(minX, maxX) - origin.x);
        if (x < 0 || x >= width || body.columns[x].Count == 0)
            return false;
        NavNode node = body.nodes[body.columns[x][Random.Range(0, body.columns[x].Count)]];
        position = node.position;
        return node.wall == 0 && Mathf.Abs(position.y - center.y) <= maxY;
    }

    private readonly List<NavLink> probe = new List<NavLink>();

    /// Whether there is any way from one place to another
    public bool HasWay(NavBody body, Vector2 from, Vector2 to)
    {
        return FindPath(body, NodeAt(body, from, 1.5f), NodeAt(body, to), probe);
    }

    /// How far one can walk on this floor from a node in a direction, up to a limit
    public float RoomToWalk(NavBody body, int node, int direction, float limit)
    {
        if (node < 0)
            return 0f;
        NavNode from = body.nodes[node];
        int column = Mathf.FloorToInt(from.position.x - origin.x);
        for (int i = 1; i <= limit; i++)
        {
            int x = column + i * direction;
            bool found = false;
            if (x >= 0 && x < width)
                foreach (int other in body.columns[x])
                    found |= body.nodes[other].surface == from.surface;
            if (!found)
                return i - 1;
        }
        return limit;
    }

    /// Only one search per physics step, so many enemies never cause a hitch
    public bool MaySearch()
    {
        int step = Mathf.RoundToInt(Time.fixedTime / Time.fixedDeltaTime);
        if (step == lastSearchStep)
            return false;
        lastSearchStep = step;
        return true;
    }

    // ---- Search (A*) ----

    private readonly List<int> heap = new List<int>();
    private readonly List<float> heapKey = new List<float>();

    /// Fills the path with links from start to goal. When the goal cannot be reached the path leads
    /// to the closest place that can, and the result is false.
    public bool FindPath(NavBody body, int start, int goal, List<NavLink> path)
    {
        path.Clear();
        if (!body.ready || start < 0 || goal < 0)
            return false;

        Vector2 end = body.nodes[goal].position;
        int search = ++body.search;
        body.cost[start] = 0f;
        body.cameFrom[start] = -1;
        body.stamp[start] = search;
        heap.Clear();
        heapKey.Clear();
        Push(start, 0f);

        int nearest = start;
        float nearestDistance = float.MaxValue;
        bool found = false;
        while (heap.Count > 0)
        {
            int index = Pop(out float key);
            NavNode node = body.nodes[index];
            Vector2 way = end - node.position;
            if (key > body.cost[index] + Guess(way) + 0.001f)
                continue;       // An older, slower entry
            float distance = Mathf.Abs(way.x) + 2f * Mathf.Abs(way.y) + (node.wall != 0 ? 1000f : 0f);
            if (distance < nearestDistance)
            {
                nearest = index;
                nearestDistance = distance;
            }
            if (index == goal)
            {
                found = true;
                break;
            }

            for (int i = node.firstLink; i < node.firstLink + node.linkCount; i++)
            {
                NavLink link = body.links[i];
                float cost = body.cost[index] + link.cost;
                if (body.stamp[link.to] == search && body.cost[link.to] <= cost)
                    continue;
                body.stamp[link.to] = search;
                body.cost[link.to] = cost;
                body.cameFrom[link.to] = index;
                body.cameBy[link.to] = i;
                Push(link.to, cost + Guess(end - body.nodes[link.to].position));
            }
        }

        for (int i = found ? goal : nearest; body.cameFrom[i] >= 0; i = body.cameFrom[i])
            path.Add(body.links[body.cameBy[i]]);
        path.Reverse();
        return found;
    }

    // Never more than the real time, so the search finds the fastest way
    private static float Guess(Vector2 way) { return Mathf.Max(Mathf.Abs(way.x) / 13f, Mathf.Abs(way.y) / 30f); }

    private void Push(int node, float key)
    {
        heap.Add(node);
        heapKey.Add(key);
        int i = heap.Count - 1;
        while (i > 0 && heapKey[(i - 1) / 2] > heapKey[i])
        {
            Swap(i, (i - 1) / 2);
            i = (i - 1) / 2;
        }
    }

    private int Pop(out float key)
    {
        int result = heap[0];
        key = heapKey[0];
        int last = heap.Count - 1;
        Swap(0, last);
        heap.RemoveAt(last);
        heapKey.RemoveAt(last);
        for (int i = 0; ;)
        {
            int child = 2 * i + 1;
            if (child >= last)
                return result;
            if (child + 1 < last && heapKey[child + 1] < heapKey[child])
                child++;
            if (heapKey[i] <= heapKey[child])
                return result;
            Swap(i, child);
            i = child;
        }
    }

    private void Swap(int a, int b)
    {
        (heap[a], heap[b]) = (heap[b], heap[a]);
        (heapKey[a], heapKey[b]) = (heapKey[b], heapKey[a]);
    }
}
