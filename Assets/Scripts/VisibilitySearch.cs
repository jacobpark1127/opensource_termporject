using System.Collections.Generic;
using UnityEngine;

public enum SearchMethod { Dijkstra, DepthFirst, BreadthFirst, AStar }

public sealed class SearchResult
{
    public readonly List<Vector2> Path = new List<Vector2>();
    public int Expanded { get; internal set; }
}

public static class VisibilitySearch
{
    public static SearchResult Find(ContinuousMap map, SearchMethod method, float extraClearance = 0f)
    {
        var vertices = new List<Vector2> { map.Start, map.Goal };
        float pad = ContinuousMap.Radius + .025f + extraClearance;
        foreach (var obstacle in map.Obstacles)
        for (int i = 0; i < 4; i++)
        {
            var point = obstacle.Corner(i, pad);
            if (map.PointClear(point)) vertices.Add(point);
            else if (extraClearance > 0f)
            {
                var fallback = obstacle.Corner(i, ContinuousMap.Radius + .025f);
                if (map.PointClear(fallback)) vertices.Add(fallback);
            }
        }

        // 그래프 간선은 캐릭터의 반경을 고려한 직선 통과가 가능한 경우에만 만든다.
        var neighbours = new List<int>[vertices.Count];
        for (int i = 0; i < vertices.Count; i++) neighbours[i] = new List<int>();
        for (int i = 0; i < vertices.Count; i++)
        for (int j = i + 1; j < vertices.Count; j++)
        {
            if (!map.SegmentClear(vertices[i], vertices[j])) continue;
            neighbours[i].Add(j);
            neighbours[j].Add(i);
        }

        var parents = new int[vertices.Count];
        for (int i = 0; i < parents.Length; i++) parents[i] = -1;
        var result = new SearchResult();
        switch (method)
        {
            case SearchMethod.DepthFirst: DepthFirst(neighbours, parents, result); break;
            case SearchMethod.BreadthFirst: BreadthFirst(neighbours, parents, result); break;
            default: Weighted(vertices, neighbours, parents, result, method == SearchMethod.AStar); break;
        }

        if (parents[1] < 0) return result;
        for (int node = 1; node != 0; node = parents[node]) result.Path.Add(vertices[node]);
        result.Path.Add(vertices[0]);
        result.Path.Reverse();
        return result;
    }

    static void DepthFirst(List<int>[] edges, int[] parents, SearchResult result)
    {
        var stack = new Stack<(int node, int parent)>();
        stack.Push((0, 0));
        while (stack.Count > 0)
        {
            var (node, parent) = stack.Pop();
            if (parents[node] >= 0) continue;
            parents[node] = parent;
            result.Expanded++;
            if (node == 1) return;
            // 장애물 주변을 먼저 따라가도록 번호가 큰 이웃을 우선 방문한다.
            foreach (int next in edges[node])
                if (parents[next] < 0) stack.Push((next, node));
        }
    }

    static void BreadthFirst(List<int>[] edges, int[] parents, SearchResult result)
    {
        var queue = new Queue<int>();
        queue.Enqueue(0);
        parents[0] = 0;
        while (queue.Count > 0)
        {
            int node = queue.Dequeue();
            result.Expanded++;
            if (node == 1) return;
            foreach (int next in edges[node])
            {
                if (parents[next] >= 0) continue;
                parents[next] = node;
                queue.Enqueue(next);
            }
        }
    }

    static void Weighted(List<Vector2> vertices, List<int>[] edges, int[] parents, SearchResult result, bool aStar)
    {
        var distance = new float[parents.Length];
        var closed = new bool[parents.Length];
        for (int i = 1; i < distance.Length; i++) distance[i] = float.PositiveInfinity;
        parents[0] = 0;
        while (true)
        {
            int node = -1;
            float priority = float.PositiveInfinity;
            for (int i = 0; i < distance.Length; i++)
            {
                if (closed[i] || float.IsPositiveInfinity(distance[i])) continue;
                float cost = distance[i] + (aStar ? Vector2.Distance(vertices[i], vertices[1]) : 0f);
                if (cost >= priority) continue;
                priority = cost;
                node = i;
            }

            if (node < 0) return;
            closed[node] = true;
            result.Expanded++;
            if (node == 1) return;
            foreach (int next in edges[node])
            {
                float candidate = distance[node] + Vector2.Distance(vertices[node], vertices[next]);
                if (closed[next] || candidate >= distance[next]) continue;
                distance[next] = candidate;
                parents[next] = node;
            }
        }
    }
}

