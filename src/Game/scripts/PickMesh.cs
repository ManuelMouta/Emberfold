using Godot;

namespace Emberfold.Game;

/// <summary>
/// The triangles of a model, kept in plain arrays so that a ray can be tested
/// against them every frame without calling the engine or allocating. One copy
/// per mesh, made the first time the cursor comes near it.
/// </summary>
public sealed class PickMesh
{
    private static readonly Dictionary<Mesh, PickMesh> Cache = [];

    private readonly Vector3[] _corners;
    private readonly Vector3 _min;
    private readonly Vector3 _max;

    private PickMesh(Mesh mesh)
    {
        _corners = mesh.GetFaces();
        Aabb box = mesh.GetAabb();
        _min = box.Position;
        _max = box.End;
    }

    public static PickMesh Of(Mesh mesh)
    {
        if (!Cache.TryGetValue(mesh, out PickMesh? pick))
        {
            Cache[mesh] = pick = new PickMesh(mesh);
        }

        return pick;
    }

    /// <summary>
    /// How far along the ray (in lengths of <paramref name="direction"/>) it first meets a
    /// face, from either side, or infinity. Only what is below <paramref name="top"/> counts.
    /// </summary>
    public float HitBy(Vector3 origin, Vector3 direction, float top = float.PositiveInfinity)
    {
        float best = float.PositiveInfinity;
        if (float.IsInfinity(HitBox(origin, direction, _min, _max)))
        {
            return best;
        }

        for (int i = 0; i + 2 < _corners.Length; i += 3)
        {
            // Moller and Trumbore's test.
            Vector3 corner = _corners[i];
            Vector3 edge1 = _corners[i + 1] - corner;
            Vector3 edge2 = _corners[i + 2] - corner;
            Vector3 p = direction.Cross(edge2);
            float determinant = edge1.Dot(p);
            if (MathF.Abs(determinant) < 1e-9f)
            {
                continue;
            }

            Vector3 s = (origin - corner) / determinant;
            float u = s.Dot(p);
            if (u is < 0f or > 1f)
            {
                continue;
            }

            Vector3 q = s.Cross(edge1);
            float v = direction.Dot(q);
            float t = edge2.Dot(q);
            if (v >= 0f && u + v <= 1f && t > 0f && t < best && origin.Y + (direction.Y * t) <= top)
            {
                best = t;
            }
        }

        return best;
    }

    /// <summary>How far along the ray it enters a box, or infinity.</summary>
    public static float HitBox(Vector3 origin, Vector3 direction, Vector3 min, Vector3 max)
    {
        float near = 0f;
        float far = float.PositiveInfinity;
        for (int axis = 0; axis < 3; axis++)
        {
            if (MathF.Abs(direction[axis]) < 1e-9f)
            {
                if (origin[axis] < min[axis] || origin[axis] > max[axis])
                {
                    return float.PositiveInfinity;
                }

                continue;
            }

            float a = (min[axis] - origin[axis]) / direction[axis];
            float b = (max[axis] - origin[axis]) / direction[axis];
            near = MathF.Max(near, MathF.Min(a, b));
            far = MathF.Min(far, MathF.Max(a, b));
        }

        return near <= far ? near : float.PositiveInfinity;
    }
}
