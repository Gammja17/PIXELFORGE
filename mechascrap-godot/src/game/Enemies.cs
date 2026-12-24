// 적: 떼거리 / 드론 / 전차 / 중장 메카 + 정예(특성 포함) + 최종 보스 + 폭발 연쇄. 수백 마리를 위해 InstancedMesh + 격자 탐색
//  game/enemies.js 이식
//  목록(list, mids, tracks ...)은 도는 중에 늘어날 수 있다. foreach 말고 번호로 돈다 (JS 의 for..of 는 뒤에 붙은 것도 돈다)
using static MechaScrap.Enemymodels;
using static MechaScrap.MathUtil;

namespace MechaScrap;

// 바닥 위에 있는 것 (rooms.clamp 가 x, z 를 고친다)
public abstract class Body { public double x, z; }

public delegate bool AiFn(Enemies en, Enemy e, AiCtx c);          // true = 이번 프레임 처리 끝 (죽었다)

public class EnemyType
{
    public string name;
    public double hp, speed, r, dmg, xp, mass, fly, boom;
    public int cap;                                               // 동시에 나오는 최대 수
    public bool swarm, bomb, shoots, calm, shield, mine, noTouch, part, inert, anchor;
    public string split;                                          // 죽으면 갈라지는 종류
    public AiFn ai;
    public Action<Game, Enemy> loot;
}
public class AffixDef { public string name; public V3 tint, aura; }
public class FinalBossDef { public string id, name, @short, mk2, breakText; public double scale, hp, speed; public Loadout build, build2; public string[] p1, p2; }

// ai(en, e, c) 가 고치는 이번 프레임 이동
public class AiCtx { public double dx, dz, d, mx, mz, sp, dt, depth; public Player p; public Game g; }

// 부위/중간 보스를 움직이는 쪽 (Guardian, MidBoss). e.guard
public abstract class EnemyCtl
{
    public Game game; public string kind, name; public double t; public bool dead;
    public abstract double dmgMul(Enemy e);
    public abstract void onKill(Enemy e);
}

// 적 하나: 일반 적, 정예, 최종 보스, 수호자 부위, 중간 보스 몸, 부서지는 소품이 모두 이 클래스 하나를 쓴다
public class Enemy : Body
{
    // ---- 공통 (Enemies.spawn) ----
    public string type; public EnemyType T;
    public double y, vx, vz, vy, stun, kx, kz, yaw, r, hp, maxHp, flash, spawnT, cd, st, speed, seed;
    public string state;
    public bool elite, gun, dead, under, inv, _killed, charging;
    public Obj<bool> affix; public List<string> affixes; public V3? tint;
    public double mass;                                           // 0 = 종류 기본값 (원본 `e.mass || T.mass`)
    public double shield, shieldMax;
    public double hitT, lastFlash, hitF;                          // 원본 `|| 0`, `|| -9` 자리: 0 = 아직 없음
    public double ice, iceLock;
    public double? doomT;                                         // 이 시간 뒤 저절로 죽는다 (수호자 부위 연쇄 폭발)
    public double[] blinkTo; public double blinkT; public double? bcd, gcd;   // 점멸, 탄막 특성
    public double shots, n, dir; public double? cx, cz;           // 공격 상태의 셈, 방향
    public int ramId = -1, bladeId = -1, _dashCut = -1;           // 이미 맞은 대시/베기 번호 (원본 undefined = -1)
    public double _saw, _tur;                                     // 톱날, 포탑에 마지막으로 맞은 시각
    public double wk, wv, wa; public double? gx, gz, gait; public double mv;   // 걸음 표현
    // ---- 역할 기체 (Troops.cs) ----
    public bool plate, exposed, fizzle, trip; public double rx, hops, lx, lz, stunT, oa, pulse, ampT, spin;
    public double? vis, scan; public Enemy ally;
    // ---- 부위 (Guardians.cs, Midbosses.cs) ----
    public bool ctrl; public EnemyCtl guard; public bool mid;
    public double a, fx, fz, lift; public double? step, aim; public string kind; public int i; public string mode; public double t, lunge;
    // ---- 최종 보스 (Enemies.spawnBoss) ----
    public bool boss; public Mech mech; public FinalBossDef V; public string legs; public int pattern; public MechAnim anim;
    public bool reborn, swapped, hot; public double acc, da, dl, ox, oz, age, a0, a1, tx, tz, sx, sz, al; public int drops; public bool p2;
    // ---- 부서지는 소품 (Hazards.cs addProp) ----
    public bool prop; public PropDef P; public Collider col; public double fuse = -1; public double? armT; public string src;
}

public class Grid(double cell = 2.5)
{
    public double cell = cell;
    readonly Dictionary<long, List<Enemy>> map = [];
    public void clear() => throw new NotImplementedException();
    public void insert(Enemy e) => throw new NotImplementedException();
    public void query(double x, double z, double r, Action<Enemy> fn) => throw new NotImplementedException();       // fn 안에서 insert 하지 않는다. 목록은 번호로 돈다
}

public class EnemyMeshes { public InstancedMesh body, glow; public List<Limb> limbs; public double[] bob; }
public class Pending { public string type; public double x, z, spread, t; public int n; public bool elite; }          // 예고 표식 → 스폰
public class Blast { public double x, z, r, dmg, t; public bool hurtsPlayer; public string src; }                       // 잠깐 뒤 터질 폭발
public class Track { public EnemyShot s; public double t; public Func<EnemyShot, double, double, bool> fn; }           // 움직임이 바뀌는 탄. fn(s, t, dt) true = 끝
public class Strike { public double x, z, r, life, dmg, t; public int n; }                                              // 바닥 표식 포격
public class Wreck { public Enemy B; public double t, next, y0; }                                                       // 쓰러지는 최종 보스

public delegate void HitFn(Enemy e, double dmg, double dirX, double dirZ, double knock, bool crit = false, bool quiet = false, bool noNum = false, double launch = 0, double stun = 0);
public delegate void BlastFn(double x, double z, double r, double dmg, bool hurtsPlayer = false, double delay = 0.06);
public delegate void SpawnBossFn(double x = 0, double z = 0);

public class Enemies
{
    public static readonly Obj<EnemyType> ENEMY_TYPES = new Obj<EnemyType>{
      // 떼거리: 작고 빠르고 약하다. 수백 마리 몰려온다
      ["mite"] = new EnemyType {
        name = "고철 벌레", hp = 7, speed = 4.4, r = 0.34, dmg = 4, xp = 1, mass = 0.6, fly = 0, cap = 360, boom = 0.3, swarm = true,
      },
      // 자폭 드론: 다가와서 번쩍이다 터진다. 폭발은 주변 적도 같이 날린다
      ["bomber"] = new EnemyType {
        name = "자폭 드론", hp = 12, speed = 5.2, r = 0.42, dmg = 14, xp = 1, mass = 0.9, fly = 0.7, cap = 70, boom = 0.9, bomb = true,
      },
      ["drone"] = new EnemyType {
        name = "정찰 드론", hp = 14, speed = 3.7, r = 0.45, dmg = 7, xp = 1, mass = 1, fly = 0.9, cap = 220, boom = 0.5,
      },
      ["tank"] = new EnemyType {
        name = "경전차", hp = 46, speed = 2.3, r = 0.75, dmg = 11, xp = 3, mass = 3, fly = 0, cap = 80, boom = 0.9, shoots = true,
      },
      // 회전 포대 드론: 거리를 두고 맴돌며 회전 고리탄을 뿌린다 (방 3부터)
      ["spinner"] = new EnemyType {
        name = "회전 포대 드론", hp = 55, speed = 2.9, r = 0.6, dmg = 9, xp = 4, mass = 2, fly = 1.0, cap = 12, boom = 0.9, shoots = true,
      },
      ["brute"] = new EnemyType {
        name = "중장 메카", hp = 190, speed = 1.9, r = 1.05, dmg = 18, xp = 10, mass = 8, fly = 0, cap = 30, boom = 1.5,
      },
    }.assign(Troops.TROOP_TYPES).assign(Guardian.GUARDIAN_PARTS).assign(MidBoss.MIDBOSS_TYPES).assign(Ops.OP_TYPES);

    // 정예 특성: 깊이 3 이후 정예에 붙는다 (깊은 방은 2개). 몸 색 + 발밑 회전 고리(aura) 색으로 구분
    public static readonly Obj<AffixDef> AFFIXES = new() {
      ["swift"] =    new() { name = "질풍", tint = [0.7, 1.35, 1.6], aura = [0.7, 1, 1] },       // 빠름
      ["armored"] =  new() { name = "중장갑", tint = [0.75, 0.85, 1.25], aura = [0.45, 0.55, 1] }, // 체력 ↑, 넉백 저항
      ["volatile"] = new() { name = "폭주", tint = [1.7, 0.55, 0.4], aura = [1, 0.35, 0.15] },    // 죽으면 폭발 + 고리탄
      ["gunner"] =   new() { name = "탄막", tint = [1.5, 0.6, 1.6], aura = [1, 0.3, 0.85] },     // 주기적으로 고리탄
      ["shielded"] = new() { name = "보호막", tint = [0.8, 1.2, 1.7], aura = [0.35, 0.8, 1] },    // 체력 50% 보호막 (안 맞으면 다시 찬다)
      ["regen"] =    new() { name = "재생", tint = [0.7, 1.5, 0.8], aura = [0.3, 1, 0.4] },      // 2초 안 맞으면 초당 5% 회복
      ["blink"] =    new() { name = "점멸", tint = [1.3, 0.8, 1.7], aura = [0.7, 0.4, 1] },      // 표식 뒤 플레이어 옆으로 순간이동
      ["brood"] =    new() { name = "번식", tint = [1.4, 1.3, 0.5], aura = [1, 0.85, 0.2] },     // 죽으면 벌레 떼가 쏟아진다
    };
    public static readonly HashSet<string> NO_BLINK = ["assassin", "mine", "splitling"];

    public static readonly HashSet<string> MK1_STATES = ["ring", "volley", "spiral", "summon", "sweep", "stomp", "stompAir", "stompFall", "drop"];
    public static readonly HashSet<string> MK2_STATES = ["halo", "rain", "charge", "galaxy", "cage"];
    public const double HOT = 70;                                 // 최종 보스가 과열되기 시작하는 시간 (초)
    public static readonly Obj<FinalBossDef> FINAL_BOSSES = new() {
      ["titan"] = new() {
        id = "titan", name = "타이탄 MK-I", @short = "타이탄", mk2 = "타이탄 MK-II", breakText = "타이탄 다리 붕괴… 코어가 살아 있다!", scale = 2.2, hp = 1, speed = 1,
        build = new() { legs = "walker", paint = "boss", weapons = [new() { id = "laser", slot = "armR" }, new() { id = "shotgun", slot = "armL" }, new() { id = "missile", slot = "shR" }, new() { id = "missile", slot = "shL" }], modules = new() { ["armor"] = 3, ["booster"] = 2, ["antenna"] = 1 } },
        build2 = new() { legs = "jet", frame = "heavy", paint = "boss", weapons = [new() { id = "laser", slot = "armR" }, new() { id = "laser", slot = "armL" }, new() { id = "missile", slot = "shR" }, new() { id = "missile", slot = "shL" }, new() { id = "missile", slot = "back" }], modules = new() { ["armor"] = 3, ["booster"] = 3, ["reactor"] = 2 } },
        p1 = ["ring", "volley", "spiral", "summon", "sweep", "stomp"], p2 = ["halo", "rain", "charge", "galaxy", "cage"],
      },
      ["bastion"] = new() {
        id = "bastion", name = "요새 바스티온", @short = "바스티온", mk2 = "바스티온 포탑 코어", breakText = "궤도 장갑 파괴… 포탑 코어가 분리된다!", scale = 2.4, hp = 1.1, speed = 0.62,
        build = new() { legs = "tankbase", frame = "fortress", head = "periscope", paint = "olive", weapons = [new() { id = "cannon", slot = "shR" }, new() { id = "cannon", slot = "shL" }, new() { id = "missile", slot = "back" }, new() { id = "shotgun", slot = "armR" }, new() { id = "shotgun", slot = "armL" }], modules = new() { ["armor"] = 3 } },
        build2 = new() { legs = "hover", frame = "fortress", head = "periscope", paint = "olive", weapons = [new() { id = "cannon", slot = "shR" }, new() { id = "cannon", slot = "shL" }, new() { id = "missile", slot = "back" }, new() { id = "laser", slot = "armR" }, new() { id = "laser", slot = "armL" }], modules = new() { ["armor"] = 3 } },
        p1 = ["rain", "ring", "summon", "volley", "stomp", "cage"], p2 = ["rain", "halo", "cage", "rain", "spiral"],
      },
      ["ren"] = new() {
        id = "ren", name = "그림자 렌", @short = "렌", mk2 = "렌 각성", breakText = "렌의 가면이 깨진다… 진짜 속도가 나온다!", scale = 2.0, hp = 0.85, speed = 1.55,
        build = new() { legs = "reverse", frame = "ninja", head = "samurai", paint = "stealth", weapons = [new() { id = "saber", slot = "armR" }, new() { id = "saber", slot = "armL" }, new() { id = "funnel", slot = "back" }], modules = new() { ["booster"] = 3 } },
        build2 = new() { legs = "jet", frame = "ninja", head = "samurai", paint = "stealth", weapons = [new() { id = "saber", slot = "armR" }, new() { id = "saber", slot = "armL" }, new() { id = "funnel", slot = "back" }, new() { id = "missile", slot = "shR" }], modules = new() { ["booster"] = 3 } },
        p1 = ["charge", "volley", "sweep", "charge", "galaxy", "summon"], p2 = ["charge", "halo", "charge", "galaxy", "cage", "sweep"],
      },
    };

    public Game game;
    public List<Enemy> list = [];
    public Grid grid = new();
    public Obj<EnemyMeshes> meshes = new();
    public Enemy boss;                                            // 최종 보스 (list 에는 없다)
    public List<MidBoss> mids = [];
    public Guardian guardian;                                     // rooms.enter 가 null 로 되돌린다
    public Hazards hazards;                                       // 공격 예고선, 레이저 (Midbosses.cs)
    public EnemyScale k = new();                                  // 난이도 배율 (rooms.scale(), 매 프레임 갱신)
    public double keep = 1, keepAcc;                              // 탄 솎기: 초반 수호자/중간 보스는 쏘는 탄 중 이 비율만 고르게 남긴다
    public List<Pending> pending = [];
    public List<Blast> blasts = [];
    public int bossCount;
    public Mesh warn;                                             // 보스 착지 경고 고리
    public InstancedMesh aura, bubble, marker, tele, teleLane, teleDisc;
    public List<Track> tracks = [];
    public List<Strike> strikes = [];
    public Wreck wreck;
    public Obj<int> kin = new();                                  // 이번 프레임 종류별 마리 수

    // 갈아끼우는 메서드
    public Action<Enemy> kill;                                    // archetypes, runhooks
    public HitFn hit;                                             // runhooks
    public BlastFn blast; public Action<double> updateBlasts;     // runhooks
    public Func<string, double, double, MidBoss> spawnMid;        // runhooks, tutorial
    public Action<string> spawnGuardian;                          // runhooks
    public SpawnBossFn spawnBoss;                                 // runhooks

    public Enemies(Game game)
    {
        this.game = game;
        kill = _kill; hit = _hit; blast = _blast; updateBlasts = _updateBlasts; spawnMid = _spawnMid; spawnGuardian = _spawnGuardian; spawnBoss = _spawnBoss;
        throw new NotImplementedException();
    }
    public int alive => list.Count + (boss != null ? 1 : 0);

    // ---- 스폰 ----
    public Enemy spawn(string type, double x, double z, bool elite = false, bool force = false, List<string> affix = null) => throw new NotImplementedException();   // 자리가 없으면 null

    // ---- 적 탄 (깊이/전력에 맞춰 피해 보정). 각도 a: atan2(dx, dz) ----
    public void shoot(double x, double z, double a, double sp, double dmg, string kind = "orb", double y = 1) => throw new NotImplementedException();
    public void ring(double x, double z, int n, double sp, double dmg, string kind = "orb", double off = 0, double y = 1) => throw new NotImplementedException();
    public void fan(double x, double z, double a, int n, double step, double sp, double dmg, string kind = "shell", double y = 1) => throw new NotImplementedException();
    public void track(double x, double z, double a, double sp, double dmg, string kind, double y, Func<EnemyShot, double, double, bool> fn) => throw new NotImplementedException();
    public void lay(double x, double z, double a, double wait, double sp, double dmg, string kind = "shell", double y = 1) => throw new NotImplementedException();
    public void curve(double x, double z, double a, double sp, double dmg, double w, double dur, string kind = "orb", double y = 1) => throw new NotImplementedException();
    public void burst(double x, double z, double a, double sp, double dmg, double go, double pop, int n, double sp2, string kind = "orb", double y = 1, bool aim = false, double step = 0.22) => throw new NotImplementedException();
    public void converge(double cx, double cz, double r, int n, double sp, double dmg, double gap = 2, double? off = null, string kind = "orb") => throw new NotImplementedException();   // off: null = Math.random() * TAU (부를 때마다)
    public void strike(double x, double z, double r, double life, double dmg, int n = 0) => throw new NotImplementedException();
    void updateStrikes(double dt) => throw new NotImplementedException();
    void updateTracks(double dt) => throw new NotImplementedException();

    MidBoss _spawnMid(string kind, double x, double z) => throw new NotImplementedException();
    public void pack(string type, double x, double z, int n, double spread = 1.6, double delay = 0) => throw new NotImplementedException();
    public void queue(string type, double x, double z, bool elite = false, double delay = 0) => throw new NotImplementedException();
    void updatePending(double dt) => throw new NotImplementedException();
    void _spawnGuardian(string kind) => throw new NotImplementedException();

    // ---- 최종 보스 ----
    void _spawnBoss(double x = 0, double z = 0) => throw new NotImplementedException();
    void rebirth(Enemy B) => throw new NotImplementedException();
    void updateReborn(Enemy B, double dt) => throw new NotImplementedException();
    void startWreck(Enemy B) => throw new NotImplementedException();
    void updateWreck(double dt) => throw new NotImplementedException();
    void updateMk2(Enemy B, double dt, double d, double toP) => throw new NotImplementedException();
    void updateBoss(double dt) => throw new NotImplementedException();

    // ---- 피해와 죽음 ----
    void _hit(Enemy e, double dmg, double dirX, double dirZ, double knock, bool crit = false, bool quiet = false, bool noNum = false, double launch = 0, double stun = 0) => throw new NotImplementedException();
    public void freeze(Enemy e, double t) => throw new NotImplementedException();
    void _kill(Enemy e) => throw new NotImplementedException();
    void affixTick(Enemy e, double dt, double d) => throw new NotImplementedException();
    void spill(string type, double x, double z, int n, double power) => throw new NotImplementedException();
    void _blast(double x, double z, double r, double dmg, bool hurtsPlayer = false, double delay = 0.06) => throw new NotImplementedException();
    void _updateBlasts(double dt) => throw new NotImplementedException();
    public void detonateAll() => throw new NotImplementedException();

    // ---- 찾기 ----
    public Enemy nearest(double x, double z, double maxR = 1e9, Enemy skip = null) => throw new NotImplementedException();
    public void each(double x, double z, double r, Action<Enemy> fn) => throw new NotImplementedException();       // 보스와 소품도 포함

    public void update(double dt) => throw new NotImplementedException();
    void poseLimbs(EnemyMeshes M, int i, in M4 mat, Enemy e, double time, double scale, V3 tint, double em) => throw new NotImplementedException();
    public void render(double time) => throw new NotImplementedException();
    public void clear() => throw new NotImplementedException();
}
