// 방의 위험 요소와 부서지는 소품, 특수 방 규칙 (정전, 수축 방어막, 구역 기믹)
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
    public static readonly HashSet<string> ZONE_SPECIAL = ["sandstorm", "press", "resonance", "eruption", "blizzard", "lowgrav"];

    public Game game; public Rooms rooms;
    public Obj<PropInst> inst = new(); public InstancedMesh chev, band;
    public List<HazardArea> list = []; public List<Enemy> props = []; public List<HazardSpot> areas = [];
    public List<HazardStrike> strikes = []; public double? gust;    // gust: 부는 방향 (없으면 null)
    public string special; public double t; public RoomCtx ctx;
    public RoomLook @base; public Light lamp;
    public double dark, rMax, rMin, ringR, ringT, gustT, windA, strikeT, reso, resoKills, freezeT; public bool resoTold, gustWarn, freezeWarn;

    static Geometry flatRing(double inner = 0.86, int seg = 28, V3? color = null) => throw new NotImplementedException();
    static double enemyDmg(Enemy e, double frac) => throw new NotImplementedException();
    static bool onFloor(Enemy e) => throw new NotImplementedException();
    static double segDist(double px, double pz, double ax, double az, double bx, double bz) => throw new NotImplementedException();

    public RoomHazards(Game game, Rooms rooms) { this.game = game; this.rooms = rooms; throw new NotImplementedException(); }
    public void clear() => throw new NotImplementedException();
    public void begin(RoomCtx ctx) => throw new NotImplementedException();
    public void populate(RoomCtx ctx) => throw new NotImplementedException();
    double[] room(RoomCtx ctx, double r, int tries = 60) => throw new NotImplementedException();     // [x, z] 또는 null
    void place(string kind, RoomCtx ctx) => throw new NotImplementedException();
    public Enemy addProp(string kind, double x, double z) => throw new NotImplementedException();    // World.cs 의 엄폐물도 이것 (ctx.cover)
    public void insertProps(Grid grid) => throw new NotImplementedException();
    public void hitProp(Enemy e, double dmg) => throw new NotImplementedException();
    void breakProp(Enemy e) => throw new NotImplementedException();
    void explode(Enemy e) => throw new NotImplementedException();
    public void setupSpecial(string kind) => throw new NotImplementedException();
    public bool outside(double x, double z, double m = 0) => throw new NotImplementedException();
    public void update(double dt) => throw new NotImplementedException();
    void alongCrack(HazardArea h, Action<double, double> fn) => throw new NotImplementedException();
    void harm(Enemy e, double frac, double dx, double dz, double stun = 0, double launch = 0, double knock = 0) => throw new NotImplementedException();
    void updateProps(double dt, bool fight) => throw new NotImplementedException();
    void blockShots() => throw new NotImplementedException();
    void updateSpecial(double dt, bool fight) => throw new NotImplementedException();
    void updateZoneSpecial(double dt, bool fight) => throw new NotImplementedException();
    public void render() => throw new NotImplementedException();
}
