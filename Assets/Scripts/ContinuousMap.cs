using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

public enum ObstacleKind { Wall, Crate, Column, Rock }

public readonly struct MapObstacle
{
    public readonly ObstacleKind Kind;
    public readonly Vector2 Position;
    public readonly float Yaw, Scale;

    public MapObstacle(ObstacleKind kind, Vector2 position, float yaw = 0f, float scale = 1f)
    {
        Kind = kind;
        Position = position;
        Yaw = yaw;
        Scale = scale;
    }

    public Vector2 HalfSize
    {
        get
        {
            switch (Kind)
            {
                case ObstacleKind.Wall: return new Vector2(1.6f, .19f) * Scale;
                case ObstacleKind.Crate: return new Vector2(.50f, .50f) * Scale;
                case ObstacleKind.Column: return new Vector2(.36f, .36f) * Scale;
                default: return new Vector2(.57f, .46f) * Scale;
            }
        }
    }

    public Vector2 ToLocal(Vector2 point)
    {
        Vector2 d = point - Position;
        float c = Mathf.Cos(Yaw * Mathf.Deg2Rad), s = Mathf.Sin(Yaw * Mathf.Deg2Rad);
        return new Vector2(c * d.x - s * d.y, s * d.x + c * d.y);
    }

    public Vector2 ToWorld(Vector2 local)
    {
        float c = Mathf.Cos(Yaw * Mathf.Deg2Rad), s = Mathf.Sin(Yaw * Mathf.Deg2Rad);
        return Position + new Vector2(c * local.x + s * local.y, -s * local.x + c * local.y);
    }

    public Vector2 Corner(int index, float padding)
    {
        Vector2 half = HalfSize + Vector2.one * padding;
        return ToWorld(new Vector2((index & 1) == 0 ? -half.x : half.x,
            (index & 2) == 0 ? -half.y : half.y));
    }

    public bool Covers(Vector2 point, float margin)
    {
        Vector2 p = ToLocal(point), half = HalfSize + Vector2.one * margin;
        return Mathf.Abs(p.x) <= half.x && Mathf.Abs(p.y) <= half.y;
    }

    public bool Intersects(Vector2 from, Vector2 to, float margin)
    {
        Vector2 p = ToLocal(from), delta = ToLocal(to) - p;
        Vector2 half = HalfSize + Vector2.one * margin;
        float enter = 0f, exit = 1f;
        return Clip(p.x, delta.x, half.x, ref enter, ref exit) &&
            Clip(p.y, delta.y, half.y, ref enter, ref exit);
    }

    static bool Clip(float start, float delta, float half, ref float enter, ref float exit)
    {
        if (Mathf.Abs(delta) < .000001f) return Mathf.Abs(start) <= half;
        float a = (-half - start) / delta, b = (half - start) / delta;
        enter = Mathf.Max(enter, Mathf.Min(a, b));
        exit = Mathf.Min(exit, Mathf.Max(a, b));
        return enter <= exit;
    }
}

// 위치와 장애물은 월드 단위의 실수 좌표다. 이산화는 Q-learning의 상태에만 사용한다.
public sealed class ContinuousMap
{
    public const int MinSize = 6, MaxSize = 32, MaxObstacles = 64;
    public const int ActionCount = 8, ObservationCount = 12;
    public const float Radius = .32f, GoalRadius = .36f, StepLength = .9f;
    readonly List<MapObstacle> obstacles = new List<MapObstacle>();
    public IReadOnlyList<MapObstacle> Obstacles => obstacles;
    public int Width { get; }
    public int Depth { get; }
    public Vector2 Start { get; private set; }
    public Vector2 Goal { get; private set; }
    public int BinCount => Width * Depth * 4;

    public ContinuousMap(int width = 8, int depth = 8)
    {
        Width = width;
        Depth = depth;
        Start = new Vector2(.85f, .85f);
        Goal = new Vector2(width - .85f, depth - .85f);
    }

    public static Vector3 World(Vector2 p, float height = 0f) => new Vector3(p.x, height, p.y);
    public bool Inside(Vector2 p, float margin = 0f) =>
        p.x >= margin && p.y >= margin && p.x <= Width - margin && p.y <= Depth - margin;

    public bool PointClear(Vector2 point)
    {
        if (!Inside(point, Radius)) return false;
        foreach (var obstacle in obstacles)
            if (obstacle.Covers(point, Radius)) return false;
        return true;
    }

    // 장애물의 보수적인 확장 직사각형과 이동 선분의 교차를 검사한다.
    public bool SegmentClear(Vector2 from, Vector2 to)
    {
        if (!Inside(from, Radius) || !Inside(to, Radius)) return false;
        foreach (var obstacle in obstacles)
            if (obstacle.Intersects(from, to, Radius)) return false;
        return true;
    }

    public bool TryObstacle(int index, MapObstacle obstacle, out string error)
    {
        if (index < 0 && obstacles.Count >= MaxObstacles)
        {
            error = $"장애물은 최대 {MaxObstacles}개입니다.";
            return false;
        }
        for (int i = 0; i < 4; i++)
        {
            if (Inside(obstacle.Corner(i, 0f))) continue;
            error = "장애물의 일부가 맵 밖으로 나갑니다.";
            return false;
        }
        if (obstacle.Covers(Start, Radius) || obstacle.Covers(Goal, Radius))
        {
            error = "장애물이 출발지나 목적지의 캐릭터 공간을 가립니다.";
            return false;
        }

        if (index < 0) obstacles.Add(obstacle);
        else obstacles[index] = obstacle;
        error = null;
        return true;
    }

    public void RemoveObstacle(int index) => obstacles.RemoveAt(index);

    public bool RestoreEndpoints(Vector2 start, Vector2 goal)
    {
        if (!PointClear(start) || !PointClear(goal) || Vector2.Distance(start, goal) <= GoalRadius * 2f)
            return false;
        Start = start;
        Goal = goal;
        return true;
    }
    public bool TryEndpoint(Vector2 point, bool start, out string error)
    {
        if (!Inside(point, Radius)) error = "맵 안쪽에서 경계와 캐릭터 반지름만큼 떨어진 위치를 선택하세요.";
        else if (!PointClear(point)) error = "장애물 안이거나 캐릭터가 들어갈 공간이 부족합니다.";
        else if (Vector2.Distance(point, start ? Goal : Start) <= GoalRadius * 2f)
            error = "출발지와 목적지는 서로 떨어져 있어야 합니다.";
        else
        {
            if (start) Start = point;
            else Goal = point;
            error = null;
            return true;
        }
        return false;
    }

    public float GoalAngle(Vector2 position)
    {
        var direction = Goal - position;
        return Mathf.Atan2(direction.y, direction.x);
    }

    public static float RelativeAngle(float bearing, int action) => bearing + action * Mathf.PI / 4f;

    // 이전 DQN은 +Z, -Z, -X, +X, 좌상, 우상, 좌하, 우하 순이었다.
    public static float LegacyAngle(int action)
    {
        switch (action)
        {
            case 0: return Mathf.PI * .5f;
            case 1: return -Mathf.PI * .5f;
            case 2: return Mathf.PI;
            case 3: return 0f;
            case 4: return Mathf.PI * .75f;
            case 5: return Mathf.PI * .25f;
            case 6: return -Mathf.PI * .75f;
            default: return -Mathf.PI * .25f;
        }
    }

    static Vector2 Direction(float angle) => new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

    public bool Step(Vector2 from, float angle, out Vector2 next, out bool reached)
    {
        Vector2 direction = Direction(angle);
        Vector2 delta = Goal - from;
        float projection = Vector2.Dot(delta, direction);
        float perpendicular = delta.sqrMagnitude - projection * projection;
        float radiusSquared = GoalRadius * GoalRadius;
        float toGoal = perpendicular <= radiusSquared
            ? projection - Mathf.Sqrt(Mathf.Max(0f, radiusSquared - perpendicular)) : float.PositiveInfinity;
        bool entersGoal = toGoal >= 0f && toGoal <= StepLength;
        next = from + direction * (entersGoal ? Mathf.Min(StepLength, toGoal + .0001f) : StepLength);
        if (!SegmentClear(from, next))
        {
            next = from;
            reached = false;
            return false;
        }
        reached = entersGoal;
        return true;
    }

    public PolicyState Observe(Vector2 position, bool legacy, bool withFeatures)
    {
        int x = Mathf.Clamp(Mathf.FloorToInt(position.x * 2f), 0, Width * 2 - 1);
        int z = Mathf.Clamp(Mathf.FloorToInt(position.y * 2f), 0, Depth * 2 - 1);
        float bearing = GoalAngle(position);
        float[] values = null;
        if (withFeatures)
        {
            values = new float[ObservationCount];
            values[0] = position.x / Width;
            values[1] = position.y / Depth;
            values[2] = (Goal.x - position.x) / Width;
            values[3] = (Goal.y - position.y) / Depth;
            for (int a = 0; a < ActionCount; a++)
            {
                float angle = legacy ? LegacyAngle(a) : RelativeAngle(bearing, a);
                values[4 + a] = SegmentClear(position, position + Direction(angle) * StepLength) ? 0f : 1f;
            }
        }
        return new PolicyState(z * Width * 2 + x, bearing, values);
    }

    public string MapKey()
    {
        var text = new StringBuilder();
        text.Append(Width).Append('/').Append(Depth);
        Append(text, Start.x); Append(text, Start.y); Append(text, Goal.x); Append(text, Goal.y);
        foreach (var obstacle in obstacles)
        {
            text.Append('/').Append((int)obstacle.Kind);
            Append(text, obstacle.Position.x); Append(text, obstacle.Position.y);
            Append(text, obstacle.Yaw); Append(text, obstacle.Scale);
        }
        return text.ToString();
    }

    static void Append(StringBuilder text, float value) =>
        text.Append('/').Append(value.ToString("R", CultureInfo.InvariantCulture));

    public static ContinuousMap Example(bool sealedMap)
    {
        if (sealedMap)
        {
            var separated = new ContinuousMap(6, 10);
            separated.TryObstacle(-1, new MapObstacle(ObstacleKind.Wall, new Vector2(3f, 5f), 0f, 1.86f), out _);
            return separated;
        }

        var maze = new ContinuousMap(14, 12);
        // 교대로 열린 가로 벽, 내부 가지와 막다른 통로.
        AddWall(maze, 2.6f, 3, 0, 1.6f);
        AddWall(maze, 7.7f, 3, 0, 1.6f);
        AddWall(maze, 6.35f, 6, 0, 1.48f);
        AddWall(maze, 11.4f, 6, 0, 1.6f);
        AddWall(maze, 2.65f, 9, 0, 1.65f);
        AddWall(maze, 7.75f, 9, 0, 1.6f);
        AddWall(maze, 4.6f, 4.1f, 90, .49f);
        AddWall(maze, 10.1f, 4f, 90, .54f);
        AddWall(maze, 5.5f, 6.97f, 90, .56f);
        AddWall(maze, 9.4f, 8.1f, 90, .52f);
        AddWall(maze, 6.4f, 1.9f, 90, .68f);
        maze.TryObstacle(-1, new MapObstacle(ObstacleKind.Column, new Vector2(11.9f, 8.5f)), out _);
        maze.TryObstacle(-1, new MapObstacle(ObstacleKind.Crate, new Vector2(1.9f, 4.7f), 24f), out _);
        maze.TryObstacle(-1, new MapObstacle(ObstacleKind.Rock, new Vector2(9.8f, 10.3f), -18f), out _);
        return maze;
    }

    static void AddWall(ContinuousMap map, float x, float z, float yaw, float scale) =>
        map.TryObstacle(-1, new MapObstacle(ObstacleKind.Wall, new Vector2(x, z), yaw, scale), out _);
}
