using System.Collections.Generic;
using UnityEngine;

public readonly struct HurdleCrossing
{
    public readonly int HurdleIndex;
    public readonly int LaunchWaypointIndex;
    public readonly Vector2 Center;
    public readonly Vector2 Direction;
    public readonly Vector2 Approach;
    public readonly Vector2 Exit;

    public HurdleCrossing(int hurdleIndex, int launchWaypointIndex, Vector2 center, Vector2 direction,
        Vector2 approach, Vector2 exit)
    {
        HurdleIndex = hurdleIndex;
        LaunchWaypointIndex = launchWaypointIndex;
        Center = center;
        Direction = direction;
        Approach = approach;
        Exit = exit;
    }
}

public static class RunningCourse
{
    public const float HurdleHeight = .18f;
    const float CourseCornerPadding = .12f;

    sealed class CachedAiRoute
    {
        public List<Vector2> Route;
        public List<HurdleCrossing> Crossings;
    }

    static readonly Dictionary<string, CachedAiRoute> aiRouteCache = new Dictionary<string, CachedAiRoute>();

    public static ContinuousMap CreateMap(int preset = 0)
    {
        if (preset == 1)
        {
            // 추천 코스 2: 양 갈래 통로 + 중앙 허들 + 후반부 S자 회피 코스
            var fork = new ContinuousMap(12, 16);
            fork.TryEndpoint(new Vector2(6f, 1.3f), true, out _);
            fork.TryEndpoint(new Vector2(6f, 14.7f), false, out _);
            Add(fork, ObstacleKind.Column, 6f, 4.1f, 0f, 1.15f);
            Add(fork, ObstacleKind.Crate, 2.75f, 5.45f, 16f, 1.05f);
            Add(fork, ObstacleKind.Crate, 9.25f, 5.45f, -16f, 1.05f);
            Add(fork, ObstacleKind.Wall, 1.95f, 8.5f, 0f, 1.20f);
            Add(fork, ObstacleKind.Wall, 10.05f, 8.5f, 0f, 1.20f);
            Add(fork, ObstacleKind.Hurdle, 6f, 8.5f, 0f, 1.25f);
            Add(fork, ObstacleKind.Rock, 3.85f, 11.75f, 18f, 1.05f);
            Add(fork, ObstacleKind.Wall, 8.15f, 12.1f, -18f, .85f);
            return fork;
        }

        // 추천 코스 1: 기본 장애물 달리기 코스 (동적 허들 장애물 포함)
        var map = new ContinuousMap(10, 16);
        map.TryEndpoint(new Vector2(5f, 1.25f), true, out _);
        map.TryEndpoint(new Vector2(5f, 14.6f), false, out _);
        Add(map, ObstacleKind.Wall, 1.74f, 8f, 0f, 1.08f);
        Add(map, ObstacleKind.Wall, 8.26f, 8f, 0f, 1.08f);
        Add(map, ObstacleKind.Hurdle, 5f, 8f, 0f, 1f);
        Add(map, ObstacleKind.Wall, 3.45f, 4.15f, 0f, .90f);
        Add(map, ObstacleKind.Wall, 7.24f, 11.8f, 0f, .95f);
        Add(map, ObstacleKind.Crate, 1.8f, 5.6f, 21f, 1.1f);
        Add(map, ObstacleKind.Crate, 8.15f, 10.4f, -19f, 1f);
        Add(map, ObstacleKind.Column, 7.4f, 3.55f, 0f, 1f);
        Add(map, ObstacleKind.Rock, 2.4f, 12.8f, 0f, 1.2f);
        return map;
    }

    static void Add(ContinuousMap map, ObstacleKind kind, float x, float z, float yaw, float scale) =>
        map.TryObstacle(-1, new MapObstacle(kind, new Vector2(x, z), yaw, scale), out _);

    public static ContinuousMap MapWithoutHurdles(ContinuousMap map)
    {
        var copy = new ContinuousMap(map.Width, map.Depth);
        copy.RestoreEndpoints(map.Start, map.Goal);
        foreach (var obs in map.Obstacles)
            if (obs.Kind != ObstacleKind.Hurdle)
                copy.TryObstacle(-1, obs, out _);
        return copy;
    }

    static void CrossingPoints(MapObstacle hurdle, int dirSign, CharacterKind character,
        out Vector2 approach, out Vector2 exit, out Vector2 align, out Vector2 preLaunch, out Vector2 dir)
    {
        float halfDepth = hurdle.HalfSize.y;
        float launchOffset = halfDepth + (character == CharacterKind.Technyong ? .155f : .395f);
        float exitOffset = halfDepth + (character == CharacterKind.Technyong ? .37f : .39f);
        float alignOffset = launchOffset + 1.35f;
        approach = hurdle.ToWorld(new Vector2(0f, -dirSign * launchOffset));
        exit = hurdle.ToWorld(new Vector2(0f, dirSign * exitOffset));
        align = hurdle.ToWorld(new Vector2(0f, -dirSign * alignOffset));
        preLaunch = hurdle.ToWorld(new Vector2(0f, -dirSign * (halfDepth + ContinuousMap.Radius + .06f)));
        dir = (exit - approach).normalized;
    }

    // 최종 장애물 달리기용 '추천 AI 길찾기': 선택한 RL 알고리즘(Q-learning / DQN / REINFORCE)으로 현재 맵 경로를 즉시 산출한다.
    public static bool RecommendedAiRoute(ContinuousMap map, LearningMethod method,
        out List<Vector2> route, out List<HurdleCrossing> crossings,
        CharacterKind character = CharacterKind.Technyong)
    {
        route = new List<Vector2>();
        crossings = new List<HurdleCrossing>();
        string cacheKey = $"{map.MapKey()}|{(int)method}|{(int)character}";
        if (aiRouteCache.TryGetValue(cacheKey, out var cached))
        {
            route.AddRange(cached.Route);
            crossings.AddRange(cached.Crossings);
            return true;
        }

        var openMap = MapWithoutHurdles(map);
        var geo = openMap.GeodesicPotential();
        var settings = FastCourseAiSettings(method);
        var rng = new System.Random(101 + (int)method * 37);
        var policy = LearningPolicy.Create(method, settings, openMap, rng);
        float shapeScale = Mathf.Clamp(settings.GoalReward * .055f, 0f, 1.8f);
        List<Vector2> bestAiPath = null;
        float bestAiLen = float.PositiveInfinity;

        for (int ep = 1; ep <= settings.Episodes; ep++)
        {
            var pos = openMap.Start;
            var obs = openMap.Observe(pos, false, policy.Network != null);
            var visits = new int[openMap.BinCount];
            visits[obs.Bin] = 1;
            bool epReached = false;

            for (int step = 1; step <= settings.MaxSteps; step++)
            {
                var action = policy.Choose(obs, true);
                bool moved = openMap.Step(pos, action.Angle, out var next, out bool reached);
                float reward = moved ? settings.MoveReward * Vector2.Distance(pos, next)
                    : settings.MoveReward + settings.CollisionPenalty;
                if (reached) { reward += settings.GoalReward; epReached = true; }
                var nextObs = moved ? openMap.Observe(next, false, policy.Network != null) : obs;
                float shaped = reward;
                if (moved)
                {
                    int v = ++visits[nextObs.Bin];
                    float curD = geo[obs.Bin], nextD = geo[nextObs.Bin];
                    if (!float.IsPositiveInfinity(curD) && !float.IsPositiveInfinity(nextD))
                        shaped += (curD - nextD) * shapeScale;
                    if (v > 1) shaped -= .18f * Mathf.Min(v - 1, 3);
                }
                else
                {
                    visits[obs.Bin]++;
                    if (method == LearningMethod.QLearning) shaped -= .15f;
                }
                bool done = reached || step == settings.MaxSteps;
                policy.Observe(obs, action, shaped, nextObs, done);
                obs = nextObs;
                pos = next;
                if (done) break;
            }
            policy.EndEpisode();

            if ((epReached && bestAiPath == null) ||
                (ep >= settings.Episodes / 3 && (ep % 20 == 0 || ep == settings.Episodes)))
            {
                var eval = EvaluatePolicyPath(openMap, policy, settings.MaxSteps, out bool reachedEval);
                if (reachedEval)
                {
                    float len = PathLength(eval);
                    if (len < bestAiLen)
                    {
                        bestAiLen = len;
                        bestAiPath = eval;
                    }
                }
            }
        }

        if (bestAiPath == null)
        {
            var finalEval = EvaluatePolicyPath(openMap, policy, settings.MaxSteps, out bool reachedFinal);
            if (reachedFinal) bestAiPath = finalEval;
        }
        if (bestAiPath == null || bestAiPath.Count < 2) return false;

        // RL 경로의 미세 지그재그를 시야선으로 정리하면서 AI가 선택한 분기 방향은 그대로 유지한다.
        var smoothed = SmoothPolyline(openMap, bestAiPath);
        if (!WithHurdle(map, smoothed, out route, out crossings, character))
            return false;

        if (aiRouteCache.Count > 24) aiRouteCache.Clear();
        aiRouteCache[cacheKey] = new CachedAiRoute
        {
            Route = new List<Vector2>(route),
            Crossings = new List<HurdleCrossing>(crossings)
        };
        return true;
    }

    static LearningSettings FastCourseAiSettings(LearningMethod method)
    {
        var rec = LearningSettings.Recommended(method);
        switch (method)
        {
            case LearningMethod.QLearning:
                rec.Episodes = 360;
                rec.MaxSteps = 160;
                rec.EpsilonDecay = .986f;
                break;
            case LearningMethod.Dqn:
                rec.Episodes = 280;
                rec.MaxSteps = 160;
                rec.EpsilonDecay = .984f;
                break;
            default:
                rec.Episodes = 320;
                rec.MaxSteps = 160;
                rec.EpsilonDecay = .985f;
                break;
        }
        return rec;
    }

    static List<Vector2> EvaluatePolicyPath(ContinuousMap map, LearningPolicy policy, int maxSteps, out bool reached)
    {
        var pts = new List<Vector2> { map.Start };
        var pos = map.Start;
        reached = false;
        for (int i = 0; i < maxSteps; i++)
        {
            var action = policy.Choose(map.Observe(pos, false, policy.Network != null), false);
            if (!map.Step(pos, action.Angle, out var next, out bool hitGoal)) continue;
            pts.Add(next);
            pos = next;
            if (!hitGoal) continue;
            if (map.SegmentClear(pos, map.Goal) && Vector2.Distance(pos, map.Goal) > .05f) pts.Add(map.Goal);
            reached = true;
            break;
        }
        return pts;
    }

    public static List<Vector2> SmoothPolyline(ContinuousMap openMap, List<Vector2> raw)
    {
        if (raw.Count <= 2) return new List<Vector2>(raw);
        var result = new List<Vector2> { raw[0] };
        int anchor = 0;
        while (anchor < raw.Count - 1)
        {
            int farthest = anchor + 1;
            for (int probe = raw.Count - 1; probe > anchor + 1; probe--)
            {
                if (SegmentClearWithMargin(openMap, raw[anchor], raw[probe], CourseCornerPadding))
                {
                    farthest = probe;
                    break;
                }
            }
            result.Add(raw[farthest]);
            anchor = farthest;
        }

        // RL 경로의 중간 꼭짓점이 장애물 모서리에 너무 바짝 붙어 있으면 물리 보행 여유(CourseCornerPadding)를 확보한다.
        for (int i = 1; i < result.Count - 1; i++)
        {
            if (PointClearWithMargin(openMap, result[i], CourseCornerPadding)) continue;
            Vector2 best = result[i];
            float bestMinClear = NearestObstacleMargin(openMap, result[i]);
            foreach (float r in new[] { .16f, .26f })
            for (int d = 0; d < 8; d++)
            {
                float ang = d * Mathf.PI * .25f;
                Vector2 cand = result[i] + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
                if (!openMap.PointClear(cand)) continue;
                if (!openMap.SegmentClear(result[i - 1], cand) || !openMap.SegmentClear(cand, result[i + 1])) continue;
                float c = NearestObstacleMargin(openMap, cand);
                if (c > bestMinClear)
                {
                    bestMinClear = c;
                    best = cand;
                }
            }
            result[i] = best;
        }
        return result;
    }

    static bool PointClearWithMargin(ContinuousMap map, Vector2 p, float extraMargin)
    {
        if (!map.PointClear(p)) return false;
        float margin = ContinuousMap.Radius + extraMargin;
        for (int i = 0; i < map.Obstacles.Count; i++)
            if (map.Obstacles[i].Intersects(p, p, margin)) return false;
        return true;
    }

    static float NearestObstacleMargin(ContinuousMap map, Vector2 p)
    {
        float best = Mathf.Min(Mathf.Min(p.x, map.Width - p.x), Mathf.Min(p.y, map.Depth - p.y));
        for (int i = 0; i < map.Obstacles.Count; i++)
        {
            var obs = map.Obstacles[i];
            Vector2 local = obs.ToLocal(p);
            Vector2 over = new Vector2(Mathf.Max(0f, Mathf.Abs(local.x) - obs.HalfSize.x),
                Mathf.Max(0f, Mathf.Abs(local.y) - obs.HalfSize.y));
            best = Mathf.Min(best, over.magnitude);
        }
        return best;
    }

    static bool SegmentClearWithMargin(ContinuousMap map, Vector2 from, Vector2 to, float extraMargin, int ignoreIndex = -1)
    {
        if (ignoreIndex >= 0)
        {
            if (!map.SegmentClearIgnoring(from, to, ignoreIndex)) return false;
        }
        else if (!map.SegmentClear(from, to)) return false;

        float margin = ContinuousMap.Radius + extraMargin;
        for (int i = 0; i < map.Obstacles.Count; i++)
            if (i != ignoreIndex && map.Obstacles[i].Intersects(from, to, margin)) return false;
        return true;
    }

    public static bool PreparedRoute(ContinuousMap map, SearchMethod method,
        out List<Vector2> route, out List<HurdleCrossing> crossings,
        CharacterKind character = CharacterKind.Technyong)
    {
        route = new List<Vector2>();
        crossings = new List<HurdleCrossing>();

        var hurdleIndices = new List<int>();
        for (int i = 0; i < map.Obstacles.Count; i++)
            if (map.Obstacles[i].Kind == ObstacleKind.Hurdle) hurdleIndices.Add(i);

        // 1) 허들이 없거나 허들을 우회해서 도착 가능한 일반 경로 확인
        var direct = VisibilitySearch.Find(map, method, CourseCornerPadding).Path;
        if (hurdleIndices.Count == 0)
        {
            if (direct.Count < 2) return false;
            route.AddRange(direct);
            return true;
        }

        // 2) 허들을 넘는 최단 경로 탐색 (우회 경로가 있으면 비교, 아니면 허들 점프 경로 생성)
        float bestLength = float.PositiveInfinity;
        List<Vector2> bestRoute = null;
        List<HurdleCrossing> bestCrossings = null;

        if (direct.Count >= 2)
        {
            bestLength = PathLength(direct);
            bestRoute = direct;
            bestCrossings = new List<HurdleCrossing>();
        }

        foreach (int hi in hurdleIndices)
        {
            var hurdle = map.Obstacles[hi];
            foreach (int dirSign in new[] { 1, -1 })
            {
                CrossingPoints(hurdle, dirSign, character, out var approach, out var exit, out var align, out var preLaunch, out var dir);
                if (!map.PointClearIgnoring(approach, hi) || !map.PointClearIgnoring(exit, hi) ||
                    !map.SegmentClearIgnoring(approach, exit, hi)) continue;

                Vector2 entryTarget = map.PointClear(align) && map.SegmentClearIgnoring(align, approach, hi) ? align :
                    (map.PointClear(preLaunch) && map.SegmentClearIgnoring(preLaunch, approach, hi) ? preLaunch : approach);
                var firstMap = MapData.Capture(map).Restore();
                var secondMap = MapData.Capture(map).Restore();
                if (!firstMap.RestoreEndpoints(map.Start, entryTarget) || !secondMap.RestoreEndpoints(exit, map.Goal)) continue;

                var wayIn = VisibilitySearch.Find(firstMap, method, CourseCornerPadding).Path;
                var wayOut = VisibilitySearch.Find(secondMap, method, CourseCornerPadding).Path;
                if (wayIn.Count < 2 || wayOut.Count < 2) continue;

                var candidate = new List<Vector2>(wayIn);
                int launchIndex;
                if (entryTarget != approach)
                {
                    launchIndex = candidate.Count;
                    candidate.Add(approach);
                }
                else
                {
                    launchIndex = candidate.Count - 1;
                }
                candidate.AddRange(wayOut);
                float len = PathLength(candidate);
                if (len < bestLength)
                {
                    bestLength = len;
                    bestRoute = candidate;
                    bestCrossings = new List<HurdleCrossing>
                    {
                        new HurdleCrossing(hi, launchIndex, hurdle.Position, dir, approach, exit)
                    };
                }
            }
        }

        if (bestRoute == null && hurdleIndices.Count > 1)
            TryChainHurdles(map, hurdleIndices, method, character, out bestRoute, out bestCrossings);

        if (bestRoute == null) return false;
        route = bestRoute;
        crossings = bestCrossings ?? new List<HurdleCrossing>();
        return true;
    }

    static bool TryChainHurdles(ContinuousMap map, List<int> hurdleIndices, SearchMethod method,
        CharacterKind character, out List<Vector2> route, out List<HurdleCrossing> crossings)
    {
        route = new List<Vector2>();
        crossings = new List<HurdleCrossing>();
        Vector2 goalDir = (map.Goal - map.Start).normalized;
        hurdleIndices.Sort((a, b) =>
            Vector2.Dot(map.Obstacles[a].Position - map.Start, goalDir)
            .CompareTo(Vector2.Dot(map.Obstacles[b].Position - map.Start, goalDir)));

        Vector2 current = map.Start;
        for (int idx = 0; idx < hurdleIndices.Count; idx++)
        {
            int hi = hurdleIndices[idx];
            var hurdle = map.Obstacles[hi];
            int dirSign = Vector2.Dot(hurdle.ToWorld(Vector2.up) - hurdle.Position, map.Goal - current) >= 0f ? 1 : -1;
            CrossingPoints(hurdle, dirSign, character, out var approach, out var exit, out var align, out var preLaunch, out var dir);
            if (!map.PointClearIgnoring(approach, hi) || !map.PointClearIgnoring(exit, hi) ||
                !map.SegmentClearIgnoring(approach, exit, hi)) return false;

            Vector2 entryTarget = map.PointClear(align) && map.SegmentClearIgnoring(align, approach, hi) ? align : preLaunch;
            var segMap = MapData.Capture(map).Restore();
            if (!segMap.RestoreEndpoints(current, entryTarget)) return false;
            var seg = VisibilitySearch.Find(segMap, method, CourseCornerPadding).Path;
            if (seg.Count < 2) return false;

            if (route.Count == 0) route.AddRange(seg);
            else for (int k = 1; k < seg.Count; k++) route.Add(seg[k]);

            int launchIndex = route.Count;
            route.Add(approach);
            route.Add(exit);
            crossings.Add(new HurdleCrossing(hi, launchIndex, hurdle.Position, dir, approach, exit));
            current = exit;
        }

        var lastMap = MapData.Capture(map).Restore();
        if (!lastMap.RestoreEndpoints(current, map.Goal)) return false;
        var tail = VisibilitySearch.Find(lastMap, method, CourseCornerPadding).Path;
        if (tail.Count < 2) return false;
        for (int k = 1; k < tail.Count; k++) route.Add(tail[k]);
        return true;
    }

    // 학습한 AI / 추천 AI 길찾기 경로에 낮은 허들이 놓인 경우 정렬 지점(align)과 도약·착지 지점을 동적으로 삽입한다.
    public static bool WithHurdle(ContinuousMap map, IReadOnlyList<Vector2> path,
        out List<Vector2> route, out List<HurdleCrossing> crossings,
        CharacterKind character = CharacterKind.Technyong)
    {
        route = new List<Vector2>();
        crossings = new List<HurdleCrossing>();
        if (path == null || path.Count < 2) return false;

        var hurdleIndices = new List<int>();
        for (int i = 0; i < map.Obstacles.Count; i++)
            if (map.Obstacles[i].Kind == ObstacleKind.Hurdle) hurdleIndices.Add(i);

        if (hurdleIndices.Count == 0)
        {
            route.AddRange(path);
            return true;
        }

        route.Add(path[0]);
        var handled = new HashSet<int>();
        for (int s = 1; s < path.Count; s++)
        {
            Vector2 from = route[route.Count - 1];
            Vector2 to = path[s];
            int hitHurdle = -1;
            float bestDist = float.PositiveInfinity;
            foreach (int hi in hurdleIndices)
            {
                if (handled.Contains(hi)) continue;
                if (map.Obstacles[hi].Intersects(from, to, ContinuousMap.Radius))
                {
                    float d = Vector2.Distance(from, map.Obstacles[hi].Position);
                    if (d < bestDist) { bestDist = d; hitHurdle = hi; }
                }
            }

            if (hitHurdle < 0)
            {
                if (SegmentClearWithMargin(map, from, to, CourseCornerPadding))
                {
                    route.Add(to);
                }
                else
                {
                    var segMap = MapData.Capture(map).Restore();
                    if (segMap.RestoreEndpoints(from, to))
                    {
                        var seg = VisibilitySearch.Find(segMap, SearchMethod.AStar, CourseCornerPadding).Path;
                        if (seg.Count >= 2)
                            for (int k = 1; k < seg.Count; k++) route.Add(seg[k]);
                        else
                            route.Add(to);
                    }
                    else
                    {
                        route.Add(to);
                    }
                }
                continue;
            }

            handled.Add(hitHurdle);
            var hurdle = map.Obstacles[hitHurdle];
            int dirSign = Vector2.Dot(hurdle.ToWorld(Vector2.up) - hurdle.Position, to - from) >= 0f ? 1 : -1;
            CrossingPoints(hurdle, dirSign, character, out var approach, out var exit, out var align, out var preLaunch, out var dir);
            if (!map.SegmentClearIgnoring(approach, exit, hitHurdle)) return false;

            // 직진 도약 안정화를 위해 align 지점을 우선 확보하고, 이미 align을 지나쳤거나 허들에 너무 가까운 앞선 웨이포인트는 되감는다.
            Vector2 entryTarget = map.PointClear(align) && map.SegmentClearIgnoring(align, approach, hitHurdle) ? align :
                (map.PointClear(preLaunch) && map.SegmentClearIgnoring(preLaunch, approach, hitHurdle) ? preLaunch : approach);

            float minDistFromHurdle = Vector2.Distance(entryTarget, hurdle.Position) + .35f;
            while (route.Count > 1)
            {
                Vector2 last = route[route.Count - 1];
                if (Vector2.Dot(last - entryTarget, dir) > -.25f || Vector2.Distance(last, hurdle.Position) < minDistFromHurdle)
                    route.RemoveAt(route.Count - 1);
                else
                    break;
            }
            from = route[route.Count - 1];

            if (entryTarget != approach)
            {
                if (SegmentClearWithMargin(map, from, entryTarget, CourseCornerPadding))
                {
                    if (Vector2.Distance(from, entryTarget) > .15f) route.Add(entryTarget);
                }
                else
                {
                    var bridgeMap = MapData.Capture(map).Restore();
                    if (bridgeMap.RestoreEndpoints(from, entryTarget))
                    {
                        var bridge = VisibilitySearch.Find(bridgeMap, SearchMethod.AStar, CourseCornerPadding).Path;
                        if (bridge.Count >= 2)
                            for (int k = 1; k < bridge.Count; k++) route.Add(bridge[k]);
                        else if (!map.SegmentClearIgnoring(from, approach, hitHurdle)) return false;
                    }
                    else if (!map.SegmentClearIgnoring(from, approach, hitHurdle)) return false;
                }
            }
            else if (!SegmentClearWithMargin(map, from, approach, CourseCornerPadding, hitHurdle))
            {
                var bridgeMap = MapData.Capture(map).Restore();
                if (!bridgeMap.RestoreEndpoints(from, approach)) return false;
                var bridge = VisibilitySearch.Find(bridgeMap, SearchMethod.AStar, CourseCornerPadding).Path;
                if (bridge.Count < 2) return false;
                for (int k = 1; k < bridge.Count; k++) route.Add(bridge[k]);
            }

            int nextIdx = s;
            while (nextIdx < path.Count - 1 &&
                   (hurdle.Intersects(exit, path[nextIdx], ContinuousMap.Radius) ||
                    Vector2.Dot(path[nextIdx] - exit, dir) < .25f))
                nextIdx++;

            int launchIndex = route.Count;
            route.Add(approach);
            route.Add(exit);
            crossings.Add(new HurdleCrossing(hitHurdle, launchIndex, hurdle.Position, dir, approach, exit));

            if (!SegmentClearWithMargin(map, exit, path[nextIdx], CourseCornerPadding, hitHurdle))
            {
                var tailMap = MapData.Capture(map).Restore();
                if (!tailMap.RestoreEndpoints(exit, path[nextIdx])) return false;
                var tail = VisibilitySearch.Find(tailMap, SearchMethod.AStar, CourseCornerPadding).Path;
                if (tail.Count < 2) return false;
                for (int k = 1; k < tail.Count; k++) route.Add(tail[k]);
                s = nextIdx;
            }
            else
            {
                s = nextIdx - 1;
            }
        }
        return route.Count >= 2;
    }

    static float PathLength(IReadOnlyList<Vector2> pts)
    {
        float total = 0f;
        for (int i = 1; i < pts.Count; i++) total += Vector2.Distance(pts[i - 1], pts[i]);
        return total;
    }
}
