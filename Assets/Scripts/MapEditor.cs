using UnityEngine;

public enum MapTool { Select, Place, Move, Start, Goal }

public sealed class MapEditor
{
    public ContinuousMap Map { get; private set; } = new ContinuousMap();
    public int Selected { get; private set; } = -1;
    public MapTool Tool { get; set; }
    public ObstacleKind Kind { get; set; }

    public void Load(ContinuousMap map)
    {
        Map = map;
        Selected = -1;
        Tool = MapTool.Select;
    }

    public bool Click(Vector2 point, int picked, out string message)
    {
        if (Tool == MapTool.Select)
        {
            Selected = picked;
            message = picked >= 0 ? "장애물이 선택되었습니다. 이동·회전·크기 변경·삭제를 사용할 수 있습니다."
                : "장애물의 몸체를 클릭해 선택하세요.";
            return false;
        }
        if (!Map.Inside(point))
        {
            message = "맵 바깥입니다. 바닥 안쪽을 클릭하세요.";
            return false;
        }
        switch (Tool)
        {
            case MapTool.Start:
            case MapTool.Goal:
                if (picked >= 0)
                {
                    message = "장애물 위에는 출발지나 목적지를 지정할 수 없습니다.";
                    return false;
                }
                return Map.TryEndpoint(point, Tool == MapTool.Start, out message);
            case MapTool.Place:
                int index = Map.Obstacles.Count;
                if (!Map.TryObstacle(-1, new MapObstacle(Kind, point), out message)) return false;
                Selected = index;
                Tool = MapTool.Select;
                return true;
            default:
                if (!GetSelected(out var original, out message)) return false;
                if (!Map.TryObstacle(Selected, new MapObstacle(original.Kind, point, original.Yaw, original.Scale), out message))
                    return false;
                Tool = MapTool.Select;
                return true;
        }
    }

    public bool Rotate(float degrees, out string message)
    {
        if (!GetSelected(out var selected, out message)) return false;
        var rotated = new MapObstacle(selected.Kind, selected.Position, Mathf.Repeat(selected.Yaw + degrees, 360f), selected.Scale);
        return Map.TryObstacle(Selected, rotated, out message);
    }

    public bool ResizeObstacle(float scale, out string message)
    {
        if (!GetSelected(out var selected, out message)) return false;
        return Map.TryObstacle(Selected, new MapObstacle(selected.Kind, selected.Position, selected.Yaw, scale), out message);
    }

    public bool Delete(out string message)
    {
        if (!GetSelected(out _, out message)) return false;
        Map.RemoveObstacle(Selected);
        Selected = -1;
        Tool = MapTool.Select;
        return true;
    }

    bool GetSelected(out MapObstacle obstacle, out string message)
    {
        obstacle = default;
        if (Selected < 0)
        {
            message = "먼저 선택 모드에서 장애물을 클릭하세요.";
            return false;
        }
        obstacle = Map.Obstacles[Selected];
        message = null;
        return true;
    }
}

