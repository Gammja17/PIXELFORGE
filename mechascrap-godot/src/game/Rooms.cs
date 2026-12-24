// 방 탐험: 구역별 방을 하나씩 생성하고,
// 적 웨이브 → 클리어 → 보상 → 출구 문(다음 방 보상 아이콘) 선택 → 다음 방… → 보스 방.
//
//  런마다 6개 구역 중 3개를 골라 순서를 섞는다 (지난 런의 첫 구역은 피하고, 안 나온 구역을 우선).
//  방마다 레이아웃(world.js)과 구역 위험 요소(hazards.js), 가끔 특수 규칙(정전, 수축 방어막)이 붙는다.
//
//  카메라가 -x,-z 쪽(화면 위)을 바라보므로 먼 벽(W: -x, S: -z)은 높게, 가까운 벽(E, N)은 낮게 만든다.
//  입구는 항상 가까운 쪽, 출구는 먼 쪽 → 플레이어는 화면 위로 전진한다 (하데스식).
//  game/rooms.js 이식
using static MechaScrap.MathUtil;

namespace MechaScrap;

public class RewardDef { public string name, icon, desc; }          // REWARDS, SPECIALS 의 한 줄 (Reward 는 ProgressTypes.cs 의 업적 보상)
public class GimmickDef { public string id, name; }
public class CurveRow(double dens, double densPw, double dmg, double dmgPw, double hp, double hpExp, double swarm, double[] mid, double haz, double troop, double xp, double guard, double bul)
{
    public double dens = dens, densPw = densPw, dmg = dmg, dmgPw = dmgPw, hp = hp, hpExp = hpExp, swarm = swarm, haz = haz, troop = troop, xp = xp, guard = guard, bul = bul;
    public double[] mid = mid;
}
public class RookieDef { public double dmg, survive; public int upTo; public string zone; public string[] ops; }
public class TroopRow(string id, double cost, int n, int plusDepth) { public string id = id; public double cost = cost; public int n = n, plusDepth = plusDepth; }
public class FactionDef { public string name; public string[] troops; }

// 난이도 배율 (rooms.scale 의 결과, en.k). 기본값 = 원본 enemies 생성자의 k. 갈아끼우는 쪽(runhooks, prologue)이 칸을 고친다
public class EnemyScale { public double pw = 1, hp = 1, swarmHp = 1, dmg = 1, dens = 1, xp = 1, bul = 1; public EnemyScale copy() => (EnemyScale)MemberwiseClone(); }
public class PathStep { public string reward, zone, layout, special, op; }          // 지나온 방
public class Prize { public Mesh mesh, glow; public double x, z, y, vy, t; public V3 col; public bool taken; }
public class RoomForce { public string zone, layout, op, special; public bool noSpecial; }   // 디버그. special null = 무작위, noSpecial = 원본의 special: null (없음)

public delegate void EnterFn(string reward, string entrySide = "E", string op = null, string zone = null);

public class Rooms
{
    //  floor: 바닥 무늬, edge: 테두리 벽 (rock | box), music: [곡, 재생 속도], guardian: 수호자 종류
    //  cover: 부서지는 엄폐물, haz: 위험 요소별 기본 개수 (깊이에 따라 늘어난다)
    public static readonly Obj<Zone> ZONES = new() {
      ["desert"] = new() {
        name = "사막 폐허", sun = new() { dir = [0.55, 0.62, 0.35], color = [1, 0.78, 0.62], k = 0.72 }, sky = [0.22, 0.23, 0.38], gnd = [0.17, 0.13, 0.15], fog = [0.09, 0.08, 0.14],
        floor = [[0.62, 0.5, 0.41], [0.56, 0.43, 0.37], [0.5, 0.38, 0.34]], wall = [[0.5, 0.38, 0.34], [0.58, 0.44, 0.37], [0.44, 0.33, 0.32]], stone = [[0.62, 0.58, 0.55], [0.5, 0.47, 0.46]],
        pattern = "noise", edge = "rock", music = ("level1", 1), guardian = "worm", cover = "sandbag", haz = new() { ["mine"] = 4, ["barrel"] = 3 },
      },
      ["factory"] = new() {
        name = "폐공장", sun = new() { dir = [0.4, 0.75, 0.5], color = [0.85, 0.9, 1], k = 0.62 }, sky = [0.24, 0.27, 0.36], gnd = [0.16, 0.16, 0.18], fog = [0.06, 0.07, 0.1],
        floor = [[0.38, 0.4, 0.44], [0.33, 0.35, 0.39], [0.3, 0.31, 0.35]], wall = [[0.36, 0.38, 0.44], [0.3, 0.32, 0.37]], stone = [[0.2, 0.55, 0.55], [0.85, 0.45, 0.2]],
        pattern = "checker", edge = "box", lamp = [1, 0.55, 0.15], music = ("level2", 1), guardian = "crane", cover = "crate", haz = new() { ["belt"] = 2, ["barrel"] = 3, ["elec"] = 1 },
      },
      ["crystal"] = new() {
        name = "수정 협곡", sun = new() { dir = [0.3, 0.8, 0.5], color = [0.72, 0.78, 1], k = 0.66 }, sky = [0.32, 0.31, 0.5], gnd = [0.17, 0.15, 0.26], fog = [0.05, 0.04, 0.1],
        floor = [[0.36, 0.34, 0.5], [0.31, 0.3, 0.46], [0.28, 0.25, 0.41]], wall = [[0.34, 0.32, 0.48], [0.42, 0.38, 0.55]], stone = [[0.45, 0.95, 1], [1, 0.45, 0.9]],
        pattern = "noise", edge = "rock", shards = true, music = ("level3", 1), guardian = "crane", cover = "crystal", haz = new() { ["pylon"] = 2.5, ["mine"] = 1 },
      },
      ["foundry"] = new() {
        name = "용암 주조소", sun = new() { dir = [0.5, 0.6, 0.4], color = [1, 0.74, 0.56], k = 0.72 }, sky = [0.34, 0.25, 0.27], gnd = [0.22, 0.13, 0.12], fog = [0.1, 0.04, 0.03],
        floor = [[0.36, 0.31, 0.32], [0.31, 0.27, 0.29], [0.42, 0.27, 0.22]], wall = [[0.32, 0.28, 0.31], [0.4, 0.34, 0.34]], stone = [[1, 0.45, 0.12], [1, 0.7, 0.2]],
        pattern = "basalt", edge = "rock", embers = true, music = ("level2", 0.92), guardian = "crane", cover = "slag", haz = new() { ["lava"] = 4, ["belt"] = 1, ["barrel"] = 2 },
      },
      ["tundra"] = new() {
        name = "동토 설원", sun = new() { dir = [0.35, 0.7, 0.6], color = [0.85, 0.92, 1], k = 0.7 }, sky = [0.32, 0.36, 0.48], gnd = [0.24, 0.26, 0.32], fog = [0.12, 0.14, 0.2],
        floor = [[0.74, 0.78, 0.85], [0.68, 0.72, 0.8], [0.6, 0.65, 0.75]], wall = [[0.45, 0.52, 0.62], [0.55, 0.62, 0.72], [0.38, 0.42, 0.5]], stone = [[0.6, 0.8, 0.95], [0.75, 0.88, 0.98]],
        pattern = "snow", edge = "rock", music = ("level3", 0.9), guardian = "worm", cover = "iceblock", haz = new() { ["ice"] = 3, ["cryo"] = 2, ["barrel"] = 1 },
      },
      ["orbital"] = new() {
        name = "궤도 정거장", sun = new() { dir = [0.2, 0.9, 0.3], color = [0.8, 0.85, 1], k = 0.48 }, sky = [0.2, 0.22, 0.32], gnd = [0.1, 0.11, 0.16], fog = [0.02, 0.02, 0.05],
        floor = [[0.34, 0.36, 0.42], [0.29, 0.31, 0.37], [0.24, 0.26, 0.31]], wall = [[0.38, 0.4, 0.48], [0.32, 0.34, 0.42]], stone = [[0.3, 0.9, 1], [0.9, 0.35, 1]],
        pattern = "plates", edge = "box", lamp = [0.3, 0.9, 1], space = true, music = ("level1", 1.1), guardian = "crane", cover = "panel", haz = new() { ["elec"] = 2, ["belt"] = 1.5, ["plasma"] = 3 },
      },
    };
    // 런 구성: 깊이 9칸 (0 출격, 2·5 수호자, 8 타이탄). 구역은 3칸씩 (newRun 에서 순서를 고른다)
    public static readonly string[] RUN_ZONES = ["desert", "desert", "desert", "factory", "factory", "factory", "crystal", "crystal", "crystal"];
    public static readonly Obj<RewardDef> REWARDS = new() {
      ["part"] =     new() { name = "부품 캐시", icon = "part", desc = "무기나 모듈 선택" },
      ["system"] =   new() { name = "시스템 튜닝", icon = "system", desc = "능력치 선택" },
      ["supply"] =   new() { name = "보급 상자", icon = "supply", desc = "수리 + 경험치" },
      ["xp"] =       new() { name = "데이터 코어", icon = "xp", desc = "대량 경험치" },
      ["elite"] =    new() { name = "정예 부대", icon = "elite", desc = "강적 + 부품" },
      ["cargo"] =    new() { name = "황금 수송선", icon = "cargo", desc = "경험치 + 정비 포인트" },
      ["guardian"] = new() { name = "구역 수호자", icon = "boss", desc = "중간 보스 + 부품" },
      ["workshop"] = new() { name = "정비 드론 기지", icon = "workshop", desc = "부품 강화, 분해, 수리" },
      ["boss"] =     new() { name = "최종 보스", icon = "boss", desc = "최종 보스" },
      ["start"] =    new() { name = "출격", icon = "part", desc = "" },
    };
    // 특수 방: 일반 전투 방(깊이 2부터)에 가끔 붙는다. 버티면 정비 포인트 +1
    public static readonly Obj<RewardDef> SPECIALS = new() {
      ["dark"] =  new() { name = "정전 구역", icon = "i_dark", desc = "정전! 주위만 보인다" },
      ["storm"] = new() { name = "수축 방어막", icon = "i_area", desc = "붉은 고리 안으로!" },
      ["sandstorm"] = new() { name = "모래 폭풍", icon = "i_wind", desc = "돌풍에 모두 밀린다!" },
      ["press"] =     new() { name = "압착 라인", icon = "i_warn", desc = "노란 표식을 피하라!" },
      ["resonance"] = new() { name = "공명 수정", icon = "power", desc = "처치할수록 번개가 찬다!" },
      ["eruption"] =  new() { name = "분화 구역", icon = "i_warn", desc = "붉은 표식을 피하라!" },
      ["blizzard"] =  new() { name = "눈보라", icon = "i_snow", desc = "한파에 적이 언다!" },
      ["lowgrav"] =   new() { name = "저중력 구역", icon = "i_fly", desc = "저중력! 적이 멀리 날아간다" },
    };
    // 구역마다 고유 기믹 방 (그 구역에서만 나온다)
    public static readonly Obj<GimmickDef> ZONE_GIMMICK = new() {
      ["desert"] = new() { id = "sandstorm", name = "모래 폭풍" }, ["factory"] = new() { id = "press", name = "압착 라인" }, ["crystal"] = new() { id = "resonance", name = "공명 수정" },
      ["foundry"] = new() { id = "eruption", name = "분화 구역" }, ["tundra"] = new() { id = "blizzard", name = "눈보라" }, ["orbital"] = new() { id = "lowgrav", name = "저중력" },
    };

    // ---- 난이도 곡선 ----
    //  초반은 무쌍(적고 약하고, 빨리 크는 만큼 적이 따라 크지 않는다) → 깊이 3부터 새 위협을 하나씩 → 6부터 전부, 탄막 최대치.
    //  깊이 0 = 출격 방(전투 없음), 2·5 = 수호자, 8 = 타이탄. 위협 등급/파일럿(runhooks.js)은 이 결과 위에 곱한다.
    //  pw = 전력 지수 power() (시작 1, 방 1 끝 ~2, 깊이 4 ~4-6, 타이탄 ~8-14). pw' = pw - 1
    //
    //  깊이 | 물량 dens       | 피해 dmg        | 체력 hp      | 중간 보스 / 보스 탄 | 새로 나오는 적 / 규칙
    //   1   | 0.70 + 0.03·pw' | 0.55            | 1.0 · pw^.30 | 없음                | 벌레, 정찰 드론, 자폭 드론(1~2기씩). 정예 1기(특성 없음). 위험 요소 적게
    //   2   | 수호자 + 벌레   | 0.60            | 1.4 · pw^.35 | 수호자 탄 45%       | 첫 수호자: 체력 ×1.05
    //   3   | 0.95 + 0.07·pw' | 1.00 + 0.01·pw' | 2.0 · pw^.45 | 1 (탄 75%)          | 첫 중간 보스(나선/하이브/박격), 경전차(단발), 돌격, 분열. 정예 특성 1개
    //   4   | 1.05 + 0.09·pw' | 1.10 + 0.02·pw' | 2.6 · pw^.55 | 1 (+35% 둘째, 90%)  | 방패, 저격, 중장 메카, 회전 포대, 총 든 드론, 중간 보스 6종 전부. 특수 방
    //   5   | 수호자 + 물량   | 1.10 + 0.03·pw' | 3.1 · pw^.62 | 수호자 탄 60%       | 두 번째 수호자: 체력 ×1.3
    //   6   | 1.30 + 0.13·pw' | 1.50 + 0.04·pw' | 4.0 · pw^.70 | 2                   | 암살, 지뢰 부설, 수리 드론. 정예 특성 2개, 포격 부채꼴 최대, 대규모 접근 3회
    //   7   | 1.50 + 0.15·pw' | 1.70 + 0.05·pw' | 4.8 · pw^.76 | 2 (+35% 셋째)       | 전부, 위험 요소 최대
    //   8   | 타이탄 + 물량   | 1.70 + 0.05·pw' | 타이탄 공식  | -                   | 타이탄 → MK-II (가장 높은 벽)
    //  맞춘 목표 (보조 없는 자동 조종, 맞을 공격의 80% 를 피하는 사람 흉내): 한 판 6~9분, 멈춤(카드/장착/상자) 25초에 한 번쯤,
    //  수호자 30~90초, 최종 보스 60~120초. 보스 전에는 거의 안 죽고 최종 보스에서 절반쯤 진다. 경험치 배율 xp 는 1.05 → 0.6 으로 내려간다
    //  물량 상한 2.4. 떼거리 체력 = swarm · pw^(e/2). 중간 보스 체력 = 1500 · mid[0] · pw^mid[1].
    //  bul = 수호자/중간 보스 탄을 고르게 솎아 내고 남기는 비율 (틈이 넓어진다, enemies.shoot)
    //  첫 두 판(game.rookieRun, tutorial.js): 첫 구역은 사막(수호자 = 샌드웜/거미), 첫 방은 섬멸전이나 짧은 방어선(28초),
    //  깊이 2 까지 적 피해 x0.7. 표 자체는 그대로 (ROOKIE)
    public static readonly CurveRow[] CURVE = [
        //     dens  dPw   dmg   mPw   hp   hpE   swarm mid         haz   troop xp    guard bul
        //      dens  dPw   dmg   mPw   hp   hpE   swarm mid         haz   troop xp    guard bul
        /* 0 */ new(0.7, 0.03, 0.55, 0, 1.0, 0.3, 1.0, [1.2, 0.4], 0, 0, 1.2, 1, 1),
        /* 1 */ new(0.7, 0.03, 0.55, 0, 1.0, 0.3, 1.0, [1.2, 0.4], 0.35, 0.1, 1.05, 1, 1),
        /* 2 */ new(0.8, 0.04, 0.6, 0, 1.4, 0.35, 1.3, [1.5, 0.4], 0.3, 0.12, 0.9, 1.05, 0.45),
        /* 3 */ new(0.95, 0.07, 1.0, 0.01, 2.0, 0.45, 1.7, [2.3, 0.45], 0.65, 0.16, 0.95, 1, 0.75),
        /* 4 */ new(1.05, 0.09, 1.1, 0.02, 2.6, 0.55, 2.1, [3.2, 0.55], 0.85, 0.2, 0.9, 1, 0.9),
        /* 5 */ new(1.2, 0.11, 1.1, 0.03, 3.1, 0.62, 2.5, [3.8, 0.6], 0.6, 0.2, 0.8, 1.3, 0.6),
        /* 6 */ new(1.3, 0.13, 1.5, 0.04, 4.0, 0.7, 2.9, [4.6, 0.65], 1.05, 0.25, 0.7, 1, 1),
        /* 7 */ new(1.5, 0.15, 1.7, 0.05, 4.8, 0.76, 3.3, [5.4, 0.7], 1.2, 0.3, 0.65, 1, 1),
        /* 8 */ new(1.6, 0.15, 1.4, 0.04, 5.2, 0.8, 3.6, [5.6, 0.7], 0.6, 0.3, 0.6, 1, 1),
    ];
    public static readonly RookieDef ROOKIE = new() { dmg = 0.7, upTo = 2, survive = 28, zone = "desert", ops = ["horde", "survive"] };
    public static CurveRow curveAt(double depth) => CURVE[Math.max(0, Math.min(CURVE.Length - 1, (int)depth))];

    // 처음 나오는 깊이 (스폰 조건). 위 표의 '새로 나오는 적' 칸과 같다
    // 역할 있는 적은 초반부터 하나씩 섞어서 컨셉을 보여준다 (처음 만나면 소개 카드)
    public static readonly Obj<int> FIRST = new() { ["tank"] = 1, ["charger"] = 1, ["splitter"] = 2, ["shield"] = 2, ["leech"] = 2, ["sniper"] = 3, ["brute"] = 3, ["spinner"] = 3, ["grappler"] = 3, ["gunDrone"] = 4, ["assassin"] = 4, ["miner"] = 3, ["medic"] = 4, ["amp"] = 4, ["buzzer"] = 2, ["roller"] = 3, ["rocketeer"] = 4 };

    // 역할 기체 스폰 표: [종류, 물량 비용, 마리 수, 이 깊이부터 +1]. 등장 깊이는 FIRST
    public static readonly TroopRow[] TROOPS = [
        new("charger", 3, 1, 6), new("splitter", 2.5, 2, 6), new("shield", 3, 1, 6), new("sniper", 3.5, 1, 7),
        new("buzzer", 2.6, 1, 5), new("roller", 3.2, 1, 7), new("rocketeer", 4, 1, 8),
        new("miner", 3, 1, 9), new("assassin", 3.5, 1, 7), new("medic", 4, 1, 9),
        new("grappler", 3.5, 1, 7), new("leech", 1.2, 3, 6), new("amp", 4.5, 1, 99),
    ];
    // 구역 세력: 구역마다 자주 나오는 역할 적 (같은 적 구성이 반복되지 않고 구역마다 성격이 다르게)
    public static readonly Obj<FactionDef> FACTIONS = new() {
      ["desert"] =  new() { name = "고철 약탈단", troops = ["splitter", "roller", "buzzer", "grappler"] },
      ["factory"] = new() { name = "공장 경비대", troops = ["shield", "amp", "buzzer", "miner"] },
      ["crystal"] = new() { name = "수정 공명체", troops = ["sniper", "assassin", "leech"] },
      ["foundry"] = new() { name = "주조소 중장대", troops = ["charger", "rocketeer", "roller", "shield"] },
      ["tundra"] =  new() { name = "설원 저격대", troops = ["sniper", "medic", "rocketeer", "leech"] },
      ["orbital"] = new() { name = "궤도 방위군", troops = ["assassin", "amp", "buzzer", "medic"] },
    };
    public const double DOOR_HALF = 2.2;
    public static readonly Obj<int[]> SIDE = new() { ["W"] = [-1, 0], ["S"] = [0, -1], ["E"] = [1, 0], ["N"] = [0, 1] }; // 방향 → (x, z) 부호

    // 런 구역 순서: 지난 런의 첫 구역은 피하고, 지난 런에 안 나온 구역에 가중치 3
    public static List<string> pickZones(int seed) => throw new NotImplementedException();

    // ---- 방 ----
    public Game game;
    public List<Mesh> meshes = []; public List<RoomAnim> anims = []; public double animT;
    public List<Collider> colliders = [];
    public List<DoorInfo> doors = []; public DoorInfo entry;
    public List<Light> lights = [];
    public double hx = 12, hz = 12;                                 // 방의 반 크기
    public List<string> zones;                                      // 이번 런의 구역 3개
    public Flow flow; public RoomHazards hazards;
    public RoomForce force = new();                                 // 디버그: new() { zone = "tundra", layout = "ring", special = "dark" }
    public Geometry barGeo;
    public object pathCuts;                                         // ensurePaths 의 결과 (검사용)
    // ---- 런 ----
    public int depth; public bool shopped; public List<PathStep> path = []; public int seed;
    public string lastLayout, lastSpecial, lastOp, bossKind, lastZone;
    public string zone, reward, op, special, layout;                // 지금 방
    public Prize prize;
    public string phase;                                            // fight | reward | clear | exits | tut
    // ---- 전투 진행 ----
    public int waves;                                               // 아직 안 나온 최종 보스 수 (원본의 [{ boss: true }] 길이)
    public double waveT, duration, roomT, acc;
    public HashSet<string> marks = [];                              // 한 번만 할 일: "0.38"(숫자는 str()), "e0.3", "m0.45", "c0", "cp0" ...
    public bool bossOn, guardOn, waitMid, told;
    public List<double> midAt = []; public double k0; public Obj<double> dmg0;
    // ---- 작전 상태 (Ops.cs) ----
    public double target; public List<ControlPoint> points = []; public int cp; public List<ControlMeshes> cpMesh = []; public bool cpSlow;
    public List<Enemy> beacons = []; public int bDead, total, spawned, mids, alive; public int midDone; public double nextT;
    public int caught, cargoTotal; public List<Enemy> cargoes = [];

    // 갈아끼우는 메서드
    public EnterFn enter;                                           // tutorial, resume, runhooks, telemetry
    public Action<double> update;                                   // tutorial
    public Action openDoors;                                        // tutorial
    public Func<EnemyScale> scale;                                  // runhooks, prologue
    public Func<List<double>> planMids;                             // runhooks

    public Rooms(Game game)
    {
        this.game = game;
        enter = _enter; update = _update; openDoors = _openDoors; scale = _scale; planMids = _planMids;
        throw new NotImplementedException();
    }
    public int last => RUN_ZONES.Length - 1;
    public bool rookie => game.rookieRun;                           // 첫 두 판 (위 ROOKIE)
    public string zoneAt(double depth) => throw new NotImplementedException();

    // ---- 난이도 ----
    public double power() => throw new NotImplementedException();
    EnemyScale _scale() => throw new NotImplementedException();
    public double midHp(double pw) => throw new NotImplementedException();
    public double guardHp() => throw new NotImplementedException();

    public void newRun() => throw new NotImplementedException();
    public List<string> rollExits(int depth) => throw new NotImplementedException();
    public void clear() => throw new NotImplementedException();
    public Mesh addMesh(Geometry geo, Material mat) => throw new NotImplementedException();
    public void addAnim(Geometry geo, Geometry glow, V3 pos, Action<RoomAnim, double, double> fn) => throw new NotImplementedException();
    void poseAnim(RoomAnim o, double dt) => throw new NotImplementedException();
    void _enter(string reward, string entrySide = "E", string op = null, string zone = null) => throw new NotImplementedException();
    void dmgReport() => throw new NotImplementedException();
    public Material glowMat(double opacity = 1) => throw new NotImplementedException();
    public (double k, string text, string icon)? opInfo() => throw new NotImplementedException();
    public List<Pin> pins() => throw new NotImplementedException();
    V3 floorColor(Zone Z, V3 c, int depth, double cs) => throw new NotImplementedException();

    // ---- 물량 ----
    public void stream(double dt, double mul, bool swarmOnly = false) => throw new NotImplementedException();
    public void surge() => throw new NotImplementedException();
    public void surgeAt(double cx, double cz, double rad) => throw new NotImplementedException();
    public void spawnElite() => throw new NotImplementedException();
    List<double> _planMids() => throw new NotImplementedException();
    public void spawnMid() => throw new NotImplementedException();
    public void spawnPrize() => throw new NotImplementedException();
    void _openDoors() => throw new NotImplementedException();
    void _update(double dt) => throw new NotImplementedException();
    void claimPrize() => throw new NotImplementedException();
    public double[] spawnSpot(double minD = 6) => throw new NotImplementedException();               // [x, z] 또는 null
    public void clamp(Body o, double r, bool isPlayer = false) => throw new NotImplementedException();   // 벽, 문, 구조물 밖으로 밀어낸다 (o.x, o.z 를 고친다)
}
