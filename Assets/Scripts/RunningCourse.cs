using System.Collections.Generic;
using UnityEngine;

public static class RunningCourse
{
    public const float HurdleZ = 8f, HurdleHeight = .18f, HurdleDepth = .25f;
    public const float ApproachZ = 7.40f, ExitZ = 8.47f;

    public static ContinuousMap CreateMap()
    {
        var map = new ContinuousMap(10, 16);
        map.TryEndpoint(new Vector2(5, 1.25f), true, out _);
        map.TryEndpoint(new Vector2(5, 14.6f), false, out _);
        Add(map, ObstacleKind.Wall, 1.74f, HurdleZ, 0, 1.08f);
        Add(map, ObstacleKind.Wall, 8.26f, HurdleZ, 0, 1.08f);
        Add(map, ObstacleKind.Wall, 3.45f, 4.15f, 0, .90f);
        Add(map, ObstacleKind.Wall, 7.24f, 11.8f, 0, .95f);
        Add(map, ObstacleKind.Crate, 1.8f, 5.6f, 21, 1.1f);
        Add(map, ObstacleKind.Crate, 8.15f, 10.4f, -19, 1);
        Add(map, ObstacleKind.Column, 7.4f, 3.55f, 0, 1);
        Add(map, ObstacleKind.Rock, 2.4f, 12.8f, 0, 1.2f);
        return map;
    }

    static void Add(ContinuousMap map, ObstacleKind kind, float x, float z, float yaw, float scale) =>
        map.TryObstacle(-1, new MapObstacle(kind, new Vector2(x, z), yaw, scale), out _);


    public static bool PreparedRoute(ContinuousMap map, SearchMethod method,
        out List<Vector2> route, out int launchIndex)
    {
        var approach = new Vector2(5, ApproachZ);
        var exit = new Vector2(5, ExitZ);
        var alignment = new Vector2(5, 5.75f);
        var first = MapData.Capture(map).Restore();
        var second = MapData.Capture(map).Restore();
        route = new List<Vector2>();
        launchIndex = -1;
        if (!first.RestoreEndpoints(map.Start, alignment) || !second.RestoreEndpoints(exit, map.Goal) ||
            !map.SegmentClear(alignment, approach) || !map.SegmentClear(approach, exit)) return false;
        var wayIn = VisibilitySearch.Find(first, method).Path;
        var wayOut = VisibilitySearch.Find(second, method).Path;
        if (wayIn.Count < 2 || wayOut.Count < 2) return false;
        route.AddRange(wayIn);
        launchIndex = wayIn.Count;
        route.Add(approach);
        route.AddRange(wayOut);
        return true;
    }

    // Replace only the piece across the barrier with an explicit take-off/landing lane.
    public static bool WithHurdle(ContinuousMap map, IReadOnlyList<Vector2> path,
        out List<Vector2> route, out int launchIndex)
    {
        route = new List<Vector2>();
        launchIndex = -1;
        for (int i = 0; i < path.Count; i++)
        {
            Vector2 a = path[i];
            if (a.y >= ApproachZ) break;
            route.Add(a);
        }

        if (route.Count == 0) return false;
        int after = route.Count;
        while (after < path.Count && path[after].y < ExitZ) after++;
        if (after == path.Count) return false;

        // The two points leave room for the feet before take-off and after landing.
        Vector2 approach = new Vector2(5, ApproachZ), exit = new Vector2(5, ExitZ);
        Vector2 previous = route[route.Count - 1], next = path[after];
        if (!map.SegmentClear(previous, approach) || !map.SegmentClear(approach, exit) ||
            !map.SegmentClear(exit, next)) return false;
        launchIndex = route.Count;
        route.Add(approach);
        route.Add(exit);
        for (int i = after; i < path.Count; i++) route.Add(path[i]);
        return true;
    }
}
