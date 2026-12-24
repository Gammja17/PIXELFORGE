// 구역 수호자: 샌드웜 / 크레인 워커 / 거미 전차 / 히드라 포대. 부위마다 적 하나(e.ctrl, e.guard = 이 객체)이고 여기서 움직인다
//  부위는 enemies.list 의 일반 적처럼 들어가서 조준, 피격, 연쇄 폭발이 그대로 적용된다. e.ctrl = true 인 부위는 기본 AI 대신 여기서 움직인다.
//
//  샌드웜 (사막): 마디로 이어진 거대 기계 벌레. 땅속으로 파고들었다가 플레이어 밑에서 솟구친다.
//                 마디를 부술수록 몸이 짧아지고 머리가 받는 피해가 커진다.
//  크레인 워커 (공장): 양팔(미사일 포대, 집게)을 달고 걷는 거대 기계.
//                 팔이 붙어 있는 동안 몸통은 피해를 25%만 받는다. 팔을 뜯어내면 그 공격이 사라진다.
//  거미 전차 (아무 구역): 다리 4개로 걷다가 플레이어 위로 도약해 내려찍는다.
//                 다리가 남아 있을수록 몸통이 단단하다 (다리 하나에 20%). 다리를 잃으면 주저앉아 도약을 못 하고 포탑처럼 버틴다.
//  히드라 포대 (아무 구역): 목이 긴 머리 3개 (레이저, 산탄, 박격). 머리가 남아 있으면 몸통은 피해를 거의 안 받는다.
//                 머리를 하나씩 끊어 그 공격을 없애고, 다 끊으면 몸통이 노출된다.
//
//  수호자 방마다 어떤 수호자가 나올지는 런마다 다르다 (pickGuardian).
//  game/guardians.js 이식
using static MechaScrap.MathUtil;

namespace MechaScrap;

public class Guardian : EnemyCtl
{
    static double R() => Math.random();
    const double TAU = Math.PI * 2;

    // 이번 런의 n 번째 수호자 방에 나올 수호자 (첫 방: 샌드웜/거미 전차, 둘째 방: 크레인 워커/히드라 포대)
    // zoneKind: 구역이 정한 수호자(worm/crane). 그 계열 안에서 원판/변종 중 하나를 고른다
    public static string pickGuardian(Rooms rooms, string zoneKind = null)
    {
        if (!string.IsNullOrEmpty(rooms.game.debugGuardian)) return rooms.game.debugGuardian;
        int n = Math.max(0, rooms.path.filter((r) => r.reward == "guardian").length - 1);
        bool crane = !string.IsNullOrEmpty(zoneKind) ? zoneKind == "crane" || zoneKind == "hydra" : n % 2 != 0;
        string[] pair = crane ? ["crane", "hydra"] : ["worm", "spider"];
        return pair[(int)(rng((double)rooms.seed + 977 + n * 31).Next() * 2)];
    }

    public static readonly Obj<EnemyType> GUARDIAN_PARTS = new() {
      ["wormHead"] = new() {
        name = "샌드웜 머리", hp = 1, speed = 0, r = 1.5, dmg = 8, xp = 20, mass = 60, fly = 0, cap = 1, boom = 2, part = true,
      },
      ["wormSeg"] = new() {
        name = "샌드웜 마디", hp = 1, speed = 0, r = 1.0, dmg = 4, xp = 4, mass = 30, fly = 0, cap = 20, boom = 1.2, part = true,
      },
      ["craneCore"] = new() {
        name = "크레인 워커", hp = 1, speed = 0, r = 2.0, dmg = 20, xp = 30, mass = 80, fly = 0, cap = 1, boom = 2.4, part = true,
      },
      ["craneGun"] = new() {
        name = "미사일 팔", hp = 1, speed = 0, r = 1.1, dmg = 12, xp = 10, mass = 40, fly = 0, cap = 1, boom = 1.6, part = true,
      },
      ["craneClaw"] = new() {
        name = "집게 팔", hp = 1, speed = 0, r = 1.2, dmg = 22, xp = 10, mass = 40, fly = 0, cap = 1, boom = 1.6, part = true,
      },
      ["spiderBody"] = new() {
        name = "거미 전차", hp = 1, speed = 0, r = 1.9, dmg = 18, xp = 30, mass = 80, fly = 0, cap = 1, boom = 2.4, part = true,
      },
      ["spiderLeg"] = new() {
        // 발끝이 원점, 몸통 쪽이 -z (yaw = 몸통에서 바깥쪽 방향)
        name = "거미 다리", hp = 1, speed = 0, r = 0.85, dmg = 10, xp = 10, mass = 40, fly = 0, cap = 4, boom = 1.4, part = true,
      },
      ["hydraCore"] = new() {
        name = "히드라 포대", hp = 1, speed = 0, r = 2.1, dmg = 20, xp = 30, mass = 90, fly = 0, cap = 1, boom = 2.6, part = true,
      },
      ["hydraHead"] = new() {
        name = "히드라 머리", hp = 1, speed = 0, r = 1.0, dmg = 14, xp = 12, mass = 40, fly = 0, cap = 3, boom = 1.6, part = true,
      },
      ["hydraNeck"] = new() {
        // 장식 (맞지 않는다)
        name = "히드라 목", hp = 1, speed = 0, r = 0.1, dmg = 0, xp = 0, mass = 99, fly = 0, cap = 15, boom = 0.5, part = true, inert = true,
      },
    };
    public static readonly double[] LEG_ANG = [0.75, -0.75, 2.3, -2.3]; // 거미 다리 방향 (몸통 기준): 앞 왼/오, 뒤 왼/오
    public static readonly string[] HEAD_KIND = ["laser", "flak", "mortar"];
    public static readonly Obj<V3> HEAD_TINT = new() { ["laser"] = [0.7, 1.15, 1.4], ["flak"] = [1.45, 0.85, 0.6], ["mortar"] = [1.3, 1.25, 0.55] };

    // game, kind(worm | crane | spider | hydra), name, t, dead 는 EnemyCtl
    public string state = "intro"; public double st; public bool done, rage, brood, erupted; public double shots, acc, spin, spinT, shotT;   // done: Enemies.update 가 부위까지 다 죽으면 켠다
    public double x, z, yaw, y, vy, sx, sz, tx, tz, cx, cz; public double? by, fanT;
    public Enemy head, core, gun, claw, body;
    public List<Enemy> segs, legs, heads; public int total;
    public List<V3> trail; public double hx, hz, hy, hyaw;        // 샌드웜: 머리가 지나간 자리 (마디가 따라감), 머리 위치
    public List<List<Enemy>> necks; public double rise;           // 히드라
    public double air; public double[] slamAt;                    // 거미 전차가 떠 있는 시간, 집게 팔이 내려찍을 자리

    public Guardian(Game game, string kind)
    {
        this.game = game; this.kind = kind; t = 0; state = "intro"; st = 0; dead = false;
        var en = game.enemies; double d = Math.max(1, game.rooms.depth);
        double pw = (0.6 + game.power * 0.1) * Math.pow(en.k.pw, 0.55) * game.rooms.guardHp(); // 플레이어 성장(레벨 + 무기 전력)에 맞춰 체력 보정. 깊이별 배율 (rooms.js CURVE guard: 첫 수호자 ×0.6, 둘째 ×0.75)
        Enemy mk(string type, double hp, double x, double z) { var e = en.spawn(type, x, z, force: true); e.ctrl = true; e.hp = e.maxHp = hp; e.guard = this; e.spawnT = 1; return e; }
        if (kind == "worm")
        {
            name = "샌드웜";
            head = mk("wormHead", (2000 + d * 300) * pw, 0, -6);
            head.y = -3;
            segs = [];
            for (int i = 0; i < 12; i++) { var s = mk("wormSeg", (190 + d * 30) * pw, 0, -6 - i); s.y = -3; segs.push(s); }
            total = segs.length;
            trail = []; // 머리가 지나간 자리 (마디가 따라감)
            hx = 0; hz = -6; hy = -3; hyaw = 0;
            state = "under"; st = 0.4; tx = 0; tz = 0;
        }
        else if (kind == "crane")
        {
            name = "크레인 워커";
            core = mk("craneCore", (4200 + d * 520) * pw, 0, -5);
            gun = mk("craneGun", (950 + d * 110) * pw, -2.4, -5);
            claw = mk("craneClaw", (1000 + d * 110) * pw, 2.4, -5);
            x = 0; z = -5; yaw = 0; y = 18; vy = 0;
            state = "drop";
            game.enemies.warn.visible = true; game.enemies.warn.position = [0, 0.05, -5]; game.enemies.warn.scale = [3.5, 1, 3.5];
        }
        else if (kind == "spider")
        {
            name = "거미 전차";
            body = mk("spiderBody", (3800 + d * 480) * pw, 0, -5);
            legs = LEG_ANG.map((a) => { var l = mk("spiderLeg", (800 + d * 100) * pw, Math.sin(a) * 2.6, -5 + Math.cos(a) * 2.6); l.a = a; l.fx = l.x; l.fz = l.z; l.lift = 0; return l; });
            x = 0; z = -5; yaw = 0; y = 16; vy = 0;
            state = "drop";
            game.enemies.warn.visible = true; game.enemies.warn.position = [0, 0.05, -5]; game.enemies.warn.scale = [3.5, 1, 3.5];
        }
        else
        {
            name = "히드라 포대";
            core = mk("hydraCore", (4400 + d * 520) * pw, 0, -5);
            core.y = -3;
            heads = HEAD_KIND.map((k, i) => { var h = mk("hydraHead", (900 + d * 105) * pw, (i - 1) * 3, -2); h.kind = k; h.tint = HEAD_TINT[k]; h.i = i; h.cd = 2 + i * 1.2; h.y = -3; return h; });
            necks = heads.map((_) => { var l = new List<Enemy>(); for (int i = 0; i < 5; i++) { var n = mk("hydraNeck", 1, 0, -5); n.under = true; n.y = -3; l.push(n); } return l; });
            x = 0; z = -5; yaw = 0; rise = 0;
            state = "rise"; st = 1.6;
            game.sfx.play("door");
        }
        game.ui.bossBar(1, name);
        game.ui.enemyIntro(this.kind, true);
        game.sfx.play("alarm");
    }

    // 부위 피해 보정 (부위 파괴 규칙)
    public override double dmgMul(Enemy e)
    {
        if (kind == "worm" && e == head) return 0.5 + 0.5 * (1 - (double)segs.filter((s) => !s.dead).length / total);
        if (kind == "crane" && e == core) return (!gun.dead || !claw.dead) ? 0.25 : 1;
        if ((kind == "spider" && state == "drop") || (kind == "hydra" && state == "rise")) return 0; // 등장 중
        if (kind == "spider" && e == body) return 0.2 + 0.2 * legs.filter((l) => l.dead).length;
        if (kind == "hydra" && e == core) return new double[] { 1, 0.7, 0.4, 0.1 }[heads.filter((h) => !h.dead).length];
        return 1;
    }
    public Enemy main => kind == "worm" ? head : kind == "spider" ? body : core;
    public List<Enemy> parts => kind switch
    {
        "worm" => [head, .. segs],
        "crane" => [core, gun, claw],
        "spider" => [body, .. legs],
        _ => [core, .. heads, .. necks.flatMap((n) => n)],
    };
    public override void onKill(Enemy e)
    {
        var g = game;
        if (e == main) { die(); return; }
        if (kind == "worm")
        {
            g.ui.toast("마디 파괴, 머리 약화", "i_break");
            if (segs.filter((s) => s.dead).length % 4 == 1) g.pickups.salvage("module", "armor", e.x, e.z, "샌드웜 마디", true);
            g.hitStop(0.05); g.fx.addTrauma(0.3);
        }
        else if (kind == "spider")
        {
            int left = legs.filter((l) => !l.dead).length;
            g.ui.toast(left != 0 ? $"다리 파괴 {4 - left}/4" : "다리 전부 파괴!", "i_break");
            if (left == 3 || left == 1) g.pickups.salvage("module", left == 3 ? "booster" : "armor", e.x, e.z, "거미 다리", true);
            g.hitStop(0.08); g.fx.addTrauma(0.45); g.sfx.play("bigboom");
            if (left == 1) g.ui.banner("도약 불가!", false, "i_break");
            if (left == 0) g.ui.banner("몸통 노출!", false, "focus");
        }
        else if (kind == "hydra")
        {
            int left = heads.filter((h) => !h.dead).length;
            g.ui.toast($"{(e.kind == "laser" ? "레이저" : e.kind == "flak" ? "산탄" : "박격")} 머리 절단!", "i_break");
            necks[e.i].forEach((n, i) => { n.doomT = 0.05 + i * 0.07; });
            if (e.kind == "laser") g.pickups.salvage("weapon", "laser", e.x, e.z, "히드라 레이저 머리", true);
            else if (e.kind == "flak") g.pickups.salvage("weapon", "shotgun", e.x, e.z, "히드라 산탄 머리", true);
            else g.pickups.salvage("weapon", "cluster", e.x, e.z, "히드라 박격 머리", true);
            g.hitStop(0.08); g.fx.addTrauma(0.45); g.sfx.play("bigboom");
            if (left == 0) g.ui.banner("몸통 노출!", false, "focus");
        }
        else
        {
            g.ui.toast(e == gun ? "미사일 팔 파괴!" : "집게 팔 파괴!", "i_break");
            g.pickups.salvage(e == gun ? "weapon" : "module", e == gun ? "missile" : "spike", e.x, e.z, e == gun ? "크레인 미사일 팔" : "크레인 집게 팔", true);
            g.hitStop(0.08); g.fx.addTrauma(0.45); g.sfx.play("bigboom");
            if (gun.dead && claw.dead) g.ui.banner("몸통 노출!", false, "focus");
        }
    }
    void die()
    {
        var g = game;
        dead = true;
        parts.forEach((p, i) => { if (!p.dead) p.doomT = 0.1 + i * 0.08; });
        g.ui.bossBar(0); g.ui.banner($"{name} 격파!", false, "trophy");
        g.sfx.play("bigboom"); g.hitStop(0.15); g.slowMo(1.0); g.fx.addTrauma(1);
        var c = main;
        for (int i = 0; i < 18; i++) g.pickups.gem(c.x + (R() - 0.5) * 4, c.z + (R() - 0.5) * 4, 5);
        g.pickups.salvage("weapon", "cannon", c.x, c.z);
        g.pickups.drop("crate", c.x + 1, c.z);
        g.enemies.warn.visible = false;
    }

    public void update(double dt)
    {
        if (dead) return;
        t += dt; st -= dt;
        switch (kind) { case "worm": updateWorm(dt); break; case "crane": updateCrane(dt); break; case "spider": updateSpider(dt); break; case "hydra": updateHydra(dt); break; }
        var c = main;
        game.ui.bossBar(Math.max(0.001, c.hp / c.maxHp), name);
    }

    // ---------- 거미 전차 ----------
    void updateSpider(double dt)
    {
        var g = game; var p = g.player; var fx = g.fx; var en = g.enemies; var B = body; var H = en.hazards;
        double dx = p.x - x, dz = p.z - z, d = Math.hypot(dx, dz), toP = Math.atan2(dx, dz); if (d == 0) d = 1;
        var alive = legs.filter((l) => !l.dead); int n = alive.length;
        bool rage = n <= 2 || B.hp < B.maxHp * 0.5;
        if (rage && !this.rage) { this.rage = true; g.ui.banner("거미 전차 분노!", true, "i_warn"); g.sfx.play("alarm"); }
        double sp = 0, bodyY = -0.28 * (4 - n); // 다리를 잃을수록 주저앉는다
        if (state == "drop" || state == "fall")
        {
            vy -= 50 * dt; y += vy * dt;
            if (state == "fall") { double k = Math.min(1, air / 0.9); air += dt; x = sx + (tx - sx) * k; z = sz + (tz - sz) * k; }
            en.warn.material.opacity = 0.35 + 0.35 * Math.sin(t * 30);
            if (y <= 0 && vy < 0)
            {
                y = 0; en.warn.visible = false;
                fx.explosion(x, 0.3, z, 2.4, color: [1, 0.6, 0.3]); fx.addTrauma(0.7); g.sfx.play("bigboom"); g.hitStop(0.08);
                for (int i = 0; i < 10; i++) fx.dust(x + (R() - 0.5) * 5, z + (R() - 0.5) * 5, 1);
                if (Math.hypot(p.x - x, p.z - z) < 3.8) p.hurt(B.T.dmg * 1.3 * en.k.dmg, p.x - x, p.z - z);
                if (state == "fall") en.ring(x, z, rage ? 24 : 16, 4.6, 10, "shell", R(), 0.8);
                foreach (var l in alive) { l.fx = x + Math.sin(yaw + l.a) * 2.6; l.fz = z + Math.cos(yaw + l.a) * 2.6; }
                state = "walk"; st = 1.4;
            }
        }
        else if (state == "walk")
        {
            yaw += Math.max(-1.2 * dt, Math.min(1.2 * dt, angDiff(toP, yaw)));
            sp = d > 5 ? 2.6 * Math.max(0.3, n / 4.0) * (rage ? 1.2 : 1) : 0;
            if (st <= 0)
            {
                List<string> opts = ["web"];
                if (n >= 2) opts.push("leap", "leap");
                if (n != 0) opts.push("legfire");
                if (!brood) opts.push("brood");
                if (rage) opts.push("spiral");
                state = opts[(int)(R() * opts.length)]; st = 0; shots = 0;
                if (state == "brood") brood = true; else if (state == "leap") brood = false;
            }
        }
        else
        {
            st += dt * 2; // update() 가 매 프레임 dt 를 빼므로 순증가 dt
            if (state == "leap")
            {
                // 웅크림 (깜빡) → 플레이어 예측 위치로 도약
                bodyY -= Math.min(0.5, st);
                B.flash = Math.sin(st * 30) > 0 ? 0.04 : 0;
                if (st > 0.7)
                {
                    state = "fall"; vy = 22; air = 0; sx = x; sz = z;
                    tx = p.x + p.vx * 0.5; tz = p.z + p.vz * 0.5;
                    var rm = g.rooms; tx = Math.max(-rm.hx + 3, Math.min(rm.hx - 3, tx)); tz = Math.max(-rm.hz + 3, Math.min(rm.hz - 3, tz));
                    en.warn.visible = true; en.warn.position = [tx, 0.05, tz]; en.warn.scale = [3.8, 1, 3.8];
                    g.sfx.play("dash");
                }
            }
            else if (state == "legfire")
            {
                // 남은 다리마다 무릎 포에서 부채꼴 3번 (다리를 부수면 줄어든다)
                if (st > 0.5 + shots * 0.45 && shots < 3)
                {
                    foreach (var l in alive) { en.fan(l.x, l.z, Math.atan2(p.x - l.x, p.z - l.z), 3, 0.22, 7, 10, "shell", 2.6); fx.muzzle([l.x, 2.9, l.z], [0, 0, 1], [1, 0.5, 0.2], 1); }
                    shots++; g.sfx.play("shotgun", vol: 0.5);
                }
                foreach (var l in alive) l.charging = st < 0.5;
                if (st > 2) { state = "walk"; st = 1.5; foreach (var l in alive) l.charging = false; }
            }
            else if (state == "web")
            {
                // 거미줄: 플레이어 둘레 표식 → 틈 하나 남긴 고리가 조여 온다 (분노: 두 겹)
                if (shots == 0) { shots = 1; cx = p.x; cz = p.z; }
                if (st < 0.8) H.ring(cx, cz, 7.5, [1, 0.3, 0.4], 0.3 + 0.4 * Math.sin(st * 30));
                else if (shots == 1) { shots = 2; en.converge(cx, cz, 7.5, 30, 3, 10, 3); if (rage) en.converge(cx, cz, 9.5, 30, 3, 10, 3); B.flash = 0.06; }
                if (st > 1.6) { state = "walk"; st = 1.3; }
            }
            else if (state == "brood")
            {
                // 알 주머니: 분열 기체 + 벌레 떼를 뒤로 쏟는다
                if (st > 0.6 && shots == 0)
                {
                    shots = 1;
                    double bx = x - Math.sin(yaw) * 2.2, bz = z - Math.cos(yaw) * 2.2;
                    en.spill("splitter", bx, bz, rage ? 3 : 2, 6);
                    en.pack("mite", bx, bz, 10, 2);
                    fx.explosion(bx, 2, bz, 1, color: [0.6, 1, 0.4], scorch: false); g.sfx.play("pop");
                }
                if (st > 1.4) { state = "walk"; st = 1.6; }
            }
            else if (state == "spiral")
            {
                if (st < 0.6) B.flash = Math.sin(st * 30) > 0 ? 0.04 : 0;
                else if ((acc += dt) > 0.1) { acc = 0; spin += 0.25; for (int k = 0; k < 3; k++) en.shoot(x, z, spin + (k / 3.0) * TAU, 5, 11, "orb", 2.4); }
                if (st > 3.2) { state = "walk"; st = 1.4; }
            }
        }
        if (state == "fall" || state == "drop") bodyY = 0;
        x += Math.sin(yaw) * sp * dt; z += Math.cos(yaw) * sp * dt;
        var RM = g.rooms;
        x = Math.max(-RM.hx + 2.5, Math.min(RM.hx - 2.5, x)); z = Math.max(-RM.hz + 2.5, Math.min(RM.hz - 2.5, z));
        double nby = (by ?? 0) + (bodyY - (by ?? 0)) * Math.min(1, dt * 6); by = nby;
        B.x = x; B.z = z; B.y = y + nby; B.yaw = yaw;
        B.exposed = n == 0;
        // 다리: 발을 디딘 자리를 유지하다 너무 멀어지면 한 걸음 (대각선 짝끼리 번갈아)
        bool airborne = state == "fall" || state == "drop";
        foreach (var l in alive)
        {
            double ix = x + Math.sin(yaw + l.a) * 2.6, iz = z + Math.cos(yaw + l.a) * 2.6;
            if (airborne) { l.fx = ix; l.fz = iz; l.lift = 0; l.x = ix; l.z = iz; l.y = y; }
            else
            {
                if (l.step == null && Math.hypot(ix - l.fx, iz - l.fz) > 1.2 && !alive.some((o) => o.step != null && (o.a > 0) == (l.a > 0))) l.step = 0;
                if (l.step is double step)
                {
                    step += dt / 0.22; l.step = step;
                    double k = Math.min(1, step);
                    l.x = l.fx + (ix + (ix - l.fx) * 0.3 - l.fx) * k; l.z = l.fz + (iz + (iz - l.fz) * 0.3 - l.fz) * k; l.y = Math.sin(k * Math.PI) * 0.8;
                    if (k >= 1) { l.fx = l.x; l.fz = l.z; l.step = null; l.y = 0; if (R() < 0.5) fx.dust(l.x, l.z, 1); }
                }
                else { l.x = l.fx; l.z = l.fz; l.y = 0; }
            }
            l.yaw = Math.atan2(l.x - x, l.z - z);
        }
        if (n == 0 && R() < 0.3) fx.sparks.emit(new() { position = [x + (R() - 0.5) * 2, 2, z + (R() - 0.5) * 2], velocity = [0, 3, 0], life = 0.3, size = 2, sizeEnd = 1, color = [1, 0.8, 0.3], colorEnd = [1, 0.3, 0.1], emissive = 1, gravity = 1 });
        // 접촉 피해 (공중에서는 없음)
        if (y < 1 && d < B.r + p.r) p.hurt(B.T.dmg * en.k.dmg, dx, dz);
        foreach (var l in alive) if (y < 1 && l.y < 0.5 && Math.hypot(p.x - l.x, p.z - l.z) < l.r * 0.7 + p.r) p.hurt(l.T.dmg * en.k.dmg, p.x - l.x, p.z - l.z);
    }

    // ---------- 히드라 포대 ----------
    void updateHydra(double dt)
    {
        var g = game; var p = g.player; var fx = g.fx; var en = g.enemies; var C = core;
        double dx = p.x - x, dz = p.z - z, d = Math.hypot(dx, dz), toP = Math.atan2(dx, dz); if (d == 0) d = 1;
        var alive = heads.filter((h) => !h.dead); bool exposed = alive.length == 0, rage = alive.length <= 1;
        if (state == "rise")
        {
            // 바닥을 뚫고 솟아오른다
            rise = Math.min(1, rise + dt / 1.4);
            if (R() < 0.6) fx.dust(x + (R() - 0.5) * 4, z + (R() - 0.5) * 4, 1);
            fx.addTrauma(0.02);
            if (rise >= 1) { state = "walk"; st = 2; fx.addTrauma(0.6); g.sfx.play("bigboom"); en.ring(x, z, 16, 4.5, 10, "orb", R(), 1.2); }
        }
        else
        {
            yaw += Math.max(-0.6 * dt, Math.min(0.6 * dt, angDiff(toP, yaw)));
            double sp = d > 6 ? (exposed ? 1.8 : 0.9) : 0;
            x += Math.sin(yaw) * sp * dt; z += Math.cos(yaw) * sp * dt;
            var RM = g.rooms;
            x = Math.max(-RM.hx + 3, Math.min(RM.hx - 3, x)); z = Math.max(-RM.hz + 3, Math.min(RM.hz - 3, z));
            // 몸통: 주기적으로 고리탄. 노출되면 나선 + 조여 오는 고리
            if (st <= 0)
            {
                if (!exposed) { en.ring(x, z, rage ? 20 : 14, 4.4, 10, "orb", R(), 1.4); st = rage ? 3 : 4.5; C.flash = 0.06; }
                else if (spinT == 0) { spinT = 2.6; st = 4; }
                else { en.converge(p.x, p.z, 8, 30, 3.4, 10, 3); st = 3; }
            }
            if (spinT > 0) { spinT -= dt; if ((acc += dt) > 0.1) { acc = 0; spin += 0.23; for (int k = 0; k < 3; k++) en.shoot(x, z, spin + (k / 3.0) * TAU, 5, 11, "orb", 1.6); } if (spinT <= 0) spinT = 0; }
            // 머리마다 따로 공격
            foreach (var h in alive) hydraHead(h, dt, rage);
        }
        // 배치: 몸통 + 머리 (몸통 앞쪽 부채꼴, 흔들림) + 목 마디 (위로 휜 곡선)
        double lift = -3 + 3 * rise;
        C.x = x; C.z = z; C.y = lift; C.yaw = yaw; C.exposed = exposed;
        foreach (var h in heads)
        {
            if (h.dead) continue;
            double a = yaw + (h.i - 1) * 1.0 + Math.sin(t * 0.9 + h.i * 2) * 0.25, r = 3.6 + Math.sin(t * 1.3 + h.i) * 0.4 + h.lunge;
            h.x = x + Math.sin(a) * r; h.z = z + Math.cos(a) * r; h.y = lift + 2.6 + Math.sin(t * 2 + h.i * 1.7) * 0.3;
            if (h.aim == null) h.yaw = Math.atan2(p.x - h.x, p.z - h.z); else h.yaw = h.aim.Value;
            h.under = state == "rise";
            var ns = necks[h.i];
            ns.forEach((nk, j) =>
            {
                if (nk.dead) return;
                double k = (j + 1.0) / (ns.length + 1);
                nk.x = x + (h.x - x) * k; nk.z = z + (h.z - z) * k;
                nk.y = lift + 1.9 + (h.y - lift - 1.9) * k + Math.sin(k * Math.PI) * 1.1 - 0.42;
            });
        }
        if (exposed && R() < 0.3) fx.sparks.emit(new() { position = [x + (R() - 0.5) * 2, 2.2, z + (R() - 0.5) * 2], velocity = [0, 3, 0], life = 0.3, size = 2, sizeEnd = 1, color = [0.5, 1, 0.9], colorEnd = [0.2, 0.4, 1], emissive = 1, gravity = 1 });
        if (rise >= 1 && d < C.r + p.r) p.hurt(C.T.dmg * en.k.dmg, dx, dz);
    }
    void hydraHead(Enemy h, double dt, bool rage)
    {
        var g = game; var p = g.player; var en = g.enemies; var H = en.hazards; var fx = g.fx;
        double toP = Math.atan2(p.x - h.x, p.z - h.z);
        if (string.IsNullOrEmpty(h.mode))
        {
            h.cd -= dt * (rage ? 1.5 : 1);
            h.charging = h.cd < 0.4;
            if (h.cd <= 0) { h.mode = h.kind; h.t = 0; h.n = 0; }
            return;
        }
        h.t += dt;
        void done(double cd) { h.mode = null; h.cd = cd; h.aim = null; h.charging = false; h.lunge = 0; }
        if (h.mode == "laser")
        {
            // 경고선 0.9초 → 1초 동안 부채꼴로 휩쓸기
            const double L = 16, W = 0.55, pre = 0.9;
            if (h.n == 0) { h.n = 1; double s = R() < 0.5 ? 1 : -1; h.a0 = toP - s * 0.7; h.a1 = toP + s * 0.7; }
            double k = Math.max(0, Math.min(1, (h.t - pre) / 1.0)), a = h.a0 + (h.a1 - h.a0) * k;
            h.aim = a; h.charging = h.t < pre;
            if (h.t < pre) { H.laser(h.x, h.z, h.a0, L, W, false, h.t); H.line(h.x, h.z, h.a1, L, 0.06, [1, 0.3, 0.3], 0.3); }
            else
            {
                H.laser(h.x, h.z, a, L, W, true, h.t);
                if (Hazards.laserHits(p.x, p.z, h.x, h.z, a, L, W * 0.5 + p.r * 0.6)) p.hurt(16 * en.k.dmg, Math.cos(a), -Math.sin(a));
            }
            if (h.t > pre + 1.0) done(3.6);
        }
        else if (h.mode == "flak")
        {
            // 고개를 뒤로 젖혔다가 (예고) 부채꼴 산탄 3번
            h.lunge = h.t < 0.45 ? -0.6 * (h.t / 0.45) : 0; h.charging = h.t < 0.45;
            if (h.t > 0.45 + h.n * 0.3 && h.n < 3) { en.fan(h.x, h.z, toP, rage ? 7 : 5, 0.18, 8, 11, "shell", h.y); h.n++; fx.muzzle([h.x, h.y, h.z], [Math.sin(toP), 0, Math.cos(toP)], [1, 0.6, 0.2], 2); g.sfx.play("shotgun", vol: 0.5); }
            if (h.t > 1.5) done(3.2);
        }
        else
        {
            // 박격: 하늘로 포탄 → 플레이어 근처 바닥 표식 4개
            h.aim = Math.atan2(p.x - h.x, p.z - h.z); h.charging = h.t < 0.4;
            if (h.t > 0.4 + h.n * 0.2 && h.n < (rage ? 6 : 4))
            {
                double lead = h.n == 0 ? 0 : 0.5, j = h.n < 2 ? 0 : 3;
                en.strike(p.x + p.vx * lead + (R() - 0.5) * j, p.z + p.vz * lead + (R() - 0.5) * j, 1.6, 1.1, 14, 6);
                h.n++; g.sfx.play("missile", vol: 0.5); fx.muzzle([h.x, h.y + 0.5, h.z], [0, 1, 0], [1, 0.7, 0.3], 2);
            }
            if (h.t > 1.8) done(3.8);
        }
    }

    // ---------- 샌드웜 ----------
    void updateWorm(double dt)
    {
        var g = game; var p = g.player; var fx = g.fx; var en = g.enemies; var H = head;
        double dx = p.x - hx, dz = p.z - hz, d = Math.hypot(dx, dz); if (d == 0) d = 1;
        if (!rage && (segs.filter((s) => s.dead).length >= total / 2.0 || H.hp < H.maxHp * 0.5)) { rage = true; g.ui.banner("샌드웜 분노!", true, "i_warn"); g.sfx.play("alarm"); }
        double speed = rage ? 5.2 : 4.4, targetY = 0;
        if (state == "swim")
        {
            // 지그재그로 다가오며 마디에서 탄을 뿌린다
            double want = Math.atan2(dx, dz) + Math.sin(t * 1.3) * 0.9;
            hyaw += Math.max(-2.2 * dt, Math.min(2.2 * dt, angDiff(want, hyaw)));
            if (st <= 0) { state = "dive"; st = 0.9; g.sfx.play("door"); }
            if ((shotT = (shotT != 0 ? shotT : 2.5) - dt) <= 0)
            {
                shotT = rage ? 2.2 : 3;
                foreach (var s in segs) if (!s.dead && R() < 0.35) en.ring(s.x, s.z, 4, 5.5, 8, "orb", t, 1.2);
            }
            // 머리: 조준 부채꼴 (반 이상 부서지면 더 넓게)
            if ((fanT = (fanT ?? 1.5) - dt) <= 0)
            {
                fanT = rage ? 1.4 : 2.2;
                en.fan(hx, hz, Math.atan2(dx, dz), rage ? 7 : 5, 0.2, 7, 10, "shell", 1);
                fx.muzzle([hx, 1, hz], [Math.sin(hyaw), 0, Math.cos(hyaw)], [1, 0.5, 0.2], 2);
            }
        }
        else if (state == "dive")
        {
            targetY = -3.2; speed = 7;
            if (st <= 0) { state = "under"; st = 1.5; }
        }
        else if (state == "under")
        {
            // 땅속에서 플레이어 위치로 이동, 바닥에 경고 표시
            targetY = -3.2; speed = 11;
            hyaw = Math.atan2(dx, dz);
            if (d < 1.5 || st < 0.65) speed = 0; // 마지막 0.65초는 위치 고정 (피할 시간)
            tx = p.x; tz = p.z;
            en.warn.visible = true; en.warn.position = [hx, 0.05, hz]; en.warn.scale = [2.8, 1, 2.8];
            en.warn.material.opacity = 0.35 + 0.35 * Math.sin(t * (st < 0.65 ? 60 : 20));
            if (R() < 0.5) fx.dust(hx + (R() - 0.5) * 2, hz + (R() - 0.5) * 2, 1);
            if (st <= 0) { state = "erupt"; st = 1.1; vy = 16; hy = -1; en.warn.visible = false; erupted = false; }
        }
        else if (state == "erupt")
        {
            speed = 2;
            vy -= 30 * dt; hy += vy * dt;
            if (!erupted)
            {
                erupted = true;
                fx.explosion(hx, 0.5, hz, 2.2, color: [1, 0.7, 0.4], debris: [0.6, 0.5, 0.35]);
                g.sfx.play("bigboom"); fx.addTrauma(0.6);
                if (Math.hypot(p.x - hx, p.z - hz) < 3.2) p.hurt(H.T.dmg * 1.3 * en.k.dmg, p.x - hx, p.z - hz);
                // 솟구칠 때 모래 파편 고리 (분노 상태는 두 겹)
                en.ring(hx, hz, 16, 4.5, 9, "shell", R(), 0.8);
                if (rage) en.ring(hx, hz, 16, 3, 9, "orb", R(), 0.8);
            }
            if (hy <= 0 && vy < 0) { hy = 0; state = "swim"; st = 4 + R() * 2; fx.dust(hx, hz, 6); }
        }
        if (state != "erupt") hy += (targetY - hy) * Math.min(1, dt * 3);
        if (state == "swim") hy = Math.sin(t * 4) * 0.25;
        hx += Math.sin(hyaw) * speed * dt; hz += Math.cos(hyaw) * speed * dt;
        var RM = g.rooms;
        hx = Math.max(-RM.hx + 1.5, Math.min(RM.hx - 1.5, hx)); hz = Math.max(-RM.hz + 1.5, Math.min(RM.hz - 1.5, hz));
        // 머리 배치
        H.x = hx; H.z = hz; H.y = hy; H.yaw = hyaw; H.under = hy < -1;
        H.rx = state == "erupt" ? -Math.max(-0.9, Math.min(0.9, vy * 0.06)) : 0;
        // 지나간 자리 기록 → 마디가 간격 1.25 로 따라감
        trail.unshift([hx, hy, hz]);
        if (trail.length > 600) trail.pop();
        int ti = 0; double acc = 0;                                 // 원본의 `|| prev` 는 일어나지 않는다 (ti 는 늘 목록 안)
        var alive = segs.filter((s) => !s.dead);
        for (int i = 0; i < alive.length; i++)
        {
            double need = 1.25 * (i + 1) + 0.4;
            while (ti < trail.length - 1 && acc < need) { V3 a = trail[ti], b = trail[ti + 1]; acc += Math.hypot(a[0] - b[0], a[2] - b[2], (a[1] - b[1]) * 0.5); ti++; }
            V3 q = trail[ti]; var s = alive[i];
            double ax = i == 0 ? hx : alive[i - 1].x, az = i == 0 ? hz : alive[i - 1].z;
            s.x = q[0]; s.z = q[2]; s.y = q[1] + Math.sin(t * 4 - i * 0.6) * 0.15;
            s.yaw = Math.atan2(ax - s.x, az - s.z);
            s.under = s.y < -1;
        }
        // 접촉 피해
        foreach (var s in (List<Enemy>)[H, .. alive]) if (!s.under && s.y < 1.5 && Math.hypot(p.x - s.x, p.z - s.z) < s.r + p.r) p.hurt(s.T.dmg * en.k.dmg, p.x - s.x, p.z - s.z);
    }

    // ---------- 크레인 워커 ----------
    void updateCrane(double dt)
    {
        var g = game; var p = g.player; var fx = g.fx; var en = g.enemies;
        var C = core; double dx = p.x - x, dz = p.z - z, d = Math.hypot(dx, dz); if (d == 0) d = 1;
        bool exposed = gun.dead && claw.dead;
        rage = gun.dead || claw.dead || C.hp < C.maxHp * 0.6; // 팔 하나를 잃으면 남은 팔이 사나워진다
        if (state == "drop")
        {
            vy -= 50 * dt; y += vy * dt;
            en.warn.material.opacity = 0.35 + 0.35 * Math.sin(t * 30);
            if (y <= 0)
            {
                y = 0; en.warn.visible = false; state = "walk"; st = 2;
                fx.explosion(x, 0.3, z, 2.6, color: [1, 0.6, 0.3]); fx.addTrauma(0.8); g.sfx.play("bigboom"); g.hitStop(0.1);
                if (d < 4.5) p.hurt(C.T.dmg * en.k.dmg, dx, dz);
            }
        }
        else
        {
            // 천천히 플레이어 쪽으로 돌고 걷는다
            double want = Math.atan2(dx, dz);
            yaw += Math.max(-0.8 * dt, Math.min(0.8 * dt, angDiff(want, yaw)));
            double sp = state == "walk" ? (exposed ? 2.6 : 1.7) : 0;
            if (d > 4) { x += Math.sin(yaw) * sp * dt; z += Math.cos(yaw) * sp * dt; }
            var RM = g.rooms;
            x = Math.max(-RM.hx + 2.5, Math.min(RM.hx - 2.5, x)); z = Math.max(-RM.hz + 2.5, Math.min(RM.hz - 2.5, z));
            if (state == "walk" && st <= 0)
            {
                List<string> opts = [];
                if (!gun.dead) opts.push("volley");
                if (!claw.dead && d < 9) opts.push("slam");
                if (exposed) opts.push("ring", "spiral");
                else if (R() < 0.4) opts.push("ring"); // 팔이 있어도 가끔 몸통 고리탄
                if (opts.length == 0) opts.push("ring");
                state = opts[(int)(R() * opts.length)]; st = 0; shots = 0;
            }
            if (state == "volley")
            {
                // 미사일 팔: 부채꼴 일제 사격 3번
                st += dt * 2;
                if (st > 0.5 + shots * 0.45 && shots < 3)
                {
                    V3 m = [gun.x + Math.sin(yaw) * 1.3, 2.8, gun.z + Math.cos(yaw) * 1.3]; double a0 = Math.atan2(p.x - m[0], p.z - m[2]);
                    en.fan(m[0], m[2], a0, rage ? 11 : 7, 0.15, 9, 12, "shell", 1.3);
                    fx.muzzle(m, [Math.sin(a0), 0, Math.cos(a0)], [1, 0.5, 0.2], 3); shots++;
                }
                if (st > 3) { state = "walk"; st = 2.2; }
            }
            else if (state == "slam")
            {
                // 집게 팔: 예고 고리 → 내려찍기
                st += dt * 2;
                if (slamAt == null) { slamAt = [p.x, p.z]; en.warn.visible = true; en.warn.position = [p.x, 0.05, p.z]; en.warn.scale = [3, 1, 3]; }
                en.warn.material.opacity = 0.35 + 0.35 * Math.sin(t * 30);
                if (st > 1.6 && slamAt != null)
                {
                    double sx = slamAt[0], sz = slamAt[1];
                    fx.explosion(sx, 0.3, sz, 1.8, color: [1, 0.55, 0.3], debris: [0.4, 0.4, 0.45]); g.sfx.play("bigboom"); fx.addTrauma(0.5);
                    if (Math.hypot(p.x - sx, p.z - sz) < 3.1) p.hurt(claw.T.dmg * en.k.dmg, p.x - sx, p.z - sz);
                    slamAt = null; en.warn.visible = false;
                }
                if (st > 2.4) { state = "walk"; st = 2; slamAt = null; en.warn.visible = false; }
            }
            else if (state == "ring")
            {
                st += dt * 2;
                if (st > 0.4 + shots * 0.5 && shots < (exposed ? 4 : 3)) { int n = exposed ? 22 : 18; en.ring(x, z, n, 6.5, 12, "orb", (shots % 2) * (Math.PI / n), 1.5); shots++; C.flash = 0.08; }
                if (st > 2.6) { state = "walk"; st = 1.6; }
            }
            else if (state == "spiral")
            {
                // 몸통 노출: 깜빡이며 예고 → 회전 나선 3팔 (불꽃이 튀는 원자로)
                st += dt * 2; // update() 가 매 프레임 dt 를 빼므로 순증가 dt
                if (st < 0.7) C.flash = Math.sin(st * 30) > 0 ? 0.04 : 0;
                else if ((acc += dt) > 0.1) { acc = 0; spin += 0.22; for (int k = 0; k < 3; k++) en.shoot(x, z, spin + (k / 3.0) * Math.PI * 2, 5, 12, "orb", 1.5); }
                if (st > 3.4) { state = "walk"; st = 1.4; }
            }
        }
        // 부위 배치 (팔은 몸통 옆에 붙어서 같이 돈다)
        double c = Math.cos(yaw), s = Math.sin(yaw);
        void place(Enemy e, double ox) { e.x = x + c * ox; e.z = z - s * ox; e.y = y; e.yaw = yaw; }
        C.x = x; C.z = z; C.y = y; C.yaw = yaw;
        if (!gun.dead) place(gun, 2.3);
        if (!claw.dead) place(claw, -2.3);
        C.exposed = exposed;
        if (exposed && R() < 0.3) fx.sparks.emit(new() { position = [x + (R() - 0.5) * 2, 2.5, z + (R() - 0.5) * 2], velocity = [0, 3, 0], life = 0.3, size = 2, sizeEnd = 1, color = [1, 0.8, 0.3], colorEnd = [1, 0.3, 0.1], emissive = 1, gravity = 1 });
        if (y < 1 && d < C.r + p.r) p.hurt(C.T.dmg * en.k.dmg, dx, dz);
    }
}
