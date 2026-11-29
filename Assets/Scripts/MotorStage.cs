using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class MotorStage : IDisposable
{
    public const float StepSeconds = .01f;
    public const int FloorMask = 1;
    readonly Scene scene;
    readonly GameObject root;
    readonly List<Material> materials = new List<Material>();
    readonly PhysicsMaterial traction;
    readonly Shader unlit, lit;
    readonly HashSet<Collider> obstacles = new HashSet<Collider>();
    readonly HashSet<Collider> hurdles = new HashSet<Collider>();
    readonly List<BoxCollider> pickableObstacles = new List<BoxCollider>();
    readonly LineRenderer selectionLine;
    HashSet<Collider> previous = new HashSet<Collider>(), current = new HashSet<Collider>();
    public PhysicsScene Physics { get; }
    public MotorRig Rig { get; }
    public MapCamera Camera { get; }
    public int Collisions { get; private set; }
    public bool HurdleContact { get; private set; }
    public bool Fell { get; private set; }
    public bool HasHurdle => hurdles.Count > 0;

    readonly bool headless;

    public MotorStage(CharacterKind character, GameObject technyongPrefab, Shader unlit, int width, int depth, bool fullScreen = false, bool headless = false)
    {
        this.headless = headless;
        this.unlit = headless ? null : (unlit != null ? unlit : Shader.Find("Universal Render Pipeline/Unlit"));
        lit = headless ? null : TechnyongCharacter.ResolveLitShader();
        scene = SceneManager.CreateScene((headless ? "Motor BG " : "Motor Physics ") + Guid.NewGuid().ToString("N"),
            new CreateSceneParameters(LocalPhysicsMode.Physics3D));
        Physics = scene.GetPhysicsScene();
        root = new GameObject(headless ? "Motor bg arena" : "Motor arena");
        SceneManager.MoveGameObjectToScene(root, scene);
        traction = new PhysicsMaterial("Motor traction")
        {
            staticFriction = .95f, dynamicFriction = .78f, frictionCombine = PhysicsMaterialCombine.Maximum
        };
        Box("Arena floor", new Vector3(width * .5f, -.13f, depth * .5f), new Vector3(width, .26f, depth),
            headless ? null : Paint(new Color(.25f, .32f, .39f)), false, 0).sharedMaterial = traction;

        if (!headless)
        {
            var stripe = Paint(new Color(.34f, .52f, .64f));
            MarkerStrip(new Vector3(width * .5f, .007f, .02f), new Vector3(width, .014f, .05f), stripe);
            MarkerStrip(new Vector3(width * .5f, .007f, depth - .02f), new Vector3(width, .014f, .05f), stripe);
            MarkerStrip(new Vector3(.02f, .007f, depth * .5f), new Vector3(.05f, .014f, depth), stripe);
            MarkerStrip(new Vector3(width - .02f, .007f, depth * .5f), new Vector3(.05f, .014f, depth), stripe);
        }

        var rigRoot = new GameObject("Jointed Character");
        rigRoot.transform.SetParent(root.transform, false);
        Rig = new MotorRig(rigRoot.transform, character, technyongPrefab, traction, headless);
        foreach (var body in rigRoot.GetComponentsInChildren<Rigidbody>())
            body.gameObject.AddComponent<MotorContact>().Stage = this;

        if (!headless)
        {
            selectionLine = new GameObject("Selected footprint", typeof(LineRenderer)).GetComponent<LineRenderer>();
            selectionLine.transform.SetParent(root.transform, false);
            selectionLine.sharedMaterial = Paint(new Color(1f, .83f, .35f), true);
            selectionLine.startWidth = selectionLine.endWidth = .052f;
            selectionLine.numCornerVertices = 3;
            selectionLine.positionCount = 0;

            var camera = new GameObject("Motor camera", typeof(Camera)).GetComponent<Camera>();
            camera.transform.SetParent(root.transform, false);
            Camera = new MapCamera(camera);
            Camera.SetFullScreen(fullScreen);
            Camera.Frame(width, depth);
        }
    }

    Material Paint(Color color, bool isUnlit = false)
    {
        var material = new Material(isUnlit || lit == null ? unlit : lit) { color = color };
        materials.Add(material);
        return material;
    }

    BoxCollider Box(string name, Vector3 at, Vector3 size, Material material, bool solid = true, int layer = 2)
    {
        GameObject shape;
        BoxCollider collider;
        if (headless)
        {
            shape = new GameObject(name);
            shape.transform.SetParent(root.transform, false);
            shape.transform.position = at;
            shape.layer = layer;
            collider = shape.AddComponent<BoxCollider>();
            collider.size = size;
        }
        else
        {
            shape = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shape.name = name;
            shape.transform.SetParent(root.transform, false);
            shape.transform.position = at;
            shape.transform.localScale = size;
            shape.layer = layer;
            shape.GetComponent<Renderer>().sharedMaterial = material;
            collider = shape.GetComponent<BoxCollider>();
        }
        if (solid) obstacles.Add(collider);
        return collider;
    }

    void MarkerStrip(Vector3 at, Vector3 scale, Material material)
    {
        var collider = Box("Boundary", at, scale, material, false);
        collider.enabled = false;
    }

    public void Mark(Vector2 point, bool goal)
    {
        var marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        marker.name = goal ? "Goal" : "Start";
        marker.transform.SetParent(root.transform, false);
        marker.transform.position = ContinuousMap.World(point, .012f);
        marker.transform.localScale = new Vector3(.62f, .012f, .62f);
        marker.GetComponent<Collider>().enabled = false;
        marker.GetComponent<Renderer>().sharedMaterial = Paint(goal ? new Color(1f, .46f, .16f) :
            new Color(.22f, .88f, .62f), true);
    }

    public void Hurdle(Vector2 point, float width, float yaw = 0f, float depth = .25f)
    {
        var collider = Box("Low hurdle", ContinuousMap.World(point, RunningCourse.HurdleHeight * .5f),
            new Vector3(width, RunningCourse.HurdleHeight, depth), headless ? null : Paint(new Color(.95f, .48f, .19f)));
        collider.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        hurdles.Add(collider);
    }

    public void AddMapObstacles(ContinuousMap map)
    {
        var wallMat = Paint(new Color(.40f, .52f, .71f));
        var crateMat = Paint(new Color(.70f, .41f, .23f));
        var colMat = Paint(new Color(.43f, .34f, .57f));
        var rockMat = Paint(new Color(.41f, .44f, .49f));
        var hurdleMat = Paint(new Color(.95f, .48f, .19f));

        foreach (var obstacle in map.Obstacles)
        {
            float height;
            Material mat;
            switch (obstacle.Kind)
            {
                case ObstacleKind.Wall: height = 1.25f * obstacle.Scale; mat = wallMat; break;
                case ObstacleKind.Crate: height = .90f * obstacle.Scale; mat = crateMat; break;
                case ObstacleKind.Column: height = 1.45f * obstacle.Scale; mat = colMat; break;
                case ObstacleKind.Hurdle: height = RunningCourse.HurdleHeight; mat = hurdleMat; break;
                default: height = .76f * obstacle.Scale; mat = rockMat; break;
            }

            var collider = Box(obstacle.Kind.ToString(), ContinuousMap.World(obstacle.Position, height * .5f),
                new Vector3(2 * obstacle.HalfSize.x, height, 2 * obstacle.HalfSize.y), mat);
            collider.transform.rotation = Quaternion.Euler(0, obstacle.Yaw, 0);
            pickableObstacles.Add(collider);
            if (obstacle.Kind == ObstacleKind.Hurdle) hurdles.Add(collider);
        }
    }

    public void Highlight(ContinuousMap map, int selected)
    {
        selectionLine.positionCount = selected < 0 || selected >= map.Obstacles.Count ? 0 : 5;
        if (selectionLine.positionCount == 0) return;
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
        for (int i = 0; i < pickableObstacles.Count; i++)
        {
            if (!pickableObstacles[i].Raycast(ray, out var hit, nearest)) continue;
            index = i;
            nearest = hit.distance;
        }
        return index;
    }

    public void DrawRoute(IReadOnlyList<Vector2> route)
    {
        var line = new GameObject("Planned route", typeof(LineRenderer)).GetComponent<LineRenderer>();
        line.transform.SetParent(root.transform, false);
        line.sharedMaterial = Paint(new Color(1f, .40f, .65f), true);
        line.startWidth = line.endWidth = .05f;
        line.positionCount = route.Count;
        for (int i = 0; i < route.Count; i++) line.SetPosition(i, ContinuousMap.World(route[i], .04f));
    }

    public void Reset(Vector2 start, Vector2 direction)
    {
        Collisions = 0;
        HurdleContact = Fell = false;
        current.Clear();
        previous.Clear();
        Rig.Reset(start, direction);
        UnityEngine.Physics.SyncTransforms();
    }

    public void NoteCollision(Collider collider)
    {
        if (obstacles.Contains(collider)) current.Add(collider);
    }

    public void Advance()
    {
        current.Clear();
        Physics.Simulate(StepSeconds);
        foreach (var obstacle in current)
            if (!previous.Contains(obstacle)) Collisions++;
        foreach (var h in hurdles)
            if (current.Contains(h)) { HurdleContact = true; break; }
        (previous, current) = (current, previous);
        Fell |= Rig.Fallen;
    }

    public void Dispose()
    {
        Rig?.Dispose();
        if (root != null) root.SetActive(false);
        if (scene.isLoaded && SceneManager.loadedSceneCount > 1) SceneManager.UnloadSceneAsync(scene);
        foreach (var material in materials) UnityEngine.Object.Destroy(material);
        UnityEngine.Object.Destroy(traction);
    }
}
