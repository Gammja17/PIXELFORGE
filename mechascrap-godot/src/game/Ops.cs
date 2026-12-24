// 작전: 방마다 무엇을 해야 하는가 (방어선 / 섬멸전 / 거점 장악 / 파괴 공작 / 정예 결투 / 수송선 습격)
//  각 작전: begin(R) 시작, update(R, dt) → true 면 전투 끝, info(R) → (진행도 0~1, 문구), pins(R) → 화면 밖 화살표 자리
//  작전 상태는 Rooms 의 '작전 상태' 칸들을 쓴다
//  game/ops.js 이식
namespace MechaScrap;

public class Pin { public double x, y, z; public string label, color; }
public class ControlMeshes { public Mesh ring, disc, beam; }        // 거점 표시 하나
public class ControlPoint { public double x, z, fill; }
public class OpDef
{
    public string name, color, @short, icon, banner;
    public Action<Rooms> begin; public Func<Rooms, double, bool> update; public Func<Rooms, (double k, string text)> info; public Func<Rooms, List<Pin>> pins;   // pins 는 없으면 null
}

public static class Ops
{
    public static readonly Obj<OpDef> OPS = new()
    {
        ["survive"] =  new() { name = "방어선", color = "#8fd3ff", @short = "시간 동안 버티기", icon = "i_clock", banner = "버텨라!", begin = survive_begin, update = survive_update, info = survive_info },
        ["horde"] =    new() { name = "섬멸전", color = "#ff8a4a", @short = "떼거리 쓸어버리기", icon = "i_horde", banner = "쓸어버려라!", begin = horde_begin, update = horde_update, info = horde_info },
        ["control"] =  new() { name = "거점 장악", color = "#5effc8", @short = "거점 3곳 점령", icon = "i_flag", banner = "원 안에서 점령!", begin = control_begin, update = control_update, info = control_info, pins = control_pins },
        ["sabotage"] = new() { name = "파괴 공작", color = "#ff5ad2", @short = "전송 비콘 파괴", icon = "i_beacon", banner = "비콘을 부숴라!", begin = sabotage_begin, update = sabotage_update, info = sabotage_info, pins = sabotage_pins },
        ["duel"] =     new() { name = "정예 결투", color = "#ffd24a", @short = "정예와 1:1", icon = "i_duel", banner = "정예 결투!", begin = duel_begin, update = duel_update, info = duel_info },
        ["raid"] =     new() { name = "수송선 습격", color = "#ffe066", @short = "도망치는 황금 드론", icon = "cargo", banner = "황금 드론을 잡아라!", begin = raid_begin, update = raid_update, info = raid_info, pins = raid_pins },
    };

    // 문 뒤 방의 작전 고르기 (보상 → 작전). 같은 방에 두 문이 같은 작전이면 하나를 바꾼다. avoid 에는 null 이 섞여 있을 수 있다
    public static string pickOp(string reward, double depth, Rng R, List<string> avoid = null) => throw new NotImplementedException();

    public static readonly Obj<EnemyType> OP_TYPES = new() {
      // 전송 비콘: 움직이지 않고, 주기적으로 주변에 적을 불러낸다
      ["beacon"] = new() {
        name = "전송 비콘", hp = 520, speed = 0, r = 1.1, dmg = 0, xp = 12, mass = 999, fly = 0, cap = 8, boom = 2.2, anchor = true, calm = true,
        ai = beacon_ai,
      },
      // 황금 수송 드론: 플레이어를 피해 도망 다닌다. 잡으면 경험치와 정비 포인트가 쏟아진다
      ["cargo"] = new() {
        name = "황금 수송 드론", hp = 90, speed = 4.6, r = 0.7, dmg = 0, xp = 8, mass = 2.5, fly = 1.1, cap = 12, boom = 1.2, calm = true,
        loot = cargo_loot,
        ai = cargo_ai,
      },
    };
    static bool beacon_ai(Enemies en, Enemy e, AiCtx c) => throw new NotImplementedException();
    static bool cargo_ai(Enemies en, Enemy e, AiCtx c) => throw new NotImplementedException();
    static void cargo_loot(Game g, Enemy e) => throw new NotImplementedException();

    static List<double[]> spots(Rooms R, int n, double minP, double minE) => throw new NotImplementedException();
    static double kills(Rooms R) => R.game.stats.kills - R.k0;
    const double CP_R = 3.2;

    static void survive_begin(Rooms R) => throw new NotImplementedException();
    static bool survive_update(Rooms R, double dt) => throw new NotImplementedException();
    static (double, string) survive_info(Rooms R) => throw new NotImplementedException();
    static void horde_begin(Rooms R) => throw new NotImplementedException();
    static bool horde_update(Rooms R, double dt) => throw new NotImplementedException();
    static (double, string) horde_info(Rooms R) => throw new NotImplementedException();
    static void control_begin(Rooms R) => throw new NotImplementedException();
    static bool control_update(Rooms R, double dt) => throw new NotImplementedException();
    static (double, string) control_info(Rooms R) => throw new NotImplementedException();
    static List<Pin> control_pins(Rooms R) => throw new NotImplementedException();
    static void sabotage_begin(Rooms R) => throw new NotImplementedException();
    static bool sabotage_update(Rooms R, double dt) => throw new NotImplementedException();
    static (double, string) sabotage_info(Rooms R) => throw new NotImplementedException();
    static List<Pin> sabotage_pins(Rooms R) => throw new NotImplementedException();
    static void duel_begin(Rooms R) => throw new NotImplementedException();
    static bool duel_update(Rooms R, double dt) => throw new NotImplementedException();
    static (double, string) duel_info(Rooms R) => throw new NotImplementedException();
    static void raid_begin(Rooms R) => throw new NotImplementedException();
    static bool raid_update(Rooms R, double dt) => throw new NotImplementedException();
    static (double, string) raid_info(Rooms R) => throw new NotImplementedException();
    static List<Pin> raid_pins(Rooms R) => throw new NotImplementedException();
}
