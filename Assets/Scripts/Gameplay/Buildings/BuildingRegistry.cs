using System.Collections.Generic;
using UnityEngine;

public class BuildingRegistry : BaseSingleton<BuildingRegistry>
{
    private List<BuildingCore> buildingCores = new List<BuildingCore>();

    protected override void Awake()
    {
        base.Awake();
        // Populate registry with modular BuildingCore instances only
        var cores = FindObjectsOfType<BuildingCore>();
        foreach (var c in cores)
        {
            AddBuildingCore(c);
        }
    }

    private void AddBuildingCore(BuildingCore core)
    {
        if (!buildingCores.Contains(core))
        {
            buildingCores.Add(core);
            // subscribe to core's OnDestroyed so we can remove it
            core.OnDestroyed += RemoveBuildingCore;
        }
    }
    private void RemoveBuildingCore(BuildingCore core)
    {
        buildingCores.Remove(core);
    }

    public List<BuildingCore> GetAllBuildingCores()
    {
        return new List<BuildingCore>(buildingCores);
    }

    public BuildingCore GetNearestBuildingCore(Vector3 position)
    {
        BuildingCore nearest = null;
        float minDistance = float.MaxValue;

        foreach (BuildingCore core in buildingCores)
        {
            float distance = Vector3.Distance(position, core.transform.position);
            if (distance < minDistance)
            {
                minDistance = distance;
                nearest = core;
            }
        }

        return nearest;
    }

    protected override void OnDestroy()
    {
        // Unsubscribe cores
        foreach (var c in buildingCores)
        {
            if (c != null) c.OnDestroyed -= RemoveBuildingCore;
        }
        base.OnDestroy();
    }
}
