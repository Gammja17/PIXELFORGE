// 구역 수호자: 샌드웜 / 크레인 워커 / 거미 전차 / 히드라 포대. 부위마다 적 하나(e.ctrl, e.guard = 이 객체)이고 여기서 움직인다
//  game/guardians.js 이식
using static MechaScrap.MathUtil;

namespace MechaScrap;

public class Guardian : EnemyCtl
{
    static double R() => Math.random();

    // 이번 런의 n 번째 수호자 방에 나올 수호자 (첫 방: 샌드웜/거미 전차, 둘째 방: 크레인 워커/히드라 포대)
    // zoneKind: 구역이 정한 수호자(worm/crane). 그 계열 안에서 원판/변종 중 하나를 고른다
    public static string pickGuardian(Rooms rooms, string zoneKind = null) => throw new NotImplementedException();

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
    public string state = "intro"; public double st; public bool done, rage, brood, erupted; public double shots, acc, spin, spinT, shotT;
    public double x, z, yaw, y, vy, sx, sz, tx, tz, cx, cz; public double? by, fanT;
    public Enemy head, core, gun, claw, body;
    public List<Enemy> segs, legs, heads; public int total;
    public List<V3> trail; public double hx, hz, hy, hyaw;        // 샌드웜
    public List<List<Enemy>> necks; public double rise;           // 히드라
    public bool air; public double[] slamAt;

    public Guardian(Game game, string kind) { this.game = game; this.kind = kind; throw new NotImplementedException(); }
    public override double dmgMul(Enemy e) => throw new NotImplementedException();
    public Enemy main => kind == "worm" ? head : kind == "spider" ? body : core;
    public List<Enemy> parts => throw new NotImplementedException();
    public override void onKill(Enemy e) => throw new NotImplementedException();
    void die() => throw new NotImplementedException();
    public void update(double dt) => throw new NotImplementedException();
    void updateSpider(double dt) => throw new NotImplementedException();
    void updateHydra(double dt) => throw new NotImplementedException();
    void hydraHead(Enemy h, double dt, bool rage) => throw new NotImplementedException();
    void updateWorm(double dt) => throw new NotImplementedException();
    void updateCrane(double dt) => throw new NotImplementedException();
}
