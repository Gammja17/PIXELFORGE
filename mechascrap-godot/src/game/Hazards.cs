// 환경 위험 요소, 부서지는 소품, 특수 방 규칙
//
//  위험 요소는 적도 똑같이 다치게 한다 (적을 끌어들이는 게 공략). 바닥 위험은 비행 모드/비행 적에게는 무해.
//    lava   용암 균열: 어둡게 식어 있다가 → 점점 빨리 맥동(예고) → 분출 (틱 피해, 드럼통 점화)
//    elec   전기 바닥: 체크무늬 두 조가 번갈아 깜빡임(예고) → 방전 (피해 + 경직)
//    belt   컨베이어: 위에 선 지상 유닛을 화살표 방향으로 민다
//    cryo   냉각 분출구: 바닥 고리가 깜빡임(예고) → 냉기 폭발 (피해 + 적 동결, 플레이어 감속)
//    ice    빙판: 플레이어는 미끄러지고, 적은 넉백이 멀리 밀린다
//    pylon  공명 수정탑: 빛이 차오름(예고) → 원형 충격파
//  소품은 enemies.grid 에 들어가서 무기/폭발에 맞는다 (enemies.hit → hitProp). 조준 대상(nearest)은 아니다.
//    barrel / plasma  폭발 드럼통: 맞으면 짧게 깜빡이다 enemies.blast 로 터짐 → 다른 드럼통에 연쇄
//    mine   지뢰: 지상 유닛이 밟으면 삑삑 → 폭발
//    엄폐물 (sandbag, crate, crystal, slag, iceblock, panel): 적 탄을 막고, 맞으면 부서진다
//  특수 방: dark (정전, 기체 주변만 밝음), storm (수축하는 방어막 고리 밖은 피해)
//  game/hazards.js 이식. 원본 파일 이름이 hazards 지만 클래스 Hazards 는 Midbosses.cs 의 예고선 풀이고, 여기는 RoomHazards 다
using static MechaScrap.Propmodels;

namespace MechaScrap;

public class PropBoom { public double r, dmg, pDmg; public V3 col; }
public class PropDef { public string name; public double hp, r; public bool walk, cover; public PropBoom boom; }

// 바닥 위험 하나 (kind: lava | belt | elec | pylon | cryo | ice ...). 종류마다 쓰는 칸이 다르다
public class HazardArea
{
    public string kind; public double t; public bool on;
    public List<double[]> segs;                   // lava: [ax, az, bx, bz, 폭]
    public List<double[]> tiles; public double half;   // elec: [x, z]
    public double x, z, r, period, warn, live, tickT, tick; public bool burst;
    public Mesh mesh; public V3 col;
    public double ux, uz, L, W, yaw, speed, off;  // belt
}
public class HazardStrike { public double x, z, t, warn, r; }       // 압착, 분화, 공명 번개
public class HazardSpot { public double x, z, r; }                  // 이미 쓴 자리
public class PropInst { public InstancedMesh body, glow; }
public class RoomLook { public double sun; public V3 sky, gnd, fog; }   // 눈보라 전의 조명

public class RoomHazards
{
    const double TAU = Math.PI * 2;
    static void add(Geometry g, Geometry part, V3? position = null, V3? rotation = null) => g.merge(part, position, rotation);

    // ---- 소품 ---- (모델은 Propmodels.cs)
    public static readonly Obj<PropDef> PROPS = new() {
      ["barrel"] = new() { name = "연료 드럼통", hp = 18, r = 0.55, boom = new() { r = 3.4, dmg = 60, pDmg = 20, col = [1, 0.55, 0.2] } },
      ["plasma"] = new() { name = "플라스마 탱크", hp = 18, r = 0.55, boom = new() { r = 3.8, dmg = 60, pDmg = 20, col = [0.4, 0.9, 1] } },
      ["mine"] = new() { name = "지뢰", hp = 1, r = 0.4, walk = true, boom = new() { r = 2.7, dmg = 45, pDmg = 16, col = [1, 0.4, 0.25] } },
      ["sandbag"] = new() { name = "모래주머니", hp = 150, r = 0.85, cover = true },
      ["crate"] = new() { name = "화물 상자", hp = 130, r = 0.8, cover = true },
      ["crystal"] = new() { name = "수정 덩어리", hp = 120, r = 0.75, cover = true },
      ["slag"] = new() { name = "슬래그 덩어리", hp = 190, r = 0.85, cover = true },
      ["iceblock"] = new() { name = "얼음 덩어리", hp = 110, r = 0.8, cover = true },
      ["panel"] = new() { name = "방호 판넬", hp = 140, r = 0.8, cover = true },
    };
    // 구역 기믹 방 (Rooms.cs ZONE_GIMMICK 가 고른다)
    public static readonly HashSet<string> ZONE_SPECIAL = ["sandstorm", "press", "resonance", "eruption", "blizzard", "lowgrav"];

    public Game game; public Rooms rooms;
    public Obj<PropInst> inst = new(); public InstancedMesh chev, band;
    public List<HazardArea> list = []; public List<Enemy> props = []; public List<HazardSpot> areas = [];
    public List<HazardStrike> strikes = []; public double? gust;    // gust: 부는 방향 (없으면 null)
    public string special; public double t; public RoomCtx ctx;
    public RoomLook @base; public Light lamp;
    public double dark, rMax, rMin, ringR, ringT, gustT, windA, strikeT, reso, resoKills, freezeT; public bool resoTold, gustWarn, freezeWarn;

    // 바닥에 눕힌 고리 (반경 1)
    static Geometry flatRing(double inner = 0.86, int seg = 28, V3? color = null)
    {
        var g = new Geometry(); V3 col = color ?? new V3(1, 1, 1);
        for (int i = 0; i < seg; i++)
        {
            double a0 = ((double)i / seg) * TAU, a1 = ((double)(i + 1) / seg) * TAU; static V3 p(double a, double r) => [Math.cos(a) * r, 0, Math.sin(a) * r];
            g.quad(p(a0, inner), p(a1, inner), p(a1, 1), p(a0, 1), col, null, [0, 1, 0]);
        }
        return g;
    }
    // 적이 위험 요소에 받는 피해: 최대 체력 비율 (정예/보스급은 훨씬 적게)
    static double enemyDmg(Enemy e, double frac)
    {
        bool big = e.boss || e.T?.part == true;
        return e.maxHp * frac * (big ? 0.04 : e.elite ? 0.3 : 1);
    }
    static bool onFloor(Enemy e) => e.prop || (e.boss ? e.y < 0.5 : !(e.T.fly > 0.05) && e.y < 0.5);
    // 점과 선분 거리
    static double segDist(double px, double pz, double ax, double az, double bx, double bz)
    {
        double vx = bx - ax, vz = bz - az, l2 = vx * vx + vz * vz; if (l2 == 0) l2 = 1; double t = Math.max(0, Math.min(1, ((px - ax) * vx + (pz - az) * vz) / l2));
        return Math.hypot(px - ax - vx * t, pz - az - vz * t);
    }
    static bool pFloorNear(Player p, Enemy e) => !p.stats.flying && p.dashT <= 0 && Math.hypot(p.x - e.x, p.z - e.z) < 0.9 + p.r * 0.3;

    public RoomHazards(Game game, Rooms rooms)
    {
        this.game = game; this.rooms = rooms;
        var sc = game.scene;
        foreach (var id in PROPS.keys)
        {
            var M = PROP_MODELS[id]();
            inst[id] = new PropInst
            {
                body = sc.add(new InstancedMesh(M.g, new Material(), 24)),
                glow = M.glow != null ? sc.add(new InstancedMesh(M.glow, new Material { emissive = 1, castShadow = false, outline = false }, 24)) : null,
            };
        }
        // 컨베이어 화살표 (^ 모양, +z 를 가리킴)
        var chevG = new Geometry();
        for (int s = -1; s <= 1; s += 2) add(chevG, Geometry.box(0.14, 0.03, 0.7, [1, 0.7, 0.2]), [s * 0.22, 0, 0], [0, -s * 0.75, 0]);
        chev = sc.add(new InstancedMesh(chevG, new Material { emissive = 1, castShadow = false, outline = false }, 200));
        // 수축 방어막 (벽 띠 + 바닥 선)
        var bandG = new Geometry();
        bandG.merge(Geometry.cylinder(1, 1, 1.6, 48, [1, 0.35, 0.25], caps: false));
        bandG.merge(flatRing(0.985, 48, [1, 0.6, 0.3]), [0, 0.04, 0]);
        band = sc.add(new InstancedMesh(bandG, new Material { emissive = 1, castShadow = false, outline = false, opacity = 0.55 }, 1));
        clear();
    }

    public void clear()
    {
        if (@base != null && special == "blizzard") { var sc = game.scene; sc.sun.intensity = @base.sun; sc.ambientSky = @base.sky; sc.ambientGround = @base.gnd; sc.skyColor = sc.fog.color = @base.fog; }
        game.lowGrav = false; strikes = []; gust = null;
        list = []; props = []; areas = []; special = null; t = 0;
        foreach (var I in inst.values) { I.body.count = 0; if (I.glow != null) I.glow.count = 0; }
        chev.count = 0; band.count = 0;
    }

    // ---- 방 배치 ----
    //  ctx: { R, hx, hz, zone, Z, depth, reward, geo, glow, colliders, ok(x, z, margin) }
    //  begin → (레이아웃이 엄폐물 addProp) → populate 로 구역 위험 요소를 채운다
    public void begin(RoomCtx ctx) { clear(); this.ctx = ctx; }
    public void populate(RoomCtx ctx)
    {
        var R = ctx.R; var Z = ctx.Z; string reward = ctx.reward; int depth = ctx.depth;
        if (reward == "start" || reward == "workshop") return;
        bool big = reward == "boss" || reward == "guardian";
        double mul = ctx.hazMul ?? (big ? 0.6 : 0.75 + depth * 0.07); // 깊이별 개수 배율 (Rooms.cs CURVE haz: 방 1 은 적게, 깊을수록 많이)
        if (Z.haz != null) foreach (var (kind, n0) in Z.haz)
        {
            double n = Math.max(0, Math.round(n0 * mul + R.range(-0.6, 0.6)));
            for (int i = 0; i < n; i++) place(kind, ctx);
        }
    }

    // 겹치지 않는 자리 (반경 r 원 + 충돌체 여유)
    double[] room(RoomCtx ctx, double r, int tries = 60)
    {
        var R = ctx.R; double hx = ctx.hx, hz = ctx.hz; var colliders = ctx.colliders; var ok = ctx.ok;
        for (int k = 0; k < tries; k++)
        {
            double x = R.range(-hx + 2 + r * 0.5, hx - 2 - r * 0.5), z = R.range(-hz + 2 + r * 0.5, hz - 2 - r * 0.5);
            if (!ok(x, z, r * 0.6)) continue;
            if (colliders.some((c) => Math.hypot(c.x - x, c.z - z) < c.r + r * 0.8 + 0.3)) continue;
            if (areas.some((a) => Math.hypot(a.x - x, a.z - z) < a.r + r)) continue;
            return [x, z];
        }
        return null;
    }
    void place(string kind, RoomCtx ctx)
    {
        var R = ctx.R; var geo = ctx.geo; var colliders = ctx.colliders;
        static Material glowMat() => new() { emissive = 1, castShadow = false, outline = false };
        if (PROPS.has(kind))
        {
            var p = room(ctx, kind == "mine" ? 1.4 : 1.1); if (p == null) return;
            addProp(kind, p[0], p[1]);
            areas.push(new HazardSpot { x = p[0], z = p[1], r = 1.2 });
            return;
        }
        var h = new HazardArea { kind = kind, t = R.Next() * 5, on = false };
        if (kind == "lava")
        {
            // 지그재그 균열 (가지 하나)
            double L = R.range(4.5, 7.5); var c = room(ctx, L * 0.55); if (c == null) return;
            double yaw = R.Next() * Math.PI, ux = Math.sin(yaw), uz = Math.cos(yaw), w = R.range(0.55, 0.75);
            List<double[]> pts = [];
            for (int i = 0; i <= 5; i++) { double t = (i / 5.0 - 0.5) * L, j = i % 5 != 0 ? R.range(-0.6, 0.6) : 0; pts.push([c[0] + ux * t + uz * j, c[1] + uz * t - ux * j]); }
            List<double[]> segs = [];
            for (int i = 0; i < 5; i++) segs.push([pts[i][0], pts[i][1], pts[i + 1][0], pts[i + 1][1], w]);
            var m = pts[2 + (int)(R.Next() * 2)]; double by = yaw + (R.Next() < 0.5 ? 1 : -1) * R.range(0.8, 1.3), bl = R.range(1.4, 2.4);
            segs.push([m[0], m[1], m[0] + Math.sin(by) * bl, m[1] + Math.cos(by) * bl, w * 0.6]);
            var gl = new Geometry();
            foreach (var q in segs)
            {
                double ax = q[0], az = q[1], bx = q[2], bz = q[3], ww = q[4];
                double len = Math.hypot(bx - ax, bz - az), a = Math.atan2(bx - ax, bz - az), mx = (ax + bx) / 2, mz = (az + bz) / 2;
                geo.merge(Geometry.box(ww + 0.55, 0.035, len + 0.4, [0.12, 0.08, 0.08]), [mx, 0, mz], [0, a, 0]); // 그을린 테두리
                gl.merge(Geometry.box(ww, 0.05, len + 0.1, [1, 0.42, 0.1]), [mx, 0, mz], [0, a, 0]);
                gl.merge(Geometry.box(ww * 0.35, 0.06, len * 0.8, [1, 0.85, 0.35]), [mx, 0, mz], [0, a, 0]); // 밝은 심
            }
            h.segs = segs; h.x = c[0]; h.z = c[1]; h.r = L * 0.55 + 1; h.period = R.range(5.5, 8); h.warn = 1.4; h.live = 0.9; h.tickT = 0.3; h.mesh = rooms.addMesh(gl, glowMat());
            areas.push(new HazardSpot { x = c[0], z = c[1], r = L * 0.5 });
        }
        else if (kind == "elec")
        {
            // 전기 바닥 판: 2~3 × 2~3 칸, 체크무늬 두 조
            int nx = 2 + (int)(R.Next() * 2), nz = 2 + (int)(R.Next() * 2); double S = 1.8, rr = Math.hypot(nx, nz) * S * 0.5;
            var c = room(ctx, rr); if (c == null) return;
            List<double[]>[] groups = [[], []]; Geometry[] gls = [new(), new()];
            for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++)
            {
                double x = c[0] + (i - (nx - 1) / 2.0) * S, z = c[1] + (j - (nz - 1) / 2.0) * S; int gi = (i + j) & 1;
                groups[gi].push([x, z]);
                geo.merge(Geometry.box(S - 0.08, 0.04, S - 0.08, [0.15, 0.16, 0.21]), [x, 0, z]);
                var gl = gls[gi]; V3 col = [0.35, 0.8, 1]; double q = S * 0.5 - 0.18;
                for (int s = -1; s <= 1; s += 2) { gl.merge(Geometry.box(S - 0.36, 0.06, 0.09, col), [x, 0, z + s * q]); gl.merge(Geometry.box(0.09, 0.06, S - 0.36, col), [x + s * q, 0, z]); }
                gl.merge(Geometry.box(0.5, 0.065, 0.08, col), [x, 0, z], [0, 0.8, 0]);
                gl.merge(Geometry.box(0.5, 0.065, 0.08, col), [x, 0, z], [0, -0.8, 0]);
            }
            double period = R.range(4.2, 5.2);
            for (int gi = 0; gi <= 1; gi++)
            {
                if (groups[gi].length == 0) continue;
                list.push(new HazardArea { kind = kind, tiles = groups[gi], half = S * 0.5, x = c[0], z = c[1], r = rr + 1, period = period, t = gi * period * 0.5 + R.Next() * 0.3, warn = 1.0, live = 1.1, tickT = 0.35, mesh = rooms.addMesh(gls[gi], glowMat()) });
            }
            areas.push(new HazardSpot { x = c[0], z = c[1], r = rr });
            return;
        }
        else if (kind == "belt")
        {
            // 컨베이어: 축 방향, 길이 6~9
            double L = R.range(6, 9), W = 2.1; var c = room(ctx, L * 0.5); if (c == null) return;
            double yaw = (R.Next() < 0.5 ? 0 : Math.PI / 2) + (R.Next() < 0.5 ? Math.PI : 0), ux = Math.round(Math.sin(yaw)), uz = Math.round(Math.cos(yaw));
            // 벽과 겹치면 포기
            for (double t = -L / 2; t <= L / 2; t += 1) if (colliders.some((q) => Math.hypot(q.x - c[0] - ux * t, q.z - c[1] - uz * t) < q.r + 1.3)) return;
            geo.merge(Geometry.box(W, 0.05, L, [0.12, 0.12, 0.14]), [c[0], 0, c[1]], [0, yaw, 0]);
            for (int s = -1; s <= 1; s += 2)
            {
                for (double t = -L / 2; t < L / 2 - 0.1; t += 0.8) geo.merge(Geometry.box(0.2, 0.12, 0.4, ((int)(t * 1.25 + 9) & 1) != 0 ? [0.85, 0.7, 0.2] : [0.15, 0.15, 0.17]), [c[0] + uz * s * W * 0.55 + ux * (t + 0.2), 0, c[1] - ux * s * W * 0.55 + uz * (t + 0.2)], [0, yaw, 0]);
                geo.merge(Geometry.cylinder(0.2, 0.2, W, 6, [0.3, 0.3, 0.34]), [c[0] + ux * s * L * 0.5 - uz * W * 0.5, 0.2, c[1] + uz * s * L * 0.5 + ux * W * 0.5], [0, yaw, Math.PI / 2]);
            }
            h.x = c[0]; h.z = c[1]; h.ux = ux; h.uz = uz; h.L = L; h.W = W; h.yaw = yaw; h.speed = 3.4; h.r = L * 0.5 + 1; h.off = 0;
            areas.push(new HazardSpot { x = c[0], z = c[1], r = L * 0.5 });
        }
        else if (kind == "cryo")
        {
            double r = 2.7; var c = room(ctx, r); if (c == null) return;
            geo.merge(Geometry.cylinder(0.85, 0.95, 0.1, 8, [0.3, 0.34, 0.4]), [c[0], 0, c[1]]);
            for (int k = -1; k <= 1; k++) geo.merge(Geometry.box(1.3, 0.14, 0.12, [0.18, 0.2, 0.26]), [c[0], 0.02, c[1] + k * 0.32]);
            var gl = new Geometry();
            gl.merge(flatRing(0.9, 28, [0.6, 0.9, 1]), [c[0], 0.05, c[1]], scale: [r, 1, r]);
            gl.merge(Geometry.cylinder(0.6, 0.6, 0.05, 8, [0.6, 0.9, 1]), [c[0], 0.06, c[1]]);
            h.x = c[0]; h.z = c[1]; h.r = r; h.period = R.range(5, 7); h.warn = 1.3; h.live = 0.45; h.mesh = rooms.addMesh(gl, glowMat());
            areas.push(new HazardSpot { x = c[0], z = c[1], r = r });
        }
        else if (kind == "ice")
        {
            double r = R.range(2.2, 3.4); var c = room(ctx, r); if (c == null) return;
            const int n = 9; List<V3> pts = [];
            for (int i = 0; i < n; i++) { double a = ((double)i / n) * TAU, k = r * R.range(0.8, 1.1); pts.push(new V3(c[0] + Math.cos(a) * k, 0.03, c[1] + Math.sin(a) * k)); }
            for (int i = 0; i < n; i++) geo.tri([c[0], 0.03, c[1]], pts[(i + 1) % n], pts[i], [0.55, 0.74, 0.9], null, [0, 1, 0]);
            for (int k = 0; k < 3; k++) { double a = R.Next() * TAU; geo.merge(Geometry.box(0.06, 0.04, r * 1.2, [0.88, 0.95, 1]), [c[0], 0.02, c[1]], [0, a, 0]); }
            h.x = c[0]; h.z = c[1]; h.r = r;
            areas.push(new HazardSpot { x = c[0], z = c[1], r = r });
        }
        else if (kind == "pylon")
        {
            double r = 3.3; var c = room(ctx, r); if (c == null) return;
            V3 col = R.pick(ctx.Z.stone); var gl = new Geometry();
            for (int k = 0; k < 4; k++) gl.merge(Geometry.cone(0.3 + R.Next() * 0.12, R.range(1.8, 2.8), 5, col), [c[0] + R.range(-0.25, 0.25), 0, c[1] + R.range(-0.25, 0.25)], [R.range(-0.25, 0.25), R.Next() * 6, R.range(-0.25, 0.25)]);
            gl.merge(flatRing(0.93, 32, col), [c[0], 0.05, c[1]], scale: [r, 1, r]);
            geo.merge(Geometry.cylinder(0.85, 1, 0.3, 7, [0.24, 0.22, 0.34]), [c[0], 0, c[1]]);
            colliders.push(new Collider { x = c[0], z = c[1], r = 0.75, block = true });
            h.x = c[0]; h.z = c[1]; h.r = r; h.col = col; h.period = R.range(6, 8); h.warn = 1.5; h.live = 0.4; h.mesh = rooms.addMesh(gl, glowMat());
            areas.push(new HazardSpot { x = c[0], z = c[1], r = r * 0.7 });
        }
        else return;
        list.push(h);
    }
    // 소품 하나를 놓는다. World.cs 의 엄폐물도 이것 (ctx.cover)
    public Enemy addProp(string kind, double x, double z)
    {
        var P = PROPS[kind]; var K = game.enemies.k; int d = Math.max(0, rooms.depth);
        double hp = P.cover ? P.hp * (1 + d * 0.25) * Math.pow(K.hp, 0.55) : P.hp * Math.pow(K.hp, 0.5);
        var e = new Enemy { prop = true, kind = kind, P = P, x = x, z = z, y = 0, r = P.r, hp = hp, maxHp = hp, flash = 0, yaw = ctx.R.Next() * TAU, T = new EnemyType { mass = 1e4, fly = 0, dmg = 0, xp = 0 }, mass = 1e4, kx = 0, kz = 0, spawnT = 9, fuse = -1 };
        if (!P.walk) { e.col = new Collider { x = x, z = z, r = P.r, block = true, prop = e }; rooms.colliders.push(e.col); }
        props.push(e);
        return e;
    }
    // enemies.update 에서: 소품을 적 격자에 넣는다 (무기/폭발 판정에 걸리게)
    public void insertProps(Grid grid) { foreach (var e in props) if (!e.dead && e.fuse < 0) grid.insert(e); }
    // enemies.hit 에서 소품이 맞았을 때
    public void hitProp(Enemy e, double dmg)
    {
        if (e.dead || e.fuse >= 0) return;
        e.hp -= dmg; e.flash = 0.08;
        if (e.hp > 0) return;
        if (e.P.boom != null) { e.fuse = e.kind == "mine" ? 0.12 : 0.16 + Math.random() * 0.14; return; }
        breakProp(e);
    }
    void breakProp(Enemy e)
    {
        var g = game; var fx = g.fx;
        e.dead = true;
        if (e.col != null) { rooms.colliders = rooms.colliders.filter((c) => c != e.col); rooms.flow.unblock(e.x, e.z, e.r); }
        fx.explosion(e.x, 0.6, e.z, 0.7, color: [1, 0.8, 0.5], scorch: false, debris: e.kind == "iceblock" ? new V3(0.7, 0.85, 0.95) : e.kind == "crate" ? new V3(0.55, 0.4, 0.25) : new V3(0.35, 0.33, 0.35));
        for (int i = 0; i < 4; i++) fx.chunk(e.x, 0.6, e.z, e.kind == "iceblock" ? [0.7, 0.85, 0.95] : [0.4, 0.36, 0.34], 5);
        g.sfx.play("clank", vol: 0.5);
    }
    void explode(Enemy e)
    {
        var g = game; var en = g.enemies; var K = en.k; var p = g.player; var B = e.P.boom; var fx = g.fx;
        e.dead = true;
        if (e.col != null) { rooms.colliders = rooms.colliders.filter((c) => c != e.col); rooms.flow.unblock(e.x, e.z, e.r); }
        en.blast(e.x, e.z, B.r, B.dmg * K.hp, false, 0);
        double dx = p.x - e.x, dz = p.z - e.z;
        if (Math.hypot(dx, dz) < B.r + p.r * 0.4) p.hurt(B.pDmg * K.dmg, dx, dz);
        fx.explosion(e.x, 0.7, e.z, e.kind == "mine" ? 1.2 : 1.7, color: B.col);
        fx.ring(e.x, 0.15, e.z, B.r, B.col, 0.35);
        fx.light([e.x, 1.2, e.z], B.col, B.r * 2.2, 1.4, 0.35);
        g.sfx.play("bigboom", vol: 0.7);
        fx.addTrauma(0.25);
    }
    // ---- 특수 방 ----
    public void setupSpecial(string kind)
    {
        special = kind; resoTold = false;
        var g = game; var sc = g.scene; var R = rooms;
        if (kind == "dark")
        {
            @base = new RoomLook { sun = sc.sun.intensity, sky = sc.ambientSky, gnd = sc.ambientGround, fog = sc.skyColor };
            sc.sun.intensity *= 0.3; sc.ambientSky = sc.ambientSky.map((v) => v * 0.5); sc.ambientGround = sc.ambientGround.map((v) => v * 0.5);
            sc.skyColor = sc.fog.color = sc.skyColor.map((v) => v * 0.4);
            lamp = new Light { position = [0, 2.5, 0], color = [1, 0.92, 0.8], radius = 8.5, intensity = 1.5 };
            R.lights.push(lamp);
            dark = 1;
        }
        else if (kind == "storm")
        {
            rMax = Math.hypot(R.hx, R.hz) + 1; rMin = 5.5; ringR = rMax; ringT = 0;
        }
        else if (kind == "sandstorm")
        {
            gustT = 3; gust = null; windA = Math.random() * 6.28;
        }
        else if (kind == "press" || kind == "eruption")
        {
            strikes = []; strikeT = 2;
        }
        else if (kind == "resonance")
        {
            reso = 0; resoKills = g.stats.kills;
        }
        else if (kind == "blizzard")
        {
            @base = new RoomLook { sun = sc.sun.intensity, sky = sc.ambientSky, gnd = sc.ambientGround, fog = sc.skyColor };
            sc.sun.intensity *= 0.55; sc.ambientSky = sc.ambientSky.map((v) => v * 0.7); sc.skyColor = sc.fog.color = [0.5, 0.56, 0.66];
            freezeT = 5;
        }
        else if (kind == "lowgrav")
        {
            g.lowGrav = true; // 원본은 배율 2.2 (평소 1). 배율은 Enemies.cs hit 에서
        }
    }
    // 고리 밖인가 (적 소환 위치 거르기)
    public bool outside(double x, double z, double m = 0) => special == "storm" && Math.hypot(x, z) > ringR - m;
    // ---- 매 프레임 ----
    public void update(double dt)
    {
        var g = game; var R = rooms; var en = g.enemies; var p = g.player; var fx = g.fx; var K = en.k;
        bool fight = R.phase == "fight";
        t += dt;
        bool pFloor = !p.stats.flying;
        bool near(double x, double z) => Math.hypot(p.x - x, p.z - z) < 15;

        foreach (var h in list)
        {
            // 상태: idle → warn → live. 방을 제압하면 꺼진다
            string st = "idle"; double k = 0;
            if (h.period != 0)
            {
                if (fight) h.t += dt;
                double ph = h.t % h.period, w0 = h.period - h.warn - h.live, l0 = h.period - h.live;
                if (fight && ph >= l0) { st = "live"; k = (ph - l0) / h.live; } else if (fight && ph >= w0) { st = "warn"; k = (ph - w0) / h.warn; }
                if (st == "live" && !h.on) { h.on = true; h.tick = 0; h.burst = true; } else h.burst = false;
                if (st != "live") h.on = false;
            }
            var M = h.mesh?.material;
            if (h.kind == "lava")
            {
                double cool = fight ? 1 : 0.4;
                if (st == "idle") M.color = [0.32 * cool, 0.3 * cool, 0.3 * cool];
                else if (st == "warn") { double f = 0.45 + 0.55 * Math.abs(Math.sin(t * (6 + k * 14))); M.color = [f, f * 0.85, f * 0.7]; if (Math.random() < 0.4) alongCrack(h, (x, z) => fx.sparks.emit(new() { position = [x, 0.1, z], velocity = [0, 1.5 + Math.random() * 2, 0], life = 0.35, size = 2, sizeEnd = 1, color = [1, 0.7, 0.2], colorEnd = [0.8, 0.2, 0.05], emissive = 1, gravity = 0.6 })); }
                else
                {
                    M.color = [1.9, 1.6, 1.2];
                    for (int i = 0; i < 3; i++) alongCrack(h, (x, z) => fx.trail.emit(new() { position = [x, 0.1, z], velocity = [(Math.random() - 0.5) * 0.8, 3 + Math.random() * 4, (Math.random() - 0.5) * 0.8], life = 0.3 + Math.random() * 0.25, size = 3 + Math.random() * 2, sizeEnd = 1, color = [1, 0.85, 0.4], colorEnd = [1, 0.25, 0.05], emissive = 1, gravity = 0 }));
                    if (h.burst) { fx.light([h.x, 1, h.z], [1, 0.5, 0.15], 7, 1.2, h.live); if (near(h.x, h.z)) g.sfx.play("boom", vol: 0.45); }
                    if ((h.tick -= dt) <= 0)
                    {
                        h.tick = h.tickT;
                        bool w(double x, double z, double r) => h.segs.some((q) => segDist(x, z, q[0], q[1], q[2], q[3]) < q[4] * 0.5 + r * 0.5);
                        en.each(h.x, h.z, h.r, (e) => { if (onFloor(e) && w(e.x, e.z, e.r)) harm(e, 0.45, 0, 0, launch: 2.5); });
                        if (pFloor && w(p.x, p.z, p.r)) p.hurt(15 * K.dmg, p.x - h.x, p.z - h.z);
                    }
                }
            }
            else if (h.kind == "elec")
            {
                if (st == "idle") M.color = fight ? [0.28, 0.28, 0.32] : [0.12, 0.12, 0.14];
                else if (st == "warn") { bool on = Math.sin(t * (24 + k * 30)) > 0; M.color = on ? [1.5, 1.5, 1.5] : [0.25, 0.25, 0.3]; }
                else
                {
                    double f = 1 + Math.random() * 0.5; M.color = [0.45 * f, 1.1 * f, 1.5 * f];
                    if (Math.random() < 0.7) { var q = h.tiles[(int)(Math.random() * h.tiles.length)]; double x = q[0], z = q[1]; fx.sparks.emit(new() { position = [x + (Math.random() - 0.5) * 1.6, 0.15, z + (Math.random() - 0.5) * 1.6], velocity = [(Math.random() - 0.5) * 4, 2 + Math.random() * 3, (Math.random() - 0.5) * 4], life = 0.18, size = 2, sizeEnd = 1, color = [0.9, 1, 1], colorEnd = [0.3, 0.7, 1], emissive = 1, gravity = 0.4 }); }
                    if (h.burst) { fx.light([h.x, 1, h.z], [0.4, 0.8, 1], 6, 1.1, h.live); if (near(h.x, h.z)) g.sfx.play("beam", vol: 0.3); }
                    if ((h.tick -= dt) <= 0)
                    {
                        h.tick = h.tickT;
                        bool w(double x, double z, double r) => h.tiles.some((q) => Math.abs(x - q[0]) < h.half + r * 0.3 && Math.abs(z - q[1]) < h.half + r * 0.3);
                        en.each(h.x, h.z, h.r, (e) => { if (onFloor(e) && w(e.x, e.z, e.r)) { harm(e, 0.32, 0, 0, stun: 0.7); fx.hitSpark([e.x, 0.6, e.z], [0.5, 0.9, 1], 2); } });
                        if (pFloor && w(p.x, p.z, p.r)) p.hurt(13 * K.dmg, p.vx, p.vz);
                    }
                }
            }
            else if (h.kind == "belt")
            {
                // 화살표가 흐르고, 위에 선 지상 유닛을 민다
                if (fight) h.off = (h.off + dt * h.speed) % 1.3;
                bool inside(Body e, double m = 0) { double rx = e.x - h.x, rz = e.z - h.z, u = rx * h.ux + rz * h.uz, v = rx * h.uz - rz * h.ux; return Math.abs(u) < h.L / 2 + m && Math.abs(v) < h.W / 2 + m; }
                if (fight)
                {
                    double v = h.speed * dt;
                    en.each(h.x, h.z, h.r, (e) => { if (!e.prop && onFloor(e) && !e.T.part && inside(e)) { e.x += h.ux * v; e.z += h.uz * v; } });
                    if (pFloor && p.dashT <= 0 && inside(p)) { p.x += h.ux * v; p.z += h.uz * v; R.clamp(p, p.r, true); }
                }
            }
            else if (h.kind == "cryo")
            {
                if (st == "idle") M.color = fight ? [0.3, 0.3, 0.32] : [0.15, 0.15, 0.16];
                else if (st == "warn")
                {
                    bool on = Math.sin(t * (14 + k * 26)) > 0; M.color = on ? [1.4, 1.4, 1.4] : [0.35, 0.35, 0.4];
                    if (Math.random() < 0.5) fx.smoke.emit(new() { position = [h.x + (Math.random() - 0.5), 0.2, h.z + (Math.random() - 0.5)], velocity = [0, 1 + Math.random(), 0], life = 0.6, size = 2, sizeEnd = 4, color = [0.85, 0.95, 1], colorEnd = [0.6, 0.75, 0.9] });
                }
                else
                {
                    M.color = [2 - k * 1.5, 2 - k * 1.5, 2 - k * 1.5];
                    if (h.burst)
                    {
                        fx.ring(h.x, 0.2, h.z, h.r, [0.7, 0.95, 1], 0.4); fx.light([h.x, 1, h.z], [0.6, 0.9, 1], 7, 1.2, 0.4);
                        for (int i = 0; i < 18; i++) { double a = Math.random() * TAU, s = 3 + Math.random() * 4; fx.smoke.emit(new() { position = [h.x, 0.3, h.z], velocity = [Math.cos(a) * s, 0.5 + Math.random(), Math.sin(a) * s], life = 0.5, size = 3, sizeEnd = 5, color = [0.9, 0.97, 1], colorEnd = [0.6, 0.8, 1] }); }
                        if (near(h.x, h.z)) g.sfx.play("shield", vol: 0.45);
                        en.each(h.x, h.z, h.r, (e) => { double dx = e.x - h.x, dz = e.z - h.z, d = Math.hypot(dx, dz); if (d == 0) d = 1; harm(e, 0.4, dx / d, dz / d, stun: 1.6, knock: 6); });
                        if (Math.hypot(p.x - h.x, p.z - h.z) < h.r + p.r * 0.4 && p.hurt(11 * K.dmg, p.x - h.x, p.z - h.z)) p.attackSlow = Math.max(p.attackSlow, 1.1);
                    }
                }
            }
            else if (h.kind == "ice")
            {
                if (Math.hypot(p.x - h.x, p.z - h.z) < h.r * 0.92 && pFloor && p.dashT <= 0) { p.ex += p.vx * 4.5 * dt; p.ez += p.vz * 4.5 * dt; }
                en.each(h.x, h.z, h.r, (e) => { if (!e.prop && onFloor(e) && Math.hypot(e.x - h.x, e.z - h.z) < h.r * 0.92) { double f = 1 + 4.5 * dt; e.kx *= f; e.kz *= f; } });
            }
            else if (h.kind == "pylon")
            {
                if (st == "idle") M.color = fight ? [0.55, 0.55, 0.55] : [0.35, 0.35, 0.35];
                else if (st == "warn") { double f = 0.6 + k * 1.4 + (Math.random() < 0.2 ? 0.4 : 0); M.color = [f, f, f]; if (Math.random() < 0.3) fx.sparks.emit(new() { position = [h.x + (Math.random() - 0.5), 0.5 + Math.random() * 2, h.z + (Math.random() - 0.5)], velocity = [0, 1, 0], life = 0.3, size = 2, sizeEnd = 1, color = [1, 1, 1], colorEnd = h.col, emissive = 1, gravity = 0 }); }
                else
                {
                    M.color = [2.4 - k * 1.6, 2.4 - k * 1.6, 2.4 - k * 1.6];
                    if (h.burst)
                    {
                        fx.ring(h.x, 0.3, h.z, h.r, h.col, 0.35); fx.ring(h.x, 1.2, h.z, h.r * 0.8, h.col, 0.3); fx.light([h.x, 2, h.z], h.col, 8, 1.4, 0.35);
                        if (near(h.x, h.z)) g.sfx.play("beam", vol: 0.4);
                        en.each(h.x, h.z, h.r, (e) => { double dx = e.x - h.x, dz = e.z - h.z, d = Math.hypot(dx, dz); if (d == 0) d = 1; harm(e, 0.5, dx / d, dz / d, knock: 10); });
                        if (Math.hypot(p.x - h.x, p.z - h.z) < h.r + p.r * 0.4) p.hurt(14 * K.dmg, p.x - h.x, p.z - h.z);
                    }
                }
            }
        }

        updateProps(dt, fight);
        blockShots();
        updateSpecial(dt, fight);
        render();
    }
    void alongCrack(HazardArea h, Action<double, double> fn) { var s = h.segs[(int)(Math.random() * h.segs.length)]; double t = Math.random(); fn(s[0] + (s[2] - s[0]) * t, s[1] + (s[3] - s[1]) * t); }
    // 위험 요소 → 유닛. 소품은 드럼통/지뢰 점화, 엄폐물은 조금 깎임
    void harm(Enemy e, double frac, double dx, double dz, double stun = 0, double launch = 0, double knock = 0)
    {
        if (e.prop) { hitProp(e, e.P.boom != null ? 1e9 : e.maxHp * 0.15); return; }
        game.enemies.hit(e, enemyDmg(e, frac), dx, dz, knock, noNum: true, stun: stun, launch: launch);
    }
    void updateProps(double dt, bool fight)
    {
        var g = game; var en = g.enemies; var p = g.player; var fx = g.fx;
        for (int i = 0; i < props.length; i++)
        {
            var e = props[i];
            if (e.dead) continue;
            e.flash = Math.max(0, e.flash - dt);
            if (e.fuse >= 0)
            {
                e.fuse -= dt;
                if (Math.random() < 0.6) fx.sparks.emit(new() { position = [e.x, 0.9, e.z], velocity = [(Math.random() - 0.5) * 3, 2 + Math.random() * 2, (Math.random() - 0.5) * 3], life = 0.2, size = 2, sizeEnd = 1, color = [1, 0.9, 0.5], colorEnd = [1, 0.3, 0.1], emissive = 1, gravity = 0.5 });
                if (e.fuse < 0) explode(e);
                continue;
            }
            // 지뢰: 지상 유닛이 밟으면 0.55초 뒤 폭발
            if (e.kind == "mine" && fight)
            {
                if (e.armT == null)
                {
                    bool hit = pFloorNear(p, e);
                    if (!hit) en.each(e.x, e.z, 0.9, (o) => { if (!o.prop && onFloor(o)) hit = true; });
                    if (hit) { e.armT = 0.55; g.sfx.play("click", vol: 0.8); }
                }
                else if ((e.armT -= dt) <= 0) { e.hp = 0; e.fuse = 0; }
            }
        }
        if (props.some((e) => e.dead)) props = props.filter((e) => !e.dead);
    }
    // 적 탄은 벽/엄폐물에 막힌다. 엄폐물은 조금씩 깎이고, 드럼통은 터진다
    void blockShots()
    {
        var S = game.shots.enemyList; var C = rooms.colliders;
        for (int i = S.length - 1; i >= 0; i--)
        {
            var s = S[i];
            foreach (var c in C)
            {
                if (!c.block || Math.abs(s.x - c.x) > c.r || Math.abs(s.z - c.z) > c.r || (s.x - c.x) * (s.x - c.x) + (s.z - c.z) * (s.z - c.z) > c.r * c.r * 0.8) continue;
                S.RemoveAt(i);
                game.fx.hitSpark([s.x, s.y, s.z], [1, 0.6, 0.35], 2);
                if (c.prop is Enemy q) hitProp(q, q.P.boom != null ? 1e9 : q.maxHp * 0.035);
                break;
            }
        }
    }
    void updateSpecial(double dt, bool fight)
    {
        var g = game; var sc = g.scene; var p = g.player; var en = g.enemies;
        if (special != null && ZONE_SPECIAL.Contains(special)) { updateZoneSpecial(dt, fight); return; }
        if (special == "dark")
        {
            // 제압하면 불이 다시 들어온다
            if (!fight) dark = Math.max(0, dark - dt * 0.8);
            var B = @base; double k = dark; double mix(double lo, double hi) => hi * (1 - k) + lo * k;
            sc.sun.intensity = mix(B.sun * 0.3, B.sun);
            sc.ambientSky = B.sky.map((v) => mix(v * 0.5, v)); sc.ambientGround = B.gnd.map((v) => mix(v * 0.5, v));
            sc.skyColor = sc.fog.color = B.fog.map((v) => mix(v * 0.4, v));
            lamp.position = [p.x, 2.6 * (p.size != 0 ? p.size : 1), p.z];
            lamp.intensity = 1.5 * k + 0.2;
        }
        else if (special == "storm")
        {
            var R = rooms;
            if (fight) { double k = Math.max(0, Math.min(1, R.roomT / (R.duration * 0.8))), s = k * k * (3 - 2 * k); ringR = rMax + (rMin - rMax) * s; }
            else ringR += dt * 12;
            if (fight && (ringT -= dt) <= 0)
            {
                ringT = 0.5;
                if (Math.hypot(p.x, p.z) > ringR - p.r * 0.5) p.hurt(8 * en.k.dmg, -p.x, -p.z);
                for (int i = 0; i < en.list.length; i++) { var e = en.list[i]; if (e.spawnT > 0.5 && Math.hypot(e.x, e.z) > ringR) en.hit(e, enemyDmg(e, 0.15), -e.x, -e.z, 2, noNum: true); }
            }
        }
    }
    // ---- 구역 기믹 방 ----
    void updateZoneSpecial(double dt, bool fight)
    {
        var g = game; var p = g.player; var en = g.enemies; var fx = g.fx; var R = rooms; var K = en.k;
        string kind = special;
        if (kind == "sandstorm")
        {
            // 모래 폭풍: 몇 초마다 한쪽으로 돌풍. 나도 적도 밀린다. 바람 방향은 화살 점으로 미리 보인다
            if (!fight) return;
            gustT -= dt;
            if (gust == null && gustT <= 1.2 && !gustWarn) { gustWarn = true; windA += (Math.random() - 0.5) * 2.4; g.ui.toast("돌풍!", "i_wind"); g.sfx.play("alarm", vol: 0.25); }
            double wx = Math.sin(windA), wz = Math.cos(windA);
            if (gustWarn && gust == null && (g.frame & 1) != 0) for (int i = 0; i < 3; i++) { double sx = p.x + (Math.random() - 0.5) * 30, sz = p.z + (Math.random() - 0.5) * 30; fx.pxr.emit(new() { position = [sx, 0.3 + Math.random() * 2, sz], velocity = [wx * 8, 0, wz * 8], life = 0.4, size = 1, sizeEnd = 1, ramp = [[0.95, 0.82, 0.6]], emissive = 0.3, hard = true }); }
            if (gustT <= 0 && gust == null) { gust = 2.2; gustWarn = false; }
            if (gust != null)
            {
                gust -= dt;
                double f = 15 * dt;
                if (p.dashT <= 0) { p.ex += wx * f; p.ez += wz * f; }
                foreach (var e in en.list) if (!e.boss && !e.T.anchor && e.guard == null && e.spawnT > 0.3) { e.kx += wx * f * 1.6; e.kz += wz * f * 1.6; }
                for (int i = 0; i < 6; i++) { double sx = p.x + (Math.random() - 0.5) * 34 - wx * 12, sz = p.z + (Math.random() - 0.5) * 34 - wz * 12; fx.pxr.emit(new() { position = [sx, 0.2 + Math.random() * 2.5, sz], velocity = [wx * 24, 0, wz * 24], life = 0.5, size = Math.random() < 0.3 ? 2 : 1, sizeEnd = 1, ramp = [[0.98, 0.88, 0.66], [0.8, 0.64, 0.45]], emissive = 0.3, hard = true }); }
                if (gust <= 0) { gust = null; gustT = 5 + Math.random() * 2; }
            }
        }
        else if (kind == "press" || kind == "eruption")
        {
            // 압착기 / 분화: 바닥 표식 1초 뒤 내리꽂힘. 적도 같이 맞는다 (끌어들이면 이득)
            if (fight)
            {
                strikeT -= dt;
                if (strikeT <= 0)
                {
                    strikeT = kind == "press" ? 1.6 : 1.1;
                    int n = kind == "press" ? 2 : 3;
                    for (int i = 0; i < n; i++)
                    {
                        bool near = i == 0; double a = Math.random() * 6.28, d = near ? Math.random() * 3 : 3 + Math.random() * 8;
                        double x = Math.max(-R.hx + 1.5, Math.min(R.hx - 1.5, p.x + Math.sin(a) * d)), z = Math.max(-R.hz + 1.5, Math.min(R.hz - 1.5, p.z + Math.cos(a) * d));
                        strikes.push(new HazardStrike { x = x, z = z, t = 0, warn = kind == "press" ? 1.1 : 0.95, r = kind == "press" ? 2.2 : 1.8 });
                    }
                }
            }
            for (int i = strikes.length - 1; i >= 0; i--)
            {
                var s = strikes[i];
                s.t += dt;
                V3 col = kind == "press" ? [1, 0.75, 0.2] : [1, 0.42, 0.12];
                if (s.t < s.warn)
                {
                    if ((g.frame & 1) == 0) { const int n = 14; double k = s.t / s.warn; for (int j = 0; j < n; j++) { double a = ((double)j / n) * 6.28 + s.t; fx.pxr.emit(new() { position = [s.x + Math.sin(a) * s.r, 0.08, s.z + Math.cos(a) * s.r], velocity = [0, 0, 0], life = 0.07, size = k > 0.7 ? 2 : 1, sizeEnd = 1, ramp = [col], emissive = 0.7, hard = true }); } }
                    if (kind == "eruption" && (g.frame & 1) != 0) fx.pxr.emit(new() { position = [s.x, 8 - 8 * (s.t / s.warn), s.z], velocity = [0, -9, 0], life = 0.06, size = 3, sizeEnd = 2, ramp = [[1, 0.95, 0.6], [1, 0.5, 0.15]], emissive = 0.8, hard = true });
                    continue;
                }
                strikes.RemoveAt(i);
                fx.explosion(s.x, 0.2, s.z, kind == "press" ? 1.1 : 1, color: col, scorch: kind == "eruption");
                if (kind == "press") { fx.ring(s.x, 0.12, s.z, s.r, [1, 0.8, 0.3], 0.18); g.sfx.play("clank", pitch: 0.6); }
                g.sfx.play("boom", vol: 0.7);
                fx.addTrauma(0.15);
                en.each(s.x, s.z, s.r, (e) => { if (e.guard == null) en.hit(e, enemyDmg(e, 0.6), e.x - s.x, e.z - s.z, 8, stun: 0.6, launch: 6); });
                if (Math.hypot(p.x - s.x, p.z - s.z) < s.r * 0.9 && !p.stats.flying) p.hurt(14 * K.dmg, p.x - s.x, p.z - s.z);
            }
        }
        else if (kind == "resonance")
        {
            // 공명 수정: 적을 처치할수록 공명이 차고, 가득 차면 번개가 근처 적 여럿을 꿰뚫는다
            double kills = g.stats.kills - resoKills; resoKills = g.stats.kills;
            if (fight) reso += kills / 22;
            if (reso >= 1)
            {
                reso = 0;
                List<Enemy> list = []; en.each(p.x, p.z, 11, (e) => { if (!e.dead && e.spawnT > 0.3) list.push(e); });
                list.sort((a, b) => b.maxHp - a.maxHp);
                V3 prev = [p.x, 1.4, p.z];
                foreach (var e in list.slice(0, 8)) { V3 q = [e.x, 0.9, e.z]; g.weapons.bolt(prev, q, [0.55, 0.95, 1]); en.hit(e, Math.max(40 * p.stats.dmgMul, enemyDmg(e, 0.5)), e.x - p.x, e.z - p.z, 4, stun: 0.5); prev = q; }
                fx.impact([p.x, 1.4, p.z], [0.55, 0.95, 1], 1.2); g.sfx.play("beam", pitch: 1.6, vol: 0.6);
                if (!resoTold) { resoTold = true; g.ui.toast("공명 방출!", "power"); } // 방마다 한 번만
            }
            if (fight && (g.frame & 3) == 0 && reso > 0.05) { double a = Math.random() * 6.28, r = 1.2; fx.pxr.emit(new() { position = [p.x + Math.sin(a) * r, 0.1, p.z + Math.cos(a) * r], velocity = [0, 2 + reso * 4, 0], life = 0.2, size = reso > 0.75 ? 2 : 1, sizeEnd = 1, ramp = [[0.8, 1, 1], [0.55, 0.95, 1]], emissive = 0.7, hard = true }); }
        }
        else if (kind == "blizzard")
        {
            // 눈보라: 시야가 흐리고, 몇 초마다 한파가 몰아쳐 모든 적이 잠깐 얼어붙는다
            if (!fight) { var B = @base; var sc = g.scene; sc.skyColor = sc.fog.color = sc.fog.color.map((v, i) => v + (B.fog[i] - v) * Math.min(1, dt * 2)); return; }
            freezeT -= dt;
            if (freezeT <= 1 && !freezeWarn) { freezeWarn = true; g.ui.toast("한파!", "i_snow"); }
            if (freezeT <= 0)
            {
                freezeT = 6.5; freezeWarn = false;
                foreach (var e in en.list) if (e.guard == null && !e.boss) { e.stun = Math.max(e.stun, 1.6); e.flash = 0.1; }
                fx.ring(p.x, 0.12, p.z, 9, [0.75, 0.92, 1], 0.4); g.sfx.play("shield", pitch: 0.7);
            }
            for (int i = 0; i < 4; i++) { double sx = p.x + (Math.random() - 0.5) * 30, sz = p.z + (Math.random() - 0.5) * 30; fx.pxr.emit(new() { position = [sx, 4 + Math.random() * 2, sz], velocity = [2.5, -5, 1], life = 0.9, size = 1, sizeEnd = 1, ramp = [[0.95, 0.97, 1]], emissive = 0.4, hard = true }); }
        }
        else if (kind == "lowgrav")
        {
            // 저중력: 넉백과 띄우기가 2배 넘게. 떠오른 점이 천천히 올라간다
            if ((g.frame & 3) == 0) { double sx = p.x + (Math.random() - 0.5) * 24, sz = p.z + (Math.random() - 0.5) * 24; fx.pxr.emit(new() { position = [sx, 0.1, sz], velocity = [0, 1.2, 0], life = 1.2, size = 1, sizeEnd = 1, ramp = [[0.6, 0.9, 1], [0.4, 0.6, 0.9]], emissive = 0.4, hard = true }); }
        }
    }
    public void render()
    {
        double t = this.t; var counts = new Dictionary<string, int>();
        foreach (var k in PROPS) counts[k.Key] = 0;
        foreach (var e in props)
        {
            var I = inst[e.kind]; int i = counts[e.kind]++;
            if (i >= 24) continue;
            double hurt = e.P.cover ? 0.82 + 0.18 * Math.max(0, e.hp / e.maxHp) : 1;
            bool fusing = e.fuse >= 0 || e.armT != null, blink = fusing && Math.sin(t * 50) > 0;
            var m = m4.fromTRS([e.x, 0, e.z], [0, e.yaw, 0], [1, hurt, 1]);
            bool f = e.flash > 0 || blink;
            I.body.setAt(i, m, f ? new V3(2.4, 2.4, 2.4) : e.P.cover ? new V3(hurt, hurt, hurt) : new V3(1, 1, 1), f ? 0.6 : 0);
            double gk = e.kind == "mine" && !fusing ? 0.45 + 0.4 * (Math.sin(t * 3 + e.yaw * 5) > 0.6 ? 1 : 0) : blink ? 2.5 : 1;
            if (I.glow != null) I.glow.setAt(i, m, [gk, gk, gk], 1);
        }
        foreach (var (k, I) in inst) { I.body.count = Math.min(24, counts[k]); if (I.glow != null) I.glow.count = I.body.count; }
        // 컨베이어 화살표
        int n = 0;
        foreach (var h in list)
        {
            if (h.kind != "belt") continue;
            for (double s = -h.L / 2 + 0.6 + h.off; s < h.L / 2 - 0.5 && n < 200; s += 1.3)
            {
                chev.setAt(n++, m4.fromTRS([h.x + h.ux * s, 0.06, h.z + h.uz * s], [0, h.yaw, 0], [1, 1, 1]), rooms.phase == "fight" ? new V3(1, 1, 1) : new V3(0.4, 0.4, 0.4), 1);
            }
        }
        chev.count = n;
        // 수축 방어막
        if (special == "storm" && ringR < rMax + 4)
        {
            double pulse = 0.85 + 0.15 * Math.sin(t * 6);
            band.setAt(0, m4.fromTRS([0, 0, 0], [0, t * 0.3, 0], [ringR, 1, ringR]), [pulse, pulse, pulse], 1);
            band.count = 1;
        }
        else band.count = 0;
    }
}
