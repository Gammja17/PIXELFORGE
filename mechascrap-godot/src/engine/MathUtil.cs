// PixelForge — 수학 유틸 (vec3 / mat4 / 노이즈 / 난수). engine/math.js 이식
// 행렬은 원본과 같은 column-major 16칸 (m[12..14] 이 위치)
using System.Runtime.CompilerServices;

namespace MechaScrap;

public static class v3
{
    public static V3 add(V3 a, V3 b) => new(a.x + b.x, a.y + b.y, a.z + b.z);
    public static V3 sub(V3 a, V3 b) => new(a.x - b.x, a.y - b.y, a.z - b.z);
    public static V3 scale(V3 a, double s) => new(a.x * s, a.y * s, a.z * s);
    public static double dot(V3 a, V3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
    public static V3 cross(V3 a, V3 b) => new(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
    public static double len(V3 a) => Math.hypot(a.x, a.y, a.z);
    public static V3 norm(V3 a) { double l = Math.hypot(a.x, a.y, a.z); if (l == 0) l = 1; return new(a.x / l, a.y / l, a.z / l); }
    public static V3 lerp(V3 a, V3 b, double t) => new(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t);
}

/// 4x4 행렬 값 타입 (원본 Float32Array(16)). m[i] 로 읽고 쓴다
public struct M4
{
    public float m0, m1, m2, m3, m4, m5, m6, m7, m8, m9, m10, m11, m12, m13, m14, m15;
    public float this[int i]
    {
        readonly get => Unsafe.Add(ref Unsafe.AsRef(in m0), i);
        set => Unsafe.Add(ref m0, i) = value;
    }
    public readonly Godot.Transform3D G => new(new Godot.Basis(new Godot.Vector3(m0, m1, m2), new Godot.Vector3(m4, m5, m6), new Godot.Vector3(m8, m9, m10)), new Godot.Vector3(m12, m13, m14));
}

public static class m4
{
    public static M4 identity() => new() { m0 = 1, m5 = 1, m10 = 1, m15 = 1 };
    public static M4 multiply(in M4 a, in M4 b)
    {
        if (Math.coarse) { var w = new M4(); for (int c = 0; c < 4; c++) for (int r = 0; r < 4; r++) w[c * 4 + r] = (float)((double)a[r] * b[c * 4] + (double)a[4 + r] * b[c * 4 + 1] + (double)a[8 + r] * b[c * 4 + 2] + (double)a[12 + r] * b[c * 4 + 3]); return w; } // 흐름 비교 때만: 원본처럼 double 로 더하고 깎는다
        M4 o;
        o.m0 = a.m0 * b.m0 + a.m4 * b.m1 + a.m8 * b.m2 + a.m12 * b.m3;
        o.m1 = a.m1 * b.m0 + a.m5 * b.m1 + a.m9 * b.m2 + a.m13 * b.m3;
        o.m2 = a.m2 * b.m0 + a.m6 * b.m1 + a.m10 * b.m2 + a.m14 * b.m3;
        o.m3 = a.m3 * b.m0 + a.m7 * b.m1 + a.m11 * b.m2 + a.m15 * b.m3;
        o.m4 = a.m0 * b.m4 + a.m4 * b.m5 + a.m8 * b.m6 + a.m12 * b.m7;
        o.m5 = a.m1 * b.m4 + a.m5 * b.m5 + a.m9 * b.m6 + a.m13 * b.m7;
        o.m6 = a.m2 * b.m4 + a.m6 * b.m5 + a.m10 * b.m6 + a.m14 * b.m7;
        o.m7 = a.m3 * b.m4 + a.m7 * b.m5 + a.m11 * b.m6 + a.m15 * b.m7;
        o.m8 = a.m0 * b.m8 + a.m4 * b.m9 + a.m8 * b.m10 + a.m12 * b.m11;
        o.m9 = a.m1 * b.m8 + a.m5 * b.m9 + a.m9 * b.m10 + a.m13 * b.m11;
        o.m10 = a.m2 * b.m8 + a.m6 * b.m9 + a.m10 * b.m10 + a.m14 * b.m11;
        o.m11 = a.m3 * b.m8 + a.m7 * b.m9 + a.m11 * b.m10 + a.m15 * b.m11;
        o.m12 = a.m0 * b.m12 + a.m4 * b.m13 + a.m8 * b.m14 + a.m12 * b.m15;
        o.m13 = a.m1 * b.m12 + a.m5 * b.m13 + a.m9 * b.m14 + a.m13 * b.m15;
        o.m14 = a.m2 * b.m12 + a.m6 * b.m13 + a.m10 * b.m14 + a.m14 * b.m15;
        o.m15 = a.m3 * b.m12 + a.m7 * b.m13 + a.m11 * b.m14 + a.m15 * b.m15;
        return o;
    }
    public static M4 ortho(double l, double r, double b, double t, double n, double f)
    {
        var m = new M4();
        m[0] = (float)(2 / (r - l)); m[5] = (float)(2 / (t - b)); m[10] = (float)(-2 / (f - n));
        m[12] = (float)(-(r + l) / (r - l)); m[13] = (float)(-(t + b) / (t - b)); m[14] = (float)(-(f + n) / (f - n)); m[15] = 1;
        return m;
    }
    public static M4 perspective(double fovy, double aspect, double n, double f)
    {
        var m = new M4(); double t = 1 / Math.tan(fovy / 2);
        m[0] = (float)(t / aspect); m[5] = (float)t; m[10] = (float)((f + n) / (n - f)); m[11] = -1; m[14] = (float)((2 * f * n) / (n - f));
        return m;
    }
    // 카메라 위치(eye)에서 forward 방향을 보는 view 행렬
    public static M4 lookDir(V3 eye, V3 fwd, V3? upHint = null)
    {
        var z = v3.norm(v3.scale(fwd, -1));
        var x = v3.cross(upHint ?? new V3(0, 1, 0), z);
        if (v3.len(x) < 1e-5) x = [1, 0, 0];
        x = v3.norm(x);
        var y = v3.cross(z, x);
        var m = new M4();
        m[0] = (float)x[0]; m[4] = (float)x[1]; m[8] = (float)x[2];
        m[1] = (float)y[0]; m[5] = (float)y[1]; m[9] = (float)y[2];
        m[2] = (float)z[0]; m[6] = (float)z[1]; m[10] = (float)z[2];
        m[12] = (float)-v3.dot(x, eye); m[13] = (float)-v3.dot(y, eye); m[14] = (float)-v3.dot(z, eye); m[15] = 1;
        return m;
    }
    // 위치/회전(오일러 XYZ, 라디안)/스케일 → 모델 행렬
    public static M4 fromTRS(V3 p, V3 r, V3 s)
    {
        var (sx, cx) = Math.sincos(r.x); var (sy, cy) = Math.sincos(r.y); var (sz, cz) = Math.sincos(r.z);
        // R = Ry * Rx * Rz  (yaw → pitch → roll, 게임에서 다루기 쉬운 순서)
        double m00 = cy * cz + sy * sx * sz, m01 = -cy * sz + sy * sx * cz, m02 = sy * cx;
        double m10 = cx * sz, m11 = cx * cz, m12 = -sx;
        double m20 = -sy * cz + cy * sx * sz, m21 = sy * sz + cy * sx * cz, m22 = cy * cx;
        M4 m;
        m.m0 = (float)(m00 * s.x); m.m1 = (float)(m10 * s.x); m.m2 = (float)(m20 * s.x); m.m3 = 0;
        m.m4 = (float)(m01 * s.y); m.m5 = (float)(m11 * s.y); m.m6 = (float)(m21 * s.y); m.m7 = 0;
        m.m8 = (float)(m02 * s.z); m.m9 = (float)(m12 * s.z); m.m10 = (float)(m22 * s.z); m.m11 = 0;
        m.m12 = (float)p.x; m.m13 = (float)p.y; m.m14 = (float)p.z; m.m15 = 1;
        return m;
    }
    public static V3 transformPoint(in M4 m, V3 p) => new(
        m.m0 * p.x + m.m4 * p.y + m.m8 * p.z + m.m12,
        m.m1 * p.x + m.m5 * p.y + m.m9 * p.z + m.m13,
        m.m2 * p.x + m.m6 * p.y + m.m10 * p.z + m.m14);
    public static V3 transformDir(in M4 m, V3 d) => new(
        m.m0 * d.x + m.m4 * d.y + m.m8 * d.z, m.m1 * d.x + m.m5 * d.y + m.m9 * d.z, m.m2 * d.x + m.m6 * d.y + m.m10 * d.z);
    // 법선 행렬: 모델 행렬 3x3의 역전치 (비균등 스케일에서도 법선이 맞도록)
    public static float[] normalMatrix(in M4 m)
    {
        var o = new float[9];
        double a00 = m[0], a01 = m[1], a02 = m[2], a10 = m[4], a11 = m[5], a12 = m[6], a20 = m[8], a21 = m[9], a22 = m[10];
        double b01 = a22 * a11 - a12 * a21, b11 = -a22 * a10 + a12 * a20, b21 = a21 * a10 - a11 * a20;
        double det = a00 * b01 + a01 * b11 + a02 * b21;
        det = det != 0 ? 1 / det : 0;
        o[0] = (float)(b01 * det); o[3] = (float)((-a22 * a01 + a02 * a21) * det); o[6] = (float)((a12 * a01 - a02 * a11) * det);
        o[1] = (float)(b11 * det); o[4] = (float)((a22 * a00 - a02 * a20) * det); o[7] = (float)((-a12 * a00 + a02 * a10) * det);
        o[2] = (float)(b21 * det); o[5] = (float)((-a21 * a00 + a01 * a20) * det); o[8] = (float)((a11 * a00 - a01 * a10) * det);
        return o;
    }
}

/// rng(seed) 가 돌려주는 난수기: R(), R.range(a, b), R.pick(arr)
public sealed class Rng(double seed = 1)
{
    uint s = (uint)(long)seed is var q && q != 0 ? q : 1;
    public double Next() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return s / 4294967296.0; }
    public double range(double a, double b) => a + (b - a) * Next();
    public T pick<T>(IReadOnlyList<T> arr) => arr[(int)(Next() * arr.Count)];
}

public static class MathUtil
{
    public static double lerp(double a, double b, double t) => a + (b - a) * t;
    public static double clamp(double x, double a, double b) => Math.min(b, Math.max(a, x));
    public static double smoothstep(double a, double b, double x) { double t = clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
    // 프레임레이트와 무관한 지수 감쇠 보간 (부드러운 카메라/회전에 사용)
    public static double damp(double a, double b, double lambda, double dt) => lerp(a, b, 1 - Math.exp(-lambda * dt));
    public static double dampAngle(double a, double b, double lambda, double dt)
    {
        double d = ((b - a + Math.PI) % (Math.PI * 2)) - Math.PI;
        if (d < -Math.PI) d += Math.PI * 2;
        return a + d * (1 - Math.exp(-lambda * dt));
    }

    // ---- 시드 난수 / 값 노이즈 ----
    /// var R = rng(7); R.Next() / R.range() / R.pick()
    public static Rng rng(double seed = 1) => new(seed);

    static double hash2(int x, int y)
    {
        // JS: (x * 374761393 + y * 668265263) | 0  — 곱은 배정밀도, 마지막에 32비트로
        int h = unchecked((int)(uint)(long)((double)x * 374761393 + (double)y * 668265263));
        h = unchecked((h ^ (int)((uint)h >> 13)) * 1274126177);
        return (uint)(h ^ (int)((uint)h >> 16)) / 4294967296.0;
    }
    public static double noise2(double x, double y)
    {
        int xi = Math.floori(x), yi = Math.floori(y); double xf = x - xi, yf = y - yi;
        double u = xf * xf * (3 - 2 * xf), v = yf * yf * (3 - 2 * yf);
        double a = hash2(xi, yi), b = hash2(xi + 1, yi), c = hash2(xi, yi + 1), d = hash2(xi + 1, yi + 1);
        return lerp(lerp(a, b, u), lerp(c, d, u), v);
    }
    public static double fbm(double x, double y, int oct = 4)
    {
        double s = 0, a = 0.5, f = 1, n = 0;
        for (int i = 0; i < oct; i++) { s += noise2(x * f, y * f) * a; n += a; a *= 0.5; f *= 2; }
        return s / n;
    }
    static double hash3(int x, int y, int z)
    {
        int h = unchecked((int)(uint)(long)((double)x * 374761393 + (double)y * 668265263 + (double)z * 2147483647));
        h = unchecked((h ^ (int)((uint)h >> 13)) * 1274126177);
        return (uint)(h ^ (int)((uint)h >> 16)) / 4294967296.0;
    }
    public static double noise3(double x, double y, double z)
    {
        int xi = Math.floori(x), yi = Math.floori(y), zi = Math.floori(z);
        double xf = x - xi, yf = y - yi, zf = z - zi;
        double u = xf * xf * (3 - 2 * xf), v = yf * yf * (3 - 2 * yf), w = zf * zf * (3 - 2 * zf);
        double c(int a, int b, int d) => hash3(xi + a, yi + b, zi + d);
        double x00 = lerp(c(0, 0, 0), c(1, 0, 0), u), x10 = lerp(c(0, 1, 0), c(1, 1, 0), u);
        double x01 = lerp(c(0, 0, 1), c(1, 0, 1), u), x11 = lerp(c(0, 1, 1), c(1, 1, 1), u);
        return lerp(lerp(x00, x10, v), lerp(x01, x11, v), w);
    }
    public static double fbm3(double x, double y, double z, int oct = 4)
    {
        double s = 0, a = 0.5, f = 1, n = 0;
        for (int i = 0; i < oct; i++) { s += noise3(x * f + i * 17.3, y * f, z * f) * a; n += a; a *= 0.5; f *= 2; }
        return s / n;
    }
    // 축(axis) 기준 회전 행렬 (로드리게스)
    public static M4 axisAngle(V3 axis, double ang)
    {
        var q = v3.norm(axis); double x = q.x, y = q.y, z = q.z, c = Math.cos(ang), s = Math.sin(ang), t = 1 - c;
        var m = new M4();
        m[0] = (float)(t * x * x + c); m[1] = (float)(t * x * y + s * z); m[2] = (float)(t * x * z - s * y);
        m[4] = (float)(t * x * y - s * z); m[5] = (float)(t * y * y + c); m[6] = (float)(t * y * z + s * x);
        m[8] = (float)(t * x * z + s * y); m[9] = (float)(t * y * z - s * x); m[10] = (float)(t * z * z + c);
        m[15] = 1;
        return m;
    }
    // 기저 벡터(오른쪽, 위, 앞)와 위치로 모델 행렬 만들기
    public static M4 basisMatrix(V3 right, V3 up, V3 fwd, V3 pos, double scale = 1)
    {
        var m = new M4();
        for (int i = 0; i < 3; i++) { m[i] = (float)(right[i] * scale); m[4 + i] = (float)(up[i] * scale); m[8 + i] = (float)(fwd[i] * scale); m[12 + i] = (float)pos[i]; }
        m[15] = 1;
        return m;
    }
    public static V3 hexColor(string hex)
    {
        int n = Convert.ToInt32(hex.Replace("#", ""), 16);
        return [((n >> 16) & 255) / 255.0, ((n >> 8) & 255) / 255.0, (n & 255) / 255.0];
    }

    // ---- game/angle.js : 각도 공용 계산. 계속 도는 각도(포탑, 드릴, 보스)는 몇 바퀴든 쌓이므로 나머지(%) 대신 반올림으로 한 바퀴를 뺀다
    const double TAU = Math.PI * 2;
    public static double wrapA(double a) => a - TAU * Math.round(a / TAU);   // -π ~ π
    public static double angDiff(double a, double b) => wrapA(a - b);        // b 에서 a 까지 가까운 쪽으로 도는 각
}
