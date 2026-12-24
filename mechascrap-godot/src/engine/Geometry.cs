// PixelForge — 로우폴리 지오메트리 빌더. engine/geometry.js 이식
// 모든 도형은 "플랫 셰이딩"(면마다 법선 하나)으로 만든다. 픽셀화했을 때 면이 또렷한 색 덩어리로 보이게.
using Godot;
using static MechaScrap.MathUtil;

namespace MechaScrap;

public class Geometry
{
    public List<double> pos = [], nrm = [], col = [], uv = [];
    public bool shared;          // 여러 InstancedMesh 가 함께 쓰면 렌더러가 자동 회수하지 않게
    internal Rid _gpu;           // Godot 메시
    internal long usedFrame;
    public int vertexCount => pos.Count / 3;

    // 삼각형 하나 추가 (반시계 방향이 앞면). 법선은 면 법선으로 자동 계산
    public Geometry tri(V3 a, V3 b, V3 c, V3? color = null, double[][] uvs = null, V3? normal = null)
    {
        var n = normal ?? v3.norm(v3.cross(v3.sub(b, a), v3.sub(c, a)));
        var k = color ?? new V3(1, 1, 1);
        put(a, n, k); put(b, n, k); put(c, n, k);
        if (uvs != null) { uv.AddRange(uvs[0]); uv.AddRange(uvs[1]); uv.AddRange(uvs[2]); } else for (int i = 0; i < 6; i++) uv.Add(0);
        return this;
    }
    void put(V3 p, V3 n, V3 c)
    {
        pos.Add(p.x); pos.Add(p.y); pos.Add(p.z); nrm.Add(n.x); nrm.Add(n.y); nrm.Add(n.z); col.Add(c.x); col.Add(c.y); col.Add(c.z);
    }
    public Geometry quad(V3 a, V3 b, V3 c, V3 d, V3? color = null, double[][] uvs = null, V3? normal = null)
    {
        tri(a, b, c, color, uvs != null ? [uvs[0], uvs[1], uvs[2]] : null, normal);
        tri(a, c, d, color, uvs != null ? [uvs[0], uvs[2], uvs[3]] : null, normal);
        return this;
    }

    // 정점 색을 함수로 다시 칠하기: fn(위치, 법선, 면인덱스) → [r,g,b]
    public Geometry paint(Func<V3, V3, int, V3> fn)
    {
        for (int i = 0; i < vertexCount; i += 3)
        {
            int face = i / 3;
            double cx = (pos[i * 3] + pos[i * 3 + 3] + pos[i * 3 + 6]) / 3;
            double cy = (pos[i * 3 + 1] + pos[i * 3 + 4] + pos[i * 3 + 7]) / 3;
            double cz = (pos[i * 3 + 2] + pos[i * 3 + 5] + pos[i * 3 + 8]) / 3;
            var c = fn([cx, cy, cz], [nrm[i * 3], nrm[i * 3 + 1], nrm[i * 3 + 2]], face);
            for (int k = 0; k < 3; k++) { int o = (i + k) * 3; col[o] = c.x; col[o + 1] = c.y; col[o + 2] = c.z; }
        }
        return this;
    }
    public Geometry paint(Func<V3, V3, V3> fn) => paint((p, n, _) => fn(p, n));

    // 다른 지오메트리를 변환해서 합치기 (드로우콜 줄이기)
    //   g.merge(o, new() { position = [..], rotation = [..], scale = 1.2 or [..], color = [..] })
    public Geometry merge(Geometry other, MergeOpt o = null)
    {
        o ??= new();
        var m = m4.fromTRS(o.position, o.rotation, o.scale);
        var nm = m4.normalMatrix(m);
        int N = other.vertexCount;
        for (int i = 0; i < N; i++)
        {
            var p = m4.transformPoint(m, [other.pos[i * 3], other.pos[i * 3 + 1], other.pos[i * 3 + 2]]);
            double n0 = other.nrm[i * 3], n1 = other.nrm[i * 3 + 1], n2 = other.nrm[i * 3 + 2];
            var nn = v3.norm([nm[0] * n0 + nm[3] * n1 + nm[6] * n2, nm[1] * n0 + nm[4] * n1 + nm[7] * n2, nm[2] * n0 + nm[5] * n1 + nm[8] * n2]);
            put(p, nn, o.color ?? new V3(other.col[i * 3], other.col[i * 3 + 1], other.col[i * 3 + 2]));
            uv.Add(other.uv[i * 2]); uv.Add(other.uv[i * 2 + 1]);
        }
        return this;
    }
    public Geometry merge(Geometry other, V3? position, V3? rotation = null, Scl? scale = null, V3? color = null)
        => merge(other, new MergeOpt { position = position ?? default, rotation = rotation ?? default, scale = scale ?? 1.0, color = color });

    /// Godot 메시로 올린다 (한 번만). 색은 1 을 넘는 값도 있어 CUSTOM0(실수)에 담는다
    internal Rid upload()
    {
        if (_gpu.IsValid) return _gpu;
        int n = vertexCount;
        var vp = new Vector3[n]; var vn = new Vector3[n]; var vc = new float[n * 3];
        for (int i = 0; i < n; i++)
        {
            vp[i] = new((float)pos[i * 3], (float)pos[i * 3 + 1], (float)pos[i * 3 + 2]);
            vn[i] = new((float)nrm[i * 3], (float)nrm[i * 3 + 1], (float)nrm[i * 3 + 2]);
        }
        for (int i = 0; i < vc.Length; i++) vc[i] = (float)col[i];
        var a = new Godot.Collections.Array(); a.Resize((int)Godot.Mesh.ArrayType.Max);
        a[(int)Godot.Mesh.ArrayType.Vertex] = vp; a[(int)Godot.Mesh.ArrayType.Normal] = vn; a[(int)Godot.Mesh.ArrayType.Custom0] = vc;
        _gpu = RenderingServer.MeshCreate();
        if (n > 0) RenderingServer.MeshAddSurfaceFromArrays(_gpu, RenderingServer.PrimitiveType.Triangles, a, null, null,
            (RenderingServer.ArrayFormat)((long)Godot.Mesh.ArrayCustomFormat.RgbFloat << (int)Godot.Mesh.ArrayFormat.FormatCustom0Shift));
        return _gpu;
    }
    public void dispose() { if (_gpu.IsValid) RenderingServer.FreeRid(_gpu); _gpu = default; }

    // ---------- 기본 도형 ----------

    // 바닥 중앙이 원점인 상자
    public static Geometry box(double w = 1, double h = 1, double d = 1, V3? color = null)
    {
        var g = new Geometry(); double x = w / 2, z = d / 2;
        static V3 P(double a, double b, double c) => new(a, b, c);
        g.quad(P(-x, 0, z), P(x, 0, z), P(x, h, z), P(-x, h, z), color);     // 앞
        g.quad(P(x, 0, -z), P(-x, 0, -z), P(-x, h, -z), P(x, h, -z), color); // 뒤
        g.quad(P(x, 0, z), P(x, 0, -z), P(x, h, -z), P(x, h, z), color);     // 오른쪽
        g.quad(P(-x, 0, -z), P(-x, 0, z), P(-x, h, z), P(-x, h, -z), color); // 왼쪽
        g.quad(P(-x, h, z), P(x, h, z), P(x, h, -z), P(-x, h, -z), color);   // 위
        g.quad(P(-x, 0, -z), P(x, 0, -z), P(x, 0, z), P(-x, 0, z), color);   // 아래
        return g;
    }

    // y=0 ~ h 원기둥 (rTop=0이면 원뿔)
    public static Geometry cylinder(double rTop = 0.5, double rBottom = 0.5, double h = 1, int seg = 6, V3? color = null, bool caps = true)
    {
        var g = new Geometry();
        for (int i = 0; i < seg; i++)
        {
            double a0 = ((double)i / seg) * Math.PI * 2, a1 = ((double)(i + 1) / seg) * Math.PI * 2;
            V3 b0 = [Math.cos(a0) * rBottom, 0, Math.sin(a0) * rBottom], b1 = [Math.cos(a1) * rBottom, 0, Math.sin(a1) * rBottom];
            V3 t0 = [Math.cos(a0) * rTop, h, Math.sin(a0) * rTop], t1 = [Math.cos(a1) * rTop, h, Math.sin(a1) * rTop];
            if (rTop > 0) g.quad(b1, b0, t0, t1, color); else g.tri(b1, b0, [0, h, 0], color);
            if (caps)
            {
                g.tri([0, 0, 0], b0, b1, color);
                if (rTop > 0) g.tri([0, h, 0], t1, t0, color);
            }
        }
        return g;
    }
    public static Geometry cone(double r = 0.5, double h = 1, int seg = 6, V3? color = null) => cylinder(0, r, h, seg, color);

    // 울퉁불퉁한 로우폴리 구 (jitter로 바위/나뭇잎 덩어리)
    public static Geometry icosphere(double r = 0.5, int subdiv = 1, V3? color = null, double jitter = 0, double seed = 1, double squashY = 1)
    {
        double t = (1 + Math.sqrt(5)) / 2;
        var verts = new List<V3> { new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0), new(0, -1, t), new(0, 1, t), new(0, -1, -t), new(0, 1, -t), new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1) }.map((q) => v3.norm(q));
        List<int[]> faces = [[0, 11, 5], [0, 5, 1], [0, 1, 7], [0, 7, 10], [0, 10, 11], [1, 5, 9], [5, 11, 4], [11, 10, 2], [10, 7, 6], [7, 1, 8], [3, 9, 4], [3, 4, 2], [3, 2, 6], [3, 6, 8], [3, 8, 9], [4, 9, 5], [2, 4, 11], [6, 2, 10], [8, 6, 7], [9, 8, 1]];
        for (int s = 0; s < subdiv; s++)
        {
            var cache = new Dictionary<(int, int), int>(); var nf = new List<int[]>();
            int mid(int a, int b)
            {
                var k = a < b ? (a, b) : (b, a);
                if (!cache.ContainsKey(k)) { verts.Add(v3.norm(v3.scale(v3.add(verts[a], verts[b]), 0.5))); cache[k] = verts.Count - 1; }
                return cache[k];
            }
            foreach (var f in faces)
            {
                int a = f[0], b = f[1], c = f[2], ab = mid(a, b), bc = mid(b, c), ca = mid(c, a);
                nf.push([a, ab, ca], [b, bc, ab], [c, ca, bc], [ab, bc, ca]);
            }
            faces = nf;
        }
        var R = rng(seed);
        verts = verts.map((v) => { double k = r * (1 + (R.Next() - 0.5) * 2 * jitter); return new V3(v[0] * k, v[1] * k * squashY, v[2] * k); });
        var g = new Geometry();
        foreach (var f in faces) g.tri(verts[f[0]], verts[f[1]], verts[f[2]], color);
        return g;
    }

    // 격자 평면 (지형/물). heightFn(x,z) → y, colorFn(중심, 법선) → 색
    public static Geometry grid(double w, double d, int nx, int nz, Func<double, double, double> heightFn = null, Func<V3, V3, V3> colorFn = null, double y0 = 0)
    {
        var g = new Geometry(); heightFn ??= (_, _) => 0;
        V3 P(int i, int j) { double x = ((double)i / nx - 0.5) * w, z = ((double)j / nz - 0.5) * d; return [x, y0 + heightFn(x, z), z]; }
        for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                V3 a = P(i, j + 1), b = P(i + 1, j + 1), c = P(i + 1, j), e = P(i, j);
                // 대각선 방향을 번갈아 바꿔서 줄무늬 없이 자연스럽게
                if ((i + j) % 2 != 0) { g.tri(a, b, c); g.tri(a, c, e); } else { g.tri(a, b, e); g.tri(b, c, e); }
            }
        if (colorFn != null) g.paint(colorFn);
        return g;
    }

    // 스프라이트용 사각형: 바닥 중앙 기준, +Z를 바라봄
    public static Geometry spriteQuad(double w = 1, double h = 1)
    {
        var g = new Geometry(); double x = w / 2;
        g.quad([-x, 0, 0], [x, 0, 0], [x, h, 0], [-x, h, 0], [1, 1, 1], [[0, 0], [1, 0], [1, 1], [0, 1]]);
        return g;
    }

    // 삼각 지붕 (집 만들 때)
    public static Geometry prism(double w = 1, double h = 0.6, double d = 1, V3? color = null)
    {
        var g = new Geometry(); double x = w / 2, z = d / 2;
        g.tri([-x, 0, z], [x, 0, z], [0, h, z], color);
        g.tri([x, 0, -z], [-x, 0, -z], [0, h, -z], color);
        g.quad([x, 0, z], [x, 0, -z], [0, h, -z], [0, h, z], color);
        g.quad([-x, 0, -z], [-x, 0, z], [0, h, z], [0, h, -z], color);
        g.quad([-x, 0, -z], [x, 0, -z], [x, 0, z], [-x, 0, z], color);
        return g;
    }
}

/// scale 자리에 숫자나 [x, y, z] 둘 다 받는다
[System.Runtime.CompilerServices.CollectionBuilder(typeof(Scl), nameof(Scl.Create))]
public readonly struct Scl(V3 v) : IEnumerable<double>
{
    public readonly V3 v = v;
    public static Scl Create(ReadOnlySpan<double> s) => new(V3.Create(s));
    public static implicit operator Scl(double s) => new(new V3(s, s, s));
    public static implicit operator Scl(V3 s) => new(s);
    public static implicit operator V3(Scl s) => s.v;
    public IEnumerator<double> GetEnumerator() => v.GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => v.GetEnumerator();
}

public class MergeOpt
{
    public V3 position, rotation;
    public Scl scale = 1.0;
    public V3? color;
}
