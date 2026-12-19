using Godot;

namespace Emberfold.Game.Art;

/// <summary>
/// Loads the meshes modelled in Blender (tools/art/*.py, written by
/// tools/build-models.sh into res://models/*.mdl).
/// </summary>
/// <remarks>
/// Format, little-endian: "B2MD", version (1), vertex count, index count;
/// per vertex 11 floats (position, normal, colour rgba, tag); then the
/// indices as 32-bit integers. The colour alpha is the part and the tag the
/// limb, as person.gdshader and animal.gdshader expect them.
/// </remarks>
public static class ModelFile
{
    private const int FloatsPerVertex = 11;
    private const int HeaderBytes = 16;

    public static ArrayMesh Load(string path)
    {
        byte[] bytes = Godot.FileAccess.GetFileAsBytes(path);
        if (bytes.Length < HeaderBytes || bytes[0] != 'B' || bytes[1] != '2' || bytes[2] != 'M' || bytes[3] != 'D')
        {
            throw new InvalidOperationException($"Not a model file: {path}");
        }

        int version = BitConverter.ToInt32(bytes, 4);
        int vertexCount = BitConverter.ToInt32(bytes, 8);
        int indexCount = BitConverter.ToInt32(bytes, 12);
        if (version != 1 || bytes.Length != HeaderBytes + (vertexCount * FloatsPerVertex * sizeof(float)) + (indexCount * sizeof(int)))
        {
            throw new InvalidOperationException($"Unsupported or damaged model file: {path}");
        }

        var vertices = new Vector3[vertexCount];
        var normals = new Vector3[vertexCount];
        var colors = new Color[vertexCount];
        var tags = new Vector2[vertexCount];
        int offset = HeaderBytes;
        for (int i = 0; i < vertexCount; i++)
        {
            ReadOnlySpan<float> v = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(bytes.AsSpan(offset, FloatsPerVertex * sizeof(float)));
            vertices[i] = new Vector3(v[0], v[1], v[2]);
            normals[i] = new Vector3(v[3], v[4], v[5]);
            colors[i] = new Color(v[6], v[7], v[8], v[9]);
            tags[i] = new Vector2(0f, v[10]);
            offset += FloatsPerVertex * sizeof(float);
        }

        int[] indices = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, int>(bytes.AsSpan(offset, indexCount * sizeof(int))).ToArray();
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Color] = colors;
        arrays[(int)Mesh.ArrayType.TexUV2] = tags;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
