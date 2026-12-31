using Godot;

namespace EarthB.Planet;

// Indexed geometry shared by branches, leaf sprays and the forest floor.
internal sealed class PlantSurface
{
    private readonly List<Vector3> positions = new(), normals = new();
    private readonly List<Vector2> uv = new(), traits = new();
    private readonly List<int> indices = new();

    public int Add(Vector3 p, Vector3 n, Vector2 texture, Vector2 extra)
    {
        positions.Add(p); normals.Add(n); uv.Add(texture); traits.Add(extra);
        return positions.Count - 1;
    }

    private void Triangle(int a, int b, int c)
    {
        if ((positions[b] - positions[a]).Cross(positions[c] - positions[a]).Dot(normals[a]) > 0) (b, c) = (c, b);
        indices.Add(a); indices.Add(b); indices.Add(c);
    }

    public void Quad(int a, int b, int c, int d)
    {
        // At the centres of radial caps a row may collapse into a single point.
        if (positions[a] != positions[b]) Triangle(a, b, c);
        if (positions[c] != positions[d]) Triangle(c, b, d);
    }

    public ArrayMesh Bake(ShaderMaterial material)
    {
        var data = new Godot.Collections.Array();
        data.Resize((int)Mesh.ArrayType.Max);
        data[(int)Mesh.ArrayType.Vertex] = positions.ToArray();
        data[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        data[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
        data[(int)Mesh.ArrayType.TexUV2] = traits.ToArray();
        data[(int)Mesh.ArrayType.Index] = indices.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, data);
        mesh.SurfaceSetMaterial(0, material);
        return mesh;
    }
}
