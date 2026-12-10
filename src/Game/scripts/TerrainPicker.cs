using Godot;

namespace Emberfold.Game;

/// <summary>
/// Finds where a screen position hits the ground. Marches along the camera
/// ray against the terrain height and refines with bisection, so no physics
/// colliders are needed for the terrain.
/// </summary>
public sealed class TerrainPicker(TerrainView terrain, int width, int height)
{
    private const float Step = 1.0f;
    private const int MaxSteps = 1200;
    private const int RefineSteps = 12;

    public float HeightAt(float x, float z) => terrain.HeightAt(x, z);

    /// <summary>Ground point under the screen position, or null when the ray leaves the map.</summary>
    public Vector3? PickPoint(Camera3D camera, Vector2 screenPosition)
    {
        Vector3 origin = camera.ProjectRayOrigin(screenPosition);
        Vector3 direction = camera.ProjectRayNormal(screenPosition);
        if (direction.Y >= -0.001f)
        {
            return null;
        }

        // Skip the empty air above the highest possible ground.
        const float MaxGround = 40f;
        float startT = origin.Y > MaxGround ? (origin.Y - MaxGround) / -direction.Y : 0f;

        float previousT = startT;
        for (int i = 0; i < MaxSteps; i++)
        {
            float t = startT + (i * Step);
            Vector3 p = origin + (direction * t);
            if (p.Y <= terrain.HeightAt(p.X, p.Z))
            {
                return Refine(origin, direction, previousT, t);
            }

            previousT = t;
        }

        return null;
    }

    /// <summary>Cell under the screen position, or null outside the map.</summary>
    public Vector2I? PickCell(Camera3D camera, Vector2 screenPosition)
    {
        if (PickPoint(camera, screenPosition) is not { } point)
        {
            return null;
        }

        int x = Mathf.FloorToInt(point.X);
        int z = Mathf.FloorToInt(point.Z);
        return x >= 0 && z >= 0 && x < width && z < height ? new Vector2I(x, z) : null;
    }

    private Vector3 Refine(Vector3 origin, Vector3 direction, float above, float below)
    {
        for (int i = 0; i < RefineSteps; i++)
        {
            float middle = (above + below) * 0.5f;
            Vector3 p = origin + (direction * middle);
            if (p.Y <= terrain.HeightAt(p.X, p.Z))
            {
                below = middle;
            }
            else
            {
                above = middle;
            }
        }

        return origin + (direction * below);
    }
}
