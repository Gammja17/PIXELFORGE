// 모델링 공용 도형: 모따기 상자, 단면을 이어 붙이는 loft, 관절 막대, 판, 통풍구. game/shapes.js 이식
//  상자만으로 만들면 장난감 블록처럼 보인다. 모서리를 깎고(하이라이트가 생김) 위아래 폭을 다르게 하면 장갑판처럼 보인다.
//  좌표: 앞 = +Z, 위 = +Y
namespace MechaScrap;

public static class Shapes
{
    public static readonly V3 DARK = [0.2, 0.21, 0.26], GREY = [0.58, 0.61, 0.67], STEEL = [0.36, 0.38, 0.45], GLASS = [0.26, 0.44, 0.64], BONE = [0.9, 0.87, 0.78], BRASS = [0.85, 0.62, 0.28];
    public static V3 lit(V3 c, double k) => new(Math.min(1, c.x * k), Math.min(1, c.y * k), Math.min(1, c.z * k));

    public static Geometry add(Geometry g, Geometry part, V3? position = null, V3? rotation = null, Scl? scale = null) => g.merge(part, position, rotation, scale);

    // 단면(모서리 깎은 사각형)을 아래에서 위로 이어 붙인 덩어리.
    //  ring = [높이, 폭, 깊이, 모서리 깎기 0~1 (기본 .3), z 밀기, x 밀기]
    public static Geometry loft(double[][] rings, V3 c, V3?[] bands = null, bool caps = true)
    {
        static double at(double[] a, int i, double d) => i < a.Length ? a[i] : d;
        V3? band(int i) => bands != null && i >= 0 && i < bands.Length ? bands[i] : null;
        var g = new Geometry();
        var R = new V3[rings.Length][];
        for (int r = 0; r < rings.Length; r++)
        {
            var q = rings[r]; double y = q[0], a = q[1] / 2, b = q[2] / 2, ch = at(q, 3, 0.3), z = at(q, 4, 0), x = at(q, 5, 0), k = Math.min(a, b) * ch;
            V3 P(double px, double pz) => new(px + x, y, pz + z);
            R[r] = [P(a, -b + k), P(a, b - k), P(a - k, b), P(-a + k, b), P(-a, b - k), P(-a, -b + k), P(-a + k, -b), P(a - k, -b)];
        }
        for (int r = 0; r < R.Length - 1; r++)
        {
            V3[] A = R[r], B = R[r + 1]; var @base = band(r) ?? c;
            bool flat = rings[r + 1][0] - rings[r][0] < 0.075;            // 얇은 띠 = 모따기 면: 위쪽은 밝게(닳은 모서리), 아래쪽은 어둡게
            double k = flat && band(r) == null ? (rings[r + 1][1] <= rings[r][1] ? 1.18 : 0.8) : 1;
            for (int i = 0; i < 8; i++)
            {
                int j = (i + 1) % 8; var col = lit(@base, k * (i % 2 != 0 ? 1.1 : 1));
                g.quad(A[j], A[i], B[i], B[j], col);
            }
        }
        if (caps)
        {
            V3[] T = R[^1], D = R[0]; V3 tc = lit(band(R.Length - 2) ?? c, 1.06), dc = lit(band(0) ?? c, 0.72);
            for (int i = 1; i < 7; i++) { g.tri(T[0], T[i + 1], T[i], tc); g.tri(D[0], D[i], D[i + 1], dc); }
        }
        return g;
    }
    // 바닥 중앙이 원점인 모따기 상자. 아주 작은 것은 그냥 상자
    public static Geometry box(double w, double h, double d, V3 c)
    {
        double m = Math.min(w, h, d);
        if (m < 0.085) return Geometry.box(w, h, d, c);
        double b = Math.min(0.2 * m, 0.06), ch = b / (Math.min(w, d) / 2);
        return loft([[0, w - 2 * b, d - 2 * b, ch], [b, w, d, ch], [h - b, w, d, ch], [h, w - 2 * b, d - 2 * b, ch]], c);
    }
    public static Geometry cbox(Geometry g, double w, double h, double d, V3 c, V3? p = null, V3? r = null)
    {
        // 중심 기준 상자. 회전도 중심 기준
        var q = box(w, h, d, c); for (int i = 1; i < q.pos.Count; i += 3) q.pos[i] -= h / 2;
        return add(g, q, p, r);
    }
    public static Geometry zcyl(Geometry g, double r, double len, V3 c, V3 p, int seg = 6) => add(g, Geometry.cylinder(r, r, len, seg, c), p, [Math.PI / 2, 0, 0]);
    public static Geometry xcyl(Geometry g, double r, double len, V3 c, V3 p, int seg = 8) => add(g, Geometry.cylinder(r, r, len, seg, c), [p[0] - len / 2, p[1], p[2]], [0, 0, -Math.PI / 2]);
    // 뒤(-Z)에서 앞(+Z)으로 이어 붙이는 loft: ring = [z, 폭, 높이, 깎기, y 밀기, x 밀기]
    public static Geometry zloft(Geometry g, double[][] rings, V3 c, V3? p = null, V3? r = null, V3?[] bands = null, bool caps = true)
    {
        static double at(double[] a, int i, double d) => i < a.Length ? a[i] : d;
        var q = new Geometry(); var R = new double[rings.Length][];
        for (int i = 0; i < R.Length; i++) { var a = rings[i]; R[i] = [a[0], a[1], a[2], at(a, 3, 0.3), -at(a, 4, 0), at(a, 5, 0)]; }
        add(q, loft(R, c, bands, caps), [0, 0, 0], [Math.PI / 2, 0, 0]);
        return add(g, q, p, r);
    }
    public static Geometry put(Geometry g, double[][] rings, V3 c, V3? p = null, V3? r = null, V3?[] bands = null, bool caps = true) => add(g, loft(rings, c, bands, caps), p, r);
    // a → b 를 잇는 막대
    public static void seg(Geometry g, V3 a, V3 b, double w, double d, V3 c)
    {
        double dx = b[0] - a[0], dy = b[1] - a[1], dz = b[2] - a[2], len = Math.hypot(dx, dy, dz);
        add(g, box(w, len, d, c), a, [Math.atan2(dz, dy), 0, Math.asin(-dx / len)]);
    }
    // 휜 관: 점들을 가는 막대로 잇는다 (연료 호스, 동력선)
    public static void pipe(Geometry g, V3[] pts, double r, V3 c) { for (int i = 0; i < pts.Length - 1; i++) seg(g, pts[i], pts[i + 1], r * 2, r * 2, c); }
    // 끝이 뾰족해지는 판 (뿔, 지느러미): 원점에서 +Y 로 자란다
    public static Geometry fin(Geometry g, double len, double w, double t, V3 c, V3? p = null, V3? r = null, double tip = 0.15, double sweep = 0) => add(g, loft([[0, t, w, 0], [len, t * 0.5, w * tip, 0, sweep]], c), p, r);
    // 통풍구: 어두운 바탕 + 가로 살
    public static void vent(Geometry g, double w, double h, V3? p = null, V3? r = null, int n = 3, V3? c = null)
    {
        var q = new Geometry();
        cbox(q, w, h, 0.05, DARK, [0, 0, 0]);
        for (int i = 0; i < n; i++) cbox(q, w * 0.86, (h / n) * 0.42, 0.05, c ?? GREY, [0, ((i + 0.5) / n - 0.5) * h, 0.022], [-0.4, 0, 0]);
        add(g, q, p, r);
    }
    // 얇은 판 (날개/꼬리날개): pts = XZ 평면 볼록 다각형 [[x, z], ...], t = 두께, 원점 높이가 판 중심
    public static Geometry slab(double[][] pts, double t, V3 c)
    {
        var g = new Geometry(); int n = pts.Length;
        double a = 0;
        for (int i = 0; i < n; i++) { double[] p = pts[i], q = pts[(i + 1) % n]; a += p[0] * q[1] - q[0] * p[1]; }
        var ps = a > 0 ? Enumerable.Reverse(pts).ToArray() : pts;
        V3 U(double[] p) => new(p[0], t / 2, p[1]); V3 D(double[] p) => new(p[0], -t / 2, p[1]);
        for (int i = 1; i < n - 1; i++) { g.tri(U(ps[0]), U(ps[i]), U(ps[i + 1]), c); g.tri(D(ps[0]), D(ps[i + 1]), D(ps[i]), c); }
        for (int i = 0; i < n; i++) { double[] p = ps[i], q = ps[(i + 1) % n]; g.quad(D(p), D(q), U(q), U(p), lit(c, 1.12)); }
        return g;
    }
    public static double[][] mirror(double[][] pts, double s) => pts.map((p) => new double[] { s * p[0], p[1] }).ToArray();
    public static Geometry ring(double r, double t, double h, int seg, V3 c)
    {
        // 납작한 고리 (y=0~h)
        var g = new Geometry(); static V3 P(double a, double q, double y) => new(Math.cos(a) * q, y, Math.sin(a) * q);
        for (int i = 0; i < seg; i++)
        {
            double a = ((double)i / seg) * Math.PI * 2, b = ((double)(i + 1) / seg) * Math.PI * 2, ri = r - t;
            g.quad(P(b, r, 0), P(a, r, 0), P(a, r, h), P(b, r, h), c); g.quad(P(a, ri, 0), P(b, ri, 0), P(b, ri, h), P(a, ri, h), c);
            g.quad(P(a, ri, h), P(b, ri, h), P(b, r, h), P(a, r, h), c); g.quad(P(b, ri, 0), P(a, ri, 0), P(a, r, 0), P(b, r, 0), c);
        }
        return g;
    }

    /**
     * 두 마디 관절 풀이. 뼈는 -Y 로 뻗고 X 축으로 돈다.
     * (ty, tz) = 끝점, bend = 1 이면 무릎이 앞(+Z), -1 이면 뒤
     * → [윗마디 각도, 아랫마디 상대 각도, 아랫마디 절대 각도]
     */
    public static V3 ik2(double ty, double tz, double L1, double L2, double bend = 1)
    {
        double d = Math.hypot(ty, tz); if (d == 0) d = 1e-4;
        double max = (L1 + L2) * 0.998, min = Math.abs(L1 - L2) * 1.02 + 0.02;
        if (d > max) { ty *= max / d; tz *= max / d; d = max; } else if (d < min) { ty *= min / d; tz *= min / d; d = min; }
        double a = Math.acos(Math.max(-1, Math.min(1, (L1 * L1 + d * d - L2 * L2) / (2 * L1 * d))));
        double t0 = Math.atan2(-tz, -ty) - a * bend;
        double ky = -Math.cos(t0) * L1, kz = -Math.sin(t0) * L1;
        double abs = Math.atan2(-(tz - kz), -(ty - ky));
        return [t0, abs - t0, abs];
    }

    // 각진 장갑판: 외곽선(pts, XY 평면, 가운데에서 모든 꼭짓점이 보이는 모양)을 +Z 로 t 만큼 돌출하고 앞 모서리를 깎는다
    //  rim 을 주면 깎인 면을 그 색으로 칠한다 (테두리 도색)
    public static Geometry plate(Geometry g, double[][] pts, double t, V3 c, V3? p = null, V3? r = null, double bev = 0.03, V3? rim = null)
    {
        double a = 0; int n = pts.Length;
        for (int i = 0; i < n; i++) { double[] u = pts[i], v = pts[(i + 1) % n]; a += u[0] * v[1] - v[0] * u[1]; }
        var Q = a < 0 ? Enumerable.Reverse(pts).ToArray() : pts; double cx = Q.reduce((s, v) => s + v[0], 0.0) / n, cy = Q.reduce((s, v) => s + v[1], 0.0) / n; var q = new Geometry();
        V3 inn(double[] v) { double dx = v[0] - cx, dy = v[1] - cy, d = Math.hypot(dx, dy); if (d == 0) d = 1; double k = Math.max(0.2, 1 - (bev * 1.3) / d); return [cx + dx * k, cy + dy * k, t]; }
        double b = Math.max(0, t - bev); var rc = rim ?? c;
        for (int i = 0; i < n; i++)
        {
            double[] u = Q[i], v = Q[(i + 1) % n]; V3 iu = inn(u), iv = inn(v); bool up = v[0] < u[0];   // 위쪽 모서리는 밝게, 아래쪽은 어둡게
            q.quad([u[0], u[1], 0], [v[0], v[1], 0], [v[0], v[1], b], [u[0], u[1], b], lit(rc, 0.82));
            q.quad([u[0], u[1], b], [v[0], v[1], b], iv, iu, lit(rc, up ? 1.15 : 0.85));
            q.tri([cx, cy, t], iu, iv, c); q.tri([cx, cy, 0], [v[0], v[1], 0], [u[0], u[1], 0], lit(c, 0.6));
        }
        return add(g, q, p, r);
    }
    // 좌우 대칭: 오른쪽(+X) 한쪽만 만들면 왼쪽까지 붙인다
    public static Geometry both(Geometry g, Action<Geometry> fn)
    {
        Geometry q = new(), m = new(); fn(q);
        static V3 V(List<double> A, int i) => new(-A[i * 3], A[i * 3 + 1], A[i * 3 + 2]);
        V3 C(int i) => new(q.col[i * 3], q.col[i * 3 + 1], q.col[i * 3 + 2]);
        for (int i = 0; i < q.vertexCount; i += 3) m.tri(V(q.pos, i), V(q.pos, i + 2), V(q.pos, i + 1), C(i), null, V(q.nrm, i));
        g.merge(q); g.merge(m); return g;
    }
    // 분사구: 바깥 통 + 안쪽 어두운 구멍 + 테. 원점에서 -Y 를 향한다
    public static Geometry nozzle(Geometry g, double r, double len, V3 p, V3? rot = null, V3? c = null, V3? hot = null)
    {
        var q = new Geometry();
        add(q, Geometry.cylinder(r * 0.6, r, len, 8, c ?? STEEL), [0, -len, 0]); add(q, ring(r * 1.08, r * 0.26, len * 0.24, 8, GREY), [0, -len, 0]);
        add(q, Geometry.cylinder(r * 0.8, r * 0.8, 0.012, 8, hot ?? new V3(0.95, 0.55, 0.2)), [0, -len - 0.004, 0]);
        return add(g, q, p, rot);
    }
}
