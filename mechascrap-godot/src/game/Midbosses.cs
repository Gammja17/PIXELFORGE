// 중간 보스 6종 + 공격 예고선/레이저(Hazards). 몸은 enemies.list 에 들어가고 (e.ctrl, e.guard = 이 객체) 여기서 움직인다
//  game/midbosses.js 이식
using static MechaScrap.MathUtil;

namespace MechaScrap;

// 바닥/공중 예고선과 레이저 풀. 매 프레임 그릴 것만 부르고 flush() 로 나머지를 숨긴다
public class Hazards
{
    public List<Mesh> lines = [], rings = []; int nl, nr;
    public Hazards(Scene scene) { throw new NotImplementedException(); }
    public void line(double x, double z, double yaw, double len, double w, V3 color, double opacity = 0.6, double y = 0.06, double h = 0.04) => throw new NotImplementedException();
    public void ring(double x, double z, double r, V3 color, double opacity = 0.6) => throw new NotImplementedException();
    public void laser(double x, double z, double yaw, double len, double w, bool live, double t) => throw new NotImplementedException();
    public void flush() => throw new NotImplementedException();
    // 점 (px,pz) 가 레이저 선분에 닿았는가
    public static bool laserHits(double px, double pz, double x, double z, double yaw, double len, double w) => throw new NotImplementedException();
}

public class MidMark { public double x, z, r, t, life; }                                    // 박격 포대의 착탄 표식

public class MidBoss : EnemyCtl
{
    static double R() => Math.random();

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

    public MidBoss(Game game, string kind, double x, double z) { this.game = game; this.kind = kind; throw new NotImplementedException(); }
    public bool phase2 => e.hp < e.maxHp * 0.5;
    public override double dmgMul(Enemy e) => state == "drop" ? 0 : 1;
    public override void onKill(Enemy e) => throw new NotImplementedException();
    void charge(bool on) => throw new NotImplementedException();
    void next(string[] states) => throw new NotImplementedException();
    public void update(double dt) => throw new NotImplementedException();                                                    // this[this.kind](...) 는 switch 로
    void place() => throw new NotImplementedException();
    void toWalk() => throw new NotImplementedException();
    void warden(double dt, double toP, bool P2) => throw new NotImplementedException();
    void lancer(double dt, double toP, bool P2, double d) => throw new NotImplementedException();
    void hive(double dt, double toP, bool P2) => throw new NotImplementedException();
    void mortar(double dt, double toP, bool P2) => throw new NotImplementedException();
    void prism(double dt, double toP, bool P2) => throw new NotImplementedException();
    void reaper(double dt, double toP, bool P2, double d) => throw new NotImplementedException();
}
