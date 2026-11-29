using System.Collections.Generic;
using UnityEngine;

// 정면 +Z, 발바닥 y=0, 수평 반경 <= 0.30. 일반 인체 비율의 3D 휴머노이드 캐릭터.
public sealed class HumanoidCharacter : MonoBehaviour
{
    public static readonly Color SkinColor = new Color(.92f, .76f, .64f);
    public static readonly Color HairColor = new Color(.15f, .16f, .20f);
    public static readonly Color ShirtColor = new Color(.22f, .46f, .76f);
    public static readonly Color PantsColor = new Color(.20f, .24f, .31f);
    public static readonly Color ShoeColor = new Color(.90f, .92f, .95f);

    readonly List<Material> materials = new List<Material>();
    readonly List<Mesh> meshes = new List<Mesh>();

    void Awake()
    {
        var skin = MakeMaterial(SkinColor, .18f);
        var hair = MakeMaterial(HairColor, .15f);
        var shirt = MakeMaterial(ShirtColor, .20f);
        var pants = MakeMaterial(PantsColor, .18f);
        var shoe = MakeMaterial(ShoeColor, .30f);
        var dark = MakeMaterial(new Color(.07f, .08f, .10f), .45f);
        var belt = MakeMaterial(new Color(.14f, .13f, .15f), .25f);

        // 머리 + 머리카락 + 목 + 눈/눈썹 (정면 +Z 식별 가능)
        AddPart("Head", BuildEllipsoid(new Vector3(.108f, .122f, .112f), 16, 20),
            new Vector3(0f, 1.24f, 0f), Quaternion.identity, skin);
        AddPart("Hair cap", BuildHairCap(), new Vector3(0f, 1.255f, -.008f), Quaternion.identity, hair);
        AddPart("Neck", TechnyongCharacter.CreateLimbSegmentMesh(.048f, .052f, .075f),
            new Vector3(0f, 1.145f, 0f), Quaternion.identity, skin);

        // 몸통 (상의 흉부 + 허리/골반)
        AddPart("Chest", BuildTorsoMesh(.148f, .125f, .102f, .090f, .31f),
            new Vector3(0f, 1.07f, 0f), Quaternion.identity, shirt);
        AddPart("Pelvis", BuildTorsoMesh(.128f, .118f, .095f, .086f, .13f),
            new Vector3(0f, .76f, 0f), Quaternion.identity, pants);
        AddPart("Belt", BuildEllipsoid(new Vector3(.129f, .022f, .094f), 10, 16),
            new Vector3(0f, .76f, 0f), Quaternion.identity, belt);

        for (int side = -1; side <= 1; side += 2)
        {
            // 눈·눈썹·귀
            AddPart("Eye", BuildEllipsoid(new Vector3(.014f, .016f, .009f), 10, 12),
                new Vector3(.040f * side, 1.245f, .102f), Quaternion.identity, dark);
            AddPart("Brow", BuildEllipsoid(new Vector3(.022f, .006f, .007f), 8, 10),
                new Vector3(.040f * side, 1.272f, .102f), Quaternion.identity, hair);
            AddPart("Ear", BuildEllipsoid(new Vector3(.015f, .024f, .018f), 8, 10),
                new Vector3(.108f * side, 1.235f, -.004f), Quaternion.identity, skin);

            // 정적 모드용 팔(상완+전완+손)과 다리(허벅지+정강이+신발) — MotorRig와 1:1 일치
            AddPart("StaticLimb UpperArm", TechnyongCharacter.CreateLimbSegmentMesh(.046f, .038f, .21f),
                new Vector3(.188f * side, 1.025f, 0f), Quaternion.Euler(0f, 0f, side * -6f), shirt);
            AddPart("StaticLimb Forearm", TechnyongCharacter.CreateLimbSegmentMesh(.036f, .028f, .20f),
                new Vector3(.208f * side, .820f, .010f), Quaternion.Euler(-8f, 0f, side * -4f), skin);

            AddPart("StaticLimb Thigh", TechnyongCharacter.CreateLimbSegmentMesh(.064f, .052f, .29f),
                new Vector3(.090f * side, .640f, 0f), Quaternion.identity, pants);
            AddPart("StaticLimb Shin", TechnyongCharacter.CreateLimbSegmentMesh(.051f, .040f, .29f),
                new Vector3(.090f * side, .350f, 0f), Quaternion.identity, pants);
            AddPart("StaticLimb Foot", TechnyongCharacter.CreatePawMesh(.105f, .062f, .205f, .038f),
                new Vector3(.090f * side, .055f, 0f), Quaternion.identity, shoe);
        }
    }

    Material MakeMaterial(Color color, float smoothness)
    {
        var material = TechnyongCharacter.CreateLitMaterial(color, null, smoothness);
        materials.Add(material);
        return material;
    }

    void AddPart(string name, Mesh mesh, Vector3 position, Quaternion rotation, Material material)
    {
        mesh.name = name;
        meshes.Add(mesh);
        var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        part.transform.SetParent(transform, false);
        part.transform.localPosition = position;
        part.transform.localRotation = rotation;
        part.GetComponent<MeshFilter>().sharedMesh = mesh;
        part.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    static Mesh BuildEllipsoid(Vector3 radii, int rings, int slices) =>
        TechnyongCharacter.BuildParametricMesh((u, v) =>
        {
            float phi = v * Mathf.PI * .5f;
            return new Vector3(radii.x * Mathf.Cos(phi) * Mathf.Cos(u), radii.y * Mathf.Sin(phi),
                radii.z * Mathf.Cos(phi) * Mathf.Sin(u));
        }, rings, slices);

    static Mesh BuildHairCap() =>
        TechnyongCharacter.BuildParametricMesh((u, v) =>
        {
            float phi = Mathf.Lerp(-.15f, Mathf.PI * .5f, (v + 1f) * .5f);
            float cosP = Mathf.Cos(phi), sinP = Mathf.Sin(phi);
            float s = Mathf.Sin(u);
            // 이마 쪽(s > 0.3)은 자연스럽게 올라가고 뒤통수는 아래까지 덮는다.
            float frontLift = s > .2f && v < 0f ? .03f * (s - .2f) : 0f;
            return new Vector3(.115f * cosP * Mathf.Cos(u), .128f * sinP + frontLift, .118f * cosP * s);
        }, 12, 18);

    static Mesh BuildTorsoMesh(float topX, float botX, float topZ, float botZ, float height) =>
        TechnyongCharacter.BuildParametricMesh((u, v) =>
        {
            float t = (v + 1f) * .5f;
            float cap = Mathf.Sqrt(Mathf.Max(0f, 1f - v * v));
            float rx = Mathf.Lerp(botX, topX, t) * Mathf.Pow(cap, .35f);
            float rz = Mathf.Lerp(botZ, topZ, t) * Mathf.Pow(cap, .35f);
            return new Vector3(rx * Mathf.Cos(u), -height * (1f - t), rz * Mathf.Sin(u));
        }, 14, 18);

    void OnDestroy()
    {
        foreach (var material in materials) Destroy(material);
        foreach (var mesh in meshes) Destroy(mesh);
    }
}
