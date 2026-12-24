// 방 지형: 구역별 벽/기둥/소품 모양, 방 배치(레이아웃), 적 길찾기 흐름장. game/world.js 이식
//
//  레이아웃은 원형 충돌체 줄(간격 1, 반경 0.62)로 벽을 만든다. 적은 rooms.clamp() 에서
//  벽에 밀릴 때 흐름장(Flow) 방향으로 벽을 따라 미끄러져 틈으로 돌아 나온다.
//  문 앞(반경 4.5)과 방 중앙(보상 상자, 반경 3.4)은 항상 비워 둔다.
using static MechaScrap.MathUtil;
using static MechaScrap.Scenery;

namespace MechaScrap;

public class LayoutDef { public string name; }

public static class World
{
    const double TAU = Math.PI * 2; static readonly double[] S2 = [-1, 1];
    static readonly (double, double)[] QUAD = [(1, 1), (1, -1), (-1, 1), (-1, -1)];

    // 방 종류별로 고를 수 있는 배치
    public static readonly Obj<LayoutDef> LAYOUTS = new()
    {
        ["open"] = new() { name = "개활지" },
        ["pillars"] = new() { name = "열주" },
        ["cross"] = new() { name = "십자 회랑" },
        ["ring"] = new() { name = "원형 투기장" },
        ["lanes"] = new() { name = "삼중 통로" },
        ["bunkers"] = new() { name = "참호" },
        ["split"] = new() { name = "전선" },
        ["courts"] = new() { name = "네 안뜰" },
        ["islands"] = new() { name = "바위섬" },
        ["zigzag"] = new() { name = "엇갈린 방벽" },
        ["spiral"] = new() { name = "소용돌이" },
        ["gates"] = new() { name = "관문" },
    };

    public static string pickLayout(Rng R, string reward, string prev)
    {
        if (reward == "start" || reward == "workshop") return "open";
        if (reward == "boss" || reward == "guardian") return "open"; // 수호자는 충돌체를 무시하고 움직인다
        var pool = LAYOUTS.keys.filter((k) => k != prev);
        return R.pick(pool);
    }

    // ---- 레이아웃 만들기 ----
    //  ctx: { R, hx, hz, zone, Z, geo, glow, colliders, cover(x, z) }
    public static RoomStyle buildLayout(string kind, RoomCtx ctx)
    {
        var R = ctx.R; double hx = ctx.hx, hz = ctx.hz; var colliders = ctx.colliders;
        var st = styleFor(ctx);
        double a = Math.min(hx, hz);
        (double, double)[] doors = [(hx, 0), (-hx, 0), (0, hz), (0, -hz)];
        bool ok(double x, double z, double m = 0.6)
        {
            if (!(Math.abs(x) < hx - 1.6 && Math.abs(z) < hz - 1.6 && Math.hypot(x, z) > 3.4 + m)) return false;
            foreach (var (dx, dz) in doors) if (!(Math.hypot(x - dx, z - dz) > 4.5 + m)) return false;
            return true;
        }
        const double H = 1.25; // 벽 높이 (카메라가 기체를 가리지 않게 낮게)
        // 벽: (x0,z0)→(x1,z1) 을 1 간격 칸으로. gaps = [[t0,t1], ...] (0~1 비율) 는 비운다
        void wall(double x0, double z0, double x1, double z1, double[][] gaps = null)
        {
            double len = Math.hypot(x1 - x0, z1 - z0); int n = Math.max(1, Math.roundi(len)); double yaw = Math.atan2(x1 - x0, z1 - z0);
            for (int i = 0; i <= n; i++)
            {
                double t = (double)i / n;
                if (gaps != null && gaps.some((g) => t > g[0] && t < g[1])) continue;
                double x = x0 + (x1 - x0) * t, z = z0 + (z1 - z0) * t;
                if (!ok(x, z)) continue;
                st.piece(x, z, yaw, len / n + 0.05, H);
                colliders.push(new Collider { x = x, z = z, r = 0.62, block = true });
            }
        }
        // h 를 안 주면 2.2~3 무작위 (자리가 안 되어도 난수는 뽑는다: 원본의 기본 인자)
        void pillar(double x, double z, double? h_ = null) { double h = h_ ?? R.range(2.2, 3); if (!ok(x, z, 0.9)) return; st.pillar(x, z, h); colliders.push(new Collider { x = x, z = z, r = 0.8, block = true }); }
        void covers(int n) { for (int i = 0; i < n; i++) { var p = spot(ctx, ok, 3.0); if (p != null) ctx.cover(p[0], p[1]); } }

        if (kind == "pillars")
        {
            // 바둑판 열주: 축(문으로 가는 길)은 비워 둔다
            //  간격은 넉넉하게, 싸움이 벌어지는 안쪽은 낮게 (키 큰 기둥이 줄줄이 서면 적과 기체를 가린다)
            double s = R.pick(new double[] { 6, 6.8 });
            for (double x = s / 2; x < hx - 2; x += s) for (double z = s / 2; z < hz - 2; z += s) foreach (var (sx, sz) in QUAD) pillar(sx * x, sz * z, Math.max(x / hx, z / hz) > 0.72 ? 2.6 : 1.6);
            covers(2 + (int)(R.Next() * 2));
        }
        else if (kind == "cross")
        {
            // 대각선 X 벽: 방이 문마다 하나씩 쐐기 넷으로 나뉘고, 중앙과 팔 끝의 틈으로만 오간다
            foreach (var (sx, sz) in QUAD)
            {
                double r0 = 4.4, r1 = a * 1.15, k = 0.7071067811865476 /* Math.SQRT1_2 */, g = R.range(0.35, 0.65);
                wall(sx * r0 * k, sz * r0 * k, sx * r1 * k, sz * r1 * k, R.Next() < 0.6 ? [[g - 0.12, g + 0.12]] : []);
            }
            covers(2);
        }
        else if (kind == "ring")
        {
            // 원형 벽: 문 방향 4곳 + 가끔 대각선이 뚫려 있다
            double rr = a * 0.55, gapA = 1.7 / rr; bool diag = R.Next() < 0.5;
            int n = Math.roundi(TAU * rr);
            for (int i = 0; i < n; i++)
            {
                double ang = ((double)i / n) * TAU;
                double off(double q) => Math.abs(angDiff(ang, q));
                if (new[] { 0, 1, 2, 3 }.some((q) => off(q * Math.PI / 2) < gapA)) continue;
                if (diag && new[] { 1, 3, 5, 7 }.some((q) => off(q * Math.PI / 4) < gapA * 0.8)) continue;
                double x = Math.cos(ang) * rr, z = Math.sin(ang) * rr;
                st.piece(x, z, -ang, TAU * rr / n + 0.05, H); // 접선 방향
                colliders.push(new Collider { x = x, z = z, r = 0.62, block = true });
            }
            // 바깥 고리에 기둥 몇 개
            for (int i = 0; i < 4; i++) { double ang = Math.PI / 4 + i * Math.PI / 2, r = a * 0.85; pillar(Math.cos(ang) * r, Math.sin(ang) * r); }
            covers(2);
        }
        else if (kind == "lanes")
        {
            // 평행 벽 두 줄: 가운데 + 한쪽에 틈 → 세 통로
            bool alongX = R.Next() < 0.5; double L = alongX ? hx : hz, c = (alongX ? hz : hx) * 0.42;
            foreach (var s in S2)
            {
                double[] g = R.Next() < 0.5 ? [0.12, 0.24] : [0.76, 0.88];
                double[][] gaps = [[0.44, 0.56], g];
                if (alongX) wall(-L + 2, s * c, L - 2, s * c, gaps); else wall(s * c, -L + 2, s * c, L - 2, gaps);
            }
            covers(3);
        }
        else if (kind == "bunkers")
        {
            // ㄱ자 참호 벽 여러 개 + 부서지는 엄폐물
            int n = 5 + (int)(R.Next() * 3);
            for (int i = 0; i < n; i++)
            {
                var p = spot(ctx, ok, 3.5); if (p == null) continue;
                double x = p[0], z = p[1], yaw = (int)(R.Next() * 4) * (Math.PI / 2), l1 = R.range(2.2, 3.4), l2 = R.range(1.6, 2.6);
                double ux = Math.sin(yaw), uz = Math.cos(yaw);
                wall(x, z, x + ux * l1, z + uz * l1);
                wall(x, z, x + uz * l2, z - ux * l2);
            }
            covers(4 + (int)(R.Next() * 3));
        }
        else if (kind == "split")
        {
            // 전선: 입구 쪽(E,N)과 출구 쪽(W,S)을 가르는 대각 방벽. 중앙 + 두 곳만 뚫려 있다
            double g1 = R.range(0.14, 0.26), g2 = R.range(0.74, 0.86);
            wall(-(hx - 2), hz - 2, hx - 2, -(hz - 2), [[g1 - 0.06, g1 + 0.06], [0.43, 0.57], [g2 - 0.06, g2 + 0.06]]);
            covers(3);
        }
        else if (kind == "courts")
        {
            // 네 모서리에 ㄱ자 안뜰: 방 가운데 십자길은 넓고, 안뜰은 입구 둘
            foreach (var (sx, sz) in QUAD)
            {
                double cx = hx * 0.36, cz = hz * 0.36, g = R.range(0.3, 0.6);
                wall(sx * cx, sz * cz, sx * (hx - 2), sz * cz, [[g, g + 0.26]]); wall(sx * cx, sz * (cz + 1), sx * cx, sz * (hz - 2), [[g, g + 0.26]]);
            }
            covers(3);
        }
        else if (kind == "islands")
        {
            // 큰 덩어리 네댓 개: 돌아서 피할 섬
            int n = 4 + (int)(R.Next() * 2);
            for (int i = 0; i < n; i++)
            {
                var p = spot(ctx, ok, 4); if (p == null) continue; double y = R.Next() < 0.5 ? 0 : Math.PI / 2; int rows = 2 + (int)(R.Next() * 2); double hk = H * R.range(1, 1.35);
                for (int u = 0; u < rows; u++) for (int v = 0; v < 3; v++) { double du = (u - (rows - 1) / 2.0) * 0.92, dv = (v - 1) * 1.02, x = p[0] + Math.cos(y) * du + Math.sin(y) * dv, z = p[1] - Math.sin(y) * du + Math.cos(y) * dv; if (!ok(x, z)) continue; st.piece(x, z, y, 1.05, hk); colliders.push(new Collider { x = x, z = z, r = 0.62, block = true }); }
            }
            covers(2);
        }
        else if (kind == "zigzag")
        {
            // 짧은 벽이 좌우로 엇갈려 S자 길을 만든다
            bool alongX = R.Next() < 0.5; double L = alongX ? hx : hz, W2 = alongX ? hz : hx;
            // 벽 셋, 사이는 8칸 이상 (랜드마크가 끼어도 커진 기체가 지나간다)
            new double[] { -0.58, 0, 0.58 }.forEach((k, i) => { double s = i % 2 != 0 ? 1 : -1, c = k * L; if (alongX) wall(c, s * (W2 - 2), c, -s * W2 * 0.12); else wall(s * (W2 - 2), c, -s * W2 * 0.12, c); });
            covers(3);
        }
        else if (kind == "spiral")
        {
            // 두 팔이 가운데서 감아 나가는 소용돌이
            double d = R.Next() < 0.5 ? 1 : -1;
            foreach (var off in new double[] { Math.PI / 4, Math.PI * 1.25 }) for (double ang = 0; ang < 2.5;)
            {
                double r = 4.6 + ang * (a - 7) / 2.5, q = off + d * ang, x = Math.sin(q) * r, z = Math.cos(q) * r; ang += 1 / r;
                if (ok(x, z)) { st.piece(x, z, q + Math.PI / 2, 1.1, H); colliders.push(new Collider { x = x, z = z, r = 0.62, block = true }); }
            }
            covers(3);
        }
        else if (kind == "gates")
        {
            // 네 방향 관문: 문에서 가운데로 오는 길목마다 기둥 한 쌍과 날개 벽
            foreach (var (ux, uz, L) in new (double, double, double)[] { (1, 0, hx), (-1, 0, hx), (0, 1, hz), (0, -1, hz) }) foreach (var s in S2)
            {
                double r = L * 0.52; (double, double) P(double w) => (ux * r + uz * s * w, uz * r + ux * s * w);
                var (x, z) = P(2.4); pillar(x, z); var (x0, z0) = P(3.5); var (x1, z1) = P(5.4); wall(x0, z0, x1, z1);
            }
            covers(4);
        }
        else
        {
            covers(R.Next() < 0.5 ? 2 : 0);
        }
        // 랜드마크: 화면 뒤쪽(-x, -z) 빈자리에 하나 (기체를 가리지 않게)
        if (ctx.landmark) for (int k = 0; k < 60; k++)
        {
            double x = -hx + R.range(3.4, hx * 0.75), z = -hz + R.range(3.4, hz * 0.75);
            if (ok(x, z, 1.6) && !colliders.some((c) => Math.hypot(c.x - x, c.z - z) < c.r + 3.3)) { st.landmark(x, z); break; }
        }
        // 구역 소품 (개활지는 많이, 구조물이 있는 방은 조금). 종류는 겹치지 않게 돌아가며
        int nProps = ctx.nProps ?? (kind == "open" ? 6 + (int)(R.Next() * 4) : 2 + (int)(R.Next() * 3));
        for (int i = 0, j = (int)(R.Next() * 9); i < nProps; i++, j++) { var p = spot(ctx, ok, 3.1); if (p != null) st.props[j % st.props.length](p[0], p[1]); }
        st.decals();
        ctx.ok = ok;
        return st;
    }

    // 비어 있는 자리 하나 (다른 충돌체와 d 이상 떨어진 곳). 없으면 null
    //  d = 다른 물체 겉면에서 새 물체 중심까지. 커진 기체(반지름 0.95)가 지나갈 틈이 남도록 물체 반지름 + 2 이상으로
    public static double[] spot(RoomCtx ctx, OkFn ok, double d = 3)
    {
        var R = ctx.R; double hx = ctx.hx, hz = ctx.hz; var colliders = ctx.colliders;
        for (int k = 0; k < 40; k++)
        {
            double x = R.range(-hx + 2, hx - 2), z = R.range(-hz + 2, hz - 2);
            if (ok(x, z) && !colliders.some((c) => Math.hypot(c.x - x, c.z - z) < c.r + d)) return [x, z];
        }
        return null;
    }

    // ---- 길 보장 ----
    //  가장 커진 기체(반지름 BODY)가 입구에서 모든 문까지 갈 수 있는지 0.5칸 격자로 확인하고,
    //  막혀 있으면 가장 짧은 길에 걸치는 충돌체를 뺀다 (모양은 남고 그 자리만 지나갈 수 있게 된다). 뺀 개수를 돌려준다
    public const double BODY = 0.95;
    public static int ensurePaths(double hx, double hz, List<Collider> colliders, DoorInfo from, IEnumerable<DoorInfo> doors)
    {
        const double S = 0.5; int nx = Math.floori((hx * 2) / S), nz = Math.floori((hz * 2) / S), N = nx * nz; var solid = new byte[N];
        double X(int i) => (i + 0.5) * S - hx; double Z(int j) => (j + 0.5) * S - hz; double lx = hx - 0.3 - BODY, lz = hz - 0.3 - BODY;
        for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++) if (Math.abs(X(i)) > lx || Math.abs(Z(j)) > lz) solid[i + j * nx] = 2; // 방 밖
        foreach (var c in colliders)
        {
            if (c.prop != null || c.prize) continue; // 부술 수 있는 것은 길을 막아도 된다
            double r = c.r + BODY;
            for (int j = Math.max(0, Math.floori((c.z - r + hz) / S)); j <= Math.min(nz - 1, (c.z + r + hz) / S); j++) for (int i = Math.max(0, Math.floori((c.x - r + hx) / S)); i <= Math.min(nx - 1, (c.x + r + hx) / S); i++)
            {
                int k = i + j * nx; double ex = X(i) - c.x, ez = Z(j) - c.z; if (solid[k] == 0 && ex * ex + ez * ez < r * r) solid[k] = 1;
            }
        }
        int cell(DoorInfo p) { double x = Math.max(-lx, Math.min(lx, p.x)), z = Math.max(-lz, Math.min(lz, p.z)); return Math.max(0, Math.min(nx - 1, Math.floori((x + hx) / S))) + Math.max(0, Math.min(nz - 1, Math.floori((z + hz) / S))) * nx; }
        // 막힌 칸은 40배 비싼 길로 치고 양동이 다익스트라 (거리는 정수)
        int[] dist = new int[N], prev = new int[N]; Array.Fill(dist, 1000000000); Array.Fill(prev, -1); List<List<int>> Q = [[cell(from)]]; dist[Q[0][0]] = 0;
        for (int d = 0; d < Q.length; d++)
        {
            var B = Q[d]; if (B == null) continue;
            for (int n = 0; n < B.length; n++)
            {
                int k = B[n];
                if (dist[k] != d) continue;
                int i = k % nx;
                foreach (int q in new[] { i > 0 ? k - 1 : -1, i < nx - 1 ? k + 1 : -1, k - nx, k + nx })
                {
                    if (q < 0 || q >= N || solid[q] == 2) continue;
                    int nd = d + (solid[q] != 0 ? 40 : 1);
                    if (nd < dist[q]) { dist[q] = nd; prev[q] = k; while (Q.length <= nd) Q.Add(null); (Q[nd] ??= []).push(q); }
                }
            }
        }
        int cut = 0;
        foreach (var D in doors) for (int k = cell(D); k >= 0; k = prev[k])
        {
            if (solid[k] != 1) continue;
            double x = X(k % nx), z = Z(k / nx);
            for (int c = colliders.length - 1; c >= 0; c--) { var o = colliders[c]; if (o.prop == null && !o.prize && Math.hypot(o.x - x, o.z - z) < o.r + BODY) { colliders.splice(c, 1); cut++; } }
        }
        return cut;
    }
}

// ---- 길찾기 흐름장 ----
//  1칸 격자에서 플레이어 칸까지의 거리(다익스트라). 적은 막혔을 때만 이 방향을 따라 미끄러진다
public class Flow
{
    public double hx, hz, t; public int nx, nz; public byte[] solid; public double[] dist; public bool ready;
    (double d, int k)[] heap = new (double, int)[256]; int heapN;
    public void build(double hx, double hz, List<Collider> colliders)
    {
        this.hx = hx; this.hz = hz;
        nx = Math.ceili(hx * 2) + 1; nz = Math.ceili(hz * 2) + 1;
        int N = nx * nz;
        solid = new byte[N];
        dist = new double[N]; Array.Fill(dist, 1e9); // 실수 32비트면 꺼낸 거리와 저장된 거리가 반올림으로 달라져 칸을 건너뛴다
        foreach (var c in colliders)
        {
            if (c.prize) continue;
            double rr = c.r + 0.3;
            for (int i = Math.max(0, Math.floori(c.x + hx - rr)); i <= Math.min(nx - 1, Math.ceili(c.x + hx + rr)); i++)
                for (int j = Math.max(0, Math.floori(c.z + hz - rr)); j <= Math.min(nz - 1, Math.ceili(c.z + hz + rr)); j++)
                    if (Math.hypot(i + 0.5 - hx - c.x, j + 0.5 - hz - c.z) < rr) solid[i + j * nx] = 1;
        }
        // 테두리에 붙은 칸은 실제로 설 수 없다 (rooms.js clamp). 길로 치면 벽 끝과 테두리 사이로 가려다 구석에 낀다
        for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++) if (Math.abs(i + 0.5 - hx) > hx - 0.7 || Math.abs(j + 0.5 - hz) > hz - 0.7) solid[i + j * nx] = 1;
        ready = false; t = 0;
    }
    // 부서진 엄폐물 자리를 다시 길로
    public void unblock(double x, double z, double r)
    {
        if (solid == null) return;
        for (int i = Math.floori(x + hx - r - 1); i <= x + hx + r + 1; i++) for (int j = Math.floori(z + hz - r - 1); j <= z + hz + r + 1; j++)
            if (i >= 0 && j >= 0 && i < nx && j < nz && Math.hypot(i + 0.5 - hx - x, j + 0.5 - hz - z) < r + 0.3) solid[i + j * nx] = 0;
    }
    public int cell(double x, double z)
    {
        int i = Math.floori(x + hx), j = Math.floori(z + hz);
        return i < 0 || j < 0 || i >= nx || j >= nz ? -1 : i + j * nx;
    }
    void push(double d, int k)
    {
        if (heapN == heap.Length) Array.Resize(ref heap, heapN * 2);
        heap[heapN++] = (d, k); int i = heapN - 1; while (i > 0) { int p = (i - 1) >> 1; if (heap[p].d <= heap[i].d) break; (heap[p], heap[i]) = (heap[i], heap[p]); i = p; }
    }
    (double d, int k) pop()
    {
        var top = heap[0]; var last = heap[--heapN];
        if (heapN > 0) { heap[0] = last; int i = 0; for (; ; ) { int l = i * 2 + 1, r = l + 1; int m = i; if (l < heapN && heap[l].d < heap[m].d) m = l; if (r < heapN && heap[r].d < heap[m].d) m = r; if (m == i) break; (heap[m], heap[i]) = (heap[i], heap[m]); i = m; } }
        return top;
    }
    public void update(double dt, double px, double pz)
    {
        if (solid == null || (t -= dt) > 0) return;
        t = 0.2;
        Array.Fill(dist, 1e9);
        int s = cell(px, pz);
        if (s < 0) return;
        // 이진 힙 다익스트라 (직선 1, 대각 1.41, 모서리 깎기 금지)
        heap[0] = (0, s); heapN = 1; dist[s] = 0;
        while (heapN > 0)
        {
            var (d, k) = pop();
            if (d > dist[k]) continue;
            int i = k % nx, j = k / nx;
            for (int di = -1; di <= 1; di++) for (int dj = -1; dj <= 1; dj++)
            {
                if (di == 0 && dj == 0) continue;
                int a = i + di, b = j + dj;
                if (a < 0 || b < 0 || a >= nx || b >= nz) continue;
                int q = a + b * nx;
                if (solid[q] != 0 || (di != 0 && dj != 0 && (solid[a + j * nx] != 0 || solid[i + b * nx] != 0))) continue;
                double nd = d + (di != 0 && dj != 0 ? 1.414 : 1);
                if (nd < dist[q]) { dist[q] = nd; push(nd, q); }
            }
        }
        ready = true;
    }
    // (x,z) 에서 플레이어로 가는 다음 칸 방향 (단위 벡터) 또는 null
    public double[] dir(double x, double z)
    {
        if (!ready) return null;
        int k = cell(x, z);
        if (k < 0) return null;
        int i = k % nx, j = k / nx;
        double best = dist[k]; int bx = 0, bz = 0;
        for (int di = -1; di <= 1; di++) for (int dj = -1; dj <= 1; dj++)
        {
            int a = i + di, b = j + dj;
            if ((di == 0 && dj == 0) || a < 0 || b < 0 || a >= nx || b >= nz) continue;
            double d = dist[a + b * nx] + (di != 0 && dj != 0 ? 0.414 : 0);
            if (d < best) { best = d; bx = di; bz = dj; }
        }
        if (bx == 0 && bz == 0) return null;
        double l = Math.hypot(bx, bz);
        return [bx / l, bz / l];
    }
}
