using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public class AStarPathfinding
{
    // Phương thức tìm đường với blocking level
    public static List<Vector3> FindPathWithBlockingLevel(Vector3 startPos, Vector3 targetPos, Grid grid, Tilemap tilemap, Dictionary<Vector3Int, BuildingCore> obstacles, int bufferSize)
    {
        // Build a smoothed penalty field from tile obstacles using a separable box blur.
        // The returned dictionary maps cell positions to an integer additional cost (0 = no penalty).
        Dictionary<Vector3Int, int> penaltyField = BuildPenaltyField(tilemap, bufferSize);
        Vector3Int startCell = grid.WorldToCell(startPos);
        Vector3Int targetCell = grid.WorldToCell(targetPos);

        // Open set as a priority queue (min-heap) keyed by fCost for efficient pop of lowest f
        PriorityQueue<Vector3Int> open = new PriorityQueue<Vector3Int>();
        HashSet<Vector3Int> openSet = new HashSet<Vector3Int>();
        HashSet<Vector3Int> closedList = new HashSet<Vector3Int>();
        Dictionary<Vector3Int, Vector3Int> cameFrom = new Dictionary<Vector3Int, Vector3Int>();
        Dictionary<Vector3Int, int> gCost = new Dictionary<Vector3Int, int>();
        Dictionary<Vector3Int, int> fCost = new Dictionary<Vector3Int, int>();
        gCost[startCell] = 0;
        fCost[startCell] = GetHeuristic(grid.GetCellCenterWorld(startCell), grid.GetCellCenterWorld(targetCell));
        open.Enqueue(startCell, fCost[startCell]);
        openSet.Add(startCell);

        while (open.Count > 0)
        {
            Vector3Int current = open.Dequeue();
            openSet.Remove(current);

            if (current == targetCell)
            {
                return RetracePath(cameFrom, current, grid);
            }

            closedList.Add(current);

            foreach (var neighborData in GetNeighborsWithBlocking(current, grid, tilemap, obstacles, penaltyField))
            {
                Vector3Int neighbor = neighborData.Item1;
                int additionalCost = neighborData.Item2;

                if (closedList.Contains(neighbor))
                    continue;

                Vector3 currentCenter = grid.GetCellCenterWorld(current);
                Vector3 neighborCenter = grid.GetCellCenterWorld(neighbor);

                int tentativeGCost = gCost[current] + GetHeuristic(currentCenter, neighborCenter) + additionalCost;

                if (!gCost.ContainsKey(neighbor) || tentativeGCost < gCost[neighbor])
                {
                    cameFrom[neighbor] = current;
                    gCost[neighbor] = tentativeGCost;
                    fCost[neighbor] = gCost[neighbor] + GetHeuristic(neighborCenter, grid.GetCellCenterWorld(targetCell));

                    if (openSet.Contains(neighbor))
                    {
                        open.UpdatePriority(neighbor, fCost[neighbor]);
                    }
                    else
                    {
                        open.Enqueue(neighbor, fCost[neighbor]);
                        openSet.Add(neighbor);
                    }
                }
            }
        }

        return new List<Vector3>(); // Không tìm thấy đường đi
    }



    // Hàm tính toán heuristic giữa 2 điểm dựa trên Octile Distance Heuristic
    private static int GetHeuristic(Vector3 a, Vector3 b)
    {
        int dx = Mathf.Abs((int)(a.x - b.x));
        int dy = Mathf.Abs((int)(a.y - b.y));
        int D = 10;  // Chi phí di chuyển ngang hoặc dọc
        int D2 = 14; // Chi phí di chuyển chéo
        return D * (dx + dy) + (D2 - 2 * D) * Mathf.Min(dx, dy);
    }

    // Note: open list selection is now handled by PriorityQueue; previous GetLowestFCostNode helper removed.
    private static List<(Vector3Int, int)> GetNeighborsWithBlocking(Vector3Int node, Grid grid, Tilemap tilemap, Dictionary<Vector3Int, BuildingCore> obstacles, Dictionary<Vector3Int, int> penaltyField)
    {
        List<(Vector3Int, int)> neighbors = new List<(Vector3Int, int)>();

        Vector3Int[] straightDirections = new Vector3Int[]
        {
        new Vector3Int(node.x + 1, node.y, node.z), // East
        new Vector3Int(node.x - 1, node.y, node.z), // West
        new Vector3Int(node.x, node.y + 1, node.z), // North
        new Vector3Int(node.x, node.y - 1, node.z)  // South
        };

        Vector3Int[] diagonalDirections = new Vector3Int[]
        {
        new Vector3Int(node.x + 1, node.y + 1, node.z), // Northeast
        new Vector3Int(node.x - 1, node.y + 1, node.z), // Northwest
        new Vector3Int(node.x + 1, node.y - 1, node.z), // Southeast
        new Vector3Int(node.x - 1, node.y - 1, node.z)  // Southwest
        };

        bool hasBlockingObstacle = obstacles.ContainsKey(node);

        // Handle straight directions
        foreach (var direction in straightDirections)
        {
            int additionalCost = 0;

            // Apply additional cost from the precomputed penalty field (smoothed distance to obstacles)
            if (penaltyField != null && penaltyField.TryGetValue(direction, out int pval) && pval > 0)
            {
                additionalCost += pval;
            }

            // Additional cost for buildings
            if (obstacles.ContainsKey(direction) && obstacles[direction] != null && obstacles[direction].data != null)
            {
                additionalCost += obstacles[direction].data.blockingLevel;
            }

            if (IsWalkable(tilemap, direction))
            {
                neighbors.Add((direction, additionalCost));
            }
        }

        // Handle diagonal directions
        foreach (var direction in diagonalDirections)
        {
            int dx = direction.x - node.x;
            int dy = direction.y - node.y;
            Vector3Int straight1 = new Vector3Int(node.x + dx, node.y, node.z);
            Vector3Int straight2 = new Vector3Int(node.x, node.y + dy, node.z);

            int additionalCost = 0;

            // Combine penalties from the diagonal cell or the adjacent straights (if any)
            if (penaltyField != null)
            {
                if (penaltyField.TryGetValue(direction, out int pv) && pv > 0) additionalCost += pv;
                if (penaltyField.TryGetValue(straight1, out int pv1) && pv1 > 0) additionalCost += pv1 / 2; // soften side penalties
                if (penaltyField.TryGetValue(straight2, out int pv2) && pv2 > 0) additionalCost += pv2 / 2;
            }

            if (obstacles.ContainsKey(direction) && obstacles[direction] != null && obstacles[direction].data != null)
            {
                additionalCost += obstacles[direction].data.blockingLevel;
            }

            if (IsWalkable(tilemap, direction) && IsWalkable(tilemap, straight1) && IsWalkable(tilemap, straight2))
            {
                neighbors.Add((direction, additionalCost));
            }
        }

        return neighbors;
    }
    private static bool IsWalkable(Tilemap tilemap, Vector3Int position)
    {
        TileBase tile = tilemap.GetTile(position);
        if (tile == null)
            return true; // Không có tile, coi như có thể đi qua
        return tilemap.GetColliderType(position) == Tile.ColliderType.None;
    }

    private static List<Vector3> RetracePath(Dictionary<Vector3Int, Vector3Int> cameFrom, Vector3Int current, Grid grid)
    {
        List<Vector3> path = new List<Vector3>();
        while (cameFrom.ContainsKey(current))
        {
            path.Add(grid.GetCellCenterWorld(current)); // Lấy vị trí trung tâm của cell cho đường đi
            current = cameFrom[current];
        }
        path.Reverse();
        return path;
    }

    // Build a penalty field based on tile obstacles. We create a binary map (1.0 for obstacle tiles, 0 otherwise),
    // then apply a separable box blur with radius = blurRadius to create a smooth falloff. The final value is scaled
    // into an integer additional cost (maxPenalty).
    private static Dictionary<Vector3Int, int> BuildPenaltyField(Tilemap tilemap, int blurRadius)
    {
        BoundsInt bounds = tilemap.cellBounds;
        int width = bounds.size.x;
        int height = bounds.size.y;

        Dictionary<Vector3Int, int> result = new Dictionary<Vector3Int, int>();

        if (width <= 0 || height <= 0)
            return result;

        float[,] field = new float[width, height];

        // initialize binary obstacle map
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                Vector3Int pos = new Vector3Int(bounds.xMin + x, bounds.yMin + y, bounds.z);
                field[x, y] = tilemap.HasTile(pos) ? 1f : 0f;
            }
        }

        // apply separable box blur with radius = blurRadius
        float[,] temp = new float[width, height];
        int radius = Mathf.Max(0, blurRadius);

        if (radius > 0)
        {
            int kernelSize = radius * 2 + 1;

            // horizontal pass
            for (int y = 0; y < height; y++)
            {
                float sum = 0f;
                // initial window
                for (int ix = -radius; ix <= radius; ix++)
                {
                    int sx = Mathf.Clamp(ix, 0, width - 1);
                    sum += field[sx, y];
                }
                for (int x = 0; x < width; x++)
                {
                    temp[x, y] = sum / kernelSize;
                    int removeIdx = x - radius;
                    int addIdx = x + radius + 1;
                    if (removeIdx >= 0) sum -= field[removeIdx, y];
                    if (addIdx < width) sum += field[addIdx, y];
                }
            }

            // vertical pass -> write back into field
            for (int x = 0; x < width; x++)
            {
                float sum = 0f;
                for (int iy = -radius; iy <= radius; iy++)
                {
                    int sy = Mathf.Clamp(iy, 0, height - 1);
                    sum += temp[x, sy];
                }
                for (int y = 0; y < height; y++)
                {
                    field[x, y] = sum / kernelSize;
                    int removeIdx = y - radius;
                    int addIdx = y + radius + 1;
                    if (removeIdx >= 0) sum -= temp[x, removeIdx];
                    if (addIdx < height) sum += temp[x, addIdx];
                }
            }
        }

        // scale blurred values into integer penalties
        const int maxPenalty = 45; // keep previous arbitrary max
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float v = field[x, y];
                if (v <= 0f) continue;
                int penalty = Mathf.Clamp(Mathf.RoundToInt(v * maxPenalty), 1, maxPenalty);
                Vector3Int pos = new Vector3Int(bounds.xMin + x, bounds.yMin + y, bounds.z);
                result[pos] = penalty;
            }
        }

        return result;
    }

}