using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public class PathfindingManager : MonoBehaviour
{
    public Grid grid;
    public Tilemap tilemap;
    public Dictionary<Vector3Int, BuildingCore> obstacles = new Dictionary<Vector3Int, BuildingCore>();
    public Transform spawnPoint;
    public Transform basePoint;

    private List<Vector3> currentPath;
    private List<BuildingCore> buildingsToAttack;
    [SerializeField]
    private int bufferSize;

    public delegate void PathUpdatedHandler(List<Vector3> newPath);
    public event PathUpdatedHandler OnPathUpdated;

    private void Start()
    {
        try
        {
            // Subscribe to BuildingCore destruction event via existing cores in scene
            var cores = FindObjectsOfType<BuildingCore>();
            foreach (var c in cores)
            {
                c.OnDestroyed += OnBuildingDestroyed;
            }
            // Calculate path on start
            currentPath = FindPathAndUpdateForAll(spawnPoint.position, basePoint.position);
            Debug.Log("PathfindingManager: Path calculated on start");
            if (currentPath != null)
            {
                Debug.Log("PathfindingManager: Path length: " + currentPath.Count);
            }
            else
            {
                Debug.Log("PathfindingManager: Path not found");
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError("PathfindingManager: Error in Start - " + e.Message + "\n" + e.StackTrace);
        }
    }

    public List<Vector3> FindPath(Vector3 startPos, Vector3 targetPos)
    {
        try
        {
            // Try to find an unblocked path
            return AStarPathfinding.FindPathWithBlockingLevel(startPos, targetPos, grid, tilemap, obstacles, bufferSize);
        }
        catch (System.Exception e)
        {
            Debug.LogError("PathfindingManager: Error in FindPath - " + e.Message + "\n" + e.StackTrace);
            return null;
        }
    }

    public List<Vector3> FindPathAndUpdateForAll(Vector3 startPos, Vector3 targetPos)
    {
        currentPath = AStarPathfinding.FindPathWithBlockingLevel(startPos, targetPos, grid, tilemap, obstacles, bufferSize);
        OnPathUpdated?.Invoke(currentPath); // Trigger path update event if needed
        return currentPath;
    }

    public void AddObstacle(Vector3Int position, BuildingCore building)
    {
        obstacles[position] = building;

        if (DoesObstacleAffectPath(position))
        {
            FindPathAndUpdateForAll(spawnPoint.position, basePoint.position);
        }
    }

    public void RemoveObstacle(Vector3Int position)
    {
        obstacles.Remove(position);
        FindPathAndUpdateForAll(spawnPoint.position, basePoint.position);
    }
    private void OnBuildingDestroyed(BuildingCore building)
    {
        // Handle building destroyed logic here
        RemoveObstacle(grid.WorldToCell(building.transform.position));
        FindPathAndUpdateForAll(spawnPoint.position, basePoint.position);
    }
    public List<Vector3> GetPath()
    {
        return currentPath;
    }

    public List<BuildingCore> GetBuildingsToAttack()
    {
        return buildingsToAttack;
    }

    private bool DoesObstacleAffectPath(Vector3Int obstaclePosition)
    {
        foreach (var pathNode in currentPath)
        {
            Vector3Int pathCell = grid.WorldToCell(pathNode);

            if (IsNeighboringCell(pathCell, obstaclePosition))
            {
                return true;
            }
        }
        return false;
    }

    private bool IsNeighboringCell(Vector3Int cell, Vector3Int obstacle)
    {
        return Mathf.Abs(cell.x - obstacle.x) <= 1 && Mathf.Abs(cell.y - obstacle.y) <= 1;
    }
    private void OnDrawGizmos()
    {
        if (currentPath == null || currentPath.Count < 2) return;

        Gizmos.color = Color.green;

        for (int i = 0; i < currentPath.Count - 1; i++)
        {
            Gizmos.DrawLine(currentPath[i], currentPath[i + 1]); // Vẽ đường giữa các điểm
            Gizmos.DrawSphere(currentPath[i], 0.1f); // Vẽ điểm tại mỗi nút của đường đi
        }
    }
}