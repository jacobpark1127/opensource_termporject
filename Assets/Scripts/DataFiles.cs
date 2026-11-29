using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class DataFiles
{
    public static void Save<T>(string name, T value)
    {
        string folder = Path.Combine(Application.persistentDataPath, "Technyong");
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, name + ".json");
        string temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonUtility.ToJson(value, true));
        if (File.Exists(path)) File.Delete(path);
        File.Move(temporary, path);
    }

    public static T Load<T>(string name) where T : class
    {
        string file = Path.Combine(Application.persistentDataPath, "Technyong", name + ".json");
        if (!File.Exists(file)) throw new InvalidDataException("아직 저장된 항목이 없습니다.");
        T value = JsonUtility.FromJson<T>(File.ReadAllText(file));
        if (value == null) throw new InvalidDataException("저장 데이터의 형식을 읽을 수 없습니다.");
        return value;
    }

    public static bool ValidNumbers(float[] values, int size, float limit)
    {
        if (values == null || values.Length != size) return false;
        foreach (float value in values)
            if (!Finite(value) || Mathf.Abs(value) > limit) return false;
        return true;
    }

    public static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
}

[Serializable]
public sealed class MapData
{
    [Serializable]
    sealed class Item
    {
        public ObstacleKind kind;
        public Vector2 position;
        public float yaw, scale;
    }

    public int version = 1, width, depth;
    public Vector2 start, goal;
    [SerializeField] List<Item> obstacles = new List<Item>();

    public static MapData Capture(ContinuousMap map)
    {
        var data = new MapData { width = map.Width, depth = map.Depth, start = map.Start, goal = map.Goal };
        foreach (var item in map.Obstacles)
            data.obstacles.Add(new Item { kind = item.Kind, position = item.Position, yaw = item.Yaw, scale = item.Scale });
        return data;
    }

    public ContinuousMap Restore()
    {
        if (version != 1 || width < ContinuousMap.MinSize || width > ContinuousMap.MaxSize ||
            depth < ContinuousMap.MinSize || depth > ContinuousMap.MaxSize || obstacles == null ||
            obstacles.Count > ContinuousMap.MaxObstacles)
            throw new InvalidDataException("맵 크기 또는 저장 형식이 맞지 않습니다.");
        var map = new ContinuousMap(width, depth);
        if (!map.RestoreEndpoints(start, goal))
            throw new InvalidDataException("출발지 또는 목적지가 잘못되었습니다.");
        foreach (var entry in obstacles)
        {
            if (entry == null || !Enum.IsDefined(typeof(ObstacleKind), entry.kind) ||
                !DataFiles.Finite(entry.yaw) || !DataFiles.Finite(entry.scale) || entry.scale < .5f || entry.scale > 2f ||
                !map.TryObstacle(-1, new MapObstacle(entry.kind, entry.position, entry.yaw, entry.scale), out _))
                throw new InvalidDataException("맵에 잘못된 장애물 데이터가 있습니다.");
        }
        return map;
    }
}

[Serializable]
public sealed class NavigationModel
{
    public int version = 1;
    public string space = "continuous-relative-v1";
    public string mapKey;
    public LearningMethod method;
    public int maxSteps;
    public int bins;
    public float[] parameters;
    public bool legacyAngles, cardinalOnly;

    public static NavigationModel Capture(LearningPolicy policy, LearningMethod method, ContinuousMap map,
        int maxSteps, bool legacy = false, bool onlyCardinal = false)
    {
        var data = new NavigationModel
        {
            method = method, mapKey = map.MapKey(), maxSteps = maxSteps,
            legacyAngles = legacy, cardinalOnly = onlyCardinal
        };
        if (policy is TabularPolicy table)
        {
            data.bins = table.Bins;
            data.parameters = table.Export();
        }
        else data.parameters = (float[])policy.Network.Parameters.Clone();
        return data;
    }

    public void Validate()
    {
        if (version != 1 || space != "continuous-relative-v1" ||
            !Enum.IsDefined(typeof(LearningMethod), method) || maxSteps < 1 || maxSteps > 500 ||
            string.IsNullOrEmpty(mapKey) || (method == LearningMethod.QLearning && (bins < 144 || bins > 16384)) ||
            !DataFiles.ValidNumbers(parameters, method == LearningMethod.QLearning ? bins * 8 : QNetwork.ParameterCount,
                1000000f))
            throw new InvalidDataException("저장한 학습한 AI 길찾기 모델의 알고리즘·공간·파라미터 형식이 맞지 않습니다.");
    }

    public LearningPolicy CreatePolicy(ContinuousMap map)
    {
        Validate();
        if (method == LearningMethod.QLearning && (mapKey != map.MapKey() || bins != map.FineBinCount))
            throw new InvalidDataException("Q-learning 좌표표는 학습한 맵에서만 불러올 수 있습니다.");
        var settings = new LearningSettings();
        LearningPolicy policy;
        if (method == LearningMethod.QLearning)
        {
            var table = new TabularPolicy(settings, new System.Random(1), map.FineBinCount);
            table.Import(parameters);
            policy = table;
        }
        else
        {
            settings.InitialParameters = parameters;
            policy = method == LearningMethod.Dqn
                ? new DqnTrainer(settings, new System.Random(1), legacyAngles, cardinalOnly ? 4 : 8)
                : LearningPolicy.Create(method, settings, map, new System.Random(1));
        }

        return policy;
    }

    public bool TryRoute(ContinuousMap map, out List<Vector2> route, out string reason)
    {
        Validate();
        route = new List<Vector2> { map.Start };
        if (method == LearningMethod.QLearning && (mapKey != map.MapKey() || bins != map.FineBinCount))
        {
            reason = "Q-learning 좌표표는 학습한 맵에서만 사용할 수 있습니다. 길찾기에서 같은 맵을 불러와 학습하세요.";
            return false;
        }

        var policy = CreatePolicy(map);
        var position = map.Start;
        for (int i = 0; i < maxSteps; i++)
        {
            var action = policy.Choose(map.Observe(position, legacyAngles, policy.Network != null), false);
            if (!map.Step(position, action.Angle, out position, out bool reached)) continue;
            route.Add(position);
            if (!reached) continue;
            if (map.SegmentClear(position, map.Goal)) route.Add(map.Goal);
            reason = mapKey == map.MapKey() ? "" : "다른 맵에서 학습한 모델을 현재 코스에서 다시 평가했습니다.";
            return true;
        }
        reason = "선택한 학습한 AI 길찾기 모델이 코스 목적지에 도달하는 경로를 만들지 못했습니다.";
        return false;
    }
}
