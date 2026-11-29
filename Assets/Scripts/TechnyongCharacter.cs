using System.Collections.Generic;
using UnityEngine;

// 정면 +Z, 발바닥 y=0. 참조 이미지의 실루엣을 Unity 메시로 구성한다.
public sealed class TechnyongCharacter : MonoBehaviour
{
    [SerializeField] Shader bodyShader;
    readonly List<Material> materials = new List<Material>();
    readonly List<Mesh> meshes = new List<Mesh>();

    void Awake()
    {
        var charcoal = ColorMaterial(new Color(.36f, .39f, .44f));
        var belly = ColorMaterial(new Color(.73f, .76f, .79f));
        var dark = ColorMaterial(new Color(.09f, .10f, .14f));
        var white = ColorMaterial(new Color(.97f, .97f, .98f));
        var blush = ColorMaterial(new Color(1f, .47f, .43f));
        var tail = ColorMaterial(new Color(.66f, .64f, .63f));
        var red = ColorMaterial(new Color(.89f, .16f, .23f));
        var blue = ColorMaterial(new Color(.15f, .32f, .78f));

        Ellipsoid("Body", new Vector3(0f, .27f, 0f), new Vector3(.365f, .43f, .274f), charcoal);
        Ellipsoid("Light gray belly", new Vector3(0f, .28f, .122f), new Vector3(.243f, .25f, .071f), belly);
        Ellipsoid("Round head", new Vector3(0f, .61f, 0f), new Vector3(.528f, .454f, .405f), charcoal);
        Ellipsoid("Round cheeks", new Vector3(0f, .52f, .032f), new Vector3(.485f, .26f, .346f), charcoal);

        for (int side = -1; side <= 1; side += 2)
        {
            Ellipsoid("Ear", new Vector3(.249f * side, .680f, -.023f), new Vector3(.101f, .093f, .086f), charcoal,
                new Vector3(0, 0, side * 24));
            Ellipsoid("Arm", new Vector3(.188f * side, .297f, .025f), new Vector3(.104f, .211f, .124f), charcoal,
                new Vector3(0, 0, side * 15));
            Ellipsoid("Short foot", new Vector3(.099f * side, .065f, .044f), new Vector3(.147f, .129f, .194f), charcoal);
            Ellipsoid("Eye", new Vector3(.107f * side, .585f, .183f), new Vector3(.056f, .057f, .028f), dark);
            Ellipsoid("Eye glint", new Vector3(.107f * side - .009f, .593f, .197f), new Vector3(.017f, .016f, .012f), white);
            Ellipsoid("Pale eyebrow", new Vector3(.100f * side, .653f, .176f), new Vector3(.047f, .026f, .026f), white);
            Ellipsoid("Pink cheek", new Vector3(.166f * side, .545f, .174f), new Vector3(.086f, .036f, .029f), blush);
            Ellipsoid("Cheek accent", new Vector3(.179f * side, .547f, .191f), new Vector3(.025f, .010f, .009f), dark);
            Tube(side > 0 ? "Red horn" : "Blue horn",
                new[] { new Vector3(.134f * side, .790f, -.012f), new Vector3(.153f * side, .863f, -.046f),
                    new Vector3(.174f * side, .922f, -.041f), new Vector3(.178f * side, .944f, -.023f) },
                new[] { .044f, .036f, .028f, .006f }, side > 0 ? red : blue);
        }

        Tube("Small smile",
            new[] { new Vector3(-.056f, .526f, .205f), new Vector3(-.032f, .510f, .209f),
                new Vector3(0, .521f, .211f), new Vector3(.032f, .510f, .209f), new Vector3(.056f, .526f, .205f) },
            new[] { .007f, .008f, .008f, .008f, .007f }, dark);
        Tube("Short upward tail",
            new[] { new Vector3(0f, .17f, -.107f), new Vector3(.034f, .13f, -.18f),
                new Vector3(.080f, .14f, -.23f), new Vector3(.110f, .182f, -.255f),
                new Vector3(.117f, .215f, -.246f) }, new[] { .050f, .046f, .041f, .034f, .019f }, charcoal);
        Ellipsoid("Tail tip", new Vector3(.118f, .205f, -.246f), new Vector3(.059f, .070f, .055f), tail);
        for (int i = 0; i < 3; i++)
            Ellipsoid("Back ridge", new Vector3(0f, .28f + .060f * i, -.125f + .011f * i),
                new Vector3(.058f, .049f, .053f), tail);
    }

    Material ColorMaterial(Color color)
    {
        var shader = bodyShader != null ? bodyShader : Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null && UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null)
            shader = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.defaultShader;
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Standard");
        var material = new Material(shader) { color = color };
        material.SetFloat("_Smoothness", .22f);
        materials.Add(material);
        return material;
    }

    void Ellipsoid(string name, Vector3 at, Vector3 dimensions, Material material, Vector3 euler = default)
    {
        var part = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        part.name = name;
        part.transform.SetParent(transform, false);
        part.transform.localPosition = at;
        part.transform.localScale = dimensions;
        part.transform.localRotation = Quaternion.Euler(euler);
        part.GetComponent<Renderer>().sharedMaterial = material;
        var collider = part.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
    }

    void Tube(string name, Vector3[] centers, float[] radii, Material material)
    {
        const int sides = 12;
        var vertices = new Vector3[centers.Length * sides];
        var indices = new List<int>();
        for (int ring = 0; ring < centers.Length; ring++)
        {
            Vector3 axis = (centers[Mathf.Min(ring + 1, centers.Length - 1)] -
                centers[Mathf.Max(ring - 1, 0)]).normalized;
            Vector3 basis = Vector3.Cross(axis, Vector3.forward).normalized;
            if (basis.sqrMagnitude < .01f) basis = Vector3.right;
            Vector3 normal = Vector3.Cross(axis, basis);
            for (int i = 0; i < sides; i++)
            {
                float t = i * Mathf.PI * 2f / sides;
                int a = ring * sides + i;
                vertices[a] = centers[ring] + radii[ring] * (basis * Mathf.Cos(t) + normal * Mathf.Sin(t));
                if (ring == 0) continue;
                int b = ring * sides + (i + 1) % sides;
                indices.Add(a - sides); indices.Add(b - sides); indices.Add(a);
                indices.Add(b - sides); indices.Add(b); indices.Add(a);
            }
        }
        for (int i = 1; i < sides - 1; i++)
        {
            int end = vertices.Length - sides;
            indices.Add(0); indices.Add(i + 1); indices.Add(i);
            indices.Add(end); indices.Add(end + i); indices.Add(end + i + 1);
        }
        var mesh = new Mesh { name = name, vertices = vertices, triangles = indices.ToArray() };
        mesh.RecalculateNormals();
        meshes.Add(mesh);
        var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        part.transform.SetParent(transform, false);
        part.GetComponent<MeshFilter>().sharedMesh = mesh;
        part.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    void OnDestroy()
    {
        foreach (var material in materials) Destroy(material);
        foreach (var mesh in meshes) Destroy(mesh);
    }
}

