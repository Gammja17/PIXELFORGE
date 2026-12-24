// 중간 보스 6종 + 공격 예고선/레이저(Hazards). 몸은 enemies.list 에 들어가고 (e.ctrl, e.guard = 이 객체) 여기서 움직인다
//  모든 패턴은 예고(충전 빛, 경고선, 바닥 표식) 뒤에 발사. 체력 50% 아래로 2페이즈 (탄이 늘고 빨라짐).
//
//  나선 포대 (warden): 회전 나선 + 엇갈린 고리 연사 + 조준 부채꼴
//  레이저 랜서 (lancer): 경고선 → 레이저 휩쓸기, 조준 부채꼴, (2페이즈) 회전 십자 레이저
//  하이브 캐리어 (hive): 꽃잎 고리 + 자폭 드론 사출 + 흔들리는 조준 연사
//  박격 포대 (mortar): 바닥 표식 포격 → 착탄 지점 고리탄, 십자 연사
//  분광 수정체 (prism): 멈췄다 터지는 탄 (꽃), 휘어 도는 은하 나선, 멈췄다 다시 조준하는 굴절탄
//  추적 돌격기 (reaper): 경고선 → 돌진하며 탄을 깔고 (돌진이 끝나면 양옆으로 퍼짐), 초승달 휩쓸기, 조여 오는 고리
//  game/midbosses.js 이식
using static MechaScrap.MathUtil;

namespace MechaScrap;

// ---- 경고선 / 바닥 표식 / 레이저: 매 프레임 그리는 즉시 모드 풀 (titan 도 같이 씀) ----
//  매 프레임 그릴 것만 부르고 flush() 로 나머지를 숨긴다
public class Hazards
{
    const double TAU = Math.PI * 2;
    public List<Mesh> lines = [], rings = []; int nl, nr;
    public Hazards(Scene scene)
    {
        var lg = new Geometry();
        lg.merge(Geometry.box(1, 1, 1), new V3(0, 0, 0.5)); // z 0~1, y 0~1
        var rg = new Geometry();
        for (int i = 0; i < 24; i++)
        {
            double a0 = (i / 24.0) * TAU, a1 = ((i + 1) / 24.0) * TAU; V3 p(double a, double r) => [Math.cos(a) * r, 0, Math.sin(a) * r];
            rg.quad(p(a0, 0.82), p(a1, 0.82), p(a1, 1), p(a0, 1), [1, 1, 1], null, [0, 1, 0]);
        }
        Mesh mk(Geometry geo) { var m = scene.add(new Mesh(geo, new Material { color = [1, 0.2, 0.3], emissive = 1, outline = false, castShadow = false, opacity = 0.6 })); m.visible = false; return m; }
        for (int i = 0; i < 48; i++) lines.push(mk(lg));
        for (int i = 0; i < 40; i++) rings.push(mk(rg));
        nl = nr = 0;
    }
    // 선: (x,z) 에서 yaw 방향으로 len 만큼. h>0.2 면 레이저 기둥처럼 보인다
    public void line(double x, double z, double yaw, double len, double w, V3 color, double opacity = 0.6, double y = 0.06, double h = 0.04)
    {
        int i = nl++; if (i >= lines.Count) return;
        var m = lines[i];
        m.visible = true; m.position = [x, y, z]; m.rotation = [0, yaw, 0]; m.scale = [w, h, len];
        m.material.color = color; m.material.opacity = opacity;
    }
    public void ring(double x, double z, double r, V3 color, double opacity = 0.6)
    {
        int i = nr++; if (i >= rings.Count) return;
        var m = rings[i];
        m.visible = true; m.position = [x, 0.05, z]; m.scale = [r, 1, r];
        m.material.color = color; m.material.opacity = opacity;
    }
    // 레이저 = 경고(얇고 깜빡) 또는 실제 빔(굵은 기둥 + 흰 심)
    public void laser(double x, double z, double yaw, double len, double w, bool live, double t)
    {
        if (!live) { line(x, z, yaw, len, 0.12, [1, 0.25, 0.3], 0.35 + 0.35 * Math.sin(t * 40)); return; }
        line(x, z, yaw, len, w, [1, 0.3, 0.55], 0.8, 0.5, 0.9);
        line(x, z, yaw, len, w * 0.4, [1, 1, 1], 1, 0.6, 0.7);
    }
    // 프레임 끝: 이번 프레임에 안 그린 것 숨기기
    public void flush()
    {
        for (int i = nl; i < lines.Count; i++) lines[i].visible = false;
        for (int i = nr; i < rings.Count; i++) rings[i].visible = false;
        nl = nr = 0;
    }
    // 점 (px,pz) 가 레이저 선분에 닿았는가
    public static bool laserHits(double px, double pz, double x, double z, double yaw, double len, double w)
    {
        double dx = Math.sin(yaw), dz = Math.cos(yaw), rx = px - x, rz = pz - z, t = rx * dx + rz * dz;
        if (t < 0 || t > len) return false;
        return Math.abs(rx * dz - rz * dx) < w;
    }
}

public class MidMark { public double x, z, r, t, life; }                                    // 박격 포대의 착탄 표식

public class MidBoss : EnemyCtl
{
    static double R() => Math.random();
    const double TAU = Math.PI * 2;

    public static readonly Obj<EnemyType> MIDBOSS_TYPES = new() {
      ["warden"] = new() {
        name = "나선 포대", hp = 1, speed = 0, r = 1.5, dmg = 16, xp = 30, mass = 50, fly = 0, cap = 3, boom = 2, part = true,
      },
      ["lancer"] = new() {
        name = "레이저 랜서", hp = 1, speed = 0, r = 1.3, dmg = 14, xp = 30, mass = 40, fly = 0.6, cap = 3, boom = 2, part = true,
      },
      ["hive"] = new() {
        name = "하이브 캐리어", hp = 1, speed = 0, r = 1.7, dmg = 16, xp = 30, mass = 60, fly = 0, cap = 3, boom = 2.2, part = true,
      },
      ["mortar"] = new() {
        name = "박격 포대", hp = 1, speed = 0, r = 1.5, dmg = 16, xp = 30, mass = 60, fly = 0, cap = 3, boom = 2.2, part = true,
      },
      ["prism"] = new() {
        name = "분광 수정체", hp = 1, speed = 0, r = 1.3, dmg = 14, xp = 30, mass = 45, fly = 1.2, cap = 3, boom = 2, part = true,
      },
      ["reaper"] = new() {
        name = "추적 돌격기", hp = 1, speed = 0, r = 1.25, dmg = 18, xp = 30, mass = 40, fly = 0, cap = 3, boom = 2, part = true,
      },
    };
    public static readonly List<string> MIDBOSS_KINDS = MIDBOSS_TYPES.keys;
    public static readonly Obj<double> HP = new() { ["warden"] = 1, ["lancer"] = 0.85, ["hive"] = 1.05, ["mortar"] = 0.95, ["prism"] = 0.9, ["reaper"] = 0.9 };

    // game, kind, name, t, dead 는 EnemyCtl
    public Enemy e;
    public string state = "drop"; public double st, vy, yaw, spin; public int pat, n;
    public List<double[]> lasers = [];                                                      // 원본에도 비우기만 한다
    public List<MidMark> marks = [];
    public double keep, sp, acc, a0, a1, dir, @base, da, dl, ox, oz, lx, lz, cx, cz; public int drops;
    public double? dir0;

    public MidBoss(Game game, string kind, double x, double z)
    {
        this.game = game; this.kind = kind; t = 0; dead = false;
        var en = game.enemies; var K = en.k;
        name = MIDBOSS_TYPES[kind].name;
        double hp = 1500 * HP[kind] * game.rooms.midHp(K.pw); // 깊이별 기본값 × 전력 보정 (rooms.js CURVE mid). 일반 적보다 전력 보정이 약하다
        e = en.spawn(kind, x, z, force: true);
        e.ctrl = true; e.guard = this; e.hp = e.maxHp = hp; e.spawnT = 1; e.y = 16; e.under = true;
        vy = 0; state = "drop"; st = 0; pat = (int)(R() * 3); yaw = 0; spin = 0; lasers = [];
        marks = [];
        // 이름은 위쪽 체력 막대와 소개 카드에 나온다 (배너까지 띄우면 세 번 겹친다)
        game.ui.enemyIntro(kind, true);
        game.sfx.play("alarm");
    }
    public bool phase2 => e.hp < e.maxHp * 0.5;

    public override double dmgMul(Enemy e) => state == "drop" ? 0 : 1;
    public override void onKill(Enemy _)
    {
        var g = game; var e = this.e;
        dead = true;
        g.ui.banner($"{name} 격파!", false, "trophy");
        g.sfx.play("bigboom"); g.hitStop(0.12); g.slowMo(0.6); g.fx.addTrauma(0.8);
        g.fx.explosion(e.x, 1.2, e.z, 2.4, color: [1, 0.5, 0.4]);
        for (int i = 0; i < 12; i++) g.pickups.gem(e.x + (R() - 0.5) * 3, e.z + (R() - 0.5) * 3, 4);
        // 노획: 중간 보스의 컨셉 무기 (자리가 없거나 최대 레벨이면 부품 상자)
        var D = Bestiary.BESTIARY[kind]?.drop;
        if (!(D is var (dk, di) && g.pickups.salvage(dk, di, e.x, e.z, name, true))) g.pickups.drop("crate", e.x, e.z);
        if (R() < 0.5) g.pickups.drop("kit", e.x + 1, e.z);
        g.addChips(1, "중간 보스");
        g.shots.enemyList.Clear(); // 격파 순간 탄막 해제
    }

    // 공통: 예고 빛 (충전 중 눈이 밝아짐 + 빛)
    void charge(bool on) { e.charging = on; if (on && R() < 0.3) game.fx.light([e.x, 2, e.z], [1, 0.4, 0.6], 4, 0.6, 0.1); }
    void next(string[] states) { state = states[pat++ % states.Length]; st = 0; n = 0; }

    public void update(double dt)
    {
        if (dead) return;
        var g = game; var p = g.player; var fx = g.fx; var en = g.enemies; var e = this.e; var H = en.hazards;
        if (e.dead) { dead = true; return; }
        t += dt; st += dt;
        double dx = p.x - e.x, dz = p.z - e.z, d = Math.hypot(dx, dz), toP = Math.atan2(dx, dz); if (d == 0) d = 1;
        bool P2 = phase2;
        double sp = 0;
        if (state == "drop")
        {
            vy -= 45 * dt; e.y += vy * dt;
            H.ring(e.x, e.z, 3, [1, 0.25, 0.35], 0.35 + 0.35 * Math.sin(t * 30));
            if (e.y <= e.T.fly)
            {
                e.y = e.T.fly; e.under = false; state = "walk"; st = 0;
                fx.explosion(e.x, 0.3, e.z, 2.2, color: [1, 0.5, 0.4]); fx.ring(e.x, 0.15, e.z, 5, [1, 0.35, 0.5], 0.45);
                fx.addTrauma(0.6); g.sfx.play("bigboom");
                if (d < 3) p.hurt(e.T.dmg * en.k.dmg, dx, dz);
                en.ring(e.x, e.z, 12, 4.5, 10, "orb", R());
            }
            place(); return;
        }
        switch (kind) // 원본의 this[this.kind](dt, {...})
        {
            case "warden": warden(dt, toP, P2); break;
            case "lancer": lancer(dt, toP, P2, d); break;
            case "hive": hive(dt, toP, P2); break;
            case "mortar": mortar(dt, toP, P2); break;
            case "prism": prism(dt, toP, P2); break;
            case "reaper": reaper(dt, toP, P2, d); break;
        }
        sp = this.sp;
        // 이동: 거리를 유지하며 맴돈다
        double keep = this.keep != 0 ? this.keep : 7, side = Math.sin(t * 0.6 + e.seed) > 0 ? 1 : -1;
        double fwd = d > keep + 1.5 ? 1 : d < keep - 1.5 ? -0.8 : 0;
        double mx = (dx / d) * fwd + (dz / d) * side * 0.6, mz = (dz / d) * fwd - (dx / d) * side * 0.6;
        e.x += mx * sp * dt; e.z += mz * sp * dt;
        g.rooms.clamp(e, e.r * 0.8);
        // 접촉 피해
        if (d < e.r + p.r && !(p.stats.flying && e.T.fly == 0)) p.hurt(e.T.dmg * en.k.dmg, dx, dz);
        place();
    }
    void place() { e.yaw = yaw; if ((kind == "lancer" || kind == "prism") && state != "drop") e.y = e.T.fly + Math.sin(t * 3) * 0.15; }

    // ---- 나선 포대 ----
    void warden(double dt, double toP, bool P2)
    {
        var e = this.e; var en = game.enemies; var fx = game.fx;
        keep = 6; sp = state == "walk" ? 1.6 : 0.4;
        yaw += dt * (state == "spiral" ? (P2 ? 3.4 : 2.6) : 0.5);
        if (state == "walk") { if (st > (P2 ? 1.0 : 1.6)) next(["spiral", "rings", "aimed"]); return; }
        const double pre = 0.8; bool live = st > pre;
        charge(!live);
        if (state == "spiral")
        {
            // 회전 나선: 팔 2개(2페이즈 3개), 반대로 도는 느린 나선 한 줄
            if (live && (acc += dt) > 0.11)
            {
                acc = 0;
                int arms = P2 ? 3 : 2;
                for (int k = 0; k < arms; k++) en.shoot(e.x, e.z, yaw + ((double)k / arms) * TAU, 5, 10, "orb", 1.6);
                if (P2 && n++ % 3 == 0) en.shoot(e.x, e.z, -yaw * 1.3, 3.6, 10, "shell", 1.6);
            }
            if (st > pre + 3.2) toWalk();
        }
        else if (state == "rings")
        {
            // 엇갈린 고리: 틈을 찾아 지나가기
            if (live && st > pre + n * 0.42 && n < (P2 ? 5 : 4)) { en.ring(e.x, e.z, P2 ? 18 : 14, 4.8, 10, "orb", (n % 2) * (Math.PI / (P2 ? 18 : 14)), 1.4); n++; e.flash = 0.06; fx.addTrauma(0.08); }
            if (st > pre + 2.4) toWalk();
        }
        else if (state == "aimed")
        {
            if (live && st > pre + n * 0.3 && n < 4) { en.fan(e.x, e.z, toP, P2 ? 7 : 5, 0.2, 7.5, 12, "shell", 1.4); n++; }
            if (st > pre + 1.6) toWalk();
        }
    }
    void toWalk() { state = "walk"; st = 0; e.charging = false; lasers = []; }

    // ---- 레이저 랜서 ----
    void lancer(double dt, double toP, bool P2, double d)
    {
        var e = this.e; var g = game; var en = g.enemies; var H = en.hazards; var p = g.player;
        keep = 8; sp = state == "walk" ? 3.2 : 0;
        void turn(double want, double k) { yaw += Math.max(-k * dt, Math.min(k * dt, angDiff(want, yaw))); }
        if (state == "walk") { turn(toP, 3); if (st > (P2 ? 0.9 : 1.4)) next(P2 ? ["sweep", "cross", "fan", "sweep"] : ["sweep", "fan"]); return; }
        const double L = 22, W = 0.55; double dmg = 18 * en.k.dmg;
        if (state == "sweep")
        {
            // 경고선 (시작 각 + 끝 각) 0.9초 → 빔이 부채꼴로 휩쓴다
            if (n == 0) { n = 1; double s = R() < 0.5 ? 1 : -1, arc = P2 ? 2.4 : 1.7; a0 = toP - s * arc / 2; a1 = toP + s * arc / 2; }
            double pre = 0.9, dur = P2 ? 1.2 : 1.5;
            charge(st < pre);
            if (st < pre) { H.laser(e.x, e.z, a0, L, W, false, t); H.line(e.x, e.z, a1, L, 0.06, [1, 0.3, 0.3], 0.3); yaw = a0; }
            else
            {
                double k = Math.min(1, (st - pre) / dur), a = a0 + (a1 - a0) * k;
                yaw = a; H.laser(e.x, e.z, a, L, W, true, t);
                if (R() < 0.5) g.fx.hitSpark([e.x + Math.sin(a) * 1.8, 0.9, e.z + Math.cos(a) * 1.8], [0.5, 1, 1], 2);
                if (Hazards.laserHits(p.x, p.z, e.x, e.z, a, L, W * 0.5 + p.r * 0.6)) p.hurt(dmg, Math.cos(a), -Math.sin(a));
                if (k >= 1) toWalk();
            }
        }
        else if (state == "cross")
        {
            // 회전 십자 레이저 (2페이즈)
            const double pre = 1.1;
            charge(st < pre);
            if (n == 0) { n = 1; dir = R() < 0.5 ? 1 : -1; @base = toP + Math.PI / 4; }
            double a = @base + (st > pre ? (st - pre) * 0.75 * dir : 0);
            for (int k = 0; k < 4; k++)
            {
                double ak = a + (k * Math.PI) / 2;
                H.laser(e.x, e.z, ak, L, W, st > pre, t);
                if (st > pre && Hazards.laserHits(p.x, p.z, e.x, e.z, ak, L, W * 0.5 + p.r * 0.6)) p.hurt(dmg, Math.cos(ak), -Math.sin(ak));
            }
            yaw = a;
            if (st > pre + 2.6) toWalk();
        }
        else if (state == "fan")
        {
            // 조준 부채꼴 3연발 (중앙 경고선)
            turn(toP, 6);
            const double pre = 0.5;
            if (st < pre) H.line(e.x, e.z, yaw, Math.min(d, 14), 0.08, [1, 0.3, 0.3], 0.5);
            charge(st < pre);
            if (st > pre + n * 0.35 && n < 3) { en.fan(e.x, e.z, yaw, P2 ? 9 : 7, 0.16, 8.5, 12, "shell", 1); n++; g.fx.muzzle([e.x + Math.sin(yaw) * 1.8, 0.9, e.z + Math.cos(yaw) * 1.8], [Math.sin(yaw), 0, Math.cos(yaw)], [0.5, 1, 1], 2); }
            if (st > pre + 1.3) toWalk();
        }
    }

    // ---- 하이브 캐리어 ----
    void hive(double dt, double toP, bool P2)
    {
        var e = this.e; var g = game; var en = g.enemies; var fx = g.fx;
        keep = 7; sp = state == "walk" ? 1.8 : 0.5;
        yaw += angDiff(toP, yaw) * Math.min(1, dt * 2);
        if (state == "walk") { if (st > (P2 ? 1.0 : 1.5)) next(["flower", "launch", "stream"]); return; }
        const double pre = 0.7; bool live = st > pre;
        charge(!live);
        if (state == "flower")
        {
            // 꽃잎: 빠른 고리 / 느린 고리를 반 칸씩 돌려 겹친다
            if (live && st > pre + this.n * 0.28 && this.n < (P2 ? 8 : 6)) { const int n = 10; double sp = this.n % 2 != 0 ? 3.4 : 5.6; en.ring(e.x, e.z, n, sp, 10, "orb", this.n * (Math.PI / n) * 0.5, 1.2); this.n++; }
            if (st > pre + 2.4) toWalk();
        }
        else if (state == "launch")
        {
            // 자폭 드론 사출 (등 뒤 발사구)
            if (live && n == 0)
            {
                n = 1;
                int c = P2 ? 8 : 5;
                for (int i = 0; i < c; i++) { double a = ((double)i / c) * TAU; var b = en.spawn("bomber", e.x + Math.sin(a) * 2.2, e.z + Math.cos(a) * 2.2); if (b != null) { b.spawnT = 0; b.vy = 6; b.y = 1.5; } }
                fx.ring(e.x, 0.2, e.z, 3.5, [1, 0.45, 0.25], 0.4); g.sfx.play("missile");
                en.ring(e.x, e.z, 8, 4, 10, "orb", R(), 1.2);
            }
            if (st > pre + 1.2) toWalk();
        }
        else if (state == "stream")
        {
            // 흔들리며 쏟아지는 조준 연사
            if (live && (acc += dt) > (P2 ? 0.07 : 0.1))
            {
                acc = 0; n++;
                double a = toP + Math.sin(st * 7) * 0.45;
                en.shoot(e.x, e.z, a, 7, 10, "shell", 1.2);
                if (P2) en.shoot(e.x, e.z, a + Math.PI, 4.5, 10, "orb", 1.2);
            }
            if (st > pre + 2.2) toWalk();
        }
    }

    // ---- 박격 포대 ----
    void mortar(double dt, double toP, bool P2)
    {
        var e = this.e; var g = game; var en = g.enemies; var fx = g.fx; var H = en.hazards; var p = g.player;
        keep = 9; sp = state == "walk" ? 1.5 : 0;
        yaw += angDiff(toP, yaw) * Math.min(1, dt * 1.5);
        // 떨어지는 포탄 (바닥 표식이 차오르면 착탄)
        for (int i = marks.length - 1; i >= 0; i--)
        {
            var m = marks[i];
            m.t += dt;
            double k = Math.min(1, m.t / m.life);
            H.ring(m.x, m.z, m.r * (0.3 + 0.7 * k), [1, 0.45, 0.2], 0.4 + 0.4 * Math.sin(m.t * (k > 0.7 ? 50 : 18)));
            H.ring(m.x, m.z, m.r, [1, 0.25, 0.2], 0.25);
            if (k >= 1)
            {
                marks.splice(i, 1);
                fx.explosion(m.x, 0.4, m.z, 1.4, color: [1, 0.55, 0.3]); g.sfx.play("boom"); fx.addTrauma(0.15);
                if (Math.hypot(p.x - m.x, p.z - m.z) < m.r + p.r * 0.5) p.hurt(16 * en.k.dmg, p.x - m.x, p.z - m.z);
                en.ring(m.x, m.z, P2 ? 8 : 6, 3.6, 9, "orb", R(), 0.8);
            }
        }
        if (state == "walk") { if (st > (P2 ? 0.9 : 1.4)) next(["barrage", "cross", "barrage", "walk2"]); return; }
        const double pre = 0.6; bool live = st > pre;
        charge(!live);
        if (state == "barrage")
        {
            // 플레이어 위치 + 예측 위치 + 주변에 포탄
            if (live && st > pre + n * 0.22 && n < (P2 ? 7 : 5))
            {
                double lead = n == 0 ? 0 : n == 1 ? 0.6 : 0, j = n < 2 ? 0 : 3.5;
                marks.push(new MidMark { x = p.x + p.vx * lead + (R() - 0.5) * j, z = p.z + p.vz * lead + (R() - 0.5) * j, r = 1.7, t = 0, life = 1.15 });
                n++; g.sfx.play("missile"); fx.muzzle([e.x, 2.6, e.z], [0, 1, 0], [1, 0.6, 0.2], 2);
            }
            if (st > pre + 1.8) toWalk();
        }
        else if (state == "cross")
        {
            // 십자 → 엑스자 연사
            if (live && st > pre + n * 0.16 && n < 10) { double off = (Math.floor(n / 5.0) % 2) * Math.PI / 4 + yaw; en.ring(e.x, e.z, P2 ? 8 : 4, 6.5, 11, "shell", off, 1.2); n++; }
            if (st > pre + 1.9) toWalk();
        }
        else toWalk();
    }

    // ---- 분광 수정체 ----
    void prism(double dt, double toP, bool P2)
    {
        var e = this.e; var g = game; var en = g.enemies;
        keep = 8; sp = state == "walk" ? 2.2 : 0.3;
        yaw += dt * (state == "galaxy" ? 2 : 0.8);
        if (state == "walk") { if (st > (P2 ? 0.9 : 1.4)) next(["bloom", "galaxy", "refract"]); return; }
        const double pre = 0.7; bool live = st > pre;
        charge(!live);
        if (state == "bloom")
        {
            // 꽃: 느린 구슬이 퍼져 나가다 멈춤 → 차례로 고리가 되어 터진다 (2페이즈 2송이)
            if (live && n < (P2 ? 2 : 1) && st > pre + n * 0.9)
            {
                int c = P2 ? 8 : 6; double off = R() * TAU;
                for (int i = 0; i < c; i++) en.burst(e.x, e.z, off + ((double)i / c) * TAU, 4.5, 10, 0.8, 1.3 + i * 0.07, P2 ? 8 : 7, 3.8, y: 1.2);
                n++; e.flash = 0.06; g.sfx.play("beam", vol: 0.4);
            }
            if (st > pre + (P2 ? 3.2 : 2.4)) toWalk();
        }
        else if (state == "galaxy")
        {
            // 은하: 팔마다 반대로 휘는 탄 → 나선 두 겹이 엇갈리며 소용돌이
            if (live && (acc += dt) > 0.13)
            {
                acc = 0;
                int arms = P2 ? 5 : 4;
                for (int k = 0; k < arms; k++) en.curve(e.x, e.z, yaw + ((double)k / arms) * TAU, 4.6, 10, (k % 2 != 0 ? 1 : -1) * 0.9, 1.6, "orb", 1.2);
            }
            if (st > pre + 2.8) toWalk();
        }
        else if (state == "refract")
        {
            // 굴절: 느린 구슬 셋 → 멈춰서 그 자리에서 플레이어 쪽으로 다시 조준한 부채꼴
            if (live && st > pre + n * 0.5 && n < (P2 ? 4 : 3))
            {
                foreach (double s in new[] { -0.5, 0, 0.5 }) en.burst(e.x, e.z, toP + s, 3.5, 10, 0.55, 0.95, P2 ? 5 : 3, 7, y: 1.2, aim: true, step: 0.2);
                n++;
            }
            if (st > pre + 2.6) toWalk();
        }
    }

    // ---- 추적 돌격기 ----
    void reaper(double dt, double toP, bool P2, double d)
    {
        var e = this.e; var g = game; var en = g.enemies; var H = en.hazards; var fx = g.fx; var p = g.player;
        keep = 6; sp = state == "walk" ? 3 : 0;
        if (state == "walk") { yaw += angDiff(toP, yaw) * Math.min(1, dt * 4); if (st > (P2 ? 0.8 : 1.3)) next(["dash", "scythe", "cage", "dash"]); return; }
        if (state == "dash")
        {
            // 경고선 → 돌진. 지나간 자리에 멈춘 탄을 깔고, 0.8초 뒤 차례로 양옆으로 퍼진다 (2페이즈 3연속)
            double pre = n != 0 ? 0.4 : 0.65;
            if (st < pre)
            {
                if (st < pre * 0.6) { da = toP; dl = Math.min(18, d + 5); }
                yaw = da; charge(true); drops = 0;
                H.line(e.x, e.z, da, dl, 1.5, [1, 0.25, 0.3], 0.2 + 0.45 * (st / pre));
            }
            else
            {
                charge(false);
                if (drops == 0) { ox = e.x; oz = e.z; lx = e.x; lz = e.z; g.sfx.play("dash"); }
                e.x += Math.sin(da) * 24 * dt; e.z += Math.cos(da) * 24 * dt;
                g.rooms.clamp(e, e.r * 0.8);
                if (R() < 0.7) fx.dust(e.x, e.z, 1);
                if ((acc += dt) > 0.05)
                {
                    acc = 0; drops++;
                    double side = drops % 2 != 0 ? 1 : -1;
                    en.lay(e.x, e.z, da + side * Math.PI / 2, 0.8, 4.2, 10, "shell");
                    if (P2) en.lay(e.x, e.z, da - side * Math.PI / 2, 0.8, 4.2, 10, "orb");
                }
                double moved = Math.hypot(e.x - lx, e.z - lz); lx = e.x; lz = e.z;
                if (Math.hypot(e.x - ox, e.z - oz) >= dl || (drops > 2 && moved < 24 * dt * 0.3))
                {
                    fx.addTrauma(0.2); fx.dust(e.x, e.z, 5);
                    if (++n < (P2 ? 3 : 1)) st = 0; else toWalk();
                }
            }
        }
        else if (state == "scythe")
        {
            // 초승달: 0.6초 동안 각도를 쓸며 점점 빠른 탄 → 휘어진 벽이 다가온다. 좌우 번갈아 2번 (2페이즈 3번, 뒤로도)
            double pre = 0.5, u = st - pre; int swings = P2 ? 3 : 2, i = Math.floori(u / 0.9); double k = (u - i * 0.9) / 0.6;
            charge(st < pre);
            if (u > 0 && i < swings && k <= 1)
            {
                if (n <= i) { n = i + 1; @base = toP; dir = (i % 2 != 0 ? -1 : 1) * (dir0 ??= R() < 0.5 ? 1 : -1); g.sfx.play("swing"); }
                if ((acc += dt) > 0.025)
                {
                    acc = 0;
                    double a = @base + dir * (k - 0.5) * 2.4, v = 4 + k * 5;
                    yaw = a;
                    en.shoot(e.x, e.z, a, v, 11, "shell", 1);
                    if (P2) en.shoot(e.x, e.z, a + Math.PI, v, 11, "shell", 1);
                }
            }
            if (u > swings * 0.9) { dir0 = null; toWalk(); }
        }
        else if (state == "cage")
        {
            // 조여 오는 고리: 플레이어 둘레에 표식 0.8초 → 틈 하나 남기고 안쪽으로 (2페이즈 한 번 더)
            const double pre = 0.8;
            if (n == 0) { n = 1; cx = p.x; cz = p.z; }
            if (st < pre) { H.ring(cx, cz, 7, [1, 0.3, 0.4], 0.3 + 0.4 * Math.sin(st * 30)); charge(true); }
            else if (n == 1) { n = 2; charge(false); en.converge(cx, cz, 7, 28, 3.2, 10, 3); cx = p.x; cz = p.z; }
            if (P2 && n == 2)
            {
                if (st < pre + 0.8) H.ring(cx, cz, 7, [1, 0.3, 0.4], 0.3 + 0.4 * Math.sin(st * 30));
                else { n = 3; en.converge(cx, cz, 7, 28, 3.6, 10, 3); }
            }
            if (st > pre + (P2 ? 2.2 : 1.6)) toWalk();
        }
    }
}
