using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public class AStarPathfindingWithCache
{
    public struct PathStats
    {
        public int NodesExpanded;
        public long ElapsedMilliseconds;
        public bool TimedOut;
        public bool CacheUsed;
        public bool CacheHit;
        public int PathLength;
    }

    // Cache key includes a mapVersion to avoid stale cached paths when obstacles/tilemap change
    private static int mapVersion = 0;

    // LRU cache structures
    private static Dictionary<(Vector3Int, Vector3Int, int), List<Vector3>> pathCache =
        new Dictionary<(Vector3Int, Vector3Int, int), List<Vector3>>();
    private static Dictionary<(Vector3Int, Vector3Int, int), long> pathSizes =
        new Dictionary<(Vector3Int, Vector3Int, int), long>();
    private static LinkedList<(Vector3Int, Vector3Int, int)> lruList =
        new LinkedList<(Vector3Int, Vector3Int, int)>();
    private static Dictionary<(Vector3Int, Vector3Int, int), LinkedListNode<(Vector3Int, Vector3Int, int)>> lruNodes =
        new Dictionary<(Vector3Int, Vector3Int, int), LinkedListNode<(Vector3Int, Vector3Int, int)>>();

    private static long currentCacheBytes = 0;

    // Default cache limits (can be tuned at runtime)
    private static int maxCacheEntries = 1024;
    private static long maxCacheBytes = 10_000_000; // ~10 MB (approximate)

    // Cost scaling: keep integer math while supporting diagonal costs
    private const int COST_STRAIGHT = 1000;
    private const int COST_DIAGONAL = 1414; // ~sqrt(2) * 1000

    // Public API: bump version when map/obstacles change
    public static void BumpMapVersion()
    {
        mapVersion++;
        ClearCache();
    }

    public static void ClearCache()
    {
        pathCache.Clear();
        pathSizes.Clear();
        lruList.Clear();
        lruNodes.Clear();
        currentCacheBytes = 0;
    }

    public static void SetCacheLimits(int maxEntries, long maxBytes)
    {
        maxCacheEntries = Mathf.Max(1, maxEntries);
    maxCacheBytes = System.Math.Max(1L, maxBytes);
        EnsureWithinLimits();
    }

    public static (int entries, long bytes, int maxEntries, long maxBytes) GetCacheStats()
    {
        return (pathCache.Count, currentCacheBytes, maxCacheEntries, maxCacheBytes);
    }

    // Main find path method — returns a world-space, smoothed path
    // This forwards to FindPathWithStats and preserves the original signature for compatibility.
    public static List<Vector3> FindPath(Vector3 startPos, Vector3 targetPos, Grid grid, Tilemap tilemap, HashSet<Vector3Int> obstacles, bool allowDiagonal = true, bool useCache = true, int maxNodeExplorations = 200000, int maxMilliseconds = 20000)
    {
        PathStats stats;
        return FindPathWithStats(startPos, targetPos, grid, tilemap, obstacles, allowDiagonal, useCache, maxNodeExplorations, maxMilliseconds, out stats);
    }

    // Detailed find that returns diagnostics via stats
    public static List<Vector3> FindPathWithStats(Vector3 startPos, Vector3 targetPos, Grid grid, Tilemap tilemap, HashSet<Vector3Int> obstacles, bool allowDiagonal, bool useCache, int maxNodeExplorations, int maxMilliseconds, out PathStats stats)
    {
        stats = new PathStats();
        Vector3Int startCell = grid.WorldToCell(startPos);
        Vector3Int targetCell = grid.WorldToCell(targetPos);
        var cacheKey = (startCell, targetCell, mapVersion);

        // Disable cache for hard queries (high heuristic) to avoid overhead
        int initialHeuristic = GetHeuristic(startCell, targetCell, allowDiagonal);
        bool effectiveUseCache = useCache && initialHeuristic <= 50;
        bool effectiveAllowDiagonal = allowDiagonal && initialHeuristic <= 50;

        stats.CacheUsed = effectiveUseCache;
        stats.CacheHit = false;

        if (effectiveUseCache && pathCache.TryGetValue(cacheKey, out var cached))
        {
            stats.CacheHit = true;
            stats.PathLength = cached.Count;
            stats.NodesExpanded = 0;
            stats.ElapsedMilliseconds = 0;
            stats.TimedOut = false;
            return new List<Vector3>(cached);
        }

        PriorityQueue<Vector3Int> open = new PriorityQueue<Vector3Int>();
        HashSet<Vector3Int> closed = new HashSet<Vector3Int>();
        Dictionary<Vector3Int, Vector3Int> cameFrom = new Dictionary<Vector3Int, Vector3Int>();
        Dictionary<Vector3Int, int> gCost = new Dictionary<Vector3Int, int> { [startCell] = 0 };

        int startH = GetHeuristic(startCell, targetCell, effectiveAllowDiagonal);
        open.Enqueue(startCell, startH);

        var sw = System.Diagnostics.Stopwatch.StartNew();
        int expanded = 0;

        while (open.Count > 0)
        {
            Vector3Int current = open.Dequeue();

            expanded++;

            if (expanded >= maxNodeExplorations || sw.ElapsedMilliseconds > maxMilliseconds)
            {
                // timed out
                stats.NodesExpanded = expanded;
                stats.ElapsedMilliseconds = sw.ElapsedMilliseconds;
                stats.TimedOut = true;
                stats.PathLength = 0;
                return new List<Vector3>();
            }

            if (current == targetCell)
            {
                List<Vector3Int> cellPath = RetraceCells(cameFrom, current);
                List<Vector3Int> smoothed = SmoothPathCells(cellPath, tilemap);
                List<Vector3> world = new List<Vector3>(smoothed.Count);
                foreach (var c in smoothed) world.Add(grid.CellToWorld(c));

                if (effectiveUseCache)
                {
                    AddToCache(cacheKey, world);
                }

                stats.NodesExpanded = expanded;
                stats.ElapsedMilliseconds = sw.ElapsedMilliseconds;
                stats.TimedOut = false;
                stats.PathLength = world.Count;
                return world;
            }

            closed.Add(current);

            foreach (Vector3Int neighbor in GetNeighbors(current, tilemap, obstacles, effectiveAllowDiagonal))
            {
                if (closed.Contains(neighbor)) continue;

                bool isDiagonal = (neighbor.x != current.x) && (neighbor.y != current.y);
                int stepCost = isDiagonal ? COST_DIAGONAL : COST_STRAIGHT;

                int tentativeG = gCost[current] + stepCost;

                if (!gCost.ContainsKey(neighbor) || tentativeG < gCost[neighbor])
                {
                    cameFrom[neighbor] = current;
                    gCost[neighbor] = tentativeG;
                    int f = tentativeG + GetHeuristic(neighbor, targetCell, effectiveAllowDiagonal);
                    // Tie-breaker: prefer lower heuristic when fCost is equal (reduces expansions)
                    f += (int)(GetHeuristic(neighbor, targetCell, effectiveAllowDiagonal) * 0.2f);
                    open.Enqueue(neighbor, f);
                }
            }
        }

        // no path found
        stats.NodesExpanded = expanded;
        stats.ElapsedMilliseconds = sw.ElapsedMilliseconds;
        stats.TimedOut = false;
        stats.PathLength = 0;
        return new List<Vector3>();
    }

    // Heuristic: octile when diagonals allowed, otherwise Manhattan. Uses same integer scale as costs.
    private static int GetHeuristic(Vector3Int a, Vector3Int b, bool octile)
    {
        int dx = Mathf.Abs(a.x - b.x);
        int dy = Mathf.Abs(a.y - b.y);
        if (!octile)
        {
            return (dx + dy) * COST_STRAIGHT;
        }
        int min = Mathf.Min(dx, dy);
        int max = Mathf.Max(dx, dy);
        return min * COST_DIAGONAL + (max - min) * COST_STRAIGHT;
    }

    // Neighbors: 4 or 8-directional. Fast walkability check via Tilemap. When diagonal, disallow cutting corners.
    private static IEnumerable<Vector3Int> GetNeighbors(Vector3Int node, Tilemap tilemap, HashSet<Vector3Int> obstacles, bool allowDiagonal)
    {
        // orthogonals
        var ortho = new Vector3Int[4]
        {
            new Vector3Int(node.x + 1, node.y, node.z),
            new Vector3Int(node.x - 1, node.y, node.z),
            new Vector3Int(node.x, node.y + 1, node.z),
            new Vector3Int(node.x, node.y - 1, node.z)
        };

        foreach (var n in ortho)
        {
            if (obstacles != null && obstacles.Contains(n)) continue;
            if (!IsWalkable(tilemap, n)) continue;
            yield return n;
        }

        if (allowDiagonal)
        {
            var diag = new Vector3Int[4]
            {
                new Vector3Int(node.x + 1, node.y + 1, node.z),
                new Vector3Int(node.x + 1, node.y - 1, node.z),
                new Vector3Int(node.x - 1, node.y + 1, node.z),
                new Vector3Int(node.x - 1, node.y - 1, node.z)
            };

            foreach (var d in diag)
            {
                // corner-cut prevention: require both adjacent orthogonals to be walkable
                var orthA = new Vector3Int(d.x, node.y, node.z);
                var orthB = new Vector3Int(node.x, d.y, node.z);
                if (obstacles != null && (obstacles.Contains(d) || obstacles.Contains(orthA) || obstacles.Contains(orthB))) continue;
                if (!IsWalkable(tilemap, d)) continue;
                if (!IsWalkable(tilemap, orthA) || !IsWalkable(tilemap, orthB)) continue;
                yield return d;
            }
        }
    }

    private static bool IsWalkable(Tilemap tilemap, Vector3Int position)
    {
        if (tilemap == null) return true;
        TileBase tile = tilemap.GetTile(position);
        return tile == null || tilemap.GetColliderType(position) == Tile.ColliderType.None;
    }

    // Retrace path returning cell positions (excluding start)
    private static List<Vector3Int> RetraceCells(Dictionary<Vector3Int, Vector3Int> cameFrom, Vector3Int current)
    {
        List<Vector3Int> path = new List<Vector3Int>();
        while (cameFrom.ContainsKey(current))
        {
            path.Add(current);
            current = cameFrom[current];
        }
        path.Reverse();
        return path;
    }

    // Simple path smoothing: remove intermediate collinear points in cell space
    private static List<Vector3Int> SmoothPathCells(List<Vector3Int> path, Tilemap tilemap)
    {
        if (path == null || path.Count < 3) return path;
        List<Vector3Int> outPath = new List<Vector3Int>();
        outPath.Add(path[0]);

        for (int i = 1; i < path.Count - 1; i++)
        {
            Vector3Int prev = path[i - 1];
            Vector3Int cur = path[i];
            Vector3Int next = path[i + 1];

            Vector3Int v1 = cur - prev;
            Vector3Int v2 = next - cur;

            // if direction changes, keep the current point
            if (v1.x != v2.x || v1.y != v2.y)
            {
                outPath.Add(cur);
            }
        }

        outPath.Add(path[path.Count - 1]);
        return outPath;
    }

    // --- Cache helpers ---
    private static void AddToCache((Vector3Int, Vector3Int, int) key, List<Vector3> worldPath)
    {
        // Only cache paths longer than 10 steps to reduce overhead on short paths
        if (worldPath == null || worldPath.Count <= 10) return;

        // approximate memory: 12 bytes per Vector3 (3 floats)
        long pathBytes = worldPath == null ? 0 : (long)worldPath.Count * 12L;

        pathCache[key] = new List<Vector3>(worldPath);
        pathSizes[key] = pathBytes;
        currentCacheBytes += pathBytes;

        var node = lruList.AddLast(key);
        lruNodes[key] = node;

        EnsureWithinLimits();
    }

    private static void EnsureWithinLimits()
    {
        while (pathCache.Count > maxCacheEntries || currentCacheBytes > maxCacheBytes)
        {
            if (lruList.First == null) break;
            var oldest = lruList.First.Value;
            lruList.RemoveFirst();
            lruNodes.Remove(oldest);

            if (pathCache.TryGetValue(oldest, out var list))
            {
                pathCache.Remove(oldest);
            }
            if (pathSizes.TryGetValue(oldest, out var size))
            {
                currentCacheBytes -= size;
                pathSizes.Remove(oldest);
            }
        }
    }
}
