// 방 작전: 같은 전투 방이라도 작전마다 규칙과 목표가 다르다 (Rooms.cs 가 부른다)
//
//  survive  방어선     제한 시간 버티기. 대규모 접근, 정예, 중간 보스 (예전 기본 방식). 특수 방(정전, 수축)은 여기만
//  horde    섬멸전     목표 수만큼 처치. 떼거리만 쏟아지고, 처치하면 연쇄 폭발 확률 +20%
//  control  거점 장악  거점 3곳을 차례로 점령. 원 안에 서 있으면 게이지가 찬다 (원 안에 적이 많으면 느려짐)
//  sabotage 파괴 공작  적을 불러내는 전송 비콘을 전부 부수면 끝. 비콘이 남아 있는 한 적이 계속 나온다
//  duel     정예 결투  떼거리 없이 정예 기체가 차례로 나온다. 깊으면 마지막에 중간 보스
//  raid     수송선 습격 황금 수송 드론이 도망 다닌다. 제한 시간 안에 잡은 만큼 보상
//
//  각 작전: begin(R) 시작, update(R, dt) → true 면 전투 끝, info(R) → (진행도 0~1, 문구, 아이콘 또는 null), pins(R) → 화면 밖 화살표 자리
//  작전 상태는 Rooms 의 '작전 상태' 칸들을 쓴다
//  game/ops.js 이식
namespace MechaScrap;

public class Pin { public double x, y, z; public string label, color; }
public class ControlMeshes { public Mesh ring, disc, beam; }        // 거점 표시 하나
public class ControlPoint { public double x, z, fill; }
public class OpDef
{
    public string name, color, @short, icon, banner;
    public Action<Rooms> begin; public Func<Rooms, double, bool> update; public Func<Rooms, (double k, string text, string icon)> info; public Func<Rooms, List<Pin>> pins;   // pins 는 없으면 null
}

public static class Ops
{
    const double TAU = Math.PI * 2;
    static void add(Geometry g, Geometry part, V3? position = null, V3? rotation = null) => g.merge(part, position, rotation);

    public static readonly Obj<OpDef> OPS = new()
    {
        ["survive"] =  new() { name = "방어선", color = "#8fd3ff", @short = "시간 동안 버티기", icon = "i_clock", banner = "버텨라!", begin = survive_begin, update = survive_update, info = survive_info },
        ["horde"] =    new() { name = "섬멸전", color = "#ff8a4a", @short = "떼거리 쓸어버리기", icon = "i_horde", banner = "쓸어버려라!", begin = horde_begin, update = horde_update, info = horde_info },
        ["control"] =  new() { name = "거점 장악", color = "#5effc8", @short = "거점 3곳 점령", icon = "i_flag", banner = "원 안에서 점령!", begin = control_begin, update = control_update, info = control_info, pins = control_pins },
        ["sabotage"] = new() { name = "파괴 공작", color = "#ff5ad2", @short = "전송 비콘 파괴", icon = "i_beacon", banner = "비콘을 부숴라!", begin = sabotage_begin, update = sabotage_update, info = sabotage_info, pins = sabotage_pins },
        ["duel"] =     new() { name = "정예 결투", color = "#ffd24a", @short = "정예와 1:1", icon = "i_duel", banner = "정예 결투!", begin = duel_begin, update = duel_update, info = duel_info },
        ["raid"] =     new() { name = "수송선 습격", color = "#ffe066", @short = "도망치는 황금 드론", icon = "cargo", banner = "황금 드론을 잡아라!", begin = raid_begin, update = raid_update, info = raid_info, pins = raid_pins },
    };

    // 문 뒤 방의 작전 고르기 (보상 → 작전). 같은 방에 두 문이 같은 작전이면 하나를 바꾼다. avoid 에는 null 이 섞여 있을 수 있다
    public static string pickOp(string reward, double depth, Rng R, List<string> avoid = null)
    {
        avoid ??= [];
        if (reward == "elite") return "duel";
        if (reward == "cargo") return "raid";
        if (reward is not ("part" or "system" or "supply" or "xp")) return null;
        List<string> pool = ["horde", "horde", "survive", "control", "control"];
        if (depth >= 2) { pool.push("sabotage"); pool.push("sabotage"); }
        if (depth >= 4) pool.push("survive");
        var ok = pool.filter((o) => !avoid.includes(o));
        return R.pick(ok.length > 0 ? ok : pool);
    }

    // ---- 작전 전용 적 ----

    public static readonly Obj<EnemyType> OP_TYPES = new() {
      // 전송 비콘: 움직이지 않고, 주기적으로 주변에 적을 불러낸다
      ["beacon"] = new() {
        name = "전송 비콘", hp = 520, speed = 0, r = 1.1, dmg = 0, xp = 12, mass = 999, fly = 0, cap = 8, boom = 2.2, anchor = true, calm = true,
        ai = beacon_ai,
      },
      // 황금 수송 드론: 플레이어를 피해 도망 다닌다. 잡으면 경험치와 정비 포인트가 쏟아진다
      ["cargo"] = new() {
        name = "황금 수송 드론", hp = 90, speed = 4.6, r = 0.7, dmg = 0, xp = 8, mass = 2.5, fly = 1.1, cap = 12, boom = 1.2, calm = true,
        loot = cargo_loot,
        ai = cargo_ai,
      },
    };
    static bool beacon_ai(Enemies en, Enemy e, AiCtx c)
    {
        c.sp = 0; e.kx = e.kz = 0;
        var g = c.g; int d = Math.max(0, g.rooms.depth);
        e.cd -= c.dt;
        e.charging = e.cd < 0.8;
        if (e.charging && (g.frame & 3) == 0) g.fx.flare([e.x, 1.7, e.z], "star4", [1, 0.4, 0.9], 1.2 + Math.random(), 0.12);
        if (e.cd <= 0)
        {
            e.cd = Math.max(2.8, 5.2 - d * 0.3);
            double a = Math.random() * TAU, x = e.x + Math.sin(a) * 2, z = e.z + Math.cos(a) * 2;
            double r = Math.random();
            if (d >= 3 && r < 0.25) en.pack("tank", x, z, 1, 0.5);
            else if (r < 0.5) en.pack("drone", x, z, 3 + (d >> 1), 1.2);
            else en.pack("mite", x, z, 8 + d * 2, 1.6);
            g.fx.flare([e.x, 1.7, e.z], "hex", [1, 0.4, 0.9], 3, 0.35, rot: 0);
            g.fx.ring(e.x, 0.15, e.z, 2.6, [1, 0.4, 0.9], 0.35);
        }
        return false;
    }
    static bool cargo_ai(Enemies en, Enemy e, AiCtx c)
    {
        // 도망: 플레이어 반대쪽 + 벽에 가까우면 벽을 따라 미끄러진다
        var R = c.g.rooms; bool near = c.d < 7;
        double mx = -c.dx / c.d, mz = -c.dz / c.d;
        if (!near) { double a = e.seed * 7 + c.g.time * 0.4; mx = Math.sin(a); mz = Math.cos(a); }
        double ex = R.hx - 2.5, ez = R.hz - 2.5;
        if (Math.abs(e.x) > ex) mx -= Math.sign(e.x) * 1.6;
        if (Math.abs(e.z) > ez) mz -= Math.sign(e.z) * 1.6;
        double l = Math.hypot(mx, mz); if (l == 0) l = 1;
        c.mx = mx / l; c.mz = mz / l; c.sp = e.speed * (near ? 1 : 0.45);
        e.yaw = Math.atan2(c.mx, c.mz);
        return false;
    }
    static void cargo_loot(Game g, Enemy e)
    {
        for (int i = 0; i < 6; i++) g.pickups.gem(e.x + (Math.random() - 0.5) * 2, e.z + (Math.random() - 0.5) * 2, 3 * (g.enemies.k.xp != 0 ? g.enemies.k.xp : 1));
        g.rooms.caught++;
        g.fx.flare([e.x, 1.2, e.z], "star8", [1, 0.9, 0.3], 3.5, 0.35);
        g.sfx.play("gem", vol: 0.8);
    }

    // ---- 공통 ----
    // 플레이어에게서 떨어진 빈 자리 n 곳 (서로도 떨어지게)
    static List<double[]> spots(Rooms R, int n, double minP, double minE)
    {
        List<double[]> @out = [];
        for (int k = 0; k < 200 && @out.length < n; k++)
        {
            var pt = R.spawnSpot(minP);
            if (pt != null && @out.every((q) => Math.hypot(q[0] - pt[0], q[1] - pt[1]) > minE)) @out.push(pt);
        }
        return @out;
    }
    static double kills(Rooms R) => R.game.stats.kills - R.k0;
    const double CP_R = 3.2;

    // 방어선 (예전 방식): 시간 흐름에 따라 물량 증가, 대규모 접근, 정예, 중간 보스
    static void survive_begin(Rooms R) { R.midAt = R.planMids(); }
    static bool survive_update(Rooms R, double dt)
    {
        var g = R.game; var en = g.enemies; int d = R.depth;
        double k = Math.min(1, R.roomT / R.duration); bool midOn = en.mids.length > 0;
        R.stream(dt, (0.6 + 0.95 * k) * (midOn ? 0.5 : 1)); // 중간 보스가 있으면 물량은 절반 (탄막에 집중)
        double[] surges = d >= 6 ? [0.3, 0.58, 0.85] : [0.38, 0.78], elites = d >= 6 ? [0.2, 0.5, 0.8] : d >= 3 ? [0.3, 0.65] : [0.5];
        foreach (double m in surges) if (k >= m && R.marks.Add(str(m))) R.surge();
        foreach (double m in elites) if (k >= m && R.marks.Add("e" + str(m))) R.spawnElite();
        foreach (double m in R.midAt) if (k >= m && R.marks.Add("m" + str(m))) R.spawnMid();
        if (k >= 1 && midOn) { if (!R.waitMid) { R.waitMid = true; g.ui.banner("중간 보스를 격파!", true, "boss"); } return false; }
        return k >= 1;
    }
    static (double, string, string) survive_info(Rooms R) => (Math.min(1, R.roomT / R.duration), str(Math.max(0, Math.ceil(R.duration - R.roomT))), null);
    // 섬멸전: 떼거리만, 목표 처치 수. 25% 마다 포위 접근
    static void horde_begin(Rooms R) { R.target = Math.round(300 + R.depth * 230); R.duration = 0; }
    static bool horde_update(Rooms R, double dt)
    {
        double k = Math.min(1, kills(R) / R.target);
        R.stream(dt, 1.15 + k * 0.7, true);
        foreach (double m in new[] { 0.2, 0.45, 0.7 }) if (k >= m && R.marks.Add(str(m))) R.surge();
        if (k >= 0.55 && R.marks.Add("e")) R.spawnElite();
        return k >= 1;
    }
    static (double, string, string) horde_info(Rooms R) => (Math.min(1, kills(R) / R.target), str(Math.max(0, R.target - kills(R))), null);
    // 거점 장악: 거점 3곳 (방 바닥에 빛나는 원). 점령하면 주변 적이 날아간다
    static void control_begin(Rooms R)
    {
        R.duration = 0;
        double h = Math.min(R.hx, R.hz) * 0.55, a0 = Math.random() * TAU;
        R.points = new[] { 0, 1, 2 }.map((i) =>
        {
            for (int k = 0; k < 30; k++)
            {
                double a = a0 + i * 2.1 + (Math.random() - 0.5) * 0.6, r = h * (0.7 + Math.random() * 0.5);
                double x = Math.sin(a) * r, z = Math.cos(a) * r;
                if (!R.colliders.some((c) => Math.hypot(c.x - x, c.z - z) < c.r + 1.2) && !R.hazards.outside(x, z, 1.5)) return new ControlPoint { x = x, z = z, fill = 0 };
            }
            return new ControlPoint { x = Math.sin(a0 + i * 2.1) * 3, z = Math.cos(a0 + i * 2.1) * 3, fill = 0 };
        });
        R.cp = 0;
        // 바닥 원(고리 + 차오르는 원판) + 빛기둥
        Geometry ring = new(), disc = new(), beam = new();
        for (int i = 0; i < 40; i++)
        {
            double b0 = (i / 40.0) * TAU, b1 = ((i + 1) / 40.0) * TAU; static V3 p(double a, double r) => [Math.sin(a) * r, 0.06, Math.cos(a) * r];
            ring.quad(p(b0, 0.9), p(b1, 0.9), p(b1, 1), p(b0, 1), [1, 1, 1], null, [0, 1, 0]);
            if (i % 4 < 2) ring.quad(p(b0, 1.08), p(b1, 1.08), p(b1, 1.14), p(b0, 1.14), [1, 1, 1], null, [0, 1, 0]);
            disc.quad([0, 0.05, 0], p(b0, 1), p(b1, 1), [0, 0.05, 0], [1, 1, 1], null, [0, 1, 0]);
        }
        add(beam, Geometry.box(0.35, 9, 0.35, [1, 1, 1]), [0, 0, 0]);
        R.cpMesh = R.points.map((P) =>
        {
            var m = new ControlMeshes { ring = R.addMesh(ring, R.glowMat()), disc = R.addMesh(disc, R.glowMat(0.55)), beam = R.addMesh(beam, R.glowMat(0.35)) };
            m.ring.position = m.disc.position = m.beam.position = [P.x, 0, P.z];
            m.ring.scale = [CP_R, 1, CP_R];
            return m;
        });
    }
    static bool control_update(Rooms R, double dt)
    {
        var g = R.game; var en = g.enemies; var p = g.player; var P = R.cp < R.points.length ? R.points[R.cp] : null;
        R.stream(dt, P != null ? 1.0 : 0.4);
        if (P == null) return en.mids.length == 0; // 거점은 다 먹었고 중간 보스만 남음
        // 거점이 바뀌면 그 둘레로 적이 몰려온다
        if (R.marks.Add("cp" + R.cp))
        {
            if (R.cp > 0) R.surgeAt(P.x, P.z, 7);
            if (R.cp == 1) R.spawnElite();
            if (R.cp == 2 && R.depth >= 3) R.spawnMid();
        }
        bool inside = Math.hypot(p.x - P.x, p.z - P.z) < CP_R;
        double crowd = 0;
        en.each(P.x, P.z, CP_R, (e) => { crowd += e.T.swarm ? 0.5 : 1; });
        double slow = crowd > 4 ? 0.35 : 1;
        R.cpSlow = inside && slow < 1;
        if (inside) P.fill += (dt / (8.5 + R.depth * 0.4)) * slow;
        else P.fill = Math.max(0, P.fill - dt * 0.03);
        if ((g.frame & 7) == 0 && inside) g.fx.streaks([P.x + (Math.random() - 0.5) * CP_R, 0.2, P.z + (Math.random() - 0.5) * CP_R], 1, [0.4, 1, 0.8], speed: [3, 5], life: 0.4, up: 4);
        if (P.fill >= 1)
        {
            P.fill = 1;
            // 점령: 충격파로 원 주변 적을 날린다
            en.blast(P.x, P.z, CP_R * 2, 80 * p.stats.dmgMul, false, 0.05);
            g.fx.flare([P.x, 1, P.z], "star8", [0.5, 1, 0.85], 6, 0.45);
            g.fx.flare([P.x, 0.5, P.z], "hex", [0.4, 1, 0.8], CP_R * 2.5, 0.5, rot: 0);
            g.fx.ring(P.x, 0.15, P.z, CP_R * 2, [0.4, 1, 0.8], 0.5);
            g.sfx.play("levelup"); g.sfx.play("boom");
            R.cp++;
            if (R.cp < 3) g.ui.banner($"점령 {R.cp}/3", false, "i_flag");
        }
        // 거점 연출: 지금 거점은 밝게 깜빡, 끝난 거점은 초록, 남은 거점은 흐리게
        for (int i = 0; i < R.cpMesh.length; i++)
        {
            var m = R.cpMesh[i]; var Q = R.points[i]; bool on = i == R.cp, done = i < R.cp; double t = g.time;
            V3 c = done ? [0.25, 0.7, 0.4] : on ? new V3(0.4, 1, 0.8).map((v) => v * (0.75 + 0.25 * Math.sin(t * 6))) : [0.35, 0.4, 0.45];
            m.ring.material.color = c; m.disc.material.color = R.cpSlow && on ? [1, 0.4, 0.3] : c;
            m.disc.visible = Q.fill > 0.01 && !done; m.disc.scale = [CP_R * Q.fill, 1, CP_R * Q.fill];
            m.beam.visible = on; m.beam.material.color = c;
        }
        return R.cp >= 3 && en.mids.length == 0;
    }
    static (double, string, string) control_info(Rooms R)
    {
        if (R.cp >= 3) return (1, "", "boss");
        var P = R.points[R.cp];
        return ((R.cp + P.fill) / 3, $"{R.cp}/3", R.cpSlow ? "i_warn" : null);
    }
    static List<Pin> control_pins(Rooms R) => R.cp < 3 ? [new Pin { x = R.points[R.cp].x, y = 1.5, z = R.points[R.cp].z, label = "거점", color = "#5effc8" }] : [];
    // 파괴 공작: 비콘 3~4개
    static void sabotage_begin(Rooms R)
    {
        R.duration = 0;
        var en = R.game.enemies; int n = R.depth >= 5 ? 4 : 3;
        R.beacons = spots(R, n, 9, 7).map((q) =>
        {
            var e = en.spawn("beacon", q[0], q[1], force: true);
            if (e != null) { e.cd = 2 + Math.random() * 2; e.spawnT = 1; }
            return e;
        }).filter((e) => e != null);
        R.bDead = 0;
    }
    static bool sabotage_update(Rooms R, double dt)
    {
        var g = R.game; int left = R.beacons.filter((e) => !e.dead).length, dead = R.beacons.length - left;
        R.stream(dt, 0.45 + dead * 0.1);
        if (dead > R.bDead)
        {
            R.bDead = dead;
            if (left > 0) g.ui.banner($"비콘 {dead}/{R.beacons.length}", false, "i_beacon");
            if (dead == 1) R.spawnElite();
            if (dead == Math.ceil(R.beacons.length / 2.0) && R.depth >= 3) R.spawnMid();
        }
        return left == 0 && g.enemies.mids.length == 0;
    }
    static (double, string, string) sabotage_info(Rooms R)
    {
        int left = R.beacons.filter((e) => !e.dead).length;
        return ((double)(R.beacons.length - left) / Math.max(1, R.beacons.length), left > 0 ? $"{R.beacons.length - left}/{R.beacons.length}" : "", left > 0 ? null : "boss");
    }
    static List<Pin> sabotage_pins(Rooms R) => R.beacons.filter((e) => !e.dead).map((e) => new Pin { x = e.x, y = 2.6, z = e.z, label = "비콘", color = "#ff5ad2" });
    // 정예 결투: 정예가 하나씩 (둘까지 동시에), 깊으면 마지막에 중간 보스
    static void duel_begin(Rooms R)
    {
        R.duration = 0;
        R.total = Math.min(4, 2 + Math.floori(R.depth / 3.0)); R.spawned = 0; R.nextT = 1.5;
        R.mids = R.depth >= 4 ? 1 : 0; R.midDone = 0;
    }
    static bool duel_update(Rooms R, double dt)
    {
        var g = R.game; var en = g.enemies;
        R.stream(dt, 0.15);
        int alive = en.list.filter((e) => e.elite && !e.dead).length + en.pending.filter((q) => q.elite).length;
        R.nextT -= dt;
        if (R.spawned < R.total && (alive == 0 || (alive < 2 && R.nextT <= 0)))
        {
            if (alive == 0) R.nextT = Math.min(R.nextT, 1.2);
            if (R.nextT <= 0) { R.spawnElite(); R.spawned++; R.nextT = 9; if (R.spawned > 1) g.ui.toast($"정예 {R.spawned}/{R.total}", "elite"); }
        }
        if (R.spawned >= R.total && alive == 0 && R.midDone < R.mids && en.mids.length == 0)
        {
            R.midDone++; R.spawnMid(); g.ui.banner("마지막 상대!", true, "boss");
        }
        R.alive = alive;
        return R.spawned >= R.total && alive == 0 && R.midDone >= R.mids && en.mids.length == 0;
    }
    static (double, string, string) duel_info(Rooms R)
    {
        int done = Math.max(0, R.spawned - R.alive);
        return ((done + R.midDone * 0.5) / (R.total + R.mids * 0.5), done >= R.total && R.mids != 0 ? "" : $"{done}/{R.total}", done >= R.total && R.mids != 0 ? "boss" : null);
    }
    // 수송선 습격: 28초. 황금 드론이 세 번에 나눠 들어온다
    static void raid_begin(Rooms R) { R.duration = 28; R.caught = 0; R.cargoTotal = 0; R.cargoes = []; }
    static bool raid_update(Rooms R, double dt)
    {
        var g = R.game; var en = g.enemies; double k = R.roomT / R.duration;
        R.stream(dt, 0.35, true);
        foreach (var (m, n) in new (double, int)[] { (0, 3), (0.3, 2 + (R.depth >= 4 ? 1 : 0)), (0.6, 2) }) if (k >= m && R.marks.Add("c" + str(m)))
        {
            foreach (var q in spots(R, n, 8, 4)) { var e = en.spawn("cargo", q[0], q[1], force: true); if (e != null) { R.cargoes.push(e); R.cargoTotal++; } }
            if (m > 0) g.ui.toast("황금 드론 추가!", "cargo");
        }
        if (k >= 1)
        {
            // 못 잡은 드론은 순간이동으로 도망
            foreach (var e in R.cargoes) if (!e.dead) { e.dead = true; g.fx.flare([e.x, 1.2, e.z], "star4", [1, 0.95, 0.6], 2.5, 0.3, rot: 0); g.fx.streaks([e.x, 1.2, e.z], 6, [1, 0.9, 0.4], speed: [8, 14]); }
            int bonus = Math.floori(R.caught / 2.0);
            if (bonus > 0) g.addChips(bonus, $"수송선 {R.caught}대 격추");
            else g.ui.toast($"{R.caught}대 격추", "cargo");
            return true;
        }
        return false;
    }
    static (double, string, string) raid_info(Rooms R) => (Math.min(1, R.roomT / R.duration), $"{R.caught}/{R.cargoTotal}", null);
    static List<Pin> raid_pins(Rooms R) => R.cargoes.filter((e) => !e.dead).map((e) => new Pin { x = e.x, y = 2, z = e.z, label = "", color = "#ffe066" });
}
