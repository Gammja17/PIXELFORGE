// 기체 계열: 격납고에서 고르는 시작 성향. 계열마다 시작 장비 하나와 고유 규칙 하나가 있다.
//  규칙은 다른 모듈을 고치지 않고 감싸서 붙인다 (runhooks.js 와 같은 방식)
//   striker 강습: 대시로 적을 꿰뚫어 베고, 대시 중 처치하면 대시가 바로 찬다
//   siege   포격: 멈춰 서면 거치 모드. 자동 무기 연사와 사거리가 오른다
//   carrier 모함: 처치할수록 호위 드론이 늘고, 드론이 대신 맞아 준다
//   bulwark 중장: 맞을 때마다 반격 충격파, 체력이 낮을수록 화력이 오른다
//  game/archetypes.js 이식
namespace MechaScrap;

public class ArchUnlock { public string text, chip; public Func<Game, bool> test; }
public class ArchDef
{
    public string name, tag, icon, rule, ruleDesc, kitText, flaw; public V3 color;
    public List<string[]> chips; public List<string[]> kit;       // kit: [[종류, id]] (weapon | module)
    public StatMods stats; public ArchUnlock unlock;              // null = 처음부터
}
public class Escort { public double a, cd, x, z, y, t; public double? yaw; }   // 모함의 호위 드론

public static class Archetypes
{
    public static readonly Obj<ArchDef> ARCHETYPES = new()
    {
        ["striker"] = new()
        {
            name = "강습", tag = "STRIKER", icon = "a_striker", color = [0.45, 0.85, 1],
            rule = "돌파 대시", chips = [["i_dash", "베고 지나감"], ["i_skull", "처치하면 재충전"], ["i_dash", "+1"]], ruleDesc = "대시로 적을 꿰뚫고 베어 낸다. 대시 중에 처치하면 대시가 바로 다시 찬다",
            kitText = "대시 +1회", kit = [], stats = new() { mul = new() { ["dashCd"] = 0.85, ["maxHp"] = 0.9 }, add = new() { ["dashCharges"] = 1 } },
            flaw = "최대 체력 -10%",
        },
        ["siege"] = new()
        {
            name = "포격", tag = "SIEGE", icon = "a_siege", color = [1, 0.62, 0.25],
            rule = "거치 포격", chips = [["i_first", "멈추면 포격 자세"], ["i_rate", "+50%"], ["i_bomb", "전차 포신"]], ruleDesc = "멈춰 서면 다리를 박고 거치 모드: 자동 무기 연사 +50%, 사거리 +20%, 방어 +2. 움직이면 풀린다",
            kitText = "전차 포신 장착", kit = [["weapon", "cannon"]], stats = new() { mul = new() { ["speed"] = 0.92 } },
            flaw = "기동 -8%",
        },
        ["carrier"] = new()
        {
            name = "모함", tag = "CARRIER", icon = "a_carrier", color = [0.45, 1, 0.8],
            rule = "호위 편대", chips = [["i_skull", "18기마다 드론"], ["i_shield", "대신 맞아 줌"], ["i_count", "비트"]], ruleDesc = "적 18기를 처치할 때마다 호위 드론 1기 (최대 5). 드론은 알아서 쏘고, 내가 맞으면 하나가 몸으로 막아 피해를 60% 줄인다",
            kitText = "호위 비트 장착, 드론 1기로 시작", kit = [["weapon", "funnel"]], stats = new() { mul = new() { ["maxHp"] = 0.92 } },
            flaw = "최대 체력 -8%", unlock = new() { text = "출격 2회", chip = "출격 2", test = (g) => (g.meta.data.life?.runs ?? 0) >= 2 },
        },
        ["bulwark"] = new()
        {
            name = "중장", tag = "BULWARK", icon = "a_bulwark", color = [1, 0.4, 0.35],
            rule = "반격 장갑", chips = [["i_burst", "맞으면 충격파"], ["i_dmg", "위기에 +50%"], ["i_shield", "장갑판"]], ruleDesc = "맞을 때마다 주변으로 반격 충격파. 체력이 낮을수록 화력이 오른다 (최대 +50%)",
            kitText = "복합 장갑판 Lv1", kit = [["module", "armor"]], stats = new() { mul = new() { ["speed"] = 0.9, ["dmgTaken"] = 0.88 } },
            flaw = "기동 -10%", unlock = new() { text = "방 6개 돌파", chip = "깊이 6", test = (g) => (g.best?.depth ?? 0) >= 6 },
        },
    };
    public static readonly List<string> ARCH_IDS = ARCHETYPES.keys;
    public static bool archUnlocked(Game g, string id) => ARCHETYPES[id]?.unlock == null || ARCHETYPES[id].unlock.test(g);

    // 계열 아이콘을 Icons.PIX 에 보탠다. 아이콘을 쓰기 전에 한 번 (installArchetypes 와 비교 덤프가 부른다)
    static bool added;
    public static void register()
    {
        if (added) return; added = true;
        Icons.PIX["a_striker"] = ["....cc....", "...cccc...", "..c.cc.c..", "....cc....", ".c..cc..c.", "cc..cc..cc", ".c..cc..c.", "....cc....", "...c..c...", "..c....c.."];
        Icons.PIX["a_siege"] = ["......oo..", ".....oo...", "....oo....", "..#oo#....", ".######...", ".#dddd#...", ".######...", "..#..#....", ".##..##...", ".........."];
        Icons.PIX["a_carrier"] = ["g......g..", ".g....g...", "..gggg....", "..g##g....", ".g####g...", "..g##g....", "..gggg....", ".g....g...", "g......g..", ".........."];
        Icons.PIX["a_bulwark"] = [".rrrrrrr..", ".r#####r..", ".r#rrr#r..", ".r#r#r#r..", ".r#rrr#r..", ".r#####r..", "..r###r...", "...r#r....", "....r.....", ".........."];
    }

    // 능력치 덧씌우기 (계열 고정치 + 거치/분노 같은 상태)
    public static StatMods archStatMods(string id, Player p = null)
    {
        var A = ARCHETYPES[id] ?? ARCHETYPES["striker"]; var mul = A.stats.mul.copy(); var add = A.stats.add.copy();
        double or1(string k) => mul[k] != 0 ? mul[k] : 1;
        if (p != null && id == "siege" && p.siege) { mul["rateMul"] = or1("rateMul") * 1.5; mul["rangeMul"] = or1("rangeMul") * 1.2; add["armor"] = add["armor"] + 2; }
        if (p != null && id == "bulwark" && (p.stats?.maxHp ?? 0) != 0) { var k = 1 - Math.max(0, p.hp) / p.stats.maxHp; mul["dmgMul"] = or1("dmgMul") * (1 + 0.5 * Math.max(0, k)); }
        return new StatMods { mul = mul, add = add };
    }
    public static void installArchetypes(Game game) => throw new NotImplementedException();
}
