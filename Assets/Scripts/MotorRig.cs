using System.Collections.Generic;
using UnityEngine;

// All linear motion and launch impulses come from the physics scene and its contacts.
public sealed class MotorRig
{
    public const string Layout = "technyong-hinges-v2";
    public const int JointCount = 8;
    public const float StandingHeight = .62f;
    readonly List<Rigidbody> bodies = new List<Rigidbody>();
    readonly List<Collider> colliders = new List<Collider>();
    readonly List<Quaternion> rotations = new List<Quaternion>();
    readonly List<Vector3> offsets = new List<Vector3>();
    readonly HingeJoint[] joints = new HingeJoint[JointCount];
    readonly BoxCollider[] feet = new BoxCollider[2];
    readonly float[] applied = new float[JointCount];
    readonly Material material;
    readonly PhysicsMaterial traction;
    public Rigidbody Torso { get; }
    public Vector3 Position => Torso.position;
    public float Upright => Vector3.Dot(Torso.rotation * Vector3.up, Vector3.up);
    public bool Fallen => Torso.position.y < .26f || Upright < .35f;
    public float Effort { get; private set; }

    public MotorRig(Transform parent, GameObject characterPrefab, Material material, PhysicsMaterial traction)
    {
        this.material = material;
        this.traction = traction;
        Torso = Part(parent, "Torso", new Vector3(0, StandingHeight, 0), 1.3f);
        AddBox(Torso, new Vector3(0, .105f, 0), new Vector3(.34f, .34f, .26f), null);
        AddBox(Torso, new Vector3(0, .40f, 0), new Vector3(.46f, .32f, .35f), null);
        var avatar = characterPrefab == null ? new GameObject("Technyong visual") :
            Object.Instantiate(characterPrefab, Torso.transform, false);
        if (characterPrefab == null) avatar.AddComponent<TechnyongCharacter>();
        avatar.transform.SetParent(Torso.transform, false);
        avatar.transform.localPosition = new Vector3(0, -.13f, 0);
        foreach (Transform part in avatar.transform)
            if (part.name == "Arm" || part.name == "Short foot") part.gameObject.SetActive(false);

        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1 : 1;
            var hip = new Vector3(side * .12f, StandingHeight - .075f, 0);
            var knee = hip + new Vector3(0, -.225f, 0);
            var thigh = Part(parent, i == 0 ? "Left thigh" : "Right thigh", hip, .24f);
            var shin = Part(parent, i == 0 ? "Left shin" : "Right shin", knee, .19f);
            var ankle = knee + new Vector3(0, -.232f, 0);
            var foot = Part(parent, i == 0 ? "Left foot" : "Right foot", ankle, .115f);
            AddBox(thigh, new Vector3(0, -.105f, 0), new Vector3(.105f, .225f, .12f), null);
            AddBox(shin, new Vector3(0, -.075f, 0), new Vector3(.093f, .17f, .108f), null);
            feet[i] = AddBox(foot, new Vector3(0, -.020f, .052f), new Vector3(.146f, .106f, .245f), traction);
            Visual(thigh, new Vector3(0, -.106f, 0), new Vector3(.13f, .236f, .14f));
            Visual(shin, new Vector3(0, -.112f, 0), new Vector3(.113f, .228f, .12f));
            Visual(foot, new Vector3(0, -.017f, .052f), new Vector3(.151f, .107f, .25f));
            
            joints[i * 3] = Joint(thigh, Torso, hip, -75, 70, 170);
            joints[i * 3 + 1] = Joint(shin, thigh, knee, -12, 111, 155);
            joints[i * 3 + 2] = Joint(foot, shin, ankle, -83, 78, 90);

            var shoulder = new Vector3(side * .205f, StandingHeight + .19f, 0);
            var arm = Part(parent, i == 0 ? "Left arm" : "Right arm", shoulder, .105f);
            AddBox(arm, new Vector3(0, -.088f, 0), new Vector3(.105f, .19f, .12f), null);
            Visual(arm, new Vector3(0, -.088f, 0), new Vector3(.11f, .214f, .13f));
            joints[6 + i] = Joint(arm, Torso, shoulder, -72, 72, 23);
        }

        // Connected bodies must not catch on each other during flexion.
        for (int i = 0; i < colliders.Count; i++)
        for (int j = i + 1; j < colliders.Count; j++) Physics.IgnoreCollision(colliders[i], colliders[j]);
    }

    Rigidbody Part(Transform parent, string name, Vector3 position, float mass)
    {
        var part = new GameObject(name) { layer = 2 };
        part.transform.SetParent(parent, false);
        part.transform.position = position;
        var body = part.AddComponent<Rigidbody>();
        body.mass = mass;
        body.linearDamping = .10f;
        body.angularDamping = .21f;
        body.solverIterations = 12;
        body.solverVelocityIterations = 6;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        bodies.Add(body);
        offsets.Add(position - new Vector3(0, StandingHeight, 0));
        rotations.Add(body.rotation);
        return body;
    }

    BoxCollider AddBox(Rigidbody body, Vector3 center, Vector3 size, PhysicsMaterial physicsMaterial)
    {
        var shape = body.gameObject.AddComponent<BoxCollider>();
        shape.center = center;
        shape.size = size;
        shape.sharedMaterial = physicsMaterial;
        colliders.Add(shape);
        return shape;
    }

    Transform Visual(Rigidbody body, Vector3 at, Vector3 size)
    {
        var visual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        visual.transform.SetParent(body.transform, false);
        visual.transform.localPosition = at;
        visual.transform.localScale = size;
        visual.GetComponent<Renderer>().sharedMaterial = material;
        var collider = visual.GetComponent<Collider>();
        collider.enabled = false;
        Object.Destroy(collider);
        return visual.transform;
    }

    static HingeJoint Joint(Rigidbody body, Rigidbody parent, Vector3 anchor, float minimum, float maximum, float strength)
    {
        var joint = body.gameObject.AddComponent<HingeJoint>();
        joint.connectedBody = parent;
        joint.axis = Vector3.right;
        joint.autoConfigureConnectedAnchor = false;
        joint.anchor = Vector3.zero;
        joint.connectedAnchor = anchor - parent.position;
        joint.enableCollision = false;
        joint.useLimits = true;
        joint.limits = new JointLimits { min = minimum, max = maximum, contactDistance = 2 };
        joint.useSpring = true;
        joint.spring = new JointSpring { spring = strength, damper = strength * .023f };
        return joint;
    }

    public void Reset(Vector2 start, Vector2 direction)
    {
        Quaternion facing = Facing(direction);
        Vector3 at = ContinuousMap.World(start, StandingHeight);
        for (int i = 0; i < bodies.Count; i++)
        {
            var body = bodies[i];
            Vector3 position = at + facing * offsets[i];
            Quaternion rotation = facing * rotations[i];
            body.transform.SetPositionAndRotation(position, rotation);
            body.position = position;
            body.rotation = rotation;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.WakeUp();
        }
        for (int i = 0; i < JointCount; i++)
        {
            var drive = joints[i].spring;
            drive.targetPosition = 0f;
            joints[i].spring = drive;
            applied[i] = 0f;
        }
    }

    public static Quaternion Facing(Vector2 heading) =>
        Quaternion.LookRotation(new Vector3(heading.x, 0, heading.y), Vector3.up);

    public bool FootGrounded(int index, MotorStage stage)
    {

        Bounds bounds = feet[index].bounds;
        if (bounds.min.y > .055f) return false;
        var origin = bounds.center + Vector3.up * .04f;
        return stage.Physics.Raycast(origin, Vector3.down, out var hit, origin.y + .02f, MotorStage.FloorMask) &&
            hit.normal.y > .5f;
    }

    public float FeetBottom => Mathf.Min(feet[0].bounds.min.y, feet[1].bounds.min.y);

    public void ReadJoints(float[] observation, int offset)
    {
        for (int i = 0; i < JointCount; i++)
        {
            observation[offset + i * 2] = joints[i].angle / 110f;
            observation[offset + i * 2 + 1] = Mathf.Clamp(joints[i].velocity / 650f, -2, 2);
        }
    }

    public void Drive(float[] targets, Vector2 direction, float lean)
    {
        Effort = 0f;
        for (int i = 0; i < JointCount; i++)
        {
            var joint = joints[i];
            var drive = joint.spring;
            float target = Mathf.Clamp(targets[i], joint.limits.min + 1f, joint.limits.max - 1f);
            applied[i] = Mathf.MoveTowards(applied[i], target, i < 6 ? 29f : 18f);
            drive.targetPosition = applied[i];
            joint.spring = drive;
            Effort += Mathf.Abs(joint.angle - drive.targetPosition) / 110f;
        }

        // A bounded angular assist keeps heading and roll manageable. It never pushes or lifts the rig.
        var orientation = Facing(direction);
        Vector3 up = Torso.rotation * Vector3.up;
        Vector3 forward = Torso.rotation * Vector3.forward;
        Vector3 desiredForward = orientation * Vector3.forward;
        var velocity = Torso.angularVelocity;
        var desiredUp = (Vector3.up + desiredForward * lean).normalized;
        var levelling = Vector3.Cross(up, desiredUp) * 17f - new Vector3(velocity.x, 0, velocity.z) * 2.4f;
        float yawError = Vector3.SignedAngle(Vector3.ProjectOnPlane(forward, Vector3.up), desiredForward, Vector3.up);
        var turning = Vector3.up * Mathf.Clamp(yawError * .14f - velocity.y * 1.3f, -12f, 12f);
        Torso.AddTorque(Vector3.ClampMagnitude(levelling, 12f) + turning, ForceMode.Force);
    }
}
