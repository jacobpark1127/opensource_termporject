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
    HashSet<Collider> previous = new HashSet<Collider>(), current = new HashSet<Collider>();
    public PhysicsScene Physics { get; }
    public MotorRig Rig { get; }
    public MapCamera Camera { get; }
    public int Collisions { get; private set; }
    public bool HurdleContact { get; private set; }
    public bool Fell { get; private set; }
    Collider hurdle;
    public bool HasHurdle => hurdle != null;

    public MotorStage(GameObject avatar, Shader unlit, int width, int depth)
    {
        this.unlit = unlit != null ? unlit : Shader.Find("Universal Render Pipeline/Unlit");
        lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null && UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null)
            lit = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.defaultShader;
        scene = SceneManager.CreateScene("Motor Physics " + Guid.NewGuid().ToString("N"),
            new CreateSceneParameters(LocalPhysicsMode.Physics3D));
        Physics = scene.GetPhysicsScene();
        root = new GameObject("Motor arena");
        SceneManager.MoveGameObjectToScene(root, scene);
        traction = new PhysicsMaterial("Motor traction")
        {
            staticFriction = .95f, dynamicFriction = .78f, frictionCombine = PhysicsMaterialCombine.Maximum
        };
        Box("Arena floor", new Vector3(width * .5f, -.13f, depth * .5f), new Vector3(width, .26f, depth),
            Paint(new Color(.25f, .32f, .39f)), false, 0).sharedMaterial = traction;
        var stripe = Paint(new Color(.34f, .52f, .64f));
        MarkerStrip(new Vector3(width * .5f, .007f, .02f), new Vector3(width, .014f, .05f), stripe);
        MarkerStrip(new Vector3(width * .5f, .007f, depth - .02f), new Vector3(width, .014f, .05f), stripe);
        MarkerStrip(new Vector3(.02f, .007f, depth * .5f), new Vector3(.05f, .014f, depth), stripe);
        MarkerStrip(new Vector3(width - .02f, .007f, depth * .5f), new Vector3(.05f, .014f, depth), stripe);
        var rigRoot = new GameObject("Jointed Technyong");
        rigRoot.transform.SetParent(root.transform, false);
        Rig = new MotorRig(rigRoot.transform, avatar, Paint(new Color(.36f, .39f, .44f)), traction);
        foreach (var body in rigRoot.GetComponentsInChildren<Rigidbody>())
            body.gameObject.AddComponent<MotorContact>().Stage = this;

        var camera = new GameObject("Motor camera", typeof(Camera)).GetComponent<Camera>();
        camera.transform.SetParent(root.transform, false);
        Camera = new MapCamera(camera);
        Camera.Frame(width, depth);
    }

    Material Paint(Color color, bool isUnlit = false)
    {
        var material = new Material(isUnlit || lit == null ? unlit : lit) { color = color };
        materials.Add(material);
        return material;
    }

    BoxCollider Box(string name, Vector3 at, Vector3 size, Material material, bool solid = true, int layer = 2)
    {
        var shape = GameObject.CreatePrimitive(PrimitiveType.Cube);
        shape.name = name;
        shape.transform.SetParent(root.transform, false);
        shape.transform.position = at;
        shape.transform.localScale = size;
        shape.layer = layer;
        shape.GetComponent<Renderer>().sharedMaterial = material;
        var collider = shape.GetComponent<BoxCollider>();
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

    public void Hurdle(Vector2 point, float width)
    {
        var collider = Box("Low hurdle", ContinuousMap.World(point, RunningCourse.HurdleHeight * .5f),
            new Vector3(width, RunningCourse.HurdleHeight, RunningCourse.HurdleDepth), Paint(new Color(.95f, .48f, .19f)));
        hurdle = collider;
    }

    public void AddMapObstacles(ContinuousMap map)
    {
        var material = Paint(new Color(.37f, .48f, .66f));
        foreach (var obstacle in map.Obstacles)
        {
            float height = (obstacle.Kind == ObstacleKind.Wall ? 1.25f : .85f) * obstacle.Scale;
            var collider = Box(obstacle.Kind.ToString(), ContinuousMap.World(obstacle.Position, height * .5f),
                new Vector3(2 * obstacle.HalfSize.x, height, 2 * obstacle.HalfSize.y), material);
            collider.transform.rotation = Quaternion.Euler(0, obstacle.Yaw, 0);
        }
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
        HurdleContact |= current.Contains(hurdle);
        (previous, current) = (current, previous);
        Fell |= Rig.Fallen;
    }

    public void Dispose()
    {
        if (root != null) root.SetActive(false);
        if (scene.isLoaded && SceneManager.loadedSceneCount > 1) SceneManager.UnloadSceneAsync(scene);
        foreach (var material in materials) UnityEngine.Object.Destroy(material);
        UnityEngine.Object.Destroy(traction);
    }
}
