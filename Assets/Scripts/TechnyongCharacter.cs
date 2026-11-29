using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public enum CharacterKind { Technyong, Human }

// 정면 +Z, 발바닥 y=0, 수평 반경 <= 0.32. 첨부된 정면·측면·후면 시트 비율에 맞춘 단일 테크뇽 3D 모델.
public sealed class TechnyongCharacter : MonoBehaviour
{
    public static readonly Color BodyColor = new Color(.37f, .40f, .44f);
    public static readonly Color BellyColor = new Color(.84f, .86f, .88f);
    public static readonly Color TuftColor = new Color(.80f, .82f, .84f);
    public static readonly Color DarkColor = new Color(.08f, .09f, .11f);
    public static readonly Color WhiteColor = new Color(.98f, .98f, .99f);
    public static readonly Color BlushColor = new Color(.96f, .56f, .47f);
    public static readonly Color RedHornColor = new Color(.87f, .24f, .26f);
    public static readonly Color BlueHornColor = new Color(.19f, .37f, .76f);

    [SerializeField] Shader bodyShader;
    readonly List<Material> materials = new List<Material>();
    readonly List<Mesh> meshes = new List<Mesh>();

    public static Shader ResolveLitShader(Shader preferred = null)
    {
        if (preferred != null) return preferred;
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null && GraphicsSettings.currentRenderPipeline != null)
            shader = GraphicsSettings.currentRenderPipeline.defaultShader;
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Standard");
        return shader;
    }

    public static Material CreateLitMaterial(Color color, Shader preferred = null, float smoothness = .20f)
    {
        var material = new Material(ResolveLitShader(preferred)) { color = color };
        material.SetFloat("_Smoothness", smoothness);
        return material;
    }

    public static GameObject CreateAvatar(CharacterKind kind, GameObject technyongPrefab, Transform parent = null)
    {
        GameObject avatar;
        if (kind == CharacterKind.Human)
        {
            avatar = new GameObject("Human");
            if (parent != null) avatar.transform.SetParent(parent, false);
            avatar.AddComponent<HumanoidCharacter>();
            return avatar;
        }

        avatar = technyongPrefab == null ? new GameObject("Technyong") :
            UnityEngine.Object.Instantiate(technyongPrefab, parent, false);
        if (parent != null && avatar.transform.parent != parent) avatar.transform.SetParent(parent, false);
        if (technyongPrefab == null) avatar.AddComponent<TechnyongCharacter>();
        return avatar;
    }

    void Awake()
    {
        var charcoal = ColorMaterial(BodyColor, .20f);
        var belly = ColorMaterial(BellyColor, .16f);
        var tuft = ColorMaterial(TuftColor, .16f);
        var dark = ColorMaterial(DarkColor, .55f);
        var white = ColorMaterial(WhiteColor, .35f);
        var blush = ColorMaterial(BlushColor, .16f);
        var red = ColorMaterial(RedHornColor, .28f);
        var blue = ColorMaterial(BlueHornColor, .28f);

        // 머리·몸통·밝은 배: 참조 시트처럼 큰 둥근 머리와 짧고 통통한 몸통 비율.
        AddPart("Head", BuildHeadMesh(), Vector3.zero, Quaternion.identity, charcoal);
        AddPart("Body", BuildBodyMesh(), Vector3.zero, Quaternion.identity, charcoal);
        AddPart("Belly", BuildBellyPatchMesh(), Vector3.zero, Quaternion.identity, belly);

        // 정면 기준 왼편(+X) 빨강 뿔, 오른편(-X) 파랑 뿔 (후면에서 반전 일치).
        BuildHorn("Red horn", +1, red);
        BuildHorn("Blue horn", -1, blue);

        for (int side = -1; side <= 1; side += 2)
        {
            // 귀: 둥글고 부드럽게 옆으로 뻗은 드래곤 귀.
            AddPart("Ear", BuildEarMesh(), new Vector3(.210f * side, .615f, -.018f),
                Quaternion.Euler(0f, side * -8f, side * -86f), charcoal);

            // 눈 + 반짝임 + 흰 타원 눈썹 (머리의 하단 볼 위쪽, 정면 곡면 앞).
            AddPart("Eye", BuildEllipsoidMesh(new Vector3(.027f, .029f, .016f), 14, 18),
                new Vector3(.082f * side, .526f, .204f), Quaternion.Euler(0f, side * 15f, 0f), dark);
            AddPart("Eye glint", BuildEllipsoidMesh(new Vector3(.009f, .0095f, .007f), 10, 12),
                new Vector3(.082f * side - .007f, .534f, .218f), Quaternion.identity, white);
            AddPart("Eye glint small", BuildEllipsoidMesh(new Vector3(.0045f, .0045f, .004f), 8, 10),
                new Vector3(.082f * side + .008f, .518f, .217f), Quaternion.identity, white);
            AddPart("Eyebrow", BuildEllipsoidMesh(new Vector3(.024f, .013f, .011f), 10, 14),
                new Vector3(.076f * side, .598f, .196f), Quaternion.Euler(-8f, side * 14f, side * -6f), white);

            // 분홍 볼터치 + 볼 옆 작은 물결 라인.
            AddPart("Cheek blush", BuildEllipsoidMesh(new Vector3(.048f, .027f, .015f), 12, 16),
                new Vector3(.146f * side, .474f, .191f), Quaternion.Euler(4f, side * 32f, side * -5f), blush);
            Tube("Cheek curl", new[]
            {
                new Vector3(.156f * side, .482f, .204f),
                new Vector3(.174f * side, .490f, .195f),
                new Vector3(.192f * side, .479f, .182f),
                new Vector3(.208f * side, .488f, .165f)
            }, new[] { .0055f, .006f, .006f, .004f }, dark);

            // 정적 모드용 짧고 통통한 팔·다리 (물리 모드에서는 MotorRig가 StaticLimb*만 숨기고 동일 비율 관절을 부착).
            AddPart("StaticLimb Arm", CreateArmMesh(.045f, .142f),
                new Vector3(.145f * side, .325f, .010f), Quaternion.Euler(4f, 0f, side * -18f), charcoal);
            AddPart("StaticLimb Leg", CreateStaticLegMesh(),
                new Vector3(.074f * side, 0f, .010f), Quaternion.identity, charcoal);
        }

        // ω 모양 미소 입.
        Tube("Smile", new[]
        {
            new Vector3(-.054f, .480f, .217f),
            new Vector3(-.038f, .468f, .223f),
            new Vector3(-.019f, .465f, .225f),
            new Vector3(0f, .475f, .226f),
            new Vector3(.019f, .465f, .225f),
            new Vector3(.038f, .468f, .223f),
            new Vector3(.054f, .480f, .217f)
        }, new[] { .0052f, .0066f, .007f, .007f, .007f, .0066f, .0052f }, dark);

        // 등 돌기 3개.
        float[] ridgeY = { .220f, .282f, .344f };
        float[] ridgeZ = { -.124f, -.127f, -.116f };
        float[] ridgeSize = { .038f, .042f, .036f };
        for (int i = 0; i < ridgeY.Length; i++)
            AddPart("Back ridge", BuildRidgeMesh(ridgeSize[i]), new Vector3(0f, ridgeY[i], ridgeZ[i]),
                Quaternion.Euler(-100f + i * 7f, 0f, 0f), tuft);

        // 위로 말린 귀여운 꼬리 + 끝의 뭉실한 밝은 회색 방울.
        Tube("Tail", new[]
        {
            new Vector3(0f, .160f, -.102f),
            new Vector3(.012f, .130f, -.165f),
            new Vector3(.028f, .128f, -.220f),
            new Vector3(.038f, .165f, -.252f),
            new Vector3(.040f, .206f, -.248f)
        }, new[] { .050f, .043f, .036f, .027f, .018f }, charcoal);
        AddPart("Tail tuft", BuildTailTuftMesh(), new Vector3(.042f, .222f, -.246f),
            Quaternion.Euler(-14f, 10f, -6f), tuft);
    }

    Material ColorMaterial(Color color, float smoothness)
    {
        var material = CreateLitMaterial(color, bodyShader, smoothness);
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

    void BuildHorn(string name, int side, Material material)
    {
        // 시트 기준: 윗머리에 붙은 통통하고 둥글게 갈라진 빨강/파랑 뿔.
        Tube(name, new[]
        {
            new Vector3(.105f * side, .705f, .004f),
            new Vector3(.126f * side, .770f, -.014f),
            new Vector3(.136f * side, .832f, -.018f),
            new Vector3(.124f * side, .878f, -.006f)
        }, new[] { .032f, .031f, .027f, .019f }, material);

        if (side < 0)
        {
            // 파랑 뿔: 바깥쪽으로 도톰한 가지 돌기.
            Tube(name + " lobe", new[]
            {
                new Vector3(.130f * side, .786f, -.015f),
                new Vector3(.170f * side, .808f, -.016f),
                new Vector3(.176f * side, .828f, -.011f)
            }, new[] { .025f, .024f, .016f }, material);
        }
        else
        {
            // 빨강 뿔: 위쪽 곡선과 어우러지는 부드러운 곁가지.
            Tube(name + " lobe", new[]
            {
                new Vector3(.130f * side, .804f, -.016f),
                new Vector3(.164f * side, .836f, -.016f),
                new Vector3(.160f * side, .858f, -.010f)
            }, new[] { .024f, .022f, .015f }, material);
        }
    }

    static Vector3 HeadSurface(float u, float v)
    {
        float phi = v * Mathf.PI * .5f;
        float cosP = Mathf.Cos(phi), sinP = Mathf.Sin(phi);
        float c = Mathf.Cos(u), s = Mathf.Sin(u);
        float cheekBulge = Mathf.Exp(-Mathf.Pow((v + .28f) / .44f, 2f));
        float crownTaper = v > 0f ? 1f - .14f * v * v : 1f;
        float rx = (.214f * crownTaper + .048f * cheekBulge) * cosP;
        float rz = (.188f * crownTaper + .022f * cheekBulge) * cosP;
        float y = .554f + .196f * sinP;
        float front = Mathf.Max(0f, s);
        float z = .008f + rz * s + .013f * front * cheekBulge * cosP;
        return new Vector3(rx * c, y, z);
    }

    static Mesh BuildHeadMesh() => BuildParametricMesh(HeadSurface, 26, 36);

    static Vector3 BodySurface(float u, float v)
    {
        float phi = v * Mathf.PI * .5f;
        float cosP = Mathf.Cos(phi), sinP = Mathf.Sin(phi);
        float c = Mathf.Cos(u), s = Mathf.Sin(u);
        float pear = 1f - .16f * v + .08f * Mathf.Exp(-Mathf.Pow((v + .3f) / .5f, 2f));
        float rx = .144f * pear * cosP;
        float rz = .122f * pear * cosP;
        float y = .254f + .146f * sinP;
        float bellyOut = Mathf.Max(0f, s) * .018f * cosP * (1f - .4f * Mathf.Abs(v + .15f));
        return new Vector3(rx * c, y, rz * s + bellyOut);
    }

    static Mesh BuildBodyMesh() => BuildParametricMesh(BodySurface, 20, 28);

    static Mesh BuildBellyPatchMesh()
    {
        const int rings = 14, slices = 18;
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        vertices.Add(BellyPoint(0f, 0f));
        for (int r = 1; r <= rings; r++)
        {
            float rad = (float)r / rings;
            for (int i = 0; i < slices; i++)
            {
                float a = i * Mathf.PI * 2f / slices;
                vertices.Add(BellyPoint(rad * Mathf.Cos(a), rad * Mathf.Sin(a)));
            }
        }
        for (int i = 0; i < slices; i++)
        {
            int next = (i + 1) % slices;
            triangles.Add(0); triangles.Add(1 + i); triangles.Add(1 + next);
        }
        for (int r = 1; r < rings; r++)
        {
            int rowA = 1 + (r - 1) * slices;
            int rowB = 1 + r * slices;
            for (int i = 0; i < slices; i++)
            {
                int next = (i + 1) % slices;
                triangles.Add(rowA + i); triangles.Add(rowB + i); triangles.Add(rowA + next);
                triangles.Add(rowA + next); triangles.Add(rowB + i); triangles.Add(rowB + next);
            }
        }
        var mesh = new Mesh { vertices = vertices.ToArray(), triangles = triangles.ToArray() };
        mesh.RecalculateNormals();
        return mesh;
    }

    static Vector3 BellyPoint(float nx, float ny)
    {
        float u = Mathf.PI * .5f - nx * .68f;
        float v = -.04f + ny * .62f;
        Vector3 p = BodySurface(u, v);
        Vector3 normal = new Vector3(p.x, (p.y - .254f) * .6f, p.z).normalized;
        float edge = Mathf.Clamp01(1f - (nx * nx + ny * ny));
        return p + normal * (.004f + .007f * edge);
    }

    static Mesh BuildEarMesh()
    {
        return BuildParametricMesh((u, v) =>
        {
            float t = (v + 1f) * .5f;
            float radius = Mathf.Sin(Mathf.Pow(1f - t, .68f) * Mathf.PI * .5f) * (1f - .10f * t);
            float c = Mathf.Cos(u), s = Mathf.Sin(u);
            return new Vector3(.034f * radius * c, t * .096f, .040f * radius * s);
        }, 12, 16);
    }

    static Mesh BuildRidgeMesh(float size)
    {
        return BuildParametricMesh((u, v) =>
        {
            float t = (v + 1f) * .5f;
            float r = Mathf.Sin(Mathf.Pow(1f - t, .72f) * Mathf.PI * .5f);
            float c = Mathf.Cos(u), s = Mathf.Sin(u);
            return new Vector3(size * .42f * r * c, size * 1.02f * t, size * .62f * r * s);
        }, 10, 14);
    }

    static Mesh BuildTailTuftMesh()
    {
        return BuildParametricMesh((u, v) =>
        {
            float phi = v * Mathf.PI * .5f;
            float cosP = Mathf.Cos(phi), sinP = Mathf.Sin(phi);
            float c = Mathf.Cos(u), s = Mathf.Sin(u);
            float pinch = v > .2f ? 1f - .38f * (v - .2f) : 1f;
            float wave = 1f + .08f * Mathf.Cos(3f * u) * cosP;
            return new Vector3(.048f * pinch * wave * cosP * c, .058f * sinP, .046f * pinch * wave * cosP * s);
        }, 14, 18);
    }

    static Mesh BuildEllipsoidMesh(Vector3 radii, int rings, int slices)
    {
        return BuildParametricMesh((u, v) =>
        {
            float phi = v * Mathf.PI * .5f;
            float cosP = Mathf.Cos(phi), sinP = Mathf.Sin(phi);
            return new Vector3(radii.x * cosP * Mathf.Cos(u), radii.y * sinP, radii.z * cosP * Mathf.Sin(u));
        }, rings, slices);
    }

    // 정적 모드용 짧고 통통한 테크뇽 다리·발 (y=0 접지, 물리 모드와 1:1 실루엣 일치).
    public static Mesh CreateStaticLegMesh()
    {
        return BuildParametricMesh((u, v) =>
        {
            float t = (v + 1f) * .5f; // 0 = sole (y=0), 1 = hip (y=0.165)
            float c = Mathf.Cos(u), s = Mathf.Sin(u);
            float footSpread = Mathf.Exp(-Mathf.Pow((t - .16f) / .22f, 2f));
            float cap = Mathf.Sqrt(Mathf.Max(0f, 1f - v * v));
            float rx = (.050f + .009f * footSpread) * Mathf.Pow(cap, .52f);
            float rz = (.052f + .026f * footSpread) * Mathf.Pow(cap, .52f);
            float zOff = .020f * footSpread;
            return new Vector3(rx * c, .165f * t, rz * s + zOff);
        }, 14, 18);
    }

    // 테크뇽·사람 공용 물방울/팔 마디 메시 (원점 = 상단 관절, -Y 방향).
    public static Mesh CreateArmMesh(float radius, float length)
    {
        return BuildParametricMesh((u, v) =>
        {
            float t = (v + 1f) * .5f;
            float cap = Mathf.Sqrt(Mathf.Max(0f, 1f - v * v));
            float mitten = 1f + .16f * Mathf.Exp(-Mathf.Pow((t - .35f) / .35f, 2f));
            float r = radius * mitten * Mathf.Pow(cap, .65f);
            float c = Mathf.Cos(u), s = Mathf.Sin(u);
            return new Vector3(r * c * .92f, -length * (1f - t) + radius * .22f, r * s * 1.06f);
        }, 14, 18);
    }

    public static Mesh CreateLimbSegmentMesh(float topRadius, float bottomRadius, float length)
    {
        return BuildParametricMesh((u, v) =>
        {
            float t = (v + 1f) * .5f;
            float cap = Mathf.Sqrt(Mathf.Max(0f, 1f - v * v));
            float baseR = Mathf.Lerp(bottomRadius, topRadius, t);
            float r = baseR * Mathf.Pow(cap, .52f);
            float c = Mathf.Cos(u), s = Mathf.Sin(u);
            float yTop = topRadius * .55f;
            float yBottom = -length - bottomRadius * .45f;
            return new Vector3(r * c, Mathf.Lerp(yBottom, yTop, t), r * s * 1.06f);
        }, 14, 18);
    }

    public static Mesh CreatePawMesh(float width, float height, float length, float forwardOffset)
    {
        return BuildParametricMesh((u, v) =>
        {
            float t = (v + 1f) * .5f;
            float cap = Mathf.Sqrt(Mathf.Max(0f, 1f - v * v));
            float flatBottom = t < .25f ? Mathf.Pow(cap, .35f) : Mathf.Pow(cap, .60f);
            float c = Mathf.Cos(u), s = Mathf.Sin(u);
            float toeRound = s > 0f ? 1f + .08f * (1f - t) : 1f;
            float x = (width * .5f) * flatBottom * toeRound * c;
            float z = forwardOffset + (length * .5f) * flatBottom * s;
            float y = Mathf.Lerp(-height * .82f, height * .40f, t);
            return new Vector3(x, y, z);
        }, 14, 20);
    }

    public static Mesh BuildParametricMesh(Func<float, float, Vector3> surface, int rings, int slices)
    {
        var vertices = new Vector3[(rings + 1) * (slices + 1)];
        var triangles = new int[rings * slices * 6];
        for (int r = 0; r <= rings; r++)
        {
            float v = -1f + 2f * r / rings;
            for (int s = 0; s <= slices; s++)
            {
                float u = s * Mathf.PI * 2f / slices;
                vertices[r * (slices + 1) + s] = surface(u, v);
            }
        }
        int idx = 0;
        for (int r = 0; r < rings; r++)
        for (int s = 0; s < slices; s++)
        {
            int a = r * (slices + 1) + s;
            int b = a + 1;
            int c = a + (slices + 1);
            int d = c + 1;
            triangles[idx++] = a; triangles[idx++] = c; triangles[idx++] = b;
            triangles[idx++] = b; triangles[idx++] = c; triangles[idx++] = d;
        }
        var mesh = new Mesh { vertices = vertices, triangles = triangles };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    void Tube(string name, Vector3[] centers, float[] radii, Material material)
    {
        const int sides = 14;
        var vertices = new List<Vector3>();
        var indices = new List<int>();
        Vector3 startAxis = (centers[1] - centers[0]).normalized;
        Vector3 endAxis = (centers[centers.Length - 1] - centers[centers.Length - 2]).normalized;
        vertices.Add(centers[0] - startAxis * radii[0] * .75f);

        for (int ring = 0; ring < centers.Length; ring++)
        {
            Vector3 axis = (centers[Mathf.Min(ring + 1, centers.Length - 1)] -
                centers[Mathf.Max(ring - 1, 0)]).normalized;
            Vector3 basis = Vector3.Cross(axis, Vector3.forward);
            if (basis.sqrMagnitude < .01f) basis = Vector3.Cross(axis, Vector3.right);
            basis.Normalize();
            Vector3 normal = Vector3.Cross(axis, basis);
            for (int i = 0; i < sides; i++)
            {
                float t = i * Mathf.PI * 2f / sides;
                vertices.Add(centers[ring] + radii[ring] * (basis * Mathf.Cos(t) + normal * Mathf.Sin(t)));
            }
        }
        int endCap = vertices.Count;
        vertices.Add(centers[centers.Length - 1] + endAxis * radii[radii.Length - 1] * .75f);

        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;
            indices.Add(0); indices.Add(1 + next); indices.Add(1 + i);
        }
        for (int ring = 0; ring < centers.Length - 1; ring++)
        {
            int rowA = 1 + ring * sides;
            int rowB = rowA + sides;
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                indices.Add(rowA + i); indices.Add(rowA + next); indices.Add(rowB + i);
                indices.Add(rowA + next); indices.Add(rowB + next); indices.Add(rowB + i);
            }
        }
        int lastRow = 1 + (centers.Length - 1) * sides;
        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;
            indices.Add(endCap); indices.Add(lastRow + i); indices.Add(lastRow + next);
        }

        var mesh = new Mesh { name = name, vertices = vertices.ToArray(), triangles = indices.ToArray() };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AddPart(name, mesh, Vector3.zero, Quaternion.identity, material);
    }

    void OnDestroy()
    {
        foreach (var material in materials) Destroy(material);
        foreach (var mesh in meshes) Destroy(mesh);
    }
}
