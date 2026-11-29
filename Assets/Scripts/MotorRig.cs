using System;
using System.Collections.Generic;
using UnityEngine;

// 모든 병진 이동과 도약 충격량은 물리 씬과 바닥/장애물 접촉에서 발생한다.
public sealed class MotorRig : IDisposable
{
    public const int JointCount = 8;
    readonly List<Rigidbody> bodies = new List<Rigidbody>();
    readonly List<Collider> colliders = new List<Collider>();
    readonly List<Quaternion> rotations = new List<Quaternion>();
    readonly List<Vector3> offsets = new List<Vector3>();
    readonly List<Mesh> meshes = new List<Mesh>();
    readonly List<Material> ownedMaterials = new List<Material>();
    readonly HingeJoint[] joints = new HingeJoint[JointCount];
    readonly BoxCollider[] feet = new BoxCollider[2];
    readonly float[] applied = new float[JointCount];
    readonly PhysicsMaterial traction;
    public CharacterKind Character { get; }
    public float StandingHeight { get; }
    public Rigidbody Torso { get; private set; }
    public Vector3 Position => Torso.position;
    public float Upright => Vector3.Dot(Torso.rotation * Vector3.up, Vector3.up);
    public bool Fallen => Torso.position.y < (Character == CharacterKind.Human ? .34f : .17f) || Upright < .35f;
    public float Effort { get; private set; }
    public int BodyCount => bodies.Count;

    public void RecordPose(List<Pose> frames)
    {
        foreach (var body in bodies)
            frames.Add(new Pose(body.position, body.rotation));
    }

    public void ApplyRecordedPose(List<Pose> frames, int offset)
    {
        for (int i = 0; i < bodies.Count; i++)
        {
            var pose = frames[offset + i];
            bodies[i].transform.SetPositionAndRotation(pose.position, pose.rotation);
        }
    }

    public static string LayoutFor(CharacterKind character) =>
        character == CharacterKind.Human ? "human-hinges-v1" : "technyong-short-v4";

    public MotorRig(Transform parent, CharacterKind character, GameObject technyongPrefab, PhysicsMaterial traction, bool headless = false)
    {
        Character = character;
        this.traction = traction;
        StandingHeight = character == CharacterKind.Human ? .72f : .34f;

        if (character == CharacterKind.Human) BuildHumanRig(parent, headless);
        else BuildTechnyongRig(parent, technyongPrefab, headless);

        // 연결된 신체 부위끼리의 자기 충돌을 방지한다.
        for (int i = 0; i < colliders.Count; i++)
        for (int j = i + 1; j < colliders.Count; j++) Physics.IgnoreCollision(colliders[i], colliders[j]);
    }

    void BuildTechnyongRig(Transform parent, GameObject technyongPrefab, bool headless)
    {
        var bodyMat = headless ? null : OwnMaterial(TechnyongCharacter.BodyColor, .20f);
        Torso = Part(parent, "Torso", new Vector3(0f, StandingHeight, 0f), .95f);
        AddBox(Torso, new Vector3(0f, -.07f, 0f), new Vector3(.28f, .24f, .23f), null);
        AddBox(Torso, new Vector3(0f, .22f, 0f), new Vector3(.42f, .34f, .34f), null);

        if (!headless)
        {
            var avatar = TechnyongCharacter.CreateAvatar(CharacterKind.Technyong, technyongPrefab, Torso.transform);
            avatar.transform.localPosition = new Vector3(0f, -StandingHeight, 0f);
            avatar.transform.localScale = Vector3.one;
            HideStaticLimbs(avatar.transform);
        }

        Mesh thighMesh = headless ? null : Track(TechnyongCharacter.CreateLimbSegmentMesh(.052f, .046f, .068f));
        Mesh shinMesh = headless ? null : Track(TechnyongCharacter.CreateLimbSegmentMesh(.046f, .042f, .062f));
        Mesh pawMesh = headless ? null : Track(TechnyongCharacter.CreatePawMesh(.108f, .044f, .150f, .024f));
        Mesh armMesh = headless ? null : Track(TechnyongCharacter.CreateArmMesh(.045f, .142f));

        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;
            var hip = new Vector3(side * .074f, .165f, .010f);
            var knee = new Vector3(side * .074f, .097f, .010f);
            var ankle = new Vector3(side * .074f, .035f, .010f);

            var thigh = Part(parent, i == 0 ? "Left thigh" : "Right thigh", hip, .12f);
            var shin = Part(parent, i == 0 ? "Left shin" : "Right shin", knee, .10f);
            var foot = Part(parent, i == 0 ? "Left foot" : "Right foot", ankle, .085f);

            AddBox(thigh, new Vector3(0f, -.034f, 0f), new Vector3(.086f, .068f, .090f), null);
            AddBox(shin, new Vector3(0f, -.031f, 0f), new Vector3(.080f, .062f, .084f), null);
            feet[i] = AddBox(foot, new Vector3(0f, -.014f, .024f), new Vector3(.106f, .042f, .148f), traction);

            if (!headless)
            {
                AttachMesh(thigh, thighMesh, "Thigh visual", Vector3.zero, Quaternion.identity, bodyMat);
                AttachMesh(shin, shinMesh, "Shin visual", Vector3.zero, Quaternion.identity, bodyMat);
                AttachMesh(foot, pawMesh, "Paw visual", Vector3.zero, Quaternion.identity, bodyMat);
            }

            joints[i * 3] = Joint(thigh, Torso, hip, -72f, 68f, 600f);
            joints[i * 3 + 1] = Joint(shin, thigh, knee, -10f, 115f, 580f);
            joints[i * 3 + 2] = Joint(foot, shin, ankle, -75f, 70f, 360f);

            var shoulder = new Vector3(side * .145f, .325f, .010f);
            var arm = Part(parent, i == 0 ? "Left arm" : "Right arm", shoulder, .06f);
            AddBox(arm, new Vector3(0f, -.068f, 0f), new Vector3(.080f, .135f, .085f), null);
            if (!headless)
                AttachMesh(arm, armMesh, "Arm visual", Vector3.zero, Quaternion.Euler(4f, 0f, side * -18f), bodyMat);
            joints[6 + i] = Joint(arm, Torso, shoulder, -72f, 72f, 20f);
        }
    }

    void BuildHumanRig(Transform parent, bool headless)
    {
        var shirtMat = headless ? null : OwnMaterial(HumanoidCharacter.ShirtColor, .20f);
        var skinMat = headless ? null : OwnMaterial(HumanoidCharacter.SkinColor, .18f);
        var pantsMat = headless ? null : OwnMaterial(HumanoidCharacter.PantsColor, .18f);
        var shoeMat = headless ? null : OwnMaterial(HumanoidCharacter.ShoeColor, .30f);

        Torso = Part(parent, "Torso", new Vector3(0f, StandingHeight, 0f), 1.35f);
        AddBox(Torso, new Vector3(0f, .16f, 0f), new Vector3(.28f, .44f, .20f), null);
        AddBox(Torso, new Vector3(0f, .52f, 0f), new Vector3(.22f, .24f, .22f), null);

        if (!headless)
        {
            var avatar = TechnyongCharacter.CreateAvatar(CharacterKind.Human, null, Torso.transform);
            avatar.transform.localPosition = new Vector3(0f, -StandingHeight, 0f);
            avatar.transform.localScale = Vector3.one;
            HideStaticLimbs(avatar.transform);
        }

        Mesh thighMesh = headless ? null : Track(TechnyongCharacter.CreateLimbSegmentMesh(.064f, .052f, .29f));
        Mesh shinMesh = headless ? null : Track(TechnyongCharacter.CreateLimbSegmentMesh(.051f, .040f, .29f));
        Mesh footMesh = headless ? null : Track(TechnyongCharacter.CreatePawMesh(.105f, .062f, .205f, .038f));
        Mesh upperArmMesh = headless ? null : Track(TechnyongCharacter.CreateLimbSegmentMesh(.046f, .038f, .21f));
        Mesh forearmMesh = headless ? null : Track(TechnyongCharacter.CreateLimbSegmentMesh(.036f, .028f, .20f));

        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;
            var hip = new Vector3(side * .090f, .640f, 0f);
            var knee = new Vector3(side * .090f, .350f, 0f);
            var ankle = new Vector3(side * .090f, .055f, 0f);

            var thigh = Part(parent, i == 0 ? "Left thigh" : "Right thigh", hip, .25f);
            var shin = Part(parent, i == 0 ? "Left shin" : "Right shin", knee, .19f);
            var foot = Part(parent, i == 0 ? "Left foot" : "Right foot", ankle, .115f);

            AddBox(thigh, new Vector3(0f, -.145f, 0f), new Vector3(.105f, .275f, .110f), null);
            AddBox(shin, new Vector3(0f, -.140f, 0f), new Vector3(.092f, .265f, .100f), null);
            feet[i] = AddBox(foot, new Vector3(0f, -.023f, .038f), new Vector3(.108f, .064f, .202f), traction);

            if (!headless)
            {
                AttachMesh(thigh, thighMesh, "Thigh visual", Vector3.zero, Quaternion.identity, pantsMat);
                AttachMesh(shin, shinMesh, "Shin visual", Vector3.zero, Quaternion.identity, pantsMat);
                AttachMesh(foot, footMesh, "Foot visual", Vector3.zero, Quaternion.identity, shoeMat);
            }

            joints[i * 3] = Joint(thigh, Torso, hip, -75f, 70f, 195f);
            joints[i * 3 + 1] = Joint(shin, thigh, knee, -8f, 112f, 180f);
            joints[i * 3 + 2] = Joint(foot, shin, ankle, -75f, 70f, 98f);

            var shoulder = new Vector3(side * .188f, 1.025f, 0f);
            var arm = Part(parent, i == 0 ? "Left arm" : "Right arm", shoulder, .10f);
            AddBox(arm, new Vector3(0f, -.19f, 0f), new Vector3(.085f, .36f, .090f), null);
            if (!headless)
            {
                AttachMesh(arm, upperArmMesh, "UpperArm visual", Vector3.zero, Quaternion.Euler(0f, 0f, side * -6f), shirtMat);
                AttachMesh(arm, forearmMesh, "Forearm visual", new Vector3(side * .020f, -.205f, .010f), Quaternion.Euler(-8f, 0f, side * -4f), skinMat);
            }
            joints[6 + i] = Joint(arm, Torso, shoulder, -75f, 75f, 26f);
        }
    }

    static void HideStaticLimbs(Transform avatarRoot)
    {
        foreach (Transform part in avatarRoot)
            if (part.name.StartsWith("StaticLimb") || part.name == "Arm" || part.name == "Short foot")
                part.gameObject.SetActive(false);
    }

    Material OwnMaterial(Color color, float smoothness)
    {
        var material = TechnyongCharacter.CreateLitMaterial(color, null, smoothness);
        ownedMaterials.Add(material);
        return material;
    }

    Mesh Track(Mesh mesh)
    {
        meshes.Add(mesh);
        return mesh;
    }

    Rigidbody Part(Transform parent, string name, Vector3 position, float mass)
    {
        var part = new GameObject(name) { layer = 2 };
        part.transform.SetParent(parent, false);
        part.transform.position = position;
        var body = part.AddComponent<Rigidbody>();
        body.mass = mass;
        body.linearDamping = .10f;
        body.angularDamping = .22f;
        body.solverIterations = 12;
        body.solverVelocityIterations = 6;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        bodies.Add(body);
        offsets.Add(position - new Vector3(0f, StandingHeight, 0f));
        rotations.Add(part.transform.rotation);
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

    void AttachMesh(Rigidbody body, Mesh mesh, string name, Vector3 localPos, Quaternion localRot, Material material)
    {
        var visual = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        visual.transform.SetParent(body.transform, false);
        visual.transform.localPosition = localPos;
        visual.transform.localRotation = localRot;
        visual.GetComponent<MeshFilter>().sharedMesh = mesh;
        visual.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    static HingeJoint Joint(Rigidbody body, Rigidbody parent, Vector3 anchor, float minimum, float maximum, float strength)
    {
        var joint = body.gameObject.AddComponent<HingeJoint>();
        joint.connectedBody = parent;
        joint.axis = Vector3.right;
        joint.autoConfigureConnectedAnchor = false;
        joint.anchor = Vector3.zero;
        joint.connectedAnchor = anchor - parent.transform.position;
        joint.enableCollision = false;
        joint.useLimits = true;
        joint.limits = new JointLimits { min = minimum, max = maximum, contactDistance = 2f };
        joint.useSpring = true;
        joint.spring = new JointSpring { spring = strength, damper = strength * .020f };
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

    public void Drive(float[] targets, Vector2 direction, float lean, float slewScale = 1f)
    {
        Effort = 0f;
        float legRate = (Character == CharacterKind.Human ? 28f : 32f) * slewScale;
        float armRate = 20f * slewScale;
        for (int i = 0; i < JointCount; i++)
        {
            var joint = joints[i];
            var drive = joint.spring;
            float target = Mathf.Clamp(targets[i], joint.limits.min + 1f, joint.limits.max - 1f);
            applied[i] = Mathf.MoveTowards(applied[i], target, i < 6 ? legRate : armRate);
            drive.targetPosition = applied[i];
            joint.spring = drive;
            Effort += Mathf.Abs(joint.angle - drive.targetPosition) / 110f;
        }

        // 감쇠가 충분한 회전 토크로 방향과 좌우/전후 자세를 안정화한다. 선형 이동력·양력은 가하지 않는다.
        var orientation = Facing(direction);
        Vector3 up = Torso.rotation * Vector3.up;
        Vector3 forward = Torso.rotation * Vector3.forward;
        Vector3 desiredForward = orientation * Vector3.forward;
        var velocity = Torso.angularVelocity;
        var desiredUp = (Vector3.up + desiredForward * lean).normalized;
        float levelGain = Character == CharacterKind.Human ? 28f : 18f;
        float levelDamp = Character == CharacterKind.Human ? 4.8f : 3.0f;
        float maxLevelTorque = Character == CharacterKind.Human ? 24f : 15f;
        var levelling = Vector3.Cross(up, desiredUp) * levelGain - new Vector3(velocity.x, 0f, velocity.z) * levelDamp;
        float yawError = Vector3.SignedAngle(Vector3.ProjectOnPlane(forward, Vector3.up), desiredForward, Vector3.up);
        float yawGain = Character == CharacterKind.Human ? .12f : .16f;
        float yawDamp = Character == CharacterKind.Human ? 1.9f : 1.6f;
        var turning = Vector3.up * Mathf.Clamp(yawError * yawGain - velocity.y * yawDamp, -12f, 12f);
        Torso.AddTorque(Vector3.ClampMagnitude(levelling, maxLevelTorque) + turning, ForceMode.Force);
    }

    public void Dispose()
    {
        foreach (var mesh in meshes)
            if (mesh != null) UnityEngine.Object.Destroy(mesh);
        meshes.Clear();
        foreach (var mat in ownedMaterials)
            if (mat != null) UnityEngine.Object.Destroy(mat);
        ownedMaterials.Clear();
    }
}
