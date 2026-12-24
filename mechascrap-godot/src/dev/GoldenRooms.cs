// 방 만들기(런 전체, 구역 x 배치 x 특수 방)와 방 진행(작전 6종, 위험 요소, 소품, 구역 기믹, 보상, 문)을 같은 씨앗으로 돌려 본다. tools/golden/rooms.golden.mjs 와 짝
//  적의 AI, 피해, 폭발, 보스 스폰은 양쪽 똑같은 간단한 흉내로 갈아끼운다 (여기서 보는 것은 Rooms / Hazards / Ops)
using System.Reflection;
using System.Runtime.CompilerServices;
namespace MechaScrap;

public static class GoldenRooms
{
    static T blank<T>() => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
    static string num(double v) => Golden.num(v);
    static string S(string v) => string.IsNullOrEmpty(v) ? "null" : v.Replace(' ', '_');
    static string N(params IEnumerable<double> a) => string.Join(' ', a.Select(num));
    static string B(bool b) => b ? "1" : "0";
    static string sum<T>(List<T> L, Func<T, double> f) { double s = 0; for (int i = 0; i < L.Count; i++) s += f(L[i]) * (1 + (i % 13) / 13.0); return num(s); }
    static string inst(InstancedMesh m)
    {
        double a = 0, b = 0;
        for (int i = 0; i < m.count; i++) { int o = i * 16; for (int c = 0; c < 4; c++) for (int r = 0; r < 3; r++) a += m.buf[o + r * 4 + c] * (c * 4 + r + 1); for (int k = 0; k < 4; k++) b += m.buf[o + 12 + k] * (k + 1); }
        return $"{m.count} {num(a)} {num(b)}";
    }
    static string or(string s) => s == "" ? "-" : s;

    sealed class Sim
    {
        public Game g; public Player p; public Enemies en; public Rooms R; public List<string> log = []; int fake = -1;
        public void w(params object[] a) => log.Add(string.Join(':', a.Select((v) => v is string or null ? S((string)v) : num(Convert.ToDouble(v)))));
        public void die(Enemy e) { e.dead = true; g.stats.kills++; e.T.loot?.Invoke(g, e); }
        public void tick() { if (fake >= 0 && --fake < 0) { en.mids = []; if (en.guardian != null) en.guardian.done = true; en.boss = null; } }
        public Sim(uint sd, bool rookie = false, double runs = 3, int level = 1, double dmgMul = 1, (int lv, bool evo)[] weapons = null)
        {
            Golden.seed(sd); var scene = new Scene();
            g = blank<Game>(); g.scene = scene; g.state = "play"; g.pendingCrates = 2; g.xpNeed = 56; g.level = level; g.rookieRun = rookie; g.stats = new(); g.seen = []; g.meta = blank<Meta>(); g.meta.data = new MetaData(); g.meta.data.life.runs = runs;
            var ui = DispatchProxy.Create<IUi, UiLog>(); ((UiLog)(object)ui).log = (n, a) => { if (n == "banner") w(n, a[0], B((bool)a[1]), a[2]); else if (n == "toast") w(n, a[0], a[1]); else w(n); }; g.ui = ui;
            g.sfx = blank<Sound>(); g.sfx.play = (n, vol, pitch, _) => w("sfx", n, vol, pitch);
            g.addXp = (v) => w("xp", v); g.offerCards = (k, t) => w("cards", k, t); g.victory = () => w("victory"); g.shots = blank<Shots>(); g.shots.enemyList = []; g.pickups = blank<Pickups>(); g.pickups.gems = []; g.pickups.gem = (x, z, v) => w("gem", x, z, v);
            g.fx = new Fx(scene);
            g.weapons = blank<WeaponSystem>(); g.weapons.game = g; g.weapons.list = (weapons ?? []).map((q, i) => new WeaponInst { id = "mg", slot = "s" + i, level = q.lv, evo = q.evo });
            p = g.player = blank<Player>(); p.game = g; p.r = 0.65; p.size = 1; p.stats = new Stats { dmgMul = dmgMul, maxHp = 100 }; p.mech = blank<Mech>(); p.mech.root = new Node();
            p.hurt = (d, x, z) => { w("hurt", d, x, z); return true; }; p.heal = (v) => w("heal", v);
            en = g.enemies = new Enemies(g); R = g.rooms = new Rooms(g);
            en.hit = (e, dmg, dx, dz, kn, _, _, noNum, launch, stun) => { if (e.prop) { R.hazards.hitProp(e, dmg); return; } w("hit", dmg, dx, dz, kn, noNum ? 1 : 0, stun, launch); e.hp -= dmg; e.kx += dx * 0.1; e.kz += dz * 0.1; if (e.hp <= 0 && !e.boss && !e.dead) die(e); };
            en.blast = (x, z, r, dmg, hp, delay) => { w("blast", x, z, r, dmg, hp ? 1 : 0, delay); en.each(x, z, r, (e) => en.hit(e, dmg, 0, 0, 1)); };
            en.spawnMid = (k, x, z) => { w("mid", k, x, z); var m = blank<MidBoss>(); m.kind = k; en.mids.Add(m); fake = 60; return m; };
            en.spawnGuardian = (k) => { w("guardian", k); en.guardian = blank<Guardian>(); fake = 100; };
            en.spawnBoss = (x, z) => { w("boss", x, z); en.boss = new Enemy { boss = true, x = x, z = z, r = 2, hp = 5000, maxHp = 5000, spawnT = 9, T = new EnemyType() }; fake = 100; };
        }
    }
    static string cols(List<Collider> l) => l.map((c) => N(c.x, c.z, c.r) + (c.block ? " b" : " -") + (c.prop != null ? " p" : " -") + (c.prize ? " z" : " -")).join(" | ");
    static string mesh(Mesh m) => $"{N([.. m.position, .. m.rotation, .. m.scale])} {B(m.visible)} {N([.. m.material.color, m.material.emissive, m.material.opacity])} {B(m.material.outline)}{B(m.material.castShadow)}";
    static string light(Scene sc) => N([.. sc.sun.direction, .. sc.sun.color, sc.sun.intensity, .. sc.ambientSky, .. sc.ambientGround, .. sc.skyColor, .. sc.fog.color]);
    static void dumpRoom(Obj<string> o, string k, Sim s)
    {
        var R = s.R; var H = R.hazards; var p = s.p;
        o[k] = $"{S(R.zone)} {S(R.reward)} {S(R.op)} {S(R.special)} {S(R.layout)} {N(R.hx, R.hz, R.depth, R.duration, R.waveT, R.waves, (int)R.pathCuts, R.k0)} {S(R.phase)} {B(R.shopped)} {S(R.lastOp)} {S(R.lastZone)} {R.zones.join(",")} {R.path.length} {B(s.g.lowGrav)}";
        o[k + ".doors"] = R.doors.concat([R.entry]).map((d) => $"{d.side} {S(d.reward)} {S(d.op)} {S(d.zone)} {B(d.open)}{B(d.entry)} {N(d.fade, d.x, d.z)} {mesh(d.barrier)}").join(" | ");
        o[k + ".col"] = $"{R.colliders.length} {cols(R.colliders)}"; o[k + ".lights"] = $"{R.lights.length} " + R.lights.map((l) => N([.. l.position, .. l.color, l.radius, l.intensity])).join(" | ");
        o[k + ".n"] = $"{R.meshes.length} {R.anims.length}"; R.meshes.forEach((m, i) => { o[$"{k}.m{i}"] = $"{Golden.geo(m.geometry)} {mesh(m)}"; });
        o[k + ".haz"] = or(H.list.map((h) => $"{h.kind} {N([h.t, h.x, h.z, h.r, h.period, h.warn, h.live, h.tickT, h.half, h.ux, h.uz, h.L, h.W, h.yaw, h.speed, h.off, .. h.col])} {N((h.segs ?? []).SelectMany((q) => q))} {N((h.tiles ?? []).SelectMany((q) => q))}").join(" | "));
        o[k + ".areas"] = or(H.areas.map((a) => N(a.x, a.z, a.r)).join(" | ")); o[k + ".props"] = or(H.props.map((e) => $"{e.kind} {N(e.x, e.z, e.r, e.hp, e.maxHp, e.yaw, e.mass, e.spawnT, e.fuse)}").join(" | "));
        o[k + ".scene"] = light(s.g.scene); o[k + ".p"] = $"{N(p.x, p.z, p.yaw, p.aimYaw, p.aimGoal)} {(R.prize != null ? N([R.prize.x, R.prize.z, R.prize.y, .. R.prize.col]) : "-")}"; o[k + ".next"] = N(Math.random());
    }
    static string scaleS(EnemyScale k) => N(k.pw, k.hp, k.swarmHp, k.dmg, k.dens, k.xp, k.bul);
    static string fxState(Fx fx)
    {
        string ps(ParticleSystem q) { var L = q.list; return $"{L.Count} {sum(L, (q) => q.p.x + 2 * q.p.y + 3 * q.p.z)} {sum(L, (q) => q.size + q.sizeEnd + q.life + q.emissive + q.gravity)} {sum(L, (q) => q.ramp != null ? q.ramp.Sum((c) => c.x + 2 * c.y + 3 * c.z) : q.color.x + q.colorEnd.z)}"; }
        return string.Join(' ', new ParticleSystem[] { fx.sparks, fx.smoke, fx.trail, fx.px, fx.pxr }.Select(ps)) + $" {fx.lights.Count} {sum(fx.lights, (l) => l.position.x + l.radius + l.intensity * 3)} {num(fx.trauma)}";
    }
    static readonly (string zone, string reward, string op, string special, int depth, string layout)[] SIMS = [
        ("desert", "part", "survive", null, 1, "open"), ("desert", "part", "survive", "sandstorm", 6, "pillars"), ("factory", "supply", "survive", "dark", 4, "cross"), ("factory", "xp", "horde", "press", 3, "lanes"), ("crystal", "system", "control", "resonance", 4, "ring"),
        ("foundry", "part", "control", "eruption", 7, "bunkers"), ("tundra", "part", "sabotage", "blizzard", 5, "islands"), ("orbital", "part", "sabotage", "lowgrav", 2, "courts"), ("orbital", "part", "survive", "storm", 7, "open"), ("tundra", "elite", "duel", null, 6, "split"),
        ("foundry", "elite", "duel", null, 3, "zigzag"), ("desert", "cargo", "raid", null, 4, "spiral"), ("crystal", "cargo", "raid", null, 1, "gates"), ("factory", "guardian", null, null, 2, "open"), ("crystal", "guardian", null, null, 5, "open"), ("orbital", "boss", null, null, 8, "open"), ("foundry", "start", null, null, 0, "open"),
        ("foundry", "part", "survive", null, 7, "gates"), ("tundra", "xp", "survive", null, 3, "courts"), ("orbital", "supply", "horde", null, 6, "spiral"), ("factory", "part", "control", null, 2, "islands"), ("desert", "part", "horde", "sandstorm", 3, "open"), ("crystal", "part", "survive", null, 6, "zigzag"), ("tundra", "part", "horde", "storm", 5, "pillars"),
    ];
    static void sim(Obj<string> o, int n)
    {
        var (zone, reward, op, special, depth, layout) = SIMS[n];
        var s = new Sim((uint)(700 + n * 31), level: 1 + depth, dmgMul: 1 + depth * 0.1, weapons: [(3, false), (2, n % 2 == 1)]); var g = s.g; var p = s.p; var en = s.en; var R = s.R; const double dt = 0.05; string k = $"sim{n}";
        R.newRun(); R.seed = 9000 + n * 101; R.depth = depth - 1; R.force = new() { zone = zone, layout = layout, special = special, noSpecial = special == null, op = op }; en.k = R.scale(); R.enter(reward, n % 2 != 0 ? "N" : "E"); dumpRoom(o, k, s); p.stats.flying = n % 7 == 5;
        var C = new AiCtx { p = p, g = g, dt = dt };
        for (int f = 0; f < 1500; f++)
        {
            g.time += dt; g.frame++; if (f % 16 == 0) en.k = R.scale(); s.tick();
            double tx = Math.sin(f * 0.021 + n) * R.hx * 0.8, tz = Math.cos(f * 0.017) * R.hz * 0.8; var P = R.prize; var D = R.doors[n % R.doors.length];
            if (R.op == "control" && R.phase == "fight" && R.cp < 3 && f % 300 < 260) { tx = R.points[R.cp].x; tz = R.points[R.cp].z; }
            if (P != null && !P.taken && n % 5 != 3) { tx = P.x; tz = P.z; } if (R.phase == "exits") { bool u = D.side == "W"; tx = u && Math.abs(p.z) < 0.5 ? -R.hx - 3 : u ? -R.hx + 2.5 : 0; tz = u ? 0 : Math.abs(p.x) < 0.5 ? -R.hz - 3 : -R.hz + 2.5; }
            double dx = tx - p.x, dz = tz - p.z, d = Math.hypot(dx, dz); if (d == 0) d = 1; double v = Math.min(6, d / dt); p.vx = dx / d * v; p.vz = dz / d * v; p.x += (p.vx + p.ex) * dt; p.z += (p.vz + p.ez) * dt; p.ex *= 0.8; p.ez *= 0.8; p.dashT = f % 97 < 5 ? 0.1 : 0; p.attackSlow = Math.max(0, p.attackSlow - dt); R.clamp(p, p.r, true);
            if (f % 10 == 0) { foreach (var q in en.pending.slice(0, 3)) for (int i = 0; i < Math.min(2, q.n != 0 ? q.n : 1); i++) { var e = en.spawn(q.type, q.x + i * 0.4, q.z, elite: q.elite, affix: q.elite ? ["swift"] : null); if (e != null) e.spawnT = 0.2; } en.pending = []; }
            en.grid.clear(); foreach (var e in en.list) en.grid.insert(e); R.hazards.insertProps(en.grid);
            for (int i = 0; i < en.list.Count; i++) { var e = en.list[i]; if (e.dead) continue; e.spawnT += dt; double ex = p.x - e.x, ez = p.z - e.z, ed = Math.hypot(ex, ez); if (ed == 0) ed = 1; C.dx = ex; C.dz = ez; C.d = ed; C.mx = ex / ed; C.mz = ez / ed; C.sp = e.speed; if (e.type == "cargo" || e.type == "beacon") e.T.ai(en, e, C); e.x += (C.mx * C.sp + e.kx) * dt; e.z += (C.mz * C.sp + e.kz) * dt; e.kx *= 0.85; e.kz *= 0.85; e.stun = Math.max(0, e.stun - dt); R.clamp(e, e.r); e.x = Math.floor(e.x * 1e6 + 0.5) / 1e6; e.z = Math.floor(e.z * 1e6 + 0.5) / 1e6; } // 마지막 자리 오차가 부딪힐 때마다 커지지 않게 끊는다
            if (f % 9 == 4 && en.list.Count > 2) { var e = en.list[f % en.list.Count]; if (!e.dead) s.die(e); } if (en.list.Count > 60) foreach (var e in en.list.slice(0, 20)) if (!e.dead && e.type != "beacon" && e.type != "cargo") s.die(e);
            if (R.op == "horde" && f % 5 == 0) g.stats.kills += 25;
            var E = g.shots.enemyList; if (f % 6 == 0) { double a = f * 0.37; E.Add(new EnemyShot { x = Math.sin(f) * 4, y = 1, z = Math.cos(f * 1.3) * 4, vx = Math.sin(a) * 7, vz = Math.cos(a) * 7 }); if (E.Count > 30) E.RemoveAt(0); } foreach (var q in E) { q.x += q.vx * dt; q.z += q.vz * dt; }
            var info = R.opInfo(); var pins = R.pins(); R.update(dt); en.list = R.phase == "fight" ? en.list.filter((e) => !e.dead) : [];
            g.fx.update(dt, dt); foreach (var q in g.scene.particles) q.update(dt);
            if (f % 15 == 0 || g.state != "play")
            {
                var H = R.hazards; string X = $"{k}.{f}";
                o[X] = $"{R.phase} {N(R.acc, R.roomT, R.waveT, R.animT)} {or(string.Join(',', R.marks))} info {(info is var (ik, it, ic) ? $"{N(ik)} {S(it)} {S(ic)}" : "-")} pins {or(pins.map((q) => $"{N(q.x, q.y, q.z)} {S(q.label)} {q.color}").join(" "))} doors {R.doors.map((q) => $"{N(q.fade, q.barrier.material.opacity)} {B(q.barrier.visible)}").join(" ")} prize {(R.prize != null ? $"{N(R.prize.x, R.prize.y, R.prize.z, R.prize.t)} {B(R.prize.taken)} {mesh(R.prize.glow)}" : "-")} op {N([R.target, R.cp, R.bDead, R.total, R.spawned, R.mids, R.midDone, R.nextT, R.caught, R.cargoTotal, .. R.op == "control" ? R.points.map((q) => q.fill) : []])} {B(R.cpSlow)} n {en.list.Count} {sum(en.list, (e) => e.x + 2 * e.z + e.hp * 0.01 + e.kx + e.stun)} col {R.colliders.length} kills {num(g.stats.kills)} chips {g.chips}";
                o[X + ".h"] = $"{or(H.list.map((h) => $"{N(h.t, h.tick, h.off)} {B(h.on)} {(h.mesh != null ? N(h.mesh.material.color) : "-")}").join(" | "))} props {H.props.length} {sum(H.props, (e) => e.hp + e.fuse + e.flash)} strikes {H.strikes.length} {sum(H.strikes, (q) => q.x + q.z + q.t)} {N(H.gust ?? 0, H.gustT, H.windA, H.strikeT, H.reso, H.freezeT, H.ringR, H.dark)} inst {string.Join(' ', H.inst.values.Select((I) => $"{inst(I.body)} {(I.glow != null ? inst(I.glow) : "-")}"))} {inst(H.chev)} {inst(H.band)}";
                o[X + ".s"] = $"{light(g.scene)} L {R.lights.length} {sum(R.lights, (l) => l.position.x + l.position.z + l.intensity)} p {N(p.x, p.z, p.ex, p.ez, p.attackSlow)} fx {fxState(g.fx)} shots {E.Count} rnd {N(Math.random())}";
                if (R.op == "control") o[X + ".cp"] = R.cpMesh.map((m) => $"{mesh(m.ring)} {mesh(m.disc)} {mesh(m.beam)}").join(" | ");
                o[X + ".log"] = or(string.Join(' ', s.log)); s.log.Clear();
            }
            if (g.state != "play") break;
        }
    }
    static void all(Obj<string> o)
    {
        { // ---- 피해 보고 (타이머가 정말 도는지도) ----
            var s = new Sim(5); s.R.newRun(); s.R.force = new() { noSpecial = true }; s.g.stats.byWeapon = new() { ["mg"] = 10 }; s.R.enter("start"); s.R.enter("part", "E", "survive"); s.g.stats.byWeapon = new() { ["mg"] = 110, ["saw"] = 300, ["other"] = 900, ["laser"] = 50, ["none"] = 0 }; s.log.Clear();
            typeof(Rooms).GetMethod("dmgReport", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(s.R, null); System.Threading.Thread.Sleep(950); runTimers(); o["dmgReport"] = string.Join(' ', s.log.slice(-2));
        }
        for (int r = 0; r < 16; r++)
        {
            var s = new Sim((uint)(1000 + r * 77), rookie: r % 5 == 0, runs: r, level: 1 + (r % 4) * 3, dmgMul: r % 3 != 0 ? 1 + r * 0.05 : 0, weapons: [.. Enumerable.Range(0, r % 5).Select((i) => (1 + ((i + r) % 5), i % 3 == 1))]); var R = s.R;
            R.newRun(); o[$"run{r}"] = $"{R.seed} {R.zones.join(" ")} {R.bossKind} {R.depth} {localStorage.getItem("mechaforge.zones")} {localStorage.getItem("mechaforge.boss")} {num(R.power())}";
            var d = new DoorInfo { reward = "start", side = "S" };
            for (int i = 0; i <= R.last; i++)
            {
                R.enter(d.reward, d.side == "W" ? "E" : "N", d.op, d.zone); string k = $"run{r}.{i}"; dumpRoom(o, k, s); s.log.Clear();
                o[k + ".k"] = $"{scaleS(R.scale())} {num(R.midHp(3.3))} {num(R.guardHp())} mids {N(R.planMids())} exits {R.rollExits(R.depth).join(" ")}";
                if (i < R.last) d = R.doors[(r + i) % R.doors.length];
            }
        }
        {
            string[] SP = [null, "dark", "storm", "sandstorm", "press", "resonance", "eruption", "blizzard", "lowgrav"], RW = ["part", "system", "supply", "xp", "elite", "cargo", "guardian", "boss", "workshop"]; int n = 0; var s = new Sim(31); s.R.newRun();
            foreach (var zone in Rooms.ZONES.keys) foreach (var layout in World.LAYOUTS.keys) { s.R.seed = 5000 + n * 13; s.R.depth = n % 8; s.R.force = new() { zone = zone, layout = layout, special = SP[n % 9], noSpecial = SP[n % 9] == null }; s.R.enter(RW[(n * 7) % 9], "WSEN"[n % 4].ToString()); dumpRoom(o, $"f.{zone}.{layout}", s); s.log.Clear(); n++; }
        }
        for (int n = 0; n < SIMS.Length; n++) sim(o, n);
    }
    [GoldenDump] static Obj<string> rooms()
    {
        var o = new Obj<string>(); var path = localStorage.path; localStorage.path = "user://golden-rooms.json"; localStorage.reload(); localStorage.clear();      // 진짜 저장은 건드리지 않는다
        try { all(o); } finally { Godot.DirAccess.RemoveAbsolute(localStorage.path); localStorage.path = path; localStorage.reload(); }
        return o;
    }
}
