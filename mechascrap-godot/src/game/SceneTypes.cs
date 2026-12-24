// 방/배경/적 모델이 함께 쓰는 자료형. 원본(rooms.js, world.js, scenery.js, hazards.js, enemymodels.js, hangar.js)에서는 즉석 객체였던 것들
namespace MechaScrap;

// ---- 구역 (rooms.js ZONES 표의 한 줄) ----
/// 햇빛 { dir, color, k }
public class ZoneSun { public V3 dir, color; public double k; }
/// 구역. floor: 바닥 무늬, edge: 테두리 벽 (rock | box), music: [곡, 재생 속도], guardian: 수호자 종류
///  cover: 부서지는 엄폐물, haz: 위험 요소별 기본 개수 (깊이에 따라 늘어난다)
public class Zone
{
    public string name;
    public ZoneSun sun;
    public V3 sky, gnd, fog;
    public V3[] floor, wall, stone;
    public string pattern, edge, guardian, cover;
    public V3? lamp;                               // factory, orbital 만
    public bool shards, embers, space;             // 없으면 false
    public (string name, double rate) music;
    public Obj<double> haz;
}

// ---- 방 배치 ----
/// 원형 충돌체. 여러 곳이 같은 것을 함께 가리킨다 (prop.col 등) → 클래스
public class Collider
{
    public double x, z, r;
    public bool block;                             // 적 탄을 막는다
    public bool prize;                             // 보상 상자 자리
    public object prop;                            // 부서지는 소품 (hazards.js addProp 의 e). 아니면 null
}

/// 문. rooms.doors / rooms.entry
public class DoorInfo
{
    public string side, reward, op, zone;          // side: W | S | E | N, zone: 구역 경계의 갈림길에서만
    public bool open, entry;
    public double fade, x, z;
    public Mesh barrier;
}

/// 움직이는 장식 (rooms.addAnim): fn(o, t, dt) 이 position/rotation/scale 을 바꾼다
public class RoomAnim
{
    public V3 position, rotation, scale = [1, 1, 1];
    public Action<RoomAnim, double, double> fn;
    public List<Mesh> m = [];
}

/// ctx.ok(x, z, 여유 = 0.6)
public delegate bool OkFn(double x, double z, double m = 0.6);

/// rooms.enter 가 만들어 배치(world.js), 구역 세트(scenery.js), 위험 요소(hazards.js)에 넘기는 것
public class RoomCtx
{
    public Rng R;
    public double hx, hz;
    public string zone;                            // 구역 id
    public Zone Z;
    public int depth;
    public string reward;
    public Geometry geo, glow;
    public List<Collider> colliders;
    public List<Light> lights;
    public int? nProps;                            // null = 배치에 따라 무작위
    public double? hazMul;                         // null = hazards 기본값
    public bool landmark;
    public Action<Geometry, Geometry, V3, Action<RoomAnim, double, double>> anim;   // (geo, glow, 위치, fn). geo/glow 는 null 가능
    public Action<double, double> cover;           // (x, z) 에 엄폐물
    public OkFn ok;                                // buildLayout 이 채운다
}

/// styleFor(ctx) 가 돌려주는 구역 세트
public class RoomStyle
{
    public Action<double, double, double, double, double> piece;   // (x, z, yaw, len, h) 벽 한 칸
    public Action<double, double, double> pillar;                  // (x, z, h)
    public Action<double, double>[] props;                         // (x, z)
    public Action<double, double> landmark;                        // (x, z)
    public Action decals;
    public Action<double, double, double, V3?, double> rock;       // (x, z, r, 색 | null, 납작함 0.8)
}

// ---- 적 모델 (enemymodels.js) ----
/// 부위를 붙이는 자리. 원본에 없던 값은 0: s 는 `a.s || 1` 로 읽는다 (0 이면 1)
public class LimbAt { public V3 p; public double yaw, s, ph; }
/// 따로 움직이는 부분. kind: leg | crawl | flapleg | roll | rotor | drill | flap | arm | gun. 없는 값은 0
public class Limb
{
    public Geometry geo;
    public string kind;
    public List<LimbAt> at;
    public double rate, amp, lift, wind, idle;     // idle: `L.idle || 0.07` (0 이면 기본값)
    public bool mirror;
    public InstancedMesh mesh;                     // enemies.js 가 만들어 붙인다
    public Limb copy() => (Limb)MemberwiseClone(); // { ...q }
}
/// 적 모델 { g 몸통, glow 발광, limbs, bob [걸음 배율, 들썩임, 좌우 기울임] | null }
public class EnemyModel
{
    public Geometry g, glow;
    public List<Limb> limbs = [];
    public double[] bob;
}

// ---- 격납고 (hangar.js buildHangar 의 결과) ----
/// 격납고의 움직이는 부분. fn 이 null 이면 update 가 직접 움직인다
public class HangarAnim { public V3 position, rotation; public List<Mesh> m = []; public Action<HangarAnim, double> fn; }
public partial class HangarProps
{
    public HangarAnim drone;
    public List<Light> lights;
    public Action<bool> show;                      // show(on)
    // update(double t, double dt, Fx fx) 는 Hangar.cs 에 (Fx 가 있어야 컴파일되므로)
}
