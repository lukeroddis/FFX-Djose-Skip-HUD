// SPDX-License-Identifier: MIT

namespace SkipHud;

/// <summary>The field camera: where a place in the game is on the screen.  World y points down.</summary>
internal sealed class Camera {
    /// <summary>What From needs: the world-to-camera matrix (16 floats), then the PS2's projection values.</summary>
    public const int VALUES = 22;
    private const int Y_SCALE = 21;
    private const float PS2_HEIGHT = 448f, CLOSEST = 1f;

    private readonly float[] _m;
    private readonly float   _lens;     // pixels for something one unit wide, one unit away
    private readonly Vector2 _centre;
    private Camera(float[] m, float lens, Vector2 centre) { _m = m; _lens = lens; _centre = centre; }

    /// <summary>Null if the values cannot be a camera (no field on screen).</summary>
    public static Camera? From(float[] m, Vector2 display) {
        if (!(m[Y_SCALE] > 1f) || !float.IsFinite(m[0]) || !float.IsFinite(m[14])) return null;
        return new(m, m[Y_SCALE] * display.Y / PS2_HEIGHT, display / 2f);   // on the HD picture the lens is square
    }

    /// <summary>In pixels; null if it is not in front of the camera.</summary>
    public Vector2? Project(Vector3 p) {
        // a row vector [x y z 1] times the matrix gives camera space
        float x = p.X * _m[0] + p.Y * _m[4] + p.Z * _m[8]  + _m[12];
        float y = p.X * _m[1] + p.Y * _m[5] + p.Z * _m[9]  + _m[13];
        float z = p.X * _m[2] + p.Y * _m[6] + p.Z * _m[10] + _m[14];
        return z > CLOSEST ? _centre + new Vector2(x, y) * (_lens / z) : null;
    }

    /// <summary>A path on the ground, (x, z) at height y; null unless every point is in front of the camera.</summary>
    public Vector2[]? ProjectPath(IEnumerable<Vector2> path, float y) {
        List<Vector2> points = [];
        foreach (Vector2 p in path) {
            if (Project(new(p.X, y, p.Y)) is not Vector2 pixel) return null;
            points.Add(pixel);
        }
        return [.. points];
    }
}
