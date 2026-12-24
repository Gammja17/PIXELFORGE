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
using static MechaScrap.Ops;
using static MechaScrap.World;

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
    public static List<string> pickZones(int seed)
    {
        var R = rng(seed ^ 0x2545f491); var ids = ZONES.keys;
        List<string> last = [];
        try { last = JSON.arr(JSON.parse(localStorage.getItem("mechaforge.zones") ?? "[]")).map((z) => z as string); } catch { /* 저장 불가 환경 */ }
        List<string> @out = [];
        while (@out.length < 3)
        {
            var pool = ids.filter((z) => !@out.includes(z) && !(@out.length == 0 && last.length > 0 && z == last[0]));
            var w = pool.map((z) => last.includes(z) ? 1.0 : 3.0);
            double r = R.Next() * w.reduce((a, b) => a + b, 0.0); int i = 0;
            while (i < pool.length - 1 && r > w[i]) r -= w[i++];
            @out.push(pool[i]);
        }
        try { localStorage.setItem("mechaforge.zones", JSON.stringify(JSON.from(@out))); } catch { /* 무시 */ }
        return @out;
    }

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
        zones = RUN_ZONES.filter((z, i) => i % 3 == 0);
        flow = new Flow();
        hazards = new RoomHazards(game, this);
        // 문 차단막 / 보상 오브젝트 공용 지오메트리
        var bar = new Geometry();
        for (int i = -2; i <= 2; i++) bar.merge(Geometry.box(0.08, 2.2, 0.08), [0, 0, i * 0.85]);
        bar.merge(Geometry.box(0.06, 0.08, 4.2), [0, 0.7, 0]);
        bar.merge(Geometry.box(0.06, 0.08, 4.2), [0, 1.5, 0]);
        barGeo = bar;
    }
    public int last => RUN_ZONES.Length - 1;
    public bool rookie => game.rookieRun;                           // 첫 두 판 (위 ROOKIE)
    public string zoneAt(double depth) => zones[Math.min(zones.length - 1, Math.floori(Math.max(0, depth) / 3))];

    // ---- 난이도 ----
    // 플레이어 전력 지수 (시작 = 1): 레벨, 무기 수/레벨/진화, 화력 배율
    public double power()
    {
        var g = game; var ws = g.weapons?.list ?? [];
        double wp = ws.reduce((s, w) => s + (w.level != 0 ? w.level : 1) + (w.evo ? 4 : 0), 0.0);
        double gp = g.power != 0 ? g.power : 1, dm = g.player?.stats?.dmgMul ?? 0;
        return Math.max(1, (1 + (gp - 1) * 0.05 + Math.max(0, wp - 1) * 0.08) * (dm != 0 ? dm : 1));
    }
    // 깊이 × 전력 → 적 체력/피해/물량 배율 (위 CURVE 표). 전력 보정은 초반엔 거의 없고 깊을수록 세진다
    //  (떼거리는 덜 단단해지고 더 많아진다). xp: 적 경험치 배율 (초반 빠른 성장)
    EnemyScale _scale()
    {
        int d = Math.max(0, depth); double pw = power(); var C = curveAt(d); double p1 = pw - 1;
        return new EnemyScale
        {
            pw = pw,
            hp = C.hp * Math.pow(pw, C.hpExp),
            swarmHp = C.swarm * Math.pow(pw, C.hpExp * 0.5),
            dmg = rookie && d <= ROOKIE.upTo ? (C.dmg + p1 * C.dmgPw) * ROOKIE.dmg : C.dmg + p1 * C.dmgPw,
            dens = Math.min(2.4, C.dens + p1 * C.densPw),
            xp = C.xp, bul = C.bul,
        };
    }
    // 중간 보스 체력 배율 (Midbosses.cs), 수호자 체력 배율 (Guardians.cs)
    public double midHp(double pw) { var mid = curveAt(depth).mid; return mid[0] * Math.pow(pw, mid[1]); }
    public double guardHp() => curveAt(depth).guard;

    public void newRun()
    {
        depth = -1; shopped = false; path = []; seed = (int)(Math.random() * 1e9); zones = pickZones(seed);
        if (rookie && zones[0] != ROOKIE.zone) zones = new List<string> { ROOKIE.zone }.concat(zones.filter((z) => z != ROOKIE.zone)).slice(0, 3);
        lastLayout = null; lastSpecial = null;
        // 최종 보스: 첫 출격은 타이탄, 그다음부터 지난번과 다른 보스 (Enemies.cs FINAL_BOSSES)
        string last = null; try { last = localStorage.getItem("mechaforge.boss"); } catch { /* 무시 */ }
        double runs = game.meta?.data?.life?.runs ?? 0; var ids = Enemies.FINAL_BOSSES.keys.filter((k) => k != last);
        bossKind = runs < 1 ? "titan" : ids[(int)(Math.random() * ids.length)];
        try { localStorage.setItem("mechaforge.boss", bossKind); } catch { /* 무시 */ }
    }

    // 다음 방 후보 (문 2개까지)
    public List<string> rollExits(int depth)
    {
        var R = rng(seed + depth * 77);
        if (depth + 1 >= last) return ["boss"];
        if (depth + 1 == 2 || depth + 1 == 5) return ["guardian"];
        List<string> pool = ["part", "part", "system", "supply", "xp", "elite"];
        if (depth >= 1) pool.push("cargo"); // 정비 기지는 4번째 방에서, 안 들렀으면 7번째 방에서 한 번 더 고를 수 있다 (판마다 한 번)
        if (depth <= 1) pool.splice(pool.indexOf("elite"), 1);
        int n = depth == 0 || (depth + 1) % 3 == 0 ? 2 : R.Next() < 0.75 ? 2 : 1; // 구역 경계에서는 갈림길 2개
        List<string> @out = [];
        if (depth == 3 || (depth == 6 && !shopped)) @out.push("workshop");
        while (@out.length < n) { var r = R.pick(pool); if (!@out.includes(r)) @out.push(r); }
        return @out;
    }
    public void clear()
    {
        foreach (var m in meshes) { game.scene.remove(m); if (m.geometry != barGeo) m.geometry.dispose(); }
        meshes = []; anims = []; colliders = []; doors = [];
        hazards.clear();
        flow.solid = null; flow.ready = false;
    }
    public Mesh addMesh(Geometry geo, Material mat) { var m = game.scene.add(new Mesh(geo, mat)); meshes.push(m); return m; }
    // 움직이는 장식 (Scenery.cs): 일반 부분과 빛나는 부분을 같은 자세로
    public void addAnim(Geometry geo, Geometry glow, V3 pos, Action<RoomAnim, double, double> fn)
    {
        var o = new RoomAnim { position = pos, rotation = [0, 0, 0], scale = [1, 1, 1], fn = fn, m = [] };
        if (geo != null) o.m.push(addMesh(geo, new Material()));
        if (glow != null) o.m.push(addMesh(glow, new Material { emissive = 0.9, castShadow = false }));
        anims.push(o); poseAnim(o, 0);
    }
    void poseAnim(RoomAnim o, double dt) { o.fn(o, animT, dt); foreach (var m in o.m) { m.position = o.position; m.rotation = o.rotation; m.scale = o.scale; } }
    // ---- 방 만들기 ----
    void _enter(string reward, string entrySide = "E", string op = null, string zone = null)
    {
        var g = game; var sc = g.scene;
        clear();
        this.depth++;
        int depth = this.depth;
        if (!string.IsNullOrEmpty(zone) && ZONES.has(zone)) { int zi = depth / 3; if (zi < zones.length) zones[zi] = zone; else zones.push(zone); } // 갈림길에서 고른 다음 구역 (깊이는 0 이상: 정수 나눗셈 = floor)
        string zoneId = force.zone ?? zoneAt(depth);
        var Z = ZONES[zoneId];
        this.zone = zoneId; this.reward = reward;
        if (reward == "workshop") shopped = true;
        var R = rng(seed + depth * 131 + 7);
        bool boss = reward == "boss";
        bool big = boss || reward == "guardian";
        bool combat = reward is "part" or "system" or "supply" or "xp" or "elite" or "cargo";
        // 작전 (Ops.cs): 문에서 정해 온 것, 없으면 여기서 고른다
        if (rookie && depth == 1 && combat && !ROOKIE.ops.includes(op)) op = R.pick(ROOKIE.ops);
        this.op = combat ? (force.op ?? op ?? pickOp(reward, depth, R, [lastOp])) : null;
        lastOp = this.op;
        this.hx = big ? 16 : R.range(15, 18); this.hz = big ? 16 : R.range(15, 18);
        if (reward == "workshop" || reward == "start") { this.hx = 9; this.hz = 9; }
        double hx = this.hx, hz = this.hz;
        // 특수 방 (연속으로는 안 나온다). 수축 방어막은 막힌 구조물이 없는 방에서만
        string special = force.special; bool anySpecial = force.special == null && !force.noSpecial; // anySpecial: 원본의 force.special === undefined (무작위)
        if (anySpecial && this.op == "survive" && depth >= 4 && lastSpecial == null && R.Next() < 0.3) special = R.Next() < 0.5 ? "dark" : "storm";
        // 구역 기믹: 전투 방이면 구역마다 한 번은 꼭 (구역 둘째 방), 그 밖에도 가끔
        else if (anySpecial && combat && depth >= 1 && lastSpecial == null && ZONE_GIMMICK.has(zoneId) && this.op != "duel" && ((depth >= 3 && depth % 3 == 1) || R.Next() < 0.25)) special = ZONE_GIMMICK[zoneId].id;
        this.special = special; lastSpecial = special;
        string layout = force.layout ?? pickLayout(R, reward, lastLayout);
        if (special == "storm" && layout is not ("open" or "pillars")) layout = R.Next() < 0.5 ? "open" : "pillars";
        this.layout = lastLayout = layout;
        path.push(new PathStep { reward = reward, zone = zoneId, layout = layout, special = special, op = this.op });

        // 조명
        sc.sun.direction = Z.sun.dir; sc.sun.color = Z.sun.color; sc.sun.intensity = Z.sun.k;
        sc.ambientSky = Z.sky; sc.ambientGround = Z.gnd; sc.skyColor = sc.fog.color = Z.fog;
        lights = [];

        // 출구 문 (먼 벽: W, S), 입구 문 (가까운 벽)
        var exits = rollExits(depth);
        List<string> farSides = exits.length == 1 ? [R.Next() < 0.5 ? "W" : "S"] : ["W", "S"];
        List<string> taken = [this.op];
        doors = exits.map((rw, i) => { var o = rookie && depth == 0 ? ROOKIE.ops[i % 2] : pickOp(rw, depth + 1, R, taken); taken.push(o); return new DoorInfo { side = farSides[i], reward = rw, op = o, open = false, fade = 0 }; });
        // 구역 경계: 문마다 다른 구역으로 이어진다 (경로 분기). 정해 둔 다음 구역 + 아직 안 간 구역 하나
        if ((depth + 1) % 3 == 0 && depth + 1 < last && doors.length >= 2)
        {
            int idx = (depth + 1) / 3; var used = zones.slice(0, idx); // 나누어떨어진다
            string next = idx < zones.length ? zones[idx] : null, plan = next != null && !used.includes(next) ? next : null;
            var pool = ZONES.keys.filter((z) => !used.includes(z) && z != plan);
            string a = plan ?? R.pick(pool); var rest = pool.filter((z) => z != a); List<string> cand = [a, rest.length > 0 ? R.pick(rest) : a];
            if (R.Next() < 0.5) cand.reverse();
            doors.forEach((d, i) => { d.zone = cand[i % 2]; });
        }
        entry = new DoorInfo { side = entrySide, reward = null, open = false, entry = true, fade = 0 };

        // 바닥
        double S = Math.max(hx, hz) * 2 + 34;
        var floor = Geometry.grid(S, S, 48, 48, (_, _) => 0, (c, _) => floorColor(Z, c, depth, S / 48));
        // 방 경계에 가장 가까운 격자선을 경계에 딱 맞춘다 (가장자리가 톱니처럼 깨지지 않게)
        double cs = S / 48; double line(double h) => Math.round((h + S / 2) / cs) * cs - S / 2; double lx = line(hx), lz = line(hz);
        void snapEdge(int k, double l, double h) { if (Math.abs(Math.abs(floor.pos[k]) - l) < 1e-3) floor.pos[k] = Math.sign(floor.pos[k]) * h; }
        for (int i = 0; i < floor.pos.length; i += 3) { snapEdge(i, lx, hx); snapEdge(i + 2, lz, hz); }
        addMesh(floor, new Material());

        Geometry geo = new(), glow = new();
        V3 pick(V3[] a) => a[(int)(R.Next() * a.Length)];
        void rock(double x, double z, double r, V3? col = null) => geo.merge(Geometry.icosphere(r, 0, col ?? pick(Z.wall), jitter: 0.3, seed: (int)(R.Next() * 1e6), squashY: 0.8), [x, r * 0.3, z], [0, R.Next() * 6, 0]);
        var allDoors = doors.concat([entry]);
        DoorInfo doorAt(string side) => allDoors.find((d) => d.side == side);

        // 테두리 벽: 문 자리를 비우고 한 줄로 채운다. far = 높게, near = 낮게
        void wallLine(string side)
        {
            int sx = SIDE[side][0], sz = SIDE[side][1]; bool far = side == "W" || side == "S"; double len = sx != 0 ? hz : hx; var door = doorAt(side);
            for (double t = -len - 1.5; t <= len + 1.5; t += far ? 1.6 : 2.2)
            {
                if (door != null && Math.abs(t) < DOOR_HALF + 0.6) continue;
                double x = sx != 0 ? sx * (hx + 0.8) : t, z = sz != 0 ? sz * (hz + 0.8) : t;
                if (Z.edge == "box")
                {
                    double h = far ? R.range(2.4, 3.2) : R.range(0.5, 0.8);
                    geo.merge(Geometry.box(sx != 0 ? 1 : 1.7, h, sx != 0 ? 1.7 : 1, pick(Z.wall)), [x, 0, z]);
                    if (far && R.Next() < 0.3) glow.merge(Geometry.box(0.25, 0.18, 0.25, Z.lamp), [x - sx * 0.55, h - 0.5, z - sz * 0.55]);
                    if (far && R.Next() < 0.4) geo.merge(Geometry.cylinder(0.12, 0.12, h + 0.6, 5, [0.25, 0.27, 0.3]), [x - sx * 0.6, 0, z - sz * 0.6]);
                    if (Z.space && far && R.Next() < 0.25) glow.merge(Geometry.box(sx != 0 ? 0.06 : 1.2, 0.5, sx != 0 ? 1.2 : 0.06, [0.5, 0.7, 1]), [x - sx * 0.52, h * 0.55, z - sz * 0.52]); // 창문 너머 별빛
                }
                else
                {
                    rock(x, z, far ? R.range(1.2, 1.9) : R.range(0.5, 0.8));
                    if (far && Z.shards && R.Next() < 0.35) for (int k = 0; k < 3; k++) glow.merge(Geometry.cone(0.18 + R.Next() * 0.15, R.range(1.2, 2.4) * (0.6 + R.Next() * 0.5), 5, pick(Z.stone)), [x - sx * 0.8 + R.range(-0.3, 0.3), 0, z - sz * 0.8 + R.range(-0.3, 0.3)], [R.range(-0.4, 0.4), R.Next() * 6, R.range(-0.4, 0.4)]);
                    if (far && Z.embers && R.Next() < 0.3) glow.merge(Geometry.box(0.9, 0.06, 0.12, pick(Z.stone)), [x - sx * 0.9, R.range(0.3, 1.2), z - sz * 0.9], [0, sx != 0 ? Math.PI / 2 : 0, R.range(-0.5, 0.5)]);
                    if (far && zoneId == "tundra") geo.merge(Geometry.icosphere(R.range(0.8, 1.2), 0, [0.9, 0.93, 0.97], squashY: 0.4, seed: (int)(R.Next() * 1e6)), [x, R.range(1.2, 1.6), z]);
                }
            }
        }
        foreach (var side in new[] { "W", "S", "E", "N" }) wallLine(side);

        // 문틀
        foreach (var d in allDoors)
        {
            int sx = SIDE[d.side][0], sz = SIDE[d.side][1]; bool far = d.side == "W" || d.side == "S";
            double cx = sx * (hx + 0.6), cz = sz * (hz + 0.6);
            d.x = cx; d.z = cz;
            double ph = far ? 3 : 1.2;
            for (int s = -1; s <= 1; s += 2)
            {
                double px = sx != 0 ? cx : s * (DOOR_HALF + 0.3), pz = sz != 0 ? cz : s * (DOOR_HALF + 0.3);
                geo.merge(Geometry.box(0.7, ph, 0.7, [0.3, 0.3, 0.36]), [px, 0, pz]);
                glow.merge(Geometry.box(0.74, 0.14, 0.74, [1, 0.8, 0.3]), [px, ph - 0.4, pz]);
            }
            if (far) geo.merge(Geometry.box(sx != 0 ? 0.7 : DOOR_HALF * 2 + 1.3, 0.5, sx != 0 ? DOOR_HALF * 2 + 1.3 : 0.7, [0.3, 0.3, 0.36]), [cx, ph, cz]);
            // 차단막
            d.barrier = addMesh(barGeo, new Material { color = d.entry ? [1, 0.3, 0.3] : [0.5, 0.9, 1], emissive = 1, outline = false, castShadow = false, opacity = 0.85 });
            d.barrier.position = [cx, 0, cz];
            d.barrier.rotation = [0, sx != 0 ? 0 : Math.PI / 2, 0];
        }

        // 내부: 레이아웃(벽, 기둥, 엄폐물, 소품) → 구역 위험 요소
        var H = hazards;
        var ctx = new RoomCtx { R = R, hx = hx, hz = hz, zone = zoneId, Z = Z, depth = depth, reward = reward, geo = geo, glow = glow, colliders = colliders, lights = lights, nProps = reward == "workshop" ? 2 : boss ? 4 : null, hazMul = curveAt(depth).haz, landmark = combat || boss || reward == "guardian", anim = (a, b, pos, fn) => addAnim(a, b, pos, fn), cover = (x, z) => H.addProp(Z.cover, x, z) };
        H.begin(ctx);
        buildLayout(layout, ctx);
        H.populate(ctx);
        pathCuts = ensurePaths(hx, hz, colliders, entry ?? new DoorInfo { x = 0, z = 0 }, doors);
        // 바닥 잔돌
        for (int i = 0; i < 40; i++) { double x = R.range(-hx, hx), z = R.range(-hz, hz); if (Z.edge == "rock") rock(x, z, R.range(0.1, 0.2), zoneId == "tundra" ? new V3(0.86, 0.9, 0.95) : null); }
        if (Z.shards) for (int i = 0; i < 10; i++) glow.merge(Geometry.cone(0.08, 0.35, 4, pick(Z.stone)), [R.range(-hx, hx), 0, R.range(-hz, hz)], [R.range(-0.5, 0.5), 0, R.range(-0.5, 0.5)]);
        if (Z.embers) for (int i = 0; i < 14; i++) glow.merge(Geometry.box(R.range(0.2, 0.5), 0.03, 0.08, pick(Z.stone)), [R.range(-hx, hx), 0.01, R.range(-hz, hz)], [0, R.Next() * 3, 0]);

        addMesh(geo, new Material());
        if (glow.vertexCount > 0) addMesh(glow, new Material { emissive = 0.9, castShadow = false });
        g.fx.extraLights = lights; g.fx.floor = Z.floor[1]; g.fx.clearMarks();
        flow.build(hx, hz, colliders);
        if (special != null) H.setupSpecial(special);

        // 보상 오브젝트 (클리어 후 등장)
        prize = null;
        phase = "fight";
        waves = boss ? 1 : 0;
        waveT = 1.2;
        // 물량전: 제한 시간 동안 버티며 쓸어버리기
        duration = boss ? 0 : rookie && depth == 1 ? ROOKIE.survive : 34 + depth * 5;
        roomT = 0; acc = 0; marks = []; bossOn = false; guardOn = false; waitMid = false; told = false;
        midAt = [];
        if (reward == "guardian") { duration = 0; waveT = 1.5; }
        if (reward == "workshop" || reward == "start") { phase = "clear"; waves = 0; }
        if (reward == "workshop") spawnPrize();

        // 플레이어를 입구에 배치 (실수로 받아야 -0 이 남아 atan2(-0, -1) = -π 가 원본과 같다)
        double esx = SIDE[entrySide][0], esz = SIDE[entrySide][1];
        var p = g.player;
        p.x = esx * (hx - 2); p.z = esz * (hz - 2);
        p.vx = p.vz = p.ex = p.ez = 0;
        p.yaw = p.aimYaw = p.aimGoal = Math.atan2(-esx, -esz);
        p.place();
        // 작전 시작 (플레이어 위치가 정해진 뒤: 비콘, 거점은 플레이어에게서 떨어진 곳에)
        k0 = g.stats.kills;
        dmg0 = g.stats.byWeapon?.copy() ?? new();
        if (this.op != null) { OPS[this.op].begin(this); setTimeout(() => g.ui.banner(OPS[this.op]?.banner ?? "", false, OPS[this.op]?.icon), 700); }
        lastZone = zoneId;
        g.ui.roomInfo(this);
    }
    // 이번 방에서 어떤 무기가 일했는지 (상위 3개 비중)
    void dmgReport()
    {
        var g = game; var B = g.stats.byWeapon ?? new(); var d = B.entries.map((q) => (k: q.Key, v: q.Value - (dmg0?[q.Key] ?? 0))).filter((q) => q.v > 0 && q.k != "other");
        double tot = d.reduce((a, q) => a + q.v, 0.0);
        if (tot == 0) return;
        var top = d.sort((a, b) => b.v - a.v).slice(0, 3).map((q) => $"{g.srcName(q.k)} {str(Math.round((q.v / tot) * 100))}%");
        setTimeout(() => g.ui.toast(top[0], "i_dmg"), 900);
    }
    public Material glowMat(double opacity = 1) => new() { emissive = 1, outline = false, castShadow = false, opacity = opacity };
    // 작전 진행도 [0~1, 문구, 아이콘], 화면 표지
    public (double k, string text, string icon)? opInfo() => op != null && phase == "fight" ? OPS[op].info(this) : null;
    public List<Pin> pins() => op != null && phase == "fight" && OPS[op].pins != null ? OPS[op].pins(this) : [];
    // 바닥 색 (구역 무늬). 방 밖은 어둡게
    V3 floorColor(Zone Z, V3 c, int depth, double cs)
    {
        // 무늬 바닥은 칸(삼각형 둘) 단위로 칠해서 삼각형 얼룩이 생기지 않게
        double snap(double v) => Z.pattern == "plates" || Z.pattern == "checker" ? (Math.floor(v / cs + 24) - 23.5) * cs : v;
        double hx = this.hx, hz = this.hz, x = snap(c[0]), z = snap(c[2]);
        double mid(double v) => Math.abs((Math.floor(v / cs + 24) - 23.5) * cs); bool inside = mid(c[0]) < hx && mid(c[2]) < hz, border = inside && (Math.abs(x) > hx - 1.2 || Math.abs(z) > hz - 1.2);
        double n = fbm(x * 0.09 + depth * 3.1, z * 0.09, 3);
        V3 tone = n > 0.56 ? Z.floor[2] : n > 0.44 ? Z.floor[1] : Z.floor[0];
        V3 col = tone;
        if (Z.pattern == "checker")
        {
            col = Z.floor[(((Math.floori(x / cs + 24) >> 1) + (Math.floori(z / cs + 24) >> 1)) & 1) != 0 ? 0 : 1];
            if (border) col = (Math.floori((x + z) * 0.7) & 1) != 0 ? [0.85, 0.7, 0.2] : [0.18, 0.18, 0.2];
        }
        else if (Z.pattern == "plates")
        {
            // 2×2 칸 철판, 판마다 톤이 조금씩 다르고 한 귀퉁이는 어두운 볼트 자리
            int ci = Math.floori(x / cs + 24), cj = Math.floori(z / cs + 24);
            col = (ci & 1) != 0 && (cj & 1) != 0 ? [0.2, 0.21, 0.26] : Z.floor[((ci >> 1) * 7 + (cj >> 1) * 3) % 3];
            if (border) col = (Math.floori((x + z) * 0.6) & 1) != 0 ? [0.25, 0.6, 0.7] : [0.16, 0.17, 0.22];
        }
        else if (Z.pattern == "basalt")
        {
            double m = fbm(x * 0.23 + 5, z * 0.23 - depth, 2);
            col = m > 0.62 ? Z.floor[2] : n > 0.5 ? Z.floor[1] : Z.floor[0]; // 붉게 달군 바위 줄기
        }
        else if (Z.pattern == "snow")
        {
            double m = fbm(x * 0.05 - 2, z * 0.05 + depth, 2);
            col = m > 0.6 ? [0.84, 0.87, 0.92] : tone; // 눈 더미
        }
        if (!inside)
        {
            if (Z.space) return fbm(x * 1.7, z * 1.7, 1) > 0.84 ? [0.3, 0.32, 0.45] : [0.02, 0.02, 0.05]; // 정거장 밖 = 우주
            col = col.map((v) => v * 0.42);
        }
        return col;
    }

    // ---- 물량 ----
    // 적 흐름: 초당 예산만큼 무리를 방 가장자리에 소환
    public void stream(double dt, double mul, bool swarmOnly = false)
    {
        var en = game.enemies; int d = depth; var K = en.k;
        if (en.list.length > 400) return;
        acc += dt * (3.8 + d * 1.4) * mul * K.dens;
        static double R() => Math.random();
        while (acc > 0)
        {
            double r = R();
            var pt = spawnSpot(9);
            if (pt == null) { acc = 0; break; }
            // 역할 기체 (Troops.cs): 깊이 3부터, 깊을수록 비중 ↑ (CURVE troop: 10% → 30%)
            var pool = TROOPS.filter((q) => d >= FIRST[q.id]);
            if (swarmOnly)
            {
                if (r < 0.2) { int n = 2 + (int)(R() * 3) + (d >> 1); en.pack("bomber", pt[0], pt[1], n, 1.2); acc -= n * 1.2; }
                else if (r < 0.4) { int n = 4 + (int)(R() * 3) + (d >> 1); en.pack("drone", pt[0], pt[1], n, 1.4); acc -= n; }
                else { int n = 12 + (int)(R() * 8) + d * 2; en.pack("mite", pt[0], pt[1], n, 2.2); acc -= n * 0.4; }
                continue;
            }
            if (pool.length > 0 && R() < curveAt(d).troop)
            {
                // 70% 는 이 구역 세력의 적 중에서 (나온 깊이가 된 것만)
                var fac = FACTIONS[zone]?.troops; var fpool = fac != null ? pool.filter((t) => fac.includes(t.id)) : [];
                var src = fpool.length > 0 && R() < 0.7 ? fpool : pool;
                var q = src[(int)(R() * src.length)]; int n = q.n + (d >= q.plusDepth ? 1 : 0);
                en.pack(q.id, pt[0], pt[1], n, 1.2); acc -= n * q.cost;
                continue;
            }
            // 아직 안 나오는 종류의 몫은 벌레 떼로
            string slot = r < 0.06 ? "brute" : r < 0.12 ? "spinner" : r < 0.22 ? "tank" : null;
            if (slot != null && d < FIRST[slot]) { double n = 8 + (int)(R() * 6) + d * 1.5; en.pack("mite", pt[0], pt[1], (int)n, 2); acc -= n * 0.4; }
            else if (slot == "brute") { en.queue("brute", pt[0], pt[1], false, 0); acc -= 7; }
            else if (slot == "spinner") { int n = d >= 6 ? 2 : 1; en.pack("spinner", pt[0], pt[1], n, 1.2); acc -= n * 3.5; }
            else if (slot == "tank") { int n = d >= 5 ? 2 : 1; en.pack("tank", pt[0], pt[1], n, 1.4); acc -= n * 3; }
            else if (r < 0.32) { int n = d <= 2 ? 1 + (int)(R() * 2) : 2 + (int)(R() * (2 + d * 0.3)); en.pack("bomber", pt[0], pt[1], n, 1.2); acc -= n * 1.2; } // 초반 자폭 드론은 1~2기씩
            else if (r < 0.54) { int n = 3 + (int)(R() * 3) + (d >> 1); en.pack("drone", pt[0], pt[1], n, 1.4); acc -= n; }
            else { double n = 8 + (int)(R() * 6) + d * 1.5; en.pack("mite", pt[0], pt[1], (int)n, 2); acc -= n * 0.4; }
        }
    }
    public void surge()
    {
        var g = game; var en = g.enemies; var p = g.player; int d = depth;
        g.ui.banner("대규모 접근!", true, "i_horde");
        g.sfx.play("alarm");
        int packs = 10 + Math.min(6, d), n = Math.roundi((5 + d * 1.1) * Math.min(1.6, en.k.dens));
        for (int i = 0; i < packs; i++)
        {
            double a = ((double)i / packs) * Math.PI * 2 + Math.random() * 0.3;
            double x = Math.max(-hx + 1, Math.min(hx - 1, p.x + Math.cos(a) * 9)), z = Math.max(-hz + 1, Math.min(hz - 1, p.z + Math.sin(a) * 9));
            // 깊은 방: 포위망 사이사이에 포격 기체
            if (d >= 3 && i % 4 == 2) en.pack(d >= 5 && i % 8 == 2 ? "spinner" : "tank", x, z, 1, 0.5, i * 0.05);
            else if (d >= 4 && i % 4 == 0) en.pack("shield", x, z, 1, 0.5, i * 0.05); // 방패 기체가 포위망 앞을 막는다
            else en.pack(d >= 3 && i % 3 == 0 ? "bomber" : "mite", x, z, n, 1.4, i * 0.05); // 초반 포위망은 벌레만 (쓸어 담는 맛)
        }
    }
    // 한 지점을 둘러싸고 몰려오는 무리 (거점 장악)
    public void surgeAt(double cx, double cz, double rad)
    {
        var g = game; var en = g.enemies; int d = depth, packs = 6 + Math.min(4, d);
        g.sfx.play("alarm");
        for (int i = 0; i < packs; i++)
        {
            double a = ((double)i / packs) * Math.PI * 2 + Math.random() * 0.4;
            double x = Math.max(-hx + 1, Math.min(hx - 1, cx + Math.cos(a) * rad)), z = Math.max(-hz + 1, Math.min(hz - 1, cz + Math.sin(a) * rad));
            if (d >= 3 && i % 3 == 1) en.pack("tank", x, z, 1, 0.5, i * 0.05);
            else en.pack(i % 2 != 0 ? "drone" : "mite", x, z, i % 2 != 0 ? 3 + (d >> 1) : 6 + d, 1.4, i * 0.05);
        }
    }
    public void spawnElite()
    {
        var en = game.enemies; int d = depth;
        var pt = spawnSpot(8);
        if (pt == null) return;
        double r = Math.random();
        // 이미 나온 종류 중에서 고른다. 방 1 은 정찰 드론 정예뿐 (특성 없음)
        var troop = new[] { "charger", "shield", "splitter", "sniper", "assassin", "buzzer", "roller" }.filter((t) => d >= FIRST[t]);
        string type = troop.length > 0 && Math.random() < 0.3 ? troop[(int)(Math.random() * troop.length)]
            : d >= FIRST["spinner"] && r < 0.25 ? "spinner" : d >= FIRST["brute"] && r < 0.6 ? "brute" : d >= FIRST["tank"] && r < 0.8 ? "tank" : "drone";
        en.queue(type, pt[0], pt[1], true, 0);
    }
    // 중간 보스: 방 1 은 없음. 깊이 3 에 첫 중간 보스, 4 는 35% 로 둘, 6 부터 둘, 7 은 35% 로 셋.
    //  정예 방은 하나 더 (최대 둘, 깊이 3 은 하나)
    List<double> _planMids()
    {
        int d = depth; string r = reward; var R = rng(seed + d * 913);
        List<double> @out = [];
        if (d < 3) return @out;
        if (r == "elite") { if (d <= 3) @out.push(0.45); else { @out.push(0.3); @out.push(0.65); } }
        else if (d >= 6) { @out.push(0.35); @out.push(0.7); }
        else @out.push(0.45);
        if (r != "elite" && (d == 4 || d >= 7) && R.Next() < 0.35) @out.push(d >= 7 ? 0.85 : 0.75);
        return @out;
    }
    public void spawnMid()
    {
        var en = game.enemies; var p = game.player;
        List<string> kinds = depth >= 4 ? MidBoss.MIDBOSS_KINDS : ["warden", "hive", "mortar"]; // 첫 중간 보스(깊이 3)는 읽기 쉬운 3종
        var pool = kinds.filter((k) => !en.mids.some((m) => m.kind == k)); int pi = (int)(Math.random() * pool.length); string kind = pi < pool.length ? pool[pi] : kinds[0];
        // 플레이어 반대편 쪽, 적당히 떨어진 곳
        double x = -Math.sign(p.x != 0 ? p.x : 1) * hx * 0.45, z = -Math.sign(p.z != 0 ? p.z : 1) * hz * 0.45;
        var pt = spawnSpot(8);
        if (Math.hypot(x - p.x, z - p.z) < 7 && pt != null) { x = pt[0]; z = pt[1]; }
        en.spawnMid(kind, x, z);
    }
    public void spawnPrize()
    {
        string kind = reward;
        Geometry geo = new(), glowG = new();
        V3 col = [1, 0.8, 0.3];
        if (kind == "workshop")
        {
            geo.merge(Geometry.box(1.2, 1.4, 0.8, [0.35, 0.37, 0.42]));
            geo.merge(Geometry.box(1.4, 0.15, 1.0, [0.95, 0.75, 0.2]));
            glowG.merge(Geometry.box(0.9, 0.6, 0.05, [0.4, 1, 0.9]), [0, 0.7, 0.42]);
            col = [0.4, 1, 0.9];
        }
        else if (kind == "supply")
        {
            geo.merge(Geometry.box(1.1, 0.8, 0.8, [0.75, 0.5, 0.25]));
            geo.merge(Geometry.box(1.15, 0.12, 0.85, [0.4, 0.3, 0.2]), [0, 0.6, 0]);
            glowG.merge(Geometry.box(0.3, 0.3, 0.05, [0.4, 1, 0.5]), [0, 0.3, 0.42]);
            col = [0.4, 1, 0.5];
        }
        else if (kind == "xp")
        {
            glowG.merge(Geometry.icosphere(0.5, 0, [0.4, 1, 0.5], squashY: 1.5), [0, 1.0, 0]);
            geo.merge(Geometry.cylinder(0.6, 0.7, 0.3, 6, [0.3, 0.3, 0.36]));
            col = [0.4, 1, 0.5];
        }
        else
        {
            // 부품 캐시 / 시스템 / 정예 / 보스: 빛나는 컨테이너
            geo.merge(Geometry.box(1.2, 0.9, 0.9, [0.3, 0.32, 0.4]));
            geo.merge(Geometry.box(1.26, 0.1, 0.96, [0.95, 0.75, 0.2]), [0, 0.45, 0]);
            V3 c = kind == "system" ? [0.4, 1, 0.5] : [1, 0.8, 0.3];
            glowG.merge(Geometry.box(0.5, 0.5, 0.05, c), [0, 0.2, 0.46]);
            glowG.merge(Geometry.box(0.05, 0.5, 0.5, c), [0.61, 0.2, 0]);
            col = c;
        }
        var m = addMesh(geo, new Material());
        var gl = addMesh(glowG, new Material { emissive = 1, castShadow = false });
        // 떨어질 자리: 가운데부터 바깥으로 돌며 구조물, 위험 지대가 없는 첫 빈자리 (가운데가 막힌 배치에서도 주울 수 있게)
        double px = 0, pz = 0;
        bool free(double x, double z) => !colliders.some((c) => Math.hypot(c.x - x, c.z - z) < c.r + 1.6) && !hazards.outside(x, z, 1.5);
        void search()
        {
            for (double r = 0; r < Math.min(hx, hz) - 2; r += 1.2) for (int k = 0; k < Math.max(1, Math.round(r * 4)); k++) { double a = (k / Math.max(1, Math.round(r * 4))) * Math.PI * 2, x = Math.cos(a) * r, z = Math.sin(a) * r; if (free(x, z)) { px = x; pz = z; return; } }
        }
        search();
        prize = new Prize { mesh = m, glow = gl, x = px, z = pz, y = 8, vy = 0, t = 0, col = col, taken = false };
        colliders.push(new Collider { x = px, z = pz, r = 0.75, prize = true });
    }
    void _openDoors()
    {
        phase = "exits";
        foreach (var d in doors) d.open = true;
        var g = game;
        g.ui.banner("출구 개방", false, "i_door");
        g.sfx.play("door");
        foreach (var d in doors) { g.fx.light([d.x, 1.5, d.z], [0.5, 0.9, 1], 5, 0.9, 0.6); g.fx.ring(d.x, 0.15, d.z, 3, [0.5, 0.9, 1], 0.4); }
    }
    void _update(double dt)
    {
        var g = game; var en = g.enemies; var p = g.player;
        // 지형: 위험 요소, 소품, 적 길찾기
        hazards.update(dt);
        if (g.state != "play") return; // 이번 프레임에 기체가 파괴됐으면 보상/승리로 넘어가지 않는다
        animT += dt; foreach (var o in anims) poseAnim(o, dt);
        flow.update(dt, p.x, p.z);
        if (special != null && !told && phase == "fight") { told = true; g.ui.banner(SPECIALS[special].desc, true, SPECIALS[special].icon); }
        // 웨이브 진행
        if (phase == "fight")
        {
            if (reward == "guardian")
            {
                waveT -= dt;
                if (!guardOn && waveT <= 0) { guardOn = true; en.spawnGuardian(Guardian.pickGuardian(this, ZONES[zone].guardian)); }
                if (en.guardian != null && !en.guardian.dead) stream(dt, 0.25);
                if (guardOn && en.guardian != null && en.guardian.done)
                {
                    guardOn = false; en.guardian = null;
                    en.detonateAll();
                    phase = "reward";
                    g.ui.banner("구역 제압!", false, "trophy"); g.sfx.play("clear"); g.addChips(3, "수호자 격파");
                    spawnPrize();
                }
            }
            else if (reward == "boss")
            {
                waveT -= dt;
                if (waves > 0 && waveT <= 0) { waves--; en.spawnBoss(0, -2); bossOn = true; }
                if (en.boss != null) stream(dt, 0.35);
                if (bossOn && en.boss == null && waves == 0)
                {
                    bossOn = false;
                    en.detonateAll();
                    phase = "reward";
                    g.victory(); return;
                }
            }
            else
            {
                roomT += dt;
                if (OPS[op].update(this, dt))
                {
                    phase = "reward";
                    en.detonateAll();
                    g.ui.banner("작전 완료!", false, "i_ok");
                    dmgReport();
                    g.addChips(1);
                    if (special != null) g.addChips(1, $"{SPECIALS[special].name} 돌파");
                    g.sfx.play("clear");
                    g.fx.addTrauma(0.3);
                    spawnPrize();
                }
            }
        }
        // 보상 오브젝트: 떨어져서 착지 → 닿으면 획득
        var P = prize;
        if (P != null && !P.taken)
        {
            P.t += dt;
            if (P.y > 0) { P.vy -= 40 * dt; P.y = Math.max(0, P.y + P.vy * dt); if (P.y == 0) { g.fx.ring(P.x, 0.15, P.z, 2.5, P.col, 0.35); g.fx.dust(P.x, P.z, 6); g.fx.addTrauma(0.15); } }
            double bob = P.y == 0 ? Math.sin(P.t * 3) * 0.05 : 0;
            P.mesh.position = [P.x, P.y, P.z]; P.glow.position = [P.x, P.y + bob, P.z];
            P.glow.material.color = new V3(1, 1, 1).map((_) => 0.8 + 0.2 * Math.sin(P.t * 5));
            // 닿으면 획득. 오래 못 주우면 (구조물에 막혔을 때 대비) 12초 뒤 자동으로 회수
            if (P.y == 0 && (Math.hypot(p.x - P.x, p.z - P.z) < 1.9 || P.t > 12)) { P.taken = true; claimPrize(); }
        }
        if (phase == "reward" && P != null && P.taken && g.state == "play") openDoors();
        if (phase == "clear" && (reward == "start" || (P != null && P.taken && g.state == "play"))) openDoors();
        // 문 차단막 페이드 (디더링)
        void fadeDoor(DoorInfo d)
        {
            d.fade = Math.min(1, d.fade + (d.open ? dt * 2 : 0));
            d.barrier.visible = d.fade < 1;
            d.barrier.material.opacity = 0.85 * (1 - d.fade);
        }
        foreach (var d in doors) fadeDoor(d);
        fadeDoor(entry);
        // 문 통과
        if (phase == "exits") foreach (var d in doors)
        {
            int sx = SIDE[d.side][0], sz = SIDE[d.side][1];
            if ((sx != 0 && p.x * sx > hx + 0.6) || (sz != 0 && p.z * sz > hz + 0.6)) { g.nextRoom(d.reward, d.side == "W" ? "E" : "N", d.op, d.zone); break; }
        }
    }
    void claimPrize()
    {
        var g = game; var P = prize; string r = reward;
        g.fx.explosion(P.x, 0.8, P.z, 0.6, color: P.col, ring: true, scorch: false, debris: [0.4, 0.4, 0.45]);
        P.mesh.visible = false; P.glow.visible = false;
        // 방 보상으로 카드를 받을 때, 아직 안 연 부품 상자는 정비 포인트로 바꾼다 (카드가 연달아 뜨지 않게)
        if (r is "part" or "elite" or "guardian" or "system" && g.pendingCrates > 0) { g.addChips(g.pendingCrates * 2, "부품 상자"); g.pendingCrates = 0; }
        colliders = colliders.filter((c) => !c.prize);
        if (r == "supply") { g.player.heal(g.player.stats.maxHp * 0.4); g.addXp(g.xpNeed * 0.4); g.ui.toast("수리 40% + 경험치", "supply"); }
        else if (r == "xp") { g.addXp(g.xpNeed * 1.05); g.ui.toast("경험치 대량", "xp"); }
        else if (r == "part" || r == "elite") g.offerCards("part", "부품 캐시");
        else if (r == "cargo") { g.player.heal(g.player.stats.maxHp * 0.25); g.ui.toast("수리 25%", "cargo"); }
        else if (r == "guardian") { g.player.heal(g.player.stats.maxHp * 0.5); g.offerCards("part", "수호자 잔해"); }
        else if (r == "system") g.offerCards("system", "시스템 튜닝");
        else if (r == "workshop") { g.player.heal(g.player.stats.maxHp * 0.3); g.addChips(2, "정비 기지"); g.openStation(); }
    }
    // 플레이어에게서 minD 이상 떨어진 빈자리 [x, z] 또는 null
    public double[] spawnSpot(double minD = 6)
    {
        var p = game.player;
        for (int k = 0; k < 20; k++)
        {
            double x = (Math.random() * 2 - 1) * (hx - 1.8), z = (Math.random() * 2 - 1) * (hz - 1.8);
            if (Math.hypot(x - p.x, z - p.z) < minD) continue;
            if (hazards.outside(x, z, 1.5)) continue;
            if (colliders.some((c) => Math.hypot(c.x - x, c.z - z) < c.r + 0.8)) continue;
            return [x, z];
        }
        return null;
    }

    // 방 경계 + 장애물 충돌 (o.x, o.z 를 고친다). 열린 출구 문 앞에서는 벽 밖으로 나갈 수 있다
    //  적은 장애물에 밀리면 흐름장 방향으로 벽을 따라 미끄러져서 틈으로 돌아 나온다
    public void clamp(Body o, double r, bool isPlayer = false)
    {
        if (isPlayer) r = Math.min(r, BODY); // 기체가 커져도 벽 사이 틈은 지나갈 수 있게
        double px = 0, pz = 0;
        foreach (var c in colliders)
        {
            double dx = o.x - c.x, dz = o.z - c.z, rr = r + c.r;
            if (Math.abs(dx) > rr || Math.abs(dz) > rr) continue;
            double d = Math.hypot(dx, dz);
            if (d < rr && d > 1e-4) { double k = (rr - d) / d; o.x += dx * k; o.z += dz * k; px += dx * k; pz += dz * k; }
        }
        if (!isPlayer && (px != 0 || pz != 0))
        {
            var f = flow.dir(o.x, o.z);
            if (f != null)
            {
                double pl = Math.hypot(px, pz), nx = px / pl, nz = pz / pl, dot = f[0] * nx + f[1] * nz, s = Math.min(pl, 0.3);
                if (dot > 0) { o.x += f[0] * s; o.z += f[1] * s; } // 길이 벽 반대쪽: 그쪽으로 빠져나간다
                else
                {
                    double tx = f[0] - dot * nx, tz = f[1] - dot * nz, tl = Math.hypot(tx, tz);
                    if (tl > 0.15) { o.x += (tx / tl) * s; o.z += (tz / tl) * s; }
                }
            }
        }
        double lx = hx - 0.3 - r, lz = hz - 0.3 - r;
        bool open(string side) { if (!isPlayer || phase != "exits") return false; foreach (var d in doors) if (d.side == side) return true; return false; }
        bool inGapZ = Math.abs(o.z) < DOOR_HALF - r * 0.5, inGapX = Math.abs(o.x) < DOOR_HALF - r * 0.5;
        if (o.x < -lx && !(open("W") && inGapZ)) o.x = -lx;
        if (o.x > lx) o.x = lx;
        if (o.z < -lz && !(open("S") && inGapX)) o.z = -lz;
        if (o.z > lz) o.z = lz;
        // 문 통로 안에서는 옆 벽에 막힘
        if (o.x < -lx) o.z = Math.max(-DOOR_HALF + r, Math.min(DOOR_HALF - r, o.z));
        if (o.z < -lz) o.x = Math.max(-DOOR_HALF + r, Math.min(DOOR_HALF - r, o.x));
    }

}
