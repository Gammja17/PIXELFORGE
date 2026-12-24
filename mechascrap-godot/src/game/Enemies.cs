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
    internal EnemyMeshes M;                                       // Enemies.meshes[type] (render 가 처음 그릴 때 채운다)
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

// 공간 격자: 근처 적만 빠르게 찾기
public class Grid(double cell = 2.5)
{
    public double cell = cell;
    readonly Dictionary<long, List<Enemy>> map = [];
    readonly Stack<List<Enemy>> pool = new();                     // 매 프레임 새로 만들지 않고 돌려 쓴다
    static long key(int ix, int iz) => (ix + 512L) * 4096 + (iz + 512L);
    public void clear() { foreach (var a in map.Values) { a.Clear(); pool.Push(a); } map.Clear(); }
    public void insert(Enemy e)
    {
        long k = key(Math.floori(e.x / cell), Math.floori(e.z / cell));
        if (!map.TryGetValue(k, out var a)) map[k] = a = pool.Count > 0 ? pool.Pop() : [];
        a.Add(e);
    }
    // 한 칸의 목록 (없으면 null)
    public List<Enemy> at(int ix, int iz) => map.TryGetValue(key(ix, iz), out var a) ? a : null;
    public void query(double x, double z, double r, Action<Enemy> fn)       // fn 안에서 insert 하지 않는다. 목록은 번호로 돈다
    {
        double c = cell; int x0 = Math.floori((x - r) / c), x1 = Math.floori((x + r) / c), z0 = Math.floori((z - r) / c), z1 = Math.floori((z + r) / c);
        for (int i = x0; i <= x1; i++) for (int j = z0; j <= z1; j++)
        {
            var a = at(i, j);
            if (a != null) for (int n = 0; n < a.Count; n++) fn(a[n]);
        }
    }
}

public enum LimbKind : byte { none, leg, crawl, flapleg, roll, rotor, drill, flap, arm, gun }
public class EnemyMeshes
{
    public InstancedMesh body, glow; public List<Limb> limbs; public double[] bob;
    // render 가 쓰는 것: 종류 이름과 도감 색, limbs 의 kind 를 미리 읽어 둔 것, 이번 프레임에 그린 수 / 정예 아닌 마리 수
    public string id; public V3? btint; public LimbKind[] kinds; public int n, kin;
    public static LimbKind kindOf(string k) => k switch { "leg" => LimbKind.leg, "crawl" => LimbKind.crawl, "flapleg" => LimbKind.flapleg, "roll" => LimbKind.roll, "rotor" => LimbKind.rotor, "drill" => LimbKind.drill, "flap" => LimbKind.flap, "arm" => LimbKind.arm, "gun" => LimbKind.gun, _ => LimbKind.none };
}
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

    readonly EnemyScale k0;                                       // 처음 k. 아직 이것이면 rooms.scale() 을 바로 읽는다 (원본의 `!k.ok`)
    readonly AiCtx ctx = new();                                   // 적마다 새로 만들지 않고 돌려 쓴다
    readonly List<EnemyMeshes> all = [];                          // meshes 의 값들 (넣은 순서)
    const double TAU = Math.PI * 2;
    static readonly V3[] CRIT_RAMP = [[1, 1, 0.8], [1, 0.85, 0.3], [1, 0.55, 0.15]], ICE_RAMP = [[1, 1, 1], [0.75, 0.93, 1], [0.45, 0.7, 1]];
    sealed class Spot : Body { }

    public Enemies(Game game)
    {
        this.game = game;
        kill = _kill; hit = _hit; blast = _blast; updateBlasts = _updateBlasts; spawnMid = _spawnMid; spawnGuardian = _spawnGuardian; spawnBoss = _spawnBoss;
        k0 = k;
        foreach (var (id, T) in ENEMY_TYPES)
        {
            var q0 = ENEMY_MODELS[id]();
            var M = new EnemyMeshes
            {
                id = id, btint = Bestiary.BESTIARY[id]?.tint,
                body = game.scene.add(new InstancedMesh(q0.g, new Material { gloss = 0.4 }, T.cap)),
                glow = game.scene.add(new InstancedMesh(q0.glow, new Material { emissive = 1, castShadow = false }, T.cap)),
                limbs = q0.limbs.map((q) => { var c = q.copy(); c.mesh = game.scene.add(new InstancedMesh(q.geo, new Material { gloss = 0.4 }, T.cap * q.at.Count)); return c; }), bob = q0.bob,
            };
            M.kinds = [.. M.limbs.map((q) => EnemyMeshes.kindOf(q.kind))];
            meshes[id] = M; all.Add(M);
        }
        hazards = new Hazards(game.scene);
        static V3 p(double a, double r) => [Math.cos(a) * r, 0, Math.sin(a) * r];
        V3 W1 = [1, 1, 1], UP = [0, 1, 0];
        // 보스 착지 경고 고리
        var ring = new Geometry();
        for (int i = 0; i < 24; i++)
        {
            double a0 = (i / 24.0) * Math.PI * 2, a1 = ((i + 1) / 24.0) * Math.PI * 2;
            ring.quad(p(a0, 0.88), p(a1, 0.88), p(a1, 1), p(a0, 1), W1, null, UP);
        }
        warn = game.scene.add(new Mesh(ring, new Material { color = [1, 0.2, 0.25], emissive = 1, outline = false, castShadow = false, opacity = 0.6 }));
        warn.visible = false;
        // 정예 특성 표시: 발밑에서 도는 점선 고리 (특성마다 하나) + 보호막 거품
        var dash = new Geometry();
        for (int i = 0; i < 16; i += 2)
        {
            double a0 = (i / 16.0) * TAU, a1 = ((i + 1.3) / 16) * TAU;
            dash.quad(p(a0, 0.84), p(a1, 0.84), p(a1, 1), p(a0, 1), W1, null, UP);
        }
        aura = game.scene.add(new InstancedMesh(dash, new Material { emissive = 1, outline = false, castShadow = false }, 96));
        bubble = game.scene.add(new InstancedMesh(Geometry.icosphere(1, 1, W1), new Material { emissive = 1, outline = false, castShadow = false, opacity = 0.3 }, 48));
        // 가독성: 모든 적 발밑에 붉은 고리 + 공격 예고(돌진 경로, 조준선, 폭발 범위)
        var ringG = new Geometry();
        for (int i = 0; i < 20; i++) { double a0 = (i / 20.0) * TAU, a1 = ((i + 1) / 20.0) * TAU; ringG.quad(p(a0, 0.8), p(a1, 0.8), p(a1, 1), p(a0, 1), W1, null, UP); }
        marker = game.scene.add(new InstancedMesh(ringG, new Material { emissive = 1, outline = false, castShadow = false }, 480));
        var lane = new Geometry();
        lane.quad([-0.5, 0, 0], [0.5, 0, 0], [0.5, 0, 1], [-0.5, 0, 1], W1, null, UP);
        tele = game.scene.add(new InstancedMesh(lane, new Material { emissive = 1, outline = false, castShadow = false }, 96));
        // 돌진 경로: 꽉 찬 붉은 판 대신 양옆 난간 + 앞을 가리키는 화살 3개 (피 웅덩이처럼 보이지 않게)
        var laneR = new Geometry();
        void rq(double ax, double az, double bx, double bz, double w) { double dx = bx - ax, dz = bz - az, l = Math.hypot(dx, dz), nx = (-dz / l) * w, nz = (dx / l) * w; laneR.quad([ax - nx, 0, az - nz], [ax + nx, 0, az + nz], [bx + nx, 0, bz + nz], [bx - nx, 0, bz - nz], W1, null, UP); }
        rq(-1 * 0.46, 0, -1 * 0.46, 1, 0.04); rq(1 * 0.46, 0, 1 * 0.46, 1, 0.04);
        for (int i = 0; i < 3; i++) { double z = 0.3 + i * 0.25; rq(-0.32, z - 0.1, 0, z, 0.03); rq(0.32, z - 0.1, 0, z, 0.03); }
        teleLane = game.scene.add(new InstancedMesh(laneR, new Material { emissive = 1, outline = false, castShadow = false }, 64));
        // 폭발 범위: 두 겹 고리
        var disc = new Geometry();
        for (int i = 0; i < 24; i++) { double a0 = (i / 24.0) * TAU, a1 = ((i + 1) / 24.0) * TAU; disc.quad(p(a0, 0.88), p(a1, 0.88), p(a1, 1), p(a0, 1), W1, null, UP); if (i % 2 != 0) disc.quad(p(a0, 0.5), p(a1, 0.5), p(a1, 0.56), p(a0, 0.56), W1, null, UP); }
        teleDisc = game.scene.add(new InstancedMesh(disc, new Material { emissive = 1, outline = false, castShadow = false }, 64));
    }
    public int alive => list.Count + (boss != null ? 1 : 0);

    // ---- 스폰 ----
    // 원본의 `.sort(() => Math.random() - 0.5)`: 섞인 결과와 난수를 뽑는 횟수가 정렬 방법에 달려 있어서 V8 의 짧은 배열 정렬(이어진 구간 + 이진 삽입)을 그대로 옮긴다
    static void randomSort(List<string> a)
    {
        int n = a.Count; if (n < 2) return;
        int run = 2; bool desc = Math.random() - 0.5 < 0;
        for (int i = 2; i < n; i++) { bool neg = Math.random() - 0.5 < 0; if (neg != desc) break; run++; }
        if (desc) a.Reverse(0, run);
        for (int s = run; s < n; s++)
        {
            int l = 0, r = s; var q = a[s];
            while (l < r) { int m = l + ((r - l) >> 1); if (Math.random() - 0.5 < 0) r = m; else l = m + 1; }
            a.RemoveAt(s); a.Insert(l, q);
        }
    }
    public Enemy spawn(string type, double x, double z, bool elite = false, bool force = false, List<string> affix = null)   // 자리가 없으면 null
    {
        var T = ENEMY_TYPES[type];
        int count = 0; foreach (var o in list) if (o.type == type) count++;
        if (!force && (count >= T.cap || list.Count >= 440)) return null;
        int depth = Math.max(0, game.rooms.depth); double t = depth * 50; var K = k; double hpMul = (T.swarm ? K.swarmHp : K.hp) * (elite ? 6 : 1);
        var e = new Enemy
        {
            type = type, T = T, x = x, z = z, y = T.fly, vx = 0, vz = 0, vy = 0, stun = 0, kx = 0, kz = 0, yaw = 0, r = T.r * (elite ? 1.3 : 1),
            hp = T.hp * hpMul, maxHp = T.hp * hpMul, flash = 0, spawnT = 0, cd = 1 + Math.random() * 2.5, state = "walk", st = 0,
            speed = T.speed * (0.9 + Math.random() * 0.2) * (1 + Math.min(0.35, t / 600)), elite = elite, seed = Math.random() * 10,
        };
        // 깊은 방: 정찰 드론 일부가 총을 든다
        if (type == "drone" && depth >= 4 && Math.random() < 0.08 + (depth - 4) * 0.03) { int guns = 0; foreach (var o in list) if (o.gun) guns++; if (guns < 14) e.gun = true; } // 깊이 4 부터 (Rooms.cs FIRST.gunDrone)
        if (elite && (depth >= 3 || affix != null) && !T.part)
        {
            var keys = affix;
            if (keys == null) { keys = AFFIXES.keys.filter((k) => !(k == "blink" && NO_BLINK.Contains(type))); randomSort(keys); keys = keys.slice(0, depth >= 6 ? 2 : 1); }
            e.affix = new(); foreach (var k in keys) e.affix[k] = true;
            e.affixes = keys;
            e.tint = AFFIXES[keys[0]].tint;
            if (e.affix["swift"]) e.speed *= 1.6;
            if (e.affix["armored"]) { e.maxHp *= 1.7; e.hp = e.maxHp; e.mass = T.mass * 4; }
            if (e.affix["shielded"]) e.shield = e.shieldMax = e.maxHp * 0.5;
            game.ui.toast($"정예: {keys.map((k) => AFFIXES[k].name).join(", ")}", "elite");
        }
        else if (elite) game.ui.toast("정예 출현", "elite");
        list.Add(e);
        // 처음 만난 적: 오른쪽에 소개 카드 (컨셉, 공략, 노획 부품)
        var g = game;
        if (Bestiary.BESTIARY[type] != null && !T.swarm && g.seen != null && !g.seen.Contains(type) && g.state == "play") { g.seen.Add(type); g.ui.enemyIntro(type); }
        return e;
    }

    // ---- 적 탄 (깊이/전력에 맞춰 피해 보정). 각도 a: atan2(dx, dz) ----
    public void shoot(double x, double z, double a, double sp, double dmg, string kind = "orb", double y = 1) { if (keep < 1 && (keepAcc += keep) < 1) return; if (keep < 1) keepAcc -= 1; game.shots.enemyShot(x, y, z, Math.sin(a) * sp, Math.cos(a) * sp, dmg * k.dmg, kind); }
    public void ring(double x, double z, int n, double sp, double dmg, string kind = "orb", double off = 0, double y = 1) { for (int i = 0; i < n; i++) shoot(x, z, off + ((double)i / n) * TAU, sp, dmg, kind, y); }
    public void fan(double x, double z, double a, int n, double step, double sp, double dmg, string kind = "shell", double y = 1) { for (int i = 0; i < n; i++) shoot(x, z, a + (i - (n - 1) / 2.0) * step, sp, dmg, kind, y); }

    // ---- 움직임이 바뀌는 탄: fn(s, t, dt) 가 true 를 돌려주면 추적 끝 ----
    //  탄이 플레이어에 맞아 사라졌으면 (목록에 없음) 더 건드리지 않는다
    public void track(double x, double z, double a, double sp, double dmg, string kind, double y, Func<EnemyShot, double, double, bool> fn)
    {
        var L = game.shots.enemyList; int n = L.Count;
        shoot(x, z, a, sp, dmg, kind, y);
        if (L.Count > n && tracks.Count < 260) tracks.Add(new Track { s = L[^1], t = 0, fn = fn });
    }
    // 깔리는 탄: 제자리에 멈춰 있다가 wait 초 뒤 a 방향으로 출발
    public void lay(double x, double z, double a, double wait, double sp, double dmg, string kind = "shell", double y = 1)
        => track(x, z, 0, 0, dmg, kind, y, (s, t, _) => { if (t < wait) return false; s.vx = Math.sin(a) * sp; s.vz = Math.cos(a) * sp; return true; });
    // 휘는 탄: dur 초 동안 초당 w 라디안씩 진행 방향이 돈다
    public void curve(double x, double z, double a, double sp, double dmg, double w, double dur, string kind = "orb", double y = 1)
        => track(x, z, a, sp, dmg, kind, y, (s, t, dt) => { double c = Math.cos(w * dt), si = Math.sin(w * dt); (s.vx, s.vz) = (s.vx * c + s.vz * si, -s.vx * si + s.vz * c); return t > dur; });
    // 멈췄다 터지는 탄: go 초 날아가 멈춤 → pop 초에 n 갈래 고리로 터진다 (aim 이면 플레이어 쪽 부채꼴)
    public void burst(double x, double z, double a, double sp, double dmg, double go, double pop, int n, double sp2, string kind = "orb", double y = 1, bool aim = false, double step = 0.22)
        => track(x, z, a, sp, dmg, kind, y, (s, t, _) =>
        {
            if (t > go && !s.stop) { s.stop = true; s.vx = s.vz = 0; s.life = Math.max(s.life, pop - t + 0.2); }
            if (t < pop) return false;
            if (!game.shots.enemyList.Contains(s)) return true;
            s.life = 0;
            var p = game.player;
            if (aim) fan(s.x, s.z, Math.atan2(p.x - s.x, p.z - s.z), n, step, sp2, dmg, "shell", s.y);
            else ring(s.x, s.z, n, sp2, dmg, "orb", Math.random(), s.y);
            game.fx.hitSpark([s.x, s.y, s.z], [1, 0.5, 0.9], 3);
            return true;
        });
    // 조여 오는 고리: (cx,cz) 둘레 반지름 r 에서 안쪽으로. gap 개 칸을 비워 빠져나갈 틈을 준다
    public void converge(double cx, double cz, double r, int n, double sp, double dmg, double gap = 2, double? off = null, string kind = "orb")   // off: null = Math.random() * TAU (부를 때마다)
    {
        double of = off ?? Math.random() * TAU;
        int skip = (int)(Math.random() * n);
        for (int i = 0; i < n; i++)
        {
            if (((i - skip + n) % n) < gap) continue;
            double a = of + ((double)i / n) * TAU;
            shoot(cx + Math.sin(a) * r, cz + Math.cos(a) * r, a + Math.PI, sp, dmg, kind, 0.9);
        }
    }
    // 바닥 표식 포격: 표식이 차오르면 착탄 (반지름 r) + n 갈래 고리
    public void strike(double x, double z, double r, double life, double dmg, int n = 0) { if (strikes.Count < 40) strikes.Add(new Strike { x = x, z = z, r = r, life = life, dmg = dmg, n = n, t = 0 }); }
    void updateStrikes(double dt)
    {
        var g = game; var p = g.player; var fx = g.fx; var H = hazards;
        for (int i = strikes.Count - 1; i >= 0; i--)
        {
            var m = strikes[i];
            m.t += dt;
            double k = Math.min(1, m.t / m.life);
            H.ring(m.x, m.z, m.r * (0.3 + 0.7 * k), [1, 0.45, 0.2], 0.4 + 0.4 * Math.sin(m.t * (k > 0.7 ? 50 : 18)));
            H.ring(m.x, m.z, m.r, [1, 0.25, 0.2], 0.25);
            if (k < 1) continue;
            strikes.RemoveAt(i);
            fx.explosion(m.x, 0.4, m.z, m.r * 0.8, color: [1, 0.55, 0.3]); g.sfx.play("boom", vol: 0.7); fx.addTrauma(0.12);
            if (Math.hypot(p.x - m.x, p.z - m.z) < m.r + p.r * 0.5) p.hurt(m.dmg * this.k.dmg, p.x - m.x, p.z - m.z);
            if (m.n != 0) ring(m.x, m.z, m.n, 3.6, 9, "orb", Math.random(), 0.8);
        }
    }
    void updateTracks(double dt)
    {
        for (int i = tracks.Count - 1; i >= 0; i--)
        {
            var q = tracks[i];
            q.t += dt;
            if (q.s.life <= 0 || q.fn(q.s, q.t, dt)) tracks.RemoveAt(i);
        }
    }

    MidBoss _spawnMid(string kind, double x, double z) { var m = new MidBoss(game, kind, x, z); mids.Add(m); return m; }

    // 무리 스폰: 한 지점에 고리 하나로 예고하고 n 마리를 흩뿌린다
    public void pack(string type, double x, double z, int n, double spread = 1.6, double delay = 0) => pending.Add(new Pending { type = type, x = x, z = z, n = n, spread = spread, t = -delay });

    // 예고 후 등장: 바닥에 붉은 표식 + 빛 기둥 → delay 뒤에 실제 스폰
    public void queue(string type, double x, double z, bool elite = false, double delay = 0) => pending.Add(new Pending { type = type, x = x, z = z, elite = elite, t = -delay });
    void updatePending(double dt)
    {
        var fx = game.fx;
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            var q = pending[i];
            q.t += dt;
            if (q.t < 0) continue;
            if (Math.random() < (pending.Count > 12 ? 0.15 : 0.5)) fx.trail.emit(new() { position = [q.x + (Math.random() - 0.5) * 0.8, 0.1, q.z + (Math.random() - 0.5) * 0.8], velocity = [0, 3 + Math.random() * 3, 0], life = 0.3, size = 2, sizeEnd = 1, color = [1, 0.4, 0.5], colorEnd = [0.6, 0.2, 0.8], emissive = 1, gravity = 0 });
            if (q.t >= 0.7)
            {
                pending.RemoveAt(i);
                if (q.n != 0) for (int k = 0; k < q.n; k++) { double a = Math.random() * 6.28, r = Math.sqrt(Math.random()) * q.spread; var e = spawn(q.type, q.x + Math.cos(a) * r, q.z + Math.sin(a) * r); if (e != null) e.spawnT = Math.random() * 0.2; }
                else spawn(q.type, q.x, q.z, elite: q.elite);
                fx.ring(q.x, 0.12, q.z, 1.6, [1, 0.35, 0.6], 0.25);
                fx.light([q.x, 1, q.z], [1, 0.35, 0.6], 3, 0.6, 0.2);
            }
        }
    }

    void _spawnGuardian(string kind) { guardian = new Guardian(game, kind); }

    // ---- 보스: 거대한 적 메카 (플레이어와 같은 부품 시스템으로 조립) ----
    void _spawnBoss(double x = 0, double z = 0)
    {
        var g = game;
        bossCount++;
        var V = FINAL_BOSSES[g.rooms.bossKind] ?? FINAL_BOSSES["titan"];
        var mech = Parts.buildMech(V.build);
        double S = V.scale;
        mech.root.scale = [S, S, S];
        g.scene.add(mech.root);
        double hp = 17500 * V.hp * (1 + g.power * 0.06) * Math.pow(k.pw, 0.6);
        // spawnT 는 원본에 없는 값(undefined): 크기 비교가 모두 거짓이어야 자동 무기가 노린다 → NaN
        boss = new Enemy { spawnT = double.NaN, mech = mech, V = V, legs = V.build.legs, x = x, z = z, y = 22, vy = 0, r = 2.0, hp = hp, maxHp = hp, flash = 0, yaw = 0, aim = 0, state = "drop", st = 0, pattern = 0, anim = new MechAnim(), boss = true, mass = 40, kx = 0, kz = 0, T = new EnemyType { dmg = 22, xp = 0 } };
        warn.visible = true;
        warn.position = [x, 0.05, z];
        warn.scale = [3.2, 1, 3.2];
        g.sfx.play("alarm");
        g.ui.bossBar(1, V.name);
        g.ui.enemyIntro(V.id, true);
    }

    // 최종 보스가 처음 쓰러지면: 다리가 터져 나가고 비행 코어 MK-II 로 재기동 (체력 55% 로 다시)
    void rebirth(Enemy B)
    {
        var g = game; var fx = g.fx;
        B.reborn = true; B.inv = true; B.hp = 1; B.state = "reborn"; B.st = 0; B.kx = B.kz = 0; B.vy = 0; B.y = 0;
        warn.visible = false;
        g.shots.enemyList.Clear(); tracks = []; strikes = [];
        g.ui.banner(B.V.breakText, true, "i_break"); g.sfx.play("alarm");
        g.hitStop(0.15); g.slowMo(1.0); fx.addTrauma(0.9);
        fx.explosion(B.x, 1.5, B.z, 2.6, color: [1, 0.55, 0.3]); g.sfx.play("bigboom");
    }
    void updateReborn(Enemy B, double dt)
    {
        var g = game; var fx = g.fx;
        B.flash = Math.sin(B.st * 25) > 0 ? 0.05 : 0;
        if (Math.random() < 0.25) { fx.explosion(B.x + (Math.random() - 0.5) * 4, Math.random() * 2, B.z + (Math.random() - 0.5) * 4, 0.9, color: [1, 0.6, 0.3]); g.sfx.play("boom", vol: 0.5); }
        if (B.st > 1.2 && !B.swapped)
        {
            // 다리 대신 추진기를 단 상체로 갈아 끼운다
            B.swapped = true;
            g.scene.remove(B.mech.root);
            B.mech = Parts.buildMech(B.V.build2);
            double s2 = B.V.scale * 1.09; B.mech.root.scale = [s2, s2, s2]; B.legs = B.V.build2.legs;
            g.scene.add(B.mech.root);
            fx.explosion(B.x, 2, B.z, 3, color: [1, 0.5, 0.3]); fx.ring(B.x, 0.2, B.z, 9, [1, 0.4, 0.3], 0.6); fx.addTrauma(0.8); g.sfx.play("bigboom");
            ring(B.x, B.z, 24, 4, 12, "orb", 0, 1.4);
        }
        if (B.swapped) B.y += (1.4 - B.y) * Math.min(1, dt * 3);
        if (B.st > 2.6)
        {
            B.inv = false; B.maxHp *= 0.55; B.hp = B.maxHp; B.state = "walk"; B.st = 0; B.pattern = 0; B.flash = 0;
            g.ui.bossBar(1, B.V.mk2); g.ui.banner($"{B.V.mk2} 기동!", true, "boss"); g.sfx.play("overdrive");
        }
    }

    // ---- 최종 보스 격파: 탄막이 꺼지고 → 무릎 꿇고 곳곳이 터지다가 → 크게 폭발한다 ----
    void startWreck(Enemy B)
    {
        var g = game; var fx = g.fx; var L = g.shots.enemyList;
        // 남은 탄은 그 자리에서 흩어진다
        for (int i = 0; i < L.Count; i++) if (i < 150) { var s = L[i]; fx.shrapnel([s.x, s.y, s.z], 2, [[1, 1, 1], [1, 0.8, 0.4], [1, 0.4, 0.25]], speed: [1, 4], up: [1, 3], life: [0.2, 0.45]); }
        L.Clear(); tracks = []; strikes = []; blasts = []; hazards.flush();
        wreck = new Wreck { B = B, t = 0, next = 0, y0 = B.y };
        fx.explosion(B.x, 1.8 + B.y, B.z, 1.8, color: [1, 0.55, 0.3]);
        g.sfx.play("bigboom"); fx.addTrauma(0.7); g.hitStop(0.18);
    }
    void updateWreck(double dt)
    {
        var W = wreck; var g = game; var fx = g.fx;
        if (W == null) return;
        var B = W.B; var m = B.mech; double END = 1.0, k = Math.min(1, W.t / END), S = B.V.scale;
        W.t += dt; W.next -= dt;
        // 떠 있던 기체는 떨어지고, 다리가 풀리며 앞으로 기운다. 끝으로 갈수록 떨림과 번쩍임이 빨라진다
        B.y = W.y0 * Math.max(0, 1 - Math.pow(W.t / 0.35, 2));
        double q = 1 - Math.pow(1 - k, 3), sh = 0.05 + k * 0.1;
        Parts.animateMech(m, B.anim, new MechPose { move = 0, dt = dt, t = g.time, legs = string.IsNullOrEmpty(B.legs) ? "walker" : B.legs, aimRel = 0, crouch = 1.6 * q });
        m.root.position = [B.x + (Math.random() - 0.5) * sh, B.y, B.z + (Math.random() - 0.5) * sh];
        m.root.rotation = [0, B.yaw, 0.1 * q];
        m.upper.rotation.x = 0.42 * q; m.head.rotation.x = 0.35 * q;
        bool f = Math.sin(W.t * W.t * 60) > 0.2;
        foreach (var mesh in m.meshes) { mesh.material.emissive = f ? 0.35 + k * 0.5 : 0; mesh.material.color = f ? new V3(2, 1.5 + k * 0.5, 1.2 + k * 0.8) : new V3(0.7, 0.66, 0.66); }
        if (W.next <= 0)
        {
            W.next = 0.13 - k * 0.07;
            V3 P = [B.x + (Math.random() - 0.5) * 1.5 * S, B.y + (0.5 + Math.random() * 1.5) * S, B.z + (Math.random() - 0.5) * 1.5 * S];
            fx.fireball(P, 0.8); fx.streaks(P, 5, [1, 0.7, 0.3], speed: [8, 15], life: 0.25); fx.chunk(P.x, P.y, P.z, m.paint.main, 7);
            fx.light(P, [1, 0.6, 0.3], 4, 0.8, 0.12); fx.addTrauma(0.08); g.sfx.play("boom", vol: 0.8);
        }
        if (W.t < END) return;
        // 대폭발: 섬광 → 겹겹이 퍼지는 불덩이와 충격파 → 장갑 조각과 연기
        wreck = null;
        g.scene.remove(m.root);
        V3 C = [B.x, 1.1 * S, B.z], A = m.paint.acc;              // 원본의 `|| [1, 0.6, 0.3]`: 모든 도색에 acc 가 있다
        fx.explosion(B.x, 1, B.z, 3.4, color: [1, 0.6, 0.25], debris: m.paint.main);
        fx.starPx(C, 8, [1, 0.85, 0.45], 5, 0.35, 0.2); fx.starPx(C, 8, [1, 1, 0.9], 3, 0.25, 0.6);
        fx.shrapnel(C, 90, [[1, 1, 0.85], [1, 0.8, 0.35], [1, 0.45, 0.15], [0.5, 0.2, 0.15]], speed: [8, 24], size: [1, 3], up: [3, 13], life: [0.45, 1]);
        fx.streaks(C, 26, [1, 0.75, 0.35], speed: [14, 28], life: 0.4, up: 0.5);
        V3[] cols = [m.paint.main, m.paint.sub, m.paint.trim, A];
        for (int i = 0; i < cols.Length; i++) for (int j = 0; j < 7; j++) { fx.chunk(B.x, 0.7 * S, B.z, cols[i], 13); var d = fx.debris[^1]; d.s *= 1.5 + (i + j) % 3 * 0.7; d.v.y += 3; }
        for (int n = 0; n < 9; n++) { int i = n; fx.after(0.05 + i * 0.045, () => { double a = i * 2.4, r = 1 + i * 0.28; fx.fireball([B.x + Math.sin(a) * r, 0.8 + (i % 3) * 0.9, B.z + Math.cos(a) * r], 1.5 - i * 0.07); }); }
        for (int n = 0; n < 3; n++) { int i = n; fx.after(i * 0.11, () => { fx.ring(B.x, 0.12 + i * 0.04, B.z, 6 + i * 3.5, i == 1 ? A : new V3(1, 0.8, 0.45), 0.5); fx.shock(B.x, B.z, 5 + i * 3.5, i == 1 ? A : new V3(1, 0.9, 0.6), 0.42); }); }
        fx.after(0.32, () => { fx.explosion(B.x, 1.4, B.z, 2.2, scorch: false); g.sfx.play("bigboom", pitch: 0.7); });
        fx.scorchMark(B.x, B.z, 6); fx.light(C, [1, 0.75, 0.4], 14, 1.6, 0.6);
        g.sfx.play("bigboom", pitch: 0.8); fx.addTrauma(1); g.hitStop(0.16); g.slowMo(0.9);
        g.ui.banner($"{B.V.@short} 격파!", false, "trophy");
        for (int i = 0; i < 30; i++) g.pickups.gem(B.x + (Math.random() - 0.5) * 5, B.z + (Math.random() - 0.5) * 5, 5);
    }

    // MK-II: 떠다니며 회전 레이저 우리, 미사일 비, 조여 오는 고리, 탄을 까는 돌진, 휘는 은하 나선
    double updateMk2(Enemy B, double dt, double d, double toP)
    {
        var g = game; var p = g.player; var fx = g.fx; var H = hazards; bool P2 = B.hp < B.maxHp * 0.5;
        B.y = 1.4 + Math.sin(g.time * 2) * 0.2;
        double move = 0;
        if (B.state == "walk")
        {
            move = 1;
            double sp = d > 5 ? 3.2 * B.V.speed : 0;
            B.x += Math.sin(toP) * sp * dt; B.z += Math.cos(toP) * sp * dt;
            B.yaw = toP;
            if (B.st > (P2 ? 0.8 : 1.2) / Math.sqrt(B.V.speed)) { var L = B.V.p2; B.state = L[B.pattern++ % L.Length]; B.st = 0; B.shots = 0; B.acc = 0; }
        }
        else if (B.state == "halo")
        {
            // 회전 레이저 우리: 짧은 빔 5(2페이즈 6)개가 몸을 중심으로 돈다. 경고 1초 → 3초
            int n = P2 ? 6 : 5; double L = 10, W = 0.8; bool live = B.st > 1;
            if (B.shots == 0) { B.shots = 1; B.spin = toP + Math.PI / n; B.dir = Math.random() < 0.5 ? 1 : -1; }
            if (live) B.spin += B.dir * (P2 ? 1.1 : 0.85) * dt;
            B.x += Math.sin(toP) * 1.4 * dt; B.z += Math.cos(toP) * 1.4 * dt; move = 0.5;
            for (int k = 0; k < n; k++)
            {
                double a = B.spin + ((double)k / n) * TAU;
                H.laser(B.x, B.z, a, L, W, live, B.st);
                if (live && Hazards.laserHits(p.x, p.z, B.x, B.z, a, L, W * 0.5 + p.r * 0.6)) p.hurt(22 * this.k.dmg, Math.sin(a), Math.cos(a));
            }
            if (B.st > 4) { B.state = "walk"; B.st = 0; }
        }
        else if (B.state == "rain")
        {
            // 미사일 비: 플레이어 자리 + 예측 자리 + 주변에 바닥 표식
            B.yaw = toP;
            if (B.st > 0.4 + B.shots * 0.18 && B.shots < (P2 ? 14 : 10))
            {
                double lead = B.shots % 3 == 1 ? 0.6 : 0, j = B.shots % 3 == 2 ? 4 : 0;
                strike(p.x + p.vx * lead + (Math.random() - 0.5) * j, p.z + p.vz * lead + (Math.random() - 0.5) * j, 1.8, 1.1, 18, P2 ? 6 : 0);
                int q = (int)B.shots % 3; V3 m = B.mech.muzzle(q == 0 ? "shR" : q == 1 ? "shL" : "back");
                fx.muzzle(m, [0, 1, 0], [1, 0.5, 0.3], 2); g.sfx.play("missile", vol: 0.6);
                B.shots++;
            }
            if (B.st > 3.4) { B.state = "walk"; B.st = 0; }
        }
        else if (B.state == "charge")
        {
            // 경고선 → 저공 돌진, 지나간 자리에 탄을 깔아 양옆으로 퍼뜨린다 (2번, 2페이즈 3번)
            double pre = B.shots != 0 ? 0.45 : 0.75;
            if (B.st < pre)
            {
                if (B.st < pre * 0.6) { B.da = toP; B.dl = Math.min(20, d + 6); }
                B.yaw = B.da; B.flash = Math.sin(B.st * 30) > 0 ? 0.04 : 0; B.drops = 0;
                H.line(B.x, B.z, B.da, B.dl, 2.6, [1, 0.25, 0.3], 0.2 + 0.45 * (B.st / pre));
            }
            else
            {
                if (B.drops == 0) { B.ox = B.x; B.oz = B.z; g.sfx.play("dash"); }
                B.x += Math.sin(B.da) * 26 * dt; B.z += Math.cos(B.da) * 26 * dt; move = 1;
                if ((B.acc += dt) > 0.05) { B.acc = 0; B.drops++; for (int s = 1; s >= -1; s -= 2) lay(B.x, B.z, B.da + s * Math.PI / 2, 0.7, 4.4, 12, B.drops % 2 != 0 ? "shell" : "orb", 1.2); }
                if (Hazards.laserHits(p.x, p.z, B.x - Math.sin(B.da) * 2, B.z - Math.cos(B.da) * 2, B.da, 4, 1.6 + p.r)) p.hurt(B.T.dmg * k.dmg, Math.sin(B.da), Math.cos(B.da));
                var RM = g.rooms; bool @out = Math.abs(B.x) > RM.hx - 2.2 || Math.abs(B.z) > RM.hz - 2.2;
                if (Math.hypot(B.x - B.ox, B.z - B.oz) >= B.dl || @out)
                {
                    fx.addTrauma(0.3); for (int i = 0; i < 6; i++) fx.dust(B.x + (Math.random() - 0.5) * 3, B.z + (Math.random() - 0.5) * 3, 1);
                    if (++B.shots < (P2 ? 3 : 2)) B.st = 0; else { B.state = "walk"; B.st = 0; }
                }
            }
        }
        else if (B.state == "galaxy")
        {
            // 은하 나선: 팔 6개, 번갈아 반대로 휜다
            if (B.st < 0.7) { B.flash = Math.sin(B.st * 30) > 0 ? 0.04 : 0; B.spin = toP; }
            else if ((B.acc += dt) > 0.15)
            {
                B.acc = 0; B.spin += 0.13;
                int arms = P2 ? 7 : 6;
                for (int k = 0; k < arms; k++) curve(B.x, B.z, B.spin + ((double)k / arms) * TAU, 5, 12, (k % 2 != 0 ? 1 : -1) * 0.8, 1.8, "orb", 1.6);
            }
            if (B.st > 3.6) { B.state = "walk"; B.st = 0; }
        }
        else if (B.state == "cage")
        {
            // 조여 오는 고리 두 겹 + 몸에서 조준 부채꼴
            if (B.shots == 0) { B.shots = 1; B.cx = p.x; B.cz = p.z; }
            double cx = B.cx ?? 0, cz = B.cz ?? 0;
            if (B.st < 0.8) H.ring(cx, cz, 8, [1, 0.3, 0.4], 0.3 + 0.4 * Math.sin(B.st * 30));
            else if (B.shots == 1) { B.shots = 2; converge(cx, cz, 8, 34, 3.2, 12, 3); converge(cx, cz, 10.5, 34, 3.2, 12, 3); }
            if (B.shots >= 2 && B.st > 1.1 + (B.shots - 2) * 0.5 && B.shots < 5) { B.shots++; V3 m = B.mech.muzzle(B.shots % 2 != 0 ? "armR" : "armL"); fan(m.x, m.z, Math.atan2(p.x - m.x, p.z - m.z), P2 ? 7 : 5, 0.18, 9, 12, "shell", 1.4); }
            if (B.st > 2.8) { B.state = "walk"; B.st = 0; }
        }
        return move;
    }

    void updateBoss(double dt)
    {
        var B = boss; var g = game; var p = g.player; var fx = g.fx;
        if (B == null) return;
        B.st += dt; B.age += dt;
        // 70초가 넘으면 과열: 김이 나고 받는 피해가 점점 늘어난다 (화력이 약한 조합도 늘어지지 않게)
        if (B.age > HOT && !B.inv)
        {
            if (!B.hot) { B.hot = true; g.ui.banner("보스 과열! 피해 증가", false, "i_od"); }
            if (Math.random() < 0.3) fx.trail.emit(new() { position = [B.x + (Math.random() - 0.5) * 2, B.y + 2 + Math.random() * 2, B.z + (Math.random() - 0.5) * 2], velocity = [0, 3, 0], life = 0.6, size = 3, sizeEnd = 1, color = [1, 0.6, 0.25], colorEnd = [0.5, 0.15, 0.1], emissive = 1, gravity = 0 });
        }
        B.flash = Math.max(0, B.flash - dt);
        double dx = p.x - B.x, dz = p.z - B.z, d = hyp1(dx, dz);
        double toP = Math.atan2(dx, dz);
        double move = 0;
        // 패턴 공유: MK-I 이 MK-II 패턴을 쓰거나 그 반대도 된다 (보스마다 패턴 목록이 다르다)
        bool mk2Turn = B.reborn ? !MK1_STATES.Contains(B.state) : MK2_STATES.Contains(B.state);
        if (B.state == "reborn") updateReborn(B, dt);
        else if (mk2Turn) { double y = B.y; move = updateMk2(B, dt, d, toP); if (!B.reborn) B.y = y; }
        bool P2 = B.hp < B.maxHp * 0.5; // 2페이즈: 패턴 간격이 짧아지고 탄이 늘어난다
        if (P2 && !B.p2 && !B.reborn) { B.p2 = true; g.ui.banner($"{B.V.@short} 출력 상승!", true, "i_warn"); g.sfx.play("alarm"); fx.ring(B.x, 0.2, B.z, 8, [1, 0.3, 0.4], 0.6); ring(B.x, B.z, 32, 5, 12, "orb", 0, 1.4); }
        void fireRing(int n, double speed, double off = 0) => ring(B.x, B.z, n, speed, 12, "orb", off, 1.4);
        if (B.state == "reborn" || mk2Turn) { /* updateReborn / updateMk2 */ }
        else if (B.state == "drop" || B.state == "stompFall")
        {
            B.vy -= 60 * dt; B.y += B.vy * dt;
            warn.material.opacity = 0.35 + 0.35 * Math.sin(B.st * 30);
            if (B.y <= 0)
            {
                B.y = 0; B.vy = 0; warn.visible = false;
                fx.explosion(B.x, 0.3, B.z, 2.6, color: [1, 0.5, 0.3]);
                fx.ring(B.x, 0.15, B.z, 7, [1, 0.4, 0.4], 0.5);
                g.sfx.play("bigboom");
                fx.addTrauma(0.8);
                g.hitStop(0.12);
                if (d < 5) p.hurt(B.T.dmg * k.dmg, -dx / d, -dz / d);
                if (B.state == "stompFall") ring(B.x, B.z, P2 ? 24 : 14, 4.5, 12, "shell", Math.random(), 0.8); // 착지 충격파
                for (int i = 0; i < 14; i++) fx.dust(B.x + (Math.random() - 0.5) * 5, B.z + (Math.random() - 0.5) * 5, 1);
                B.state = "walk"; B.st = 0;
            }
        }
        else if (B.state == "walk")
        {
            move = 1;
            double sp = (2.2 + bossCount * 0.3) * B.V.speed;
            B.x += (dx / d) * sp * dt; B.z += (dz / d) * sp * dt;
            B.yaw = toP;
            if (B.st > (P2 ? 1.3 : 2.0) / Math.sqrt(B.V.speed)) { var L = B.V.p1; B.state = L[B.pattern++ % L.Length]; B.st = 0; B.shots = 0; B.acc = 0; }
        }
        else if (B.state == "ring")
        {
            // 원형 탄막 (엇갈린 고리, 2페이즈 5파)
            B.yaw = toP;
            int n = 16 + bossCount * 2 + (P2 ? 6 : 0);
            if (B.st > 0.5 + B.shots * 0.5 && B.shots < (P2 ? 5 : 3)) { fireRing(n, 6, (B.shots % 2) * (Math.PI / n)); B.shots++; B.flash = 0.08; fx.light([B.x, 3, B.z], [1, 0.4, 0.3], 8, 1.1, 0.2); fx.addTrauma(0.15); }
            if (B.st > (P2 ? 3.2 : 2.4)) { B.state = "walk"; B.st = 0; }
        }
        else if (B.state == "volley")
        {
            // 플레이어 쪽 부채꼴 사격
            B.yaw = toP;
            if (B.st > 0.6 + B.shots * 0.32 && B.shots < (P2 ? 7 : 5))
            {
                V3 m0 = B.mech.muzzle(B.shots % 2 != 0 ? "shR" : "shL");
                fan(m0.x, m0.z, Math.atan2(p.x - m0.x, p.z - m0.z), P2 ? 7 : 5, 0.16, 10, 12, "orb", 1.4);
                fx.muzzle(m0, [Math.sin(toP), 0, Math.cos(toP)], [1, 0.4, 0.3], 2);
                B.shots++;
            }
            if (B.st > (P2 ? 3.2 : 2.6)) { B.state = "walk"; B.st = 0; }
        }
        else if (B.state == "spiral")
        {
            // 회전 나선 (예고: 깜빡임). 2페이즈는 팔 4개 + 역회전 포탄
            if (B.st < 0.7) { B.flash = Math.sin(B.st * 30) > 0 ? 0.04 : 0; B.spin = toP; }
            else if ((B.acc += dt) > 0.1)
            {
                B.acc = 0; B.shots++;
                int arms = P2 ? 4 : 3;
                B.spin += 0.2;
                for (int k = 0; k < arms; k++) shoot(B.x, B.z, B.spin + ((double)k / arms) * TAU, 5.2, 12, "orb", 1.6);
                if (P2 && B.shots % 2 != 0) shoot(B.x, B.z, -B.spin * 1.4, 3.8, 12, "shell", 1.6);
            }
            if (B.st > 3.9) { B.state = "walk"; B.st = 0; }
        }
        else if (B.state == "sweep")
        {
            // 레이저 휩쓸기: 경고선 1초 → 부채꼴로 쓸기 (2페이즈는 반대쪽 빔 추가)
            var H = hazards; double L = 26, W = 0.9, pre = 1.0, dur = 1.7;
            if (B.shots == 0) { B.shots = 1; double s = Math.random() < 0.5 ? 1 : -1; B.a0 = toP - s * 1.1; B.a1 = toP + s * 1.1; }
            double k = Math.max(0, Math.min(1, (B.st - pre) / dur)), a = B.a0 + (B.a1 - B.a0) * k; bool live = B.st > pre;
            B.yaw = a;
            for (int q = 0; q < (P2 ? 2 : 1); q++)
            {
                double off = q == 0 ? 0 : Math.PI;
                H.laser(B.x, B.z, a + off, L, W, live, B.st);
                if (!live) H.line(B.x, B.z, B.a1 + off, L, 0.06, [1, 0.3, 0.3], 0.3);
                else if (Hazards.laserHits(p.x, p.z, B.x, B.z, a + off, L, W * 0.5 + p.r * 0.6)) p.hurt(24 * this.k.dmg, Math.cos(a), -Math.sin(a));
            }
            if (B.st > pre + dur) { B.state = "walk"; B.st = 0; }
        }
        else if (B.state == "summon")
        {
            if (B.st > 0.4 && B.shots == 0)
            {
                B.shots = 1;
                for (int i = 0; i < 8; i++) { double a = (i / 8.0) * Math.PI * 2; var e = spawn(P2 && i % 2 != 0 ? "spinner" : "drone", B.x + Math.cos(a) * 3, B.z + Math.sin(a) * 3); if (e != null) e.spawnT = 0; }
                fx.ring(B.x, 0.2, B.z, 4, [1, 0.3, 0.6], 0.4);
            }
            if (B.st > 1.4) { B.state = "walk"; B.st = 0; }
        }
        else if (B.state == "stomp")
        {
            // 웅크림 → 플레이어 위치로 점프
            if (B.st < 0.6) { B.flash = Math.sin(B.st * 40) > 0 ? 0.05 : 0; }
            else
            {
                B.state = "stompAir"; B.st = 0; B.vy = 26; B.tx = p.x + p.vx * 0.5; B.tz = p.z + p.vz * 0.5; B.sx = B.x; B.sz = B.z;
                warn.visible = true; warn.position = [B.tx, 0.05, B.tz]; warn.scale = [4.5, 1, 4.5];
            }
        }
        else if (B.state == "stompAir")
        {
            double k = Math.min(1, B.st / 0.85);
            B.x = B.sx + (B.tx - B.sx) * k; B.z = B.sz + (B.tz - B.sz) * k;
            B.vy -= 60 * dt; B.y = Math.max(0.01, B.y + B.vy * dt);
            warn.material.opacity = 0.35 + 0.35 * Math.sin(B.st * 30);
            if (B.vy < 0 && B.st > 0.5) { B.state = "stompFall"; }
        }
        // 넉백 감쇠 + 지형
        B.x += B.kx * dt; B.z += B.kz * dt; B.kx *= Math.exp(-6 * dt); B.kz *= Math.exp(-6 * dt);
        g.rooms.clamp(B, B.r * 0.7);
        // 접촉 피해
        if (B.y < 1 && d < B.r + p.r) p.hurt(B.T.dmg * k.dmg, dx / d, dz / d);
        // 애니메이션
        B.aim = B.yaw;
        var m = B.mech;
        m.root.position = [B.x, B.y, B.z];
        m.root.rotation.y = B.yaw;
        // 공격할 때는 팔을 들어 겨누고, 뛰어오르거나 부하를 부를 때는 두 팔을 치켜든다
        bool act = B.state != "walk" && B.state != "drop", high = B.state == "stomp" || B.state == "stompAir" || B.state == "summon";
        B.al = B.al + ((high ? 0.85 : act ? 0.12 : 0) - B.al) * (1 - Math.exp(-(high ? 9 : 14) * dt));
        var lift = B.al > 0.01 ? new ArmPose { lift = B.al, reach = B.al * 0.45 } : null;
        Parts.animateMech(m, B.anim, new MechPose { move = move, dt = dt, t = g.time, legs = string.IsNullOrEmpty(B.legs) ? "walker" : B.legs, aimRel = 0, arms = lift != null ? new() { ["armR"] = lift, ["armL"] = lift } : null });
        bool f = B.flash > 0;
        // 공격 예고는 밝게 번쩍, 맞은 것은 짧고 옅게 (계속 맞아도 모델이 보이게)
        B.hitF = Math.max(0, B.hitF - dt);
        bool hf = B.hitF > 0;
        foreach (var mesh in m.meshes) { mesh.material.emissive = f ? 0.5 : hf ? 0.12 : 0; mesh.material.color = f ? new V3(1.9, 1.6, 1.6) : hf ? new V3(1.35, 1.25, 1.25) : new V3(1, 1, 1); }
    }
    static double hyp1(double a, double b) { double d = Math.hypot(a, b); return d > 0 ? d : 1; }                            // Math.hypot(a, b) || 1

    // ---- 피격 ----
    void _hit(Enemy e, double dmg, double dirX, double dirZ, double knock, bool crit = false, bool quiet = false, bool noNum = false, double launch = 0, double stun = 0)
    {
        var g = game;
        if (e.dead || e.under || e.inv) return;
        if (e.prop) { g.rooms.hazards.hitProp(e, dmg); return; } // 환경 소품 (Hazards.cs)
        if (e.guard != null) { dmg *= e.guard.dmgMul(e); launch = 0; stun = 0; knock = 0; }
        double hot = e.boss ? e.age - HOT : e.guard != null ? e.guard.t - 40 : 0; // 오래 끌면 과열 (수호자는 40초부터)
        if (hot > 0) dmg *= 1 + Math.min(2, hot * 0.03);
        e.hitT = g.time;
        V3 col = crit ? new V3(1, 0.85, 0.2) : new V3(1, 1, 1);
        // 방패 기체: 정면에서 날아온 공격은 대부분 막힌다 (방향 없는 공격은 플레이어 쪽에서 온 것으로)
        if (e.T.shield && !(e.stun > 0))
        {
            double ax = dirX, az = dirZ;
            if (ax == 0 && az == 0) { ax = e.x - g.player.x; az = e.z - g.player.z; }
            if ((ax * Math.sin(e.yaw) + az * Math.cos(e.yaw)) / hyp1(ax, az) < -0.35)
            {
                dmg *= 0.12; knock *= 0.25; launch = 0; col = new V3(0.5, 0.8, 1);
                if (Math.random() < 0.35) { g.fx.hitSpark([e.x + Math.sin(e.yaw) * 0.6, 0.9, e.z + Math.cos(e.yaw) * 0.6], [0.5, 0.9, 1], 3); g.sfx.play("tink", vol: 0.3); }
            }
        }
        // 갑주충: 말고 있으면 튕겨내고, 뒤집히면 크게 다친다
        if (e.plate) { dmg *= 0.2; knock *= 0.2; launch = 0; stun = 0; col = new V3(0.5, 0.8, 1); if (Math.random() < 0.25) { g.fx.hitSpark([e.x, 0.8, e.z], [0.5, 0.9, 1], 3); g.sfx.play("tink", vol: 0.25); } }
        else if (e.exposed && e.type == "roller") { dmg *= 1.7; col = new V3(1, 0.85, 0.2); }
        // 보호막 특성: 보호막이 먼저 깎인다
        if (e.shield > 0)
        {
            double a = Math.min(e.shield, dmg);
            e.shield -= a; dmg -= a; col = new V3(0.5, 0.8, 1);
            if (e.shield <= 0) { g.fx.ring(e.x, e.y + 0.8, e.z, e.r * 2.4, [0.4, 0.85, 1], 0.35); g.fx.hitSpark([e.x, e.y + 0.8, e.z], [0.5, 0.9, 1], 10); g.sfx.play("tink"); }
            if (dmg <= 0) { e.flash = 0.04; return; }
        }
        if (e.ice > g.time) dmg *= 1.4;
        if (e.ampT > g.time) dmg *= 0.7;
        e.hp -= dmg;
        // 하얀 번쩍임은 0.18초에 한 번만 (지속 피해가 계속 들어와도 하얗게 덮이지 않게). 치명타와 큰 공격은 항상
        bool bigE = e.boss || e.guard != null || e.mid; double since = g.time - (e.lastFlash != 0 ? e.lastFlash : -9);
        if (bigE ? since > 0.2 : crit || !quiet || since > 0.18) { if (e.boss) e.hitF = 0.06; else e.flash = bigE ? 0.045 : 0.09; e.lastFlash = g.time; }
        // 맞은 자리 모양 이펙트: 치명타는 8갈래 금빛 섬광 + 육각, 일반은 십자 + 맞은 방향으로 튀는 줄기, 잔탄은 가끔만
        if (crit || !quiet || Math.random() < 0.3)
        {
            var hp = new V3(e.x - dirX * e.r * 0.5, e.y + (e.boss ? 2.2 : 0.8), e.z - dirZ * e.r * 0.5); (double, double)? dir = dirX != 0 || dirZ != 0 ? (dirX, dirZ) : null;
            if (crit)
            {
                // 치명타: 금빛 8갈래 점 섬광 + 작은 고리 + 굵은 파편
                g.fx.starPx(hp, 8, [1, 0.8, 0.2], 1.1, 0.18, Math.random());
                g.fx.ring(hp.x, 0.12, hp.z, 1.3, [1, 0.8, 0.25], 0.2);
                g.fx.shrapnel(hp, 6, CRIT_RAMP, dir: dir, spread: 1.4, speed: [6, 12], size: [1, 3], up: [1, 4]);
            }
            else g.fx.hitSpark(hp, col.z < 0.5 ? col : new V3(1, 0.8, 0.45), quiet ? 2 : 5, dir);
        }
        double lg = g.lowGrav ? 2.2 : 1, k = (knock * lg) / (e.mass != 0 ? e.mass : e.T.mass);                        // 저중력 배율은 원본 game.lowGrav 의 값
        e.kx += dirX * k; e.kz += dirZ * k;
        if (!e.boss && !e.T.anchor)
        {
            if (launch != 0) e.vy = Math.max(e.vy, (launch * Math.sqrt(lg)) / Math.sqrt(e.T.mass));   // 띄우기
            if (stun != 0) e.stun = Math.max(e.stun, stun);
        }
        g.stats.dealt += dmg;
        if (!noNum && (!quiet || crit)) g.fx.number([e.x, e.y + (e.boss ? 4 : 1), e.z], dmg, color: col, big: crit, key: e);
        if (e.boss) { g.ui.bossBar(Math.max(0, e.hp / e.maxHp)); if (crit) g.hitStop(0.03); }
        if (e.hp <= 0 && e.boss && !e.reborn) { rebirth(e); return; }
        if (e.hp <= 0) kill(e);
    }

    // 빙결: 잠깐 멈추고 피해를 더 받는다. 보스와 수호자는 얼지 않고, 풀린 직후에는 다시 얼지 않는다
    public void freeze(Enemy e, double t)
    {
        double now = game.time;
        if (e.dead || e.boss || e.guard != null || e.ctrl || e.T.anchor || e.iceLock > now) return;
        e.ice = now + t; e.iceLock = now + t + 1.2; e.stun = Math.max(e.stun, t * (e.elite ? 0.5 : 1));
    }

    void _kill(Enemy e)
    {
        var g = game; var fx = g.fx;
        if (e.ice > g.time && !e._killed) { fx.shrapnel([e.x, e.y + 0.7, e.z], 10, ICE_RAMP, speed: [4, 9], size: [2, 3.4], up: [2, 6], life: [0.3, 0.55]); g.sfx.play("tink", pitch: 1.7, vol: 0.4); }
        if (e._killed) return; // 같은 적이 한 프레임에 두 번 처치되지 않게 (보상 중복 방지)
        e._killed = true;
        e.dead = true;
        if (e.T.inert) { fx.explosion(e.x, e.y, e.z, 0.6, scorch: false); return; } // 장식 부위 (히드라 목)
        if (e.T.mine)
        {
            // 지뢰: 밟아서 터지면 플레이어도 다치고, 쏴서 터뜨리면 주변 적만 다친다. 처치 수/경험치 없음
            if (e.fizzle || e.doomT != null) { fx.pop(e.x, 0.2, e.z, [1, 0.5, 0.2]); return; }
            blast(e.x, e.z, 1.9, e.trip ? e.T.dmg * 2 * this.k.dmg : 18 * g.player.stats.dmgMul, e.trip, 0.02);
            fx.ring(e.x, 0.15, e.z, 1.9, [1, 0.4, 0.2], 0.3);
            return;
        }
        g.stats.kills++;
        g.onKill();
        if (!string.IsNullOrEmpty(g.dmgSrc) && g.weapons.isManualId(g.dmgSrc)) g.weapons.overclock(); // 손으로 잡으면 자동 무기 재장전 당김
        if (e.boss)
        {
            boss = null;
            warn.visible = false;
            g.ui.bossBar(0);
            startWreck(e);
            return;
        }
        var T = e.T;
        if (T.swarm && !e.elite) { fx.pop(e.x, 0.3, e.z, [1, 0.6, 0.25]); g.sfx.play("pop"); }
        else
        {
            // 처치 모양: 날틀은 푸른 8갈래 섬광, 덩치는 육각 충격파 + 큰 폭발, 정예는 금빛
            V3 P = [e.x, e.y + 0.8, e.z];
            if (e.elite) { fx.flare(P, "star8", [1, 0.85, 0.3], 4, 0.35); fx.flare(P, "hex", [1, 0.8, 0.3], 3.5, 0.4, rot: 0); }
            else if (T.fly != 0 || e.type == "drone") { fx.flare(P, "star8", [0.55, 0.9, 1], 2.2, 0.2); fx.streaks(P, 6, [0.6, 0.95, 1], speed: [8, 15]); }
            else if (e.type == "brute" || e.type == "tank") fx.flare(P, "hex", [1, 0.6, 0.25], 2.8, 0.3, rot: 0);
            g.sfx.play(e.elite || e.type == "brute" ? "bigboom" : "boom", vol: e.elite ? 0.8 : 1);
            fx.explosion(e.x, e.y + 0.4, e.z, T.boom * (e.elite ? 1.4 : 1), debris: e.type == "drone" ? new V3(0.3, 0.27, 0.36) : new V3(0.3, 0.32, 0.28), scorch: e.type != "drone" && !T.bomb);
        }
        // 연쇄 폭발: 자폭 드론은 항상, 나머지는 '연쇄 기폭' 능력치 확률로
        g.player.addOd(T.xp * 0.0045 * (e.elite ? 6 : 1));
        // 섬멸전 방: 연쇄 폭발 확률 +20%
        double chain = g.player.stats.chain + (g.rooms.op == "horde" && g.rooms.phase == "fight" ? 0.2 : 0);
        T.loot?.Invoke(g, e);
        if (e.affix != null && e.affix["volatile"] && e.doomT == null) { blast(e.x, e.z, 2.8, T.dmg * 2.5 * this.k.dmg, true, 0.35); ring(e.x, e.z, 12, 4.2, T.dmg, "orb", Math.random()); fx.ring(e.x, 0.15, e.z, 2.8, [1, 0.3, 0.2], 0.4); }
        if (e.doomT == null)
        {
            if (T.split != null) spill(T.split, e.x, e.z, e.elite ? 6 : 3, 7);  // 분열: 조각이 튀어나온다
            if (e.affix != null && e.affix["brood"]) spill("mite", e.x, e.z, 8, 9);
        }
        if (T.bomb) blast(e.x, e.z, 2.2, 26 * this.k.dmg, true, 0.04);
        else if (chain != 0 && Math.random() < chain) blast(e.x, e.z, 1.6 + (e.elite ? 1 : 0) + T.r, (8 + e.maxHp * 0.6) * g.player.stats.dmgMul, false, 0.07);
        // 부품 노획: 적의 부위가 뜯겨 나와 떨어진다
        // 노획: 그 적의 컨셉 무기를 뜯어낸다 (정예는 항상, 역할 있는 일반 적은 가끔)
        var B = Bestiary.BESTIARY[e.type]; var sal = B?.drop != null && (e.elite || (!T.swarm && e.type != "drone" && Math.random() < 0.02)) ? B.drop : null;
        if (e.elite) g.addChips(1);
        bool got = sal is var (sk, sid) && g.pickups.salvage(sk, sid, e.x, e.z, B.name, e.elite);
        // 뜯을 게 없는 정예: 가끔만 부품 상자(카드), 보통은 정비 포인트 + 수리 키트 (전투가 자꾸 멈추지 않게)
        if (!got && e.elite) { if (Math.random() < 0.16) g.pickups.drop("crate", e.x, e.z); else { g.addChips(1, "정예"); g.pickups.drop("kit", e.x, e.z); } }
        e.guard?.onKill(e);
        if (e.type == "brute") { g.hitStop(0.05); }
        double xp = T.xp * (e.elite ? 5 : 1) * (this.k.xp != 0 ? this.k.xp : 1); // 초반 방은 경험치 보너스 (rooms CURVE)
        g.pickups.gem(e.x, e.z, xp);
        double r = Math.random();
        if ((!T.swarm && e.type != "drone" && r < 0.03) || r < 0.003) g.pickups.drop("kit", e.x + 0.5, e.z);
        else if (r > 0.9985) g.pickups.drop("magnet", e.x + 0.5, e.z);
    }

    // 정예 특성: 재생 / 보호막 재충전 / 점멸
    void affixTick(Enemy e, double dt, double d)
    {
        var g = game; var fx = g.fx; var A = e.affix; double quiet = g.time - e.hitT;
        if (A["regen"] && quiet > 2 && e.hp < e.maxHp)
        {
            e.hp = Math.min(e.maxHp, e.hp + e.maxHp * 0.05 * dt);
            if (Math.random() < 0.15) fx.trail.emit(new() { position = [e.x + (Math.random() - 0.5) * e.r * 2, e.y + 0.3, e.z + (Math.random() - 0.5) * e.r * 2], velocity = [0, 2.5, 0], life = 0.5, size = 2, sizeEnd = 0.5, color = [0.4, 1, 0.5], colorEnd = [0.1, 0.5, 0.2], emissive = 1, gravity = 0 });
        }
        if (A["shielded"] && quiet > 4 && e.shield < e.shieldMax)
        {
            if (e.shield <= 0) g.sfx.play("tune", vol: 0.3);
            e.shield = Math.min(e.shieldMax, e.shield + e.shieldMax * 0.4 * dt);
        }
        if (A["blink"] && e.spawnT > 1 && e.state == "walk")
        {
            // 도착 지점에 0.45초 표식 → 순간이동 (플레이어 옆쪽, 너무 가깝지 않게)
            if (e.blinkTo != null)
            {
                e.blinkT -= dt;
                hazards.ring(e.blinkTo[0], e.blinkTo[1], e.r * 1.8, [0.75, 0.4, 1], 0.35 + 0.35 * Math.sin(e.blinkT * 40));
                if (e.blinkT <= 0)
                {
                    fx.ring(e.x, 0.15, e.z, 1.5, [0.75, 0.4, 1], 0.25);
                    e.x = e.blinkTo[0]; e.z = e.blinkTo[1]; e.blinkTo = null; e.kx = e.kz = 0;
                    fx.ring(e.x, 0.15, e.z, 1.5, [0.75, 0.4, 1], 0.25); fx.light([e.x, 1, e.z], [0.75, 0.4, 1], 3, 0.8, 0.2);
                }
            }
            else if ((e.bcd = (e.bcd ?? 2 + Math.random() * 2) - dt) <= 0 && d < 16)
            {
                e.bcd = 3.5 + Math.random() * 2;
                var p = g.player; double a = Math.atan2(e.x - p.x, e.z - p.z) + (Math.random() < 0.5 ? 1 : -1) * (1.1 + Math.random() * 0.8), r = Math.max(4, Math.min(8, d));
                var spot = new Spot { x = p.x + Math.sin(a) * r, z = p.z + Math.cos(a) * r };
                g.rooms.clamp(spot, e.r);
                e.blinkTo = [spot.x, spot.z]; e.blinkT = 0.45;
            }
        }
    }

    // 죽은 자리에서 작은 적이 사방으로 튀어나온다
    public void spill(string type, double x, double z, int n, double power)
    {
        for (int i = 0; i < n; i++)
        {
            double a = ((double)i / n) * TAU + Math.random() * 0.5; var s = spawn(type, x + Math.sin(a) * 0.3, z + Math.cos(a) * 0.3);
            if (s != null) { s.spawnT = 0.15; s.kx = Math.sin(a) * power; s.kz = Math.cos(a) * power; s.y = 0.2; s.vy = 5 + Math.random() * 2; }
        }
    }

    // ---- 폭발 (연쇄) ----
    //  hurtsPlayer: 자폭 드론 폭발은 플레이어도 다친다. 약간의 지연 뒤에 터져서 연쇄가 눈에 보인다
    void _blast(double x, double z, double r, double dmg, bool hurtsPlayer = false, double delay = 0.06) { if (blasts.Count < 160) blasts.Add(new Blast { x = x, z = z, r = r, dmg = dmg, hurtsPlayer = hurtsPlayer, t = -delay }); }
    void _updateBlasts(double dt)
    {
        var g = game; var fx = g.fx; var p = g.player;
        int n = 0;
        for (int i = blasts.Count - 1; i >= 0; i--)
        {
            if (i >= blasts.Count) continue; // 폭발이 최종 보스를 쓰러뜨리면 startWreck 이 목록을 비운다 (원본은 여기서 오류로 그 프레임을 버린다)
            var b = blasts[i];
            b.t += dt;
            if (b.t < 0) continue;
            blasts.RemoveAt(i);
            if (++n > 14) { blasts.Add(b); b.t = -0.02; continue; } // 한 프레임에 너무 많이 터지지 않게
            g.sfx.play("boom");
            fx.explosion(b.x, 0.5, b.z, Math.min(1.4, b.r * 0.45), color: b.hurtsPlayer ? new V3(1, 0.35, 0.2) : new V3(1, 0.65, 0.25), scorch: b.r > 2);
            each(b.x, b.z, b.r, (e) =>
            {
                if (e.boss) { hit(e, b.dmg * 0.5, 0, 0, 0, noNum: true); return; }
                double dx = e.x - b.x, dz = e.z - b.z, d = hyp1(dx, dz);
                hit(e, b.dmg, dx / d, dz / d, 9, noNum: true, launch: 3);
            });
            if (b.hurtsPlayer && Math.hypot(p.x - b.x, p.z - b.z) < b.r + p.r * 0.5) p.hurt(b.dmg * 0.5, p.x - b.x, p.z - b.z);
        }
    }
    // 방 클리어: 남은 적이 플레이어 가까운 순서로 줄줄이 터진다
    public void detonateAll()
    {
        var p = game.player;
        var L = list.sorted((a, b) => Math.hypot(a.x - p.x, a.z - p.z) - Math.hypot(b.x - p.x, b.z - p.z));
        for (int i = 0; i < L.Count; i++) L[i].doomT = 0.15 + i * Math.min(0.03, 1.6 / L.Count);
        pending = [];
    }

    // ---- 찾기 ----
    // 가장 가까운 적 (보스 포함)
    public Enemy nearest(double x, double z, double maxR = 1e9, Enemy skip = null)
    {
        Enemy best = null; double bd = maxR * maxR;
        foreach (var e in list)
        {
            if (e == skip || e.spawnT < 0.2 || e.under || e.T.mine) continue;
            double ex = e.x - x, ez = e.z - z, d = ex * ex + ez * ez;
            if (d < bd) { bd = d; best = e; }
        }
        var B = boss;
        if (B != null && B != skip && B.y < 3) { double q = Math.max(0, Math.hypot(B.x - x, B.z - z) - B.r), d = q * q; if (d < bd) best = B; }
        return best;
    }

    // 반경 안의 모든 적 (보스와 소품도 포함). grid.query 를 풀어 써서 부를 때마다 대리자를 새로 만들지 않는다
    public void each(double x, double z, double r, Action<Enemy> fn)
    {
        double R = r + 2.1, c = grid.cell; int x0 = Math.floori((x - R) / c), x1 = Math.floori((x + R) / c), z0 = Math.floori((z - R) / c), z1 = Math.floori((z + R) / c);
        for (int i = x0; i <= x1; i++) for (int j = z0; j <= z1; j++)
        {
            var a = grid.at(i, j); if (a == null) continue;
            for (int n = 0; n < a.Count; n++)
            {
                var e = a[n]; if (e.dead || e.under) continue;
                double ex = e.x - x, ez = e.z - z, rr = r + e.r;
                if (ex * ex + ez * ez < rr * rr) fn(e);
            }
        }
        var B = boss;
        if (B != null && B.y < 3 && Math.hypot(B.x - x, B.z - z) < r + B.r) fn(B);
    }

    public void update(double dt)
    {
        var g = game; var p = g.player; var fx = g.fx; int depth = Math.max(0, g.rooms.depth);
        if ((g.frame & 15) == 0 || k == k0) k = g.rooms.scale().copy();
        updateWreck(dt);
        updatePending(dt);
        grid.clear();
        for (int i = 0; i < list.Count; i++) grid.insert(list[i]);
        g.rooms.hazards.insertProps(grid); // 드럼통, 엄폐물도 무기/폭발에 맞는다 (Hazards.cs)

        var L = list; double kd = Math.exp(-7 * dt);
        for (int li = 0; li < L.Count; li++)
        {
            var e = L[li]; var T = e.T;
            if (e.doomT != null && (e.doomT -= dt) <= 0) { if (!e.dead) { e.hp = 0; kill(e); } continue; }
            if (e.dead) continue;
            e.spawnT += dt; e.st += dt;
            if (e.ctrl) { e.flash = Math.max(0, e.flash - dt); continue; } // 수호자 부위: Guardians.cs 가 움직임
            e.flash = Math.max(0, e.flash - dt);
            double dx = p.x - e.x, dz = p.z - e.z, d = hyp1(dx, dz);
            double mx = dx / d, mz = dz / d, sp = e.speed;
            // 탄막 특성 정예: 주기적으로 고리탄
            if (e.affix != null && e.affix["gunner"] && e.spawnT > 1) { e.gcd = (e.gcd ?? 2) - dt; if (e.gcd < 0.5) e.charging = true; if (e.gcd <= 0) { e.gcd = 3; e.charging = false; ring(e.x, e.z, 12, 4.6, T.dmg, "orb", e.st, 0.9); } }
            if (e.affixes != null) affixTick(e, dt, d);
            if (T.ai != null)
            {
                // Troops.cs 의 적: 각자 ai 가 이동/공격을 정한다
                var c = ctx; c.dx = dx; c.dz = dz; c.d = d; c.mx = mx; c.mz = mz; c.sp = sp; c.dt = dt; c.depth = depth; c.p = p; c.g = g;
                if (T.ai(this, e, c)) continue;
                mx = c.mx; mz = c.mz; sp = c.sp;
            }
            else if (e.type == "tank")
            {
                // 사거리 안이면 거리 유지 + 포격 (0.5초 예고). 깊을수록 부채꼴 / 연발
                if (d < 8) { sp *= -0.3; }
                else if (d < 11) { sp *= 0.25; }
                e.cd -= dt;
                if (e.cd < 0.5 && d < 14) e.charging = true;
                if (e.cd <= 0)
                {
                    e.charging = false;
                    e.shots = e.shots + 1;
                    e.cd = (3 + Math.random() * 1.5) * (depth >= 5 ? 0.75 : 1);
                    if (depth >= 6 && e.shots % 2 != 0) e.cd = 0.3; // 빠른 2연발
                    if (d < 14)
                    {
                        double a = Math.atan2(dx, dz), mx2 = e.x + Math.sin(a) * 0.9, mz2 = e.z + Math.cos(a) * 0.9;
                        fan(mx2, mz2, a, depth >= 6 ? 5 : depth >= 4 ? 3 : 1, 0.22, 7.5, T.dmg, "shell", 0.75);
                        fx.muzzle([mx2, 0.75, mz2], [Math.sin(a), 0, Math.cos(a)], [1, 0.5, 0.2], 1);
                        e.kx -= Math.sin(a) * 2; e.kz -= Math.cos(a) * 2;
                    }
                }
                e.yaw = Math.atan2(dx, dz);
            }
            else if (e.type == "spinner")
            {
                // 회전 포대: 거리 유지하며 옆으로 돌고, 예고 후 회전 고리 3파
                double side = Math.sin(g.time * 0.7 + e.seed * 3) > 0 ? 1 : -1, f = d > 9 ? 1 : d < 6 ? -1 : 0;
                mx = (dx / d) * f + (dz / d) * side * 0.8; mz = (dz / d) * f - (dx / d) * side * 0.8;
                e.yaw += dt * (e.state == "burst" ? 9 : 2);
                if (e.state == "walk") { e.cd -= dt; e.charging = e.cd < 0.6; if (e.cd <= 0 && d < 15) { e.state = "burst"; e.st = 0; e.n = 0; e.dir = Math.random() < 0.5 ? 1 : -1; } }
                else
                {
                    sp *= 0.3;
                    int n = Math.min(10, 6 + (depth >> 1));
                    if (e.st > e.n * 0.2 && e.n < 3) { ring(e.x, e.z, n, 4.4, T.dmg, "orb", e.dir * e.n * 0.22 + e.seed, 1); e.n++; }
                    if (e.n >= 3) { e.state = "walk"; e.cd = 3.2 + Math.random() * 1.5; e.charging = false; }
                }
            }
            else if (e.type == "brute")
            {
                // 걷기 → 예고(번쩍임) → 돌진 → 경직
                if (e.state == "walk") { e.cd -= dt; if (e.cd <= 0 && d < 10) { e.state = "wind"; e.st = 0; e.cx = mx; e.cz = mz; } e.yaw = Math.atan2(dx, dz); }
                else if (e.state == "wind") { sp = 0; e.yaw = Math.atan2(e.cx ?? 0, e.cz ?? 0); if (e.st > 0.7) { e.state = "charge"; e.st = 0; } }
                else if (e.state == "charge")
                {
                    mx = e.cx ?? 0; mz = e.cz ?? 0; sp = 13; if (Math.random() < 0.5) fx.dust(e.x, e.z, 1);
                    if (e.st > 0.55) { e.state = "rest"; e.st = 0; if (depth >= 4) ring(e.x, e.z, depth >= 7 ? 12 : 8, 4.2, T.dmg * 0.6, "shell", Math.random(), 0.6); } // 깊은 방: 돌진 끝 충격파
                }
                else { sp = 0; if (e.st > 0.7) { e.state = "walk"; e.cd = 2.5 + Math.random() * 2; } }
            }
            else if (T.swarm)
            {
                // 벌레: 곧장 달려든다 (개체마다 살짝 다른 각도)
                double w = Math.sin(g.time * 3 + e.seed) * 0.5;
                double c = Math.cos(w), s = Math.sin(w);
                (mx, mz) = (mx * c - mz * s, mx * s + mz * c);
                e.yaw = Math.atan2(mx, mz);
            }
            else if (T.bomb)
            {
                // 자폭 드론: 가까이 오면 멈춰서 번쩍이다 터진다
                if (e.state == "walk" && d < 1.9) { e.state = "fuse"; e.st = 0; }
                if (e.state == "fuse") { sp = 0; e.charging = Math.sin(e.st * 40) > 0; if (e.st > 0.55) { e.hp = 0; kill(e); continue; } }
                e.yaw = Math.atan2(dx, dz);
            }
            else
            {
                // 드론: 살짝 흔들리며 추적. 총 든 드론은 예고 후 조준탄 (깊으면 3갈래)
                double w = Math.sin(g.time * 2 + e.seed) * 0.35;
                double c = Math.cos(w), s = Math.sin(w);
                (mx, mz) = (mx * c - mz * s, mx * s + mz * c);
                e.yaw = Math.atan2(mx, mz);
                if (e.gun)
                {
                    if (d < 5) sp *= 0.4;
                    e.cd -= dt; e.charging = e.cd < 0.5 && d < 12;
                    if (e.cd <= 0) { e.cd = 3.5 + Math.random() * 2; if (d < 12) fan(e.x, e.z, Math.atan2(dx, dz), depth >= 6 ? 3 : 1, 0.28, 5.5, T.dmg, "orb", 0.9); }
                }
            }
            // 띄워짐 / 경직: 공중에서는 움직이지 못한다
            bool air = e.y > T.fly + 0.01 || e.vy > 0;
            if (air)
            {
                e.vy = e.vy - 28 * dt; e.y += e.vy * dt;
                if (e.y <= T.fly) { e.y = T.fly; e.vy = 0; e.stun = Math.max(e.stun, 0.3); if (T.fly == 0) { fx.dust(e.x, e.z, 3); fx.addTrauma(0.03); } }
            }
            if (air || e.stun > 0)
            {
                sp = 0; e.charging = false; e.cd = Math.max(e.cd, 0.6);
                if (e.stun > 0) e.stun -= dt;
                if (e.state == "charge" || e.state == "wind") { e.state = "rest"; e.st = 0; }
                else if (T.calm && e.state != "walk") { e.state = "walk"; e.st = 0; e.cd = Math.max(e.cd, 1); } // 조준/수리 빔 끊김
            }
            if (e.spawnT < 0.35) sp *= 0.2;
            if (e.ampT > g.time) sp *= 1.35; // 증폭 탑 (Troops.cs amp)
            e.x += (mx * sp + e.kx) * dt;
            e.z += (mz * sp + e.kz) * dt;
            e.kx *= kd; e.kz *= kd;

            // 서로 밀어내기 (grid.query 를 풀어 썼다: 적마다 대리자를 만들지 않게. 도는 순서는 같다)
            if (!T.swarm || ((int)(e.seed * 1000 + g.frame) & 1) != 0)
            {
                double c = grid.cell, R = e.r + 1.1; int x0 = Math.floori((e.x - R) / c), x1 = Math.floori((e.x + R) / c), z0 = Math.floori((e.z - R) / c), z1 = Math.floori((e.z + R) / c);
                for (int i = x0; i <= x1; i++) for (int j = z0; j <= z1; j++)
                {
                    var a = grid.at(i, j); if (a == null) continue;
                    for (int n = 0; n < a.Count; n++)
                    {
                        var o = a[n]; if (o == e) continue;
                        double ox = e.x - o.x, oz = e.z - o.z, rr = e.r + o.r, dd = ox * ox + oz * oz;
                        if (dd < rr * rr && dd > 1e-6)
                        {
                            double dl = Math.sqrt(dd), push = ((rr - dl) / dl) * 0.5 * (o.T.mass / (o.T.mass + T.mass)) * 1.6;
                            e.x += ox * push * 0.5; e.z += oz * push * 0.5;
                        }
                    }
                }
            }
            if (T.fly == 0) g.rooms.clamp(e, e.r); else g.rooms.clamp(e, 0.3);

            // 접촉 피해
            if (e.spawnT > 0.3 && !e.under && !T.mine && !T.noTouch && d < e.r + p.r && e.y < T.fly + 0.6 && !(p.stats.flying && T.fly == 0)) // 비행 모드: 지상 적과 부딪혀도 안전
            {
                double dmg = e.state == "charge" ? T.dmg * 1.5 : T.dmg;
                if (p.hurt(dmg * (e.elite ? 1.5 : 1) * this.k.dmg, dx / d, dz / d)) { e.kx -= mx * 6; e.kz -= mz * 6; }
                // 탱크 다리로 대시 들이받기
                if (p.dashT > 0 && p.stats.ram != 0 && e.ramId != p.dashId) { e.ramId = p.dashId; hit(e, p.stats.ram * p.stats.dmgMul, mx, mz, 16); g.hitStop(0.03); }
            }
        }
        // 중간 보스 (체력 바: 가장 먼저 나온 것)
        if (mids.Count > 0)
        {
            keep = this.k.bul;
            var ms = mids; for (int i = 0; i < ms.Count; i++) ms[i].update(dt);
            keep = 1;
            mids = mids.filter((q) => !q.dead);
            var m = mids.Count > 0 ? mids[0] : null;
            g.ui.bossBar(m != null ? Math.max(0.001, m.e.hp / m.e.maxHp) : 0, m == null ? null : mids.Count > 1 ? $"{m.name} 외 {mids.Count - 1}" : m.name);
        }
        updateBoss(dt);
        if (guardian != null) { keep = this.k.bul; guardian.update(dt); keep = 1; if (guardian.dead && !list.some((e) => e.guard == guardian)) guardian.done = true; }
        updateTracks(dt);
        updateStrikes(dt);
        hazards.flush();
        updateBlasts(dt);
        // 처치된 적 정리
        bool any = false; foreach (var e in list) if (e.dead) { any = true; break; }
        if (any) { var live = new List<Enemy>(list.Count); foreach (var e in list) if (!e.dead) live.Add(e); list = live; }
        render(g.time);
    }

    // 다리, 날개, 회전날, 팔: 몸통 행렬에 부위별 회전을 얹는다 (Enemymodels.cs 의 limbs)
    void poseLimbs(EnemyMeshes M, int i, in M4 mat, Enemy e, double time, double scale, V3 tint, double em)
    {
        bool busy = e.charging || e.state == "wind"; double goal = busy ? 1 : 0;
        e.wk = e.wk + (goal - e.wk) * 0.25;   // 예비 동작 정도 (팔 치켜들기, 포신 당기기)
        e.wv = (e.wv + (goal - e.wa) * 0.12) * 0.78; e.wa = e.wa + e.wv;
        double mv = e.mv, gait = e.gait ?? 0;
        for (int q = 0; q < M.limbs.Count; q++)
        {
            var L = M.limbs[q]; var kind = M.kinds[q];
            int n = L.at.Count; double amp = L.amp, step = gait * L.rate / scale;
            for (int k = 0; k < n; k++)
            {
                var a = L.at[k]; double ph = step + a.ph, s = a.s != 0 ? a.s : 1;
                double x = 0, y = a.yaw, z = 0, px = a.p.x, py = a.p.y, pz = a.p.z;
                switch (kind)
                {
                    case LimbKind.leg: { double w = Math.sin(ph) * amp * mv; if (y != 0) { x = w * Math.cos(y); } else x = w; py += Math.max(0, -Math.cos(ph)) * L.lift * mv; break; }
                    case LimbKind.crawl: y += Math.sin(ph) * amp * mv * s; z = Math.max(0, -Math.cos(ph)) * L.lift * mv; break;
                    case LimbKind.flapleg: y += Math.sin(time * L.rate + a.ph + k) * amp * 0.4 * s; z = Math.sin(time * L.rate * 0.7 + k * 1.7) * amp; break;
                    case LimbKind.roll: x = (step + (L.idle != 0 ? time * L.idle : 0)) % TAU; break;
                    case LimbKind.rotor: y = ((time * L.rate * s) + e.seed) % TAU; break;
                    case LimbKind.drill: z = (time * L.rate * (busy ? 3 : 1)) % TAU; break;
                    case LimbKind.flap: z = Math.sin(time * L.rate + a.ph) * amp * s; break;
                    case LimbKind.arm:
                    {
                        // 걸을 때 크게 젓고, 서 있어도 숨쉬듯 오르내리고, 내리칠 때는 용수철(wa)이 지나쳤다 돌아온다
                        bool jaw = amp == 0; double sw = Math.sin(ph), wa = jaw ? e.wk : e.wa;
                        x = sw * amp * 1.7 * mv * (1 - e.wk) + Math.sin(time * 2.4 + e.seed + k * 0.7) * (L.idle != 0 ? L.idle : 0.07) + L.wind * wa;
                        if (!jaw) py += (Math.max(0, -sw) * 0.07 - Math.cos(ph * 2) * 0.03) * mv * a.p.y;
                        z = -s * (0.12 * e.wk + (jaw ? 0 : Math.abs(sw) * 0.08 * mv)); break;
                    }
                    case LimbKind.gun: pz -= amp * e.wk; if (busy) px += Math.sin(time * 70) * 0.012; break;
                }
                L.mesh.setAt(i * n + k, m4.multiply(mat, m4.fromTRS(new V3(px, py, pz), new V3(x, y, z), new V3(L.mirror && s < 0 ? -1 : 1, 1, 1))), tint, em);
            }
        }
    }

    public void render(double time)
    {
        foreach (var M in all) { M.n = 0; M.kin = 0; }
        int na = 0, nb = 0, nm = 0, nt = 0, nd = 0, nl = 0;
        var p = game.player; double blink = 0.82 + 0.18 * Math.sin(time * 22); // 너무 어둡게 꺼지면 예고선이 갈색 줄로 보인다
        var RED = new V3(1 * blink, 0.18 * blink, 0.25 * blink);
        double hotK = 0.5 + 0.5 * Math.sin(time * 22); var AIM = new V3(1, 0.5 + 0.4 * hotK, 0.15 + 0.6 * hotK); // 조준선: 주황 ↔ 밝은 노랑
        // 같은 적이 떼로 몰려오면 고리와 체력 막대가 겹겹이 쌓여 지저분하다: 7기부터는 공격하려는 놈만 고리를 단다
        foreach (var e in list) { e.M ??= meshes[e.type]; if (!e.dead && !e.elite) e.M.kin++; }
        kin.clear(); foreach (var M in all) if (M.kin > 0) kin[M.id] = M.kin;
        foreach (var e in list)
        {
            var T = e.T; var M = e.M; double vis = e.vis ?? 1; bool winding = e.state == "wind", fusing = e.state == "fuse";
            // 발밑 고리: 적이 어디 있는지, 얼마나 큰지 한눈에
            if (!e.under && vis > 0.3 && nm < marker.capacity && e.guard == null && (e.elite || (!T.swarm && ((M.kin > 0 && M.kin < 7) || e.charging || winding || fusing))))
            {
                double r = e.r * 1.25 + 0.12;
                marker.setAt(nm++, m4.fromTRS(new V3(e.x, 0.05, e.z), default, new V3(r, 1, r)), e.elite ? new V3(1, 0.8, 0.2) : new V3(0.75, 0.16, 0.2), 1);
            }
            // 공격 예고
            if (nt < tele.capacity)
            {
                if (winding)
                {
                    // 돌진: 진행 방향으로 붉은 길
                    double yaw = e.cx != null ? Math.atan2(e.cx.Value, e.cz ?? 0) : e.yaw, len = e.type == "brute" ? 8 : 5;
                    if (nl < teleLane.capacity) teleLane.setAt(nl++, m4.fromTRS(new V3(e.x, 0.06, e.z), new V3(0, yaw, 0), new V3(e.r * 2.1, 1, len)), RED, 1);
                }
                else if (e.charging && (T.shoots || e.type == "tank"))
                {
                    // 포격 조준선
                    double yaw = Math.atan2(p.x - e.x, p.z - e.z);
                    tele.setAt(nt++, m4.fromTRS(new V3(e.x, 0.07, e.z), new V3(0, yaw, 0), new V3(0.16, 1, Math.min(14, Math.hypot(p.x - e.x, p.z - e.z) + 1))), AIM, 1);
                }
            }
            // 자폭: 폭발 범위 원
            if (fusing && nd < teleDisc.capacity) teleDisc.setAt(nd++, m4.fromTRS(new V3(e.x, 0.05, e.z), default, new V3(2.2, 1, 2.2)), RED, 1);
            if (M.n >= M.body.capacity) continue; // 강제 소환으로 그릴 칸을 넘으면 그 적은 그리지 않는다 (터지지 않게)
            int i = M.n++;
            double pop = Math.min(1, e.spawnT / 0.25);
            double s = (e.elite ? 1.35 : 1) * (pop < 1 ? pop * (1.3 - 0.3 * pop) : 1) * vis;
            // 크기 0 (막 나타난 적, 숨은 암살자)으로 나누면 원본은 NaN 행렬이 되어 안 보인다. Godot 에는 NaN 을 보내지 않고 크기 0 으로만 숨긴다
            double sd = s != 0 ? s : 1;
            // 정예 특성 고리 (특성마다 하나, 바깥 고리는 반대로 돈다) + 보호막 거품
            if (e.affixes != null && s > 0.01)
            {
                for (int j = 0; j < e.affixes.Count; j++)
                {
                    if (na >= aura.capacity) break;
                    double r = e.r * (1.45 + j * 0.4) * (1 + Math.sin(time * 5 + j) * 0.05);
                    aura.setAt(na++, m4.fromTRS(new V3(e.x, e.y + 0.07 + j * 0.02, e.z), new V3(0, (j != 0 ? -1 : 1) * time * 2.2 + e.seed, 0), new V3(r, 1, r)), AFFIXES[e.affixes[j]].aura, 1);
                }
                if (e.shield > 0 && nb < bubble.capacity)
                {
                    double k = e.shield / e.shieldMax, r = e.r * 1.55;
                    bubble.setAt(nb++, m4.fromTRS(new V3(e.x, e.y + e.r * 0.9, e.z), new V3(0, time, 0), new V3(r, r, r)), new V3(0.3 + 0.2 * k, 0.6 + 0.3 * k, 1), 1);
                }
            }
            double y = e.y, roll = (e.y > T.fly + 0.05) ? e.vy * 0.08 : 0;
            if (T.fly != 0) { y += Math.sin(time * 4 + e.seed) * 0.12; roll = Math.sin(time * 3 + e.seed) * 0.15; }
            if (winding && e.type == "brute") y += Math.abs(Math.sin(e.st * 30)) * 0.05;
            // 맞으면 0.09초 동안 새하얀 실루엣 + 옆으로 퍼졌다 돌아오는 찌그러짐
            double hk = Math.max(0, e.flash) / 0.09, sq = 1 + hk * 0.28;
            // 이동 거리로 걸음을 센다: 실제로 움직인 만큼만 다리가 움직여서 발이 미끄러져 보이지 않는다
            double gd = Math.min(0.6, Math.hypot(e.x - (e.gx ?? e.x), e.z - (e.gz ?? e.z)));
            e.gx = e.x; e.gz = e.z; double gait = (e.gait ?? e.seed) + gd; e.gait = gait; e.mv = e.mv + (Math.min(1, gd * 34) - e.mv) * 0.2;
            double lean = 0;
            if (M.bob != null) { double b = gait * M.bob[0] / sd; y += Math.abs(Math.sin(b)) * M.bob[1] * e.mv * s; roll += Math.sin(b) * M.bob[2] * e.mv; }
            else if (T.fly != 0) lean = e.mv * 0.22;                       // 날것은 나아가는 쪽으로 숙인다
            double ox = 0, oz = 0;
            if (e.rx != 0 && e.type == "roller") { double h = 0.46 * s; y += h - Math.cos(e.rx) * h; double b = -Math.sin(e.rx) * h; ox = Math.sin(e.yaw) * b; oz = Math.cos(e.yaw) * b; }  // 몸 가운데를 축으로 구른다
            var mat = m4.fromTRS(new V3(e.x + ox, y, e.z + oz), new V3(e.rx + lean, e.yaw, roll), new V3(s * sq, s / sq, s * sq));
            bool wind = winding && Math.sin(e.st * 28) > 0, f = e.flash > 0;
            V3 tint = f ? (hk > 0.45 ? new V3(1.9, 1.9, 1.9) : new V3(1.7, 0.85, 0.8)) : e.ice > time ? new V3(0.75, 1.5, 2.3) : wind ? new V3(2.4, 1, 1) : e.elite ? (e.tint ?? new V3(1.35, 1.2, 0.75)) : (e.tint ?? M.btint ?? new V3(1.12, 1.08, 1.12));
            double em = f ? 0.5 : wind ? 0.5 : 0.1;
            M.body.setAt(i, mat, tint, em);
            if (M.limbs.Count > 0) poseLimbs(M, i, mat, e, time, sd, tint, em);
            double glowK = e.charging || winding ? 2.2 : 1;
            double gk = e.exposed ? 1.6 + Math.sin(time * 14) * 0.6 : glowK;
            M.glow.setAt(i, mat, e.elite ? new V3(1.6 * glowK, 1.3 * glowK, 0.4) : new V3(gk, gk, gk), 1);
        }
        foreach (var M in all) { M.body.count = M.n; M.glow.count = M.n; foreach (var q in M.limbs) q.mesh.count = M.n * q.at.Count; }
        aura.count = na; bubble.count = nb;
        marker.count = nm; tele.count = nt; teleDisc.count = nd; teleLane.count = nl;
        marker.dirty = tele.dirty = teleDisc.dirty = teleLane.dirty = true;
    }

    public void clear()
    {
        list = []; pending = []; blasts = []; guardian = null; mids = []; tracks = []; strikes = [];
        hazards.flush();
        if (boss != null) { game.scene.remove(boss.mech.root); boss = null; }
        if (wreck != null) { game.scene.remove(wreck.B.mech.root); wreck = null; }
        warn.visible = false;
        render(0);
    }
}
