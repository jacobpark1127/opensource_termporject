using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class SimulationWorld : MonoBehaviour
{
    readonly List<Material> materials = new List<Material>();
    readonly List<BoxCollider> obstacleHits = new List<BoxCollider>();
    readonly List<Transform> obstacleViews = new List<Transform>();
    GameObject technyongPrefab;
    CharacterKind currentCharacter;
    Material floorMaterial, borderMaterial, wallMaterial, wooden, column, rock, hurdleMaterial, metal;
    Transform character, floor, start, goal;
    Transform[] edges;
    LineRenderer beforeLine, resultLine, selectionLine;
    Shader surfaceShader, litShader;
    public MapCamera CameraControl { get; private set; }

    public void Build(GameObject prefab, Shader boardShader, CharacterKind initialCharacter = CharacterKind.Technyong)
    {
        technyongPrefab = prefab;
        surfaceShader = boardShader != null ? boardShader : Shader.Find("Universal Render Pipeline/Unlit");
        litShader = Shader.Find("Universal Render Pipeline/Lit");
        if (litShader == null && UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null)
            litShader = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.defaultShader;
        var cameraObject = new GameObject("Orbit camera", typeof(Camera));
        cameraObject.transform.SetParent(transform, false);
        CameraControl = new MapCamera(cameraObject.GetComponent<Camera>());

        floorMaterial = MaterialFor(new Color(.23f, .29f, .39f), true);
        borderMaterial = MaterialFor(new Color(.34f, .47f, .64f));
        wallMaterial = MaterialFor(new Color(.40f, .52f, .71f), true);
        wooden = MaterialFor(new Color(.70f, .41f, .23f), true);
        column = MaterialFor(new Color(.43f, .34f, .57f), true);
        rock = MaterialFor(new Color(.41f, .44f, .49f), true);
        hurdleMaterial = MaterialFor(new Color(.95f, .48f, .19f), true);
        metal = MaterialFor(new Color(.25f, .26f, .31f), true);
        floor = Primitive(PrimitiveType.Cube, "Continuous floor", transform, Vector3.zero, Vector3.one, floorMaterial);
        edges = new Transform[4];
        for (int i = 0; i < edges.Length; i++)
            edges[i] = Primitive(PrimitiveType.Cube, "Map edge", transform, Vector3.zero, Vector3.one, borderMaterial);
        start = MakeMarker("Start marker", new Color(.23f, .90f, .64f));
        goal = MakeMarker("Goal marker", new Color(1f, .50f, .27f));

        SetCharacterKind(initialCharacter);

        beforeLine = MakeLine("Before training", new Color(.26f, .78f, 1f), .044f);
        resultLine = MakeLine("Current route", new Color(1f, .38f, .65f), .062f);
        selectionLine = MakeLine("Selected footprint", new Color(1f, .83f, .35f), .052f);
    }

    public void SetCharacterKind(CharacterKind kind)
    {
        currentCharacter = kind;
        Vector3 prevPos = character != null ? character.position : Vector3.zero;
        Quaternion prevRot = character != null ? character.rotation : Quaternion.Euler(0, 155, 0);
        if (character != null) Destroy(character.gameObject);
        character = new GameObject(kind == CharacterKind.Human ? "사람" : "테크뇽").transform;
        character.SetParent(transform, false);
        TechnyongCharacter.CreateAvatar(kind, technyongPrefab, character);
        character.SetPositionAndRotation(prevPos, prevRot);
    }

    Material MaterialFor(Color color, bool lit = false)
    {
        var material = new Material(lit && litShader != null ? litShader : surfaceShader) { color = color };
        materials.Add(material);
        return material;
    }

    static Transform Primitive(PrimitiveType type, string name, Transform parent, Vector3 at, Vector3 scale, Material material)
    {
        var visual = GameObject.CreatePrimitive(type);
        visual.name = name;
        visual.transform.SetParent(parent, false);
        visual.transform.localPosition = at;
        visual.transform.localScale = scale;
        visual.GetComponent<Renderer>().sharedMaterial = material;
        var collider = visual.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
        return visual.transform;
    }

    Transform MakeMarker(string name, Color color)
    {
        var root = new GameObject(name).transform;
        root.SetParent(transform, false);
        var material = MaterialFor(color);
        Primitive(PrimitiveType.Cylinder, "Marker disc", root, new Vector3(0, .015f, 0), new Vector3(.70f, .012f, .70f), material);
        if (name == "Goal marker")
        {
            Primitive(PrimitiveType.Cylinder, "Goal pole", root, new Vector3(0, .42f, 0), new Vector3(.055f, .42f, .055f), material);
            Primitive(PrimitiveType.Cube, "Goal flag", root, new Vector3(.15f, .76f, 0), new Vector3(.30f, .17f, .045f), material);
        }
        return root;
    }

    LineRenderer MakeLine(string name, Color color, float width)
    {
        var line = new GameObject(name).AddComponent<LineRenderer>();
        line.transform.SetParent(transform, false);
        line.sharedMaterial = MaterialFor(color);
        line.startWidth = line.endWidth = width;
        line.numCornerVertices = 3;
        line.positionCount = 0;
        return line;
    }

    public void DrawMap(ContinuousMap map, int selected, bool frame)
    {
        float x = map.Width, z = map.Depth;
        floor.localPosition = new Vector3(x / 2f, -.11f, z / 2f);
        floor.localScale = new Vector3(x, .22f, z);
        for (int i = 0; i < edges.Length; i++)
        {
            edges[i].localScale = i < 2 ? new Vector3(x, .025f, .048f) : new Vector3(.048f, .025f, z);
            edges[i].localPosition = i < 2 ? new Vector3(x / 2f, .008f, i == 0 ? 0f : z)
                : new Vector3(i == 2 ? 0f : x, .008f, z / 2f);
        }
        start.position = ContinuousMap.World(map.Start);
        goal.position = ContinuousMap.World(map.Goal);
        foreach (var item in obstacleViews)
        {
            item.gameObject.SetActive(false);
            Destroy(item.gameObject);
        }
        obstacleViews.Clear();
        obstacleHits.Clear();
        foreach (var item in map.Obstacles) AddObstacle(item);
        Highlight(map, selected);
        if (frame) CameraControl.Frame(map.Width, map.Depth);
        Physics.SyncTransforms();
    }

    void AddObstacle(MapObstacle item)
    {
        var root = new GameObject(item.Kind.ToString()).transform;
        root.SetParent(transform, false);
        root.position = ContinuousMap.World(item.Position);
        root.rotation = Quaternion.Euler(0f, item.Yaw, 0f);
        Vector2 size = item.HalfSize * 2f;
        float height;
        switch (item.Kind)
        {
            case ObstacleKind.Wall:
                height = 1.5f * item.Scale;
                Primitive(PrimitiveType.Cube, "Wall", root, new Vector3(0, height / 2, 0),
                    new Vector3(size.x, height, size.y), wallMaterial);
                Primitive(PrimitiveType.Cube, "Wall cap", root, new Vector3(0, height - .041f, 0),
                    new Vector3(size.x + .001f, .084f, size.y + .001f), borderMaterial);
                break;
            case ObstacleKind.Crate:
                height = item.Scale;
                Primitive(PrimitiveType.Cube, "Crate", root, new Vector3(0, height / 2, 0),
                    new Vector3(size.x, height, size.y), wooden);
                for (int side = -1; side <= 1; side += 2)
                    Primitive(PrimitiveType.Cube, "Crate band", root, new Vector3(side * size.x * .29f, height / 2, 0),
                        new Vector3(.10f * item.Scale, height + .001f, size.y + .001f), metal);
                break;
            case ObstacleKind.Column:
                height = 1.85f * item.Scale;
                Primitive(PrimitiveType.Cylinder, "Column", root, new Vector3(0, height / 2, 0),
                    new Vector3(size.x * .79f, height / 2, size.y * .79f), column);
                foreach (float y in new[] { .07f * item.Scale, height - .07f * item.Scale })
                    Primitive(PrimitiveType.Cylinder, "Column rim", root, new Vector3(0, y, 0),
                        new Vector3(size.x, .07f * item.Scale, size.y), metal);
                break;
            case ObstacleKind.Hurdle:
                height = RunningCourse.HurdleHeight;
                Primitive(PrimitiveType.Cube, "Hurdle", root, new Vector3(0, height / 2, 0),
                    new Vector3(size.x, height, size.y), hurdleMaterial);
                break;
            default:
                height = .76f * item.Scale;
                Primitive(PrimitiveType.Sphere, "Rock body", root, new Vector3(0, height * .41f, 0),
                    new Vector3(size.x, height * .82f, size.y), rock);
                Primitive(PrimitiveType.Sphere, "Rock face", root, new Vector3(size.x * .12f, height * .62f, 0),
                    new Vector3(size.x * .65f, height * .71f, size.y * .70f), rock);
                break;
        }
        var hit = root.gameObject.AddComponent<BoxCollider>();
        hit.size = new Vector3(size.x, height, size.y);
        hit.center = Vector3.up * height * .5f;
        hit.isTrigger = true;
        obstacleViews.Add(root);
        obstacleHits.Add(hit);
    }

    public void Highlight(ContinuousMap map, int selected)
    {
        selectionLine.positionCount = selected < 0 ? 0 : 5;
        if (selected < 0) return;
        int[] order = { 0, 1, 3, 2, 0 };
        for (int i = 0; i < order.Length; i++)
            selectionLine.SetPosition(i, ContinuousMap.World(map.Obstacles[selected].Corner(order[i], .05f), .045f));
    }

    public bool TryFloor(Ray ray, out Vector2 point)
    {
        point = default;
        if (!new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float distance)) return false;
        var p = ray.GetPoint(distance);
        point = new Vector2(p.x, p.z);
        return true;
    }

    public int PickObstacle(Ray ray)
    {
        int index = -1;
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < obstacleHits.Count; i++)
        {
            if (!obstacleHits[i].Raycast(ray, out var hit, nearest)) continue;
            index = i;
            nearest = hit.distance;
        }
        return index;
    }

    public void Place(Vector2 point) =>
        character.SetPositionAndRotation(ContinuousMap.World(point), Quaternion.Euler(0, 155, 0));

    public void PlaceFacing(Vector2 point, Vector2 direction)
    {
        Quaternion rot = direction.sqrMagnitude > .0001f
            ? Quaternion.LookRotation(new Vector3(direction.x, 0f, direction.y), Vector3.up)
            : character.rotation;
        character.SetPositionAndRotation(ContinuousMap.World(point), rot);
    }

    public void DrawPaths(IReadOnlyList<Vector2> before, IReadOnlyList<Vector2> result)
    {
        DrawPath(beforeLine, before, .045f);
        DrawPath(resultLine, result, .065f);
    }

    static void DrawPath(LineRenderer line, IReadOnlyList<Vector2> path, float height)
    {
        line.positionCount = path?.Count ?? 0;
        for (int i = 0; i < line.positionCount; i++)
            line.SetPosition(i, ContinuousMap.World(path[i], height));
    }

    public IEnumerator Move(Vector2 point, float angle, Func<float> speed, Func<bool> paused = null, float hold = 0f)
    {
        Vector3 target = ContinuousMap.World(point);
        Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        Quaternion facing = Quaternion.LookRotation(direction);
        float elapsed = 0f;
        do
        {
            if (paused == null || !paused())
            {
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;
                character.rotation = Quaternion.RotateTowards(character.rotation, facing, 1080f * dt);
                character.position = Vector3.MoveTowards(character.position, target, speed() * dt);
            }
            yield return null;
        }
        while (elapsed < hold || (character.position - target).sqrMagnitude > .000001f || (paused != null && paused()));
        character.position = target;
    }

    public IEnumerator Follow(IReadOnlyList<Vector2> path, Func<float> speed)
    {
        Place(path[0]);
        for (int i = 1; i < path.Count; i++)
        {
            Vector2 direction = path[i] - path[i - 1];
            yield return Move(path[i], Mathf.Atan2(direction.y, direction.x), speed);
        }
    }

    void OnDestroy()
    {
        foreach (var material in materials) Destroy(material);
    }
}
