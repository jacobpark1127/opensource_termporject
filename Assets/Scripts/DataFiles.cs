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
                !DataFiles.Finite(entry.yaw) || !DataFiles.Finite(entry.scale) || entry.scale < .25f || entry.scale > 2.5f ||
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

    bool MatchesMapKey(ContinuousMap map) =>
        mapKey == map.MapKey() || mapKey == RunningCourse.MapWithoutHurdles(map).MapKey();

    static ContinuousMap MapForNavigation(ContinuousMap map)
    {
        foreach (var obs in map.Obstacles)
            if (obs.Kind == ObstacleKind.Hurdle)
                return RunningCourse.MapWithoutHurdles(map);
        return map;
    }

    public LearningPolicy CreatePolicy(ContinuousMap map)
    {
        Validate();
        var evalMap = MapForNavigation(map);
        if (method == LearningMethod.QLearning && (!MatchesMapKey(map) || bins != evalMap.FineBinCount))
            throw new InvalidDataException(
                "Q-learning은 학습한 맵과 구조가 같아야 합니다. 길찾기 → 맵 편집에서 '최종 코스 맵 불러오기'로 학습하거나, DQN·REINFORCE 또는 추천 AI를 사용하세요.");
        var settings = new LearningSettings();
        LearningPolicy policy;
        if (method == LearningMethod.QLearning)
        {
            var table = new TabularPolicy(settings, new System.Random(1), evalMap.FineBinCount);
            table.Import(parameters);
            policy = table;
        }
        else
        {
            settings.InitialParameters = parameters;
            policy = method == LearningMethod.Dqn
                ? new DqnTrainer(settings, new System.Random(1), legacyAngles, cardinalOnly ? 4 : 8)
                : LearningPolicy.Create(method, settings, evalMap, new System.Random(1));
        }

        return policy;
    }

    public bool TryRoute(ContinuousMap map, out List<Vector2> route, out string reason)
    {
        Validate();
        var evalMap = MapForNavigation(map);
        route = new List<Vector2> { evalMap.Start };
        if (method == LearningMethod.QLearning && (!MatchesMapKey(map) || bins != evalMap.FineBinCount))
        {
            reason = "Q-learning은 학습한 맵과 구조가 같아야 합니다. 길찾기 → 맵 편집에서 '최종 코스 맵 불러오기'로 학습하거나, DQN·REINFORCE 또는 추천 AI를 사용하세요.";
            return false;
        }

        var policy = CreatePolicy(evalMap);
        int actionCount = cardinalOnly ? 4 : ContinuousMap.ActionCount;
        int stepBudget = Mathf.Max(maxSteps, 160);
        var recentPositions = new List<Vector2>(stepBudget + 1) { evalMap.Start };
        var visitCounts = new int[evalMap.BinCount];
        visitCounts[evalMap.Observe(evalMap.Start, false, false).Bin] = 1;
        var ranked = new int[actionCount];
        float[] scoreScratch = policy.Network != null ? new float[actionCount] : null;
        float[] geodesic = null;

        var position = evalMap.Start;
        for (int step = 0; step < stepBudget; step++)
        {
            var obs = evalMap.Observe(position, legacyAngles, policy.Network != null);
            if (policy.Network != null)
            {
                var predicted = policy.Network.Predict(obs.Features);
                for (int a = 0; a < actionCount; a++)
                {
                    ranked[a] = a;
                    scoreScratch[a] = predicted[a];
                }
                // Q값·정책 점수 내림차순으로 후보 행동 정렬
                for (int a = 1; a < actionCount; a++)
                {
                    int key = ranked[a];
                    float keyScore = scoreScratch[key];
                    int j = a - 1;
                    while (j >= 0 && scoreScratch[ranked[j]] < keyScore)
                    {
                        ranked[j + 1] = ranked[j];
                        j--;
                    }
                    ranked[j + 1] = key;
                }
            }
            else
            {
                int preferred = Mathf.Clamp(policy.Choose(obs, false).Choice, 0, actionCount - 1);
                ranked[0] = preferred;
                int cursor = 1;
                for (int a = 0; a < actionCount; a++)
                    if (a != preferred) ranked[cursor++] = a;
            }

            bool chosen = false;
            bool chosenReached = false;
            Vector2 chosenNext = position;
            int chosenBin = -1;

            // 1단계: 정책 점수 순으로 막히지 않고 직전 2~4스텝 왕복 및 재방문이 아닌 유효 행동 선택
            for (int r = 0; r < actionCount; r++)
            {
                int a = ranked[r];
                float angle = legacyAngles ? ContinuousMap.LegacyAngle(a) : ContinuousMap.RelativeAngle(obs.Bearing, a);
                if (!evalMap.Step(position, angle, out var cand, out bool candReached)) continue;
                int candBin = evalMap.Observe(cand, false, false).Bin;
                if (candReached)
                {
                    chosen = true;
                    chosenReached = true;
                    chosenNext = cand;
                    chosenBin = candBin;
                    break;
                }
                if (!IsRecentBacktrack(recentPositions, cand) && visitCounts[candBin] == 0)
                {
                    chosen = true;
                    chosenNext = cand;
                    chosenBin = candBin;
                    break;
                }
            }

            // 2단계: 타 맵 전이 중 장애물/왕복 루프에 걸린 경우 차선 유효 행동으로 탈출
            if (!chosen)
            {
                if (geodesic == null) geodesic = evalMap.GeodesicPotential();
                int bestRank = int.MaxValue;
                int bestVisits = int.MaxValue;
                float bestGeo = float.PositiveInfinity;
                bool bestAvoidsBacktrack = false;

                for (int r = 0; r < actionCount; r++)
                {
                    int a = ranked[r];
                    float angle = legacyAngles ? ContinuousMap.LegacyAngle(a) : ContinuousMap.RelativeAngle(obs.Bearing, a);
                    if (!evalMap.Step(position, angle, out var cand, out bool candReached)) continue;
                    int candBin = evalMap.Observe(cand, false, false).Bin;
                    if (candReached)
                    {
                        chosen = true;
                        chosenReached = true;
                        chosenNext = cand;
                        chosenBin = candBin;
                        break;
                    }

                    bool avoidsBacktrack = !IsRecentBacktrack(recentPositions, cand);
                    int v = visitCounts[candBin];
                    float g = geodesic[candBin];

                    bool better = !chosen
                        || (avoidsBacktrack && !bestAvoidsBacktrack)
                        || (avoidsBacktrack == bestAvoidsBacktrack &&
                            (v < bestVisits
                             || (v == bestVisits && g + 1e-3f < bestGeo)
                             || (v == bestVisits && Mathf.Abs(g - bestGeo) <= 1e-3f && r < bestRank)));
                    if (better)
                    {
                        chosen = true;
                        chosenNext = cand;
                        chosenBin = candBin;
                        bestAvoidsBacktrack = avoidsBacktrack;
                        bestVisits = v;
                        bestGeo = g;
                        bestRank = r;
                    }
                }
            }

            if (!chosen) break;
            position = chosenNext;
            route.Add(position);
            recentPositions.Add(position);
            if (chosenBin >= 0) visitCounts[chosenBin]++;

            if (!chosenReached) continue;
            if (evalMap.SegmentClear(position, evalMap.Goal) && Vector2.Distance(position, evalMap.Goal) > .05f)
                route.Add(evalMap.Goal);
            reason = MatchesMapKey(map) ? "" : "다른 맵에서 학습한 모델을 현재 코스에서 다시 평가했습니다.";
            return true;
        }
        reason = "선택한 학습한 AI 길찾기 모델이 코스 목적지에 도달하는 경로를 만들지 못했습니다.";
        return false;
    }

    static bool IsRecentBacktrack(List<Vector2> recent, Vector2 candidate)
    {
        int start = Mathf.Max(0, recent.Count - 4);
        for (int i = start; i < recent.Count; i++)
            if (Vector2.Distance(recent[i], candidate) < .42f)
                return true;
        return false;
    }
}
