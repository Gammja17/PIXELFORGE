// 반복 플레이 콘텐츠: 위협 등급(하데스 Heat 식 난이도 조절), 파일럿, 업적. game/progress.js 이식
//  상태 저장과 보상 지급은 Meta.cs, 런 규칙 적용은 Runhooks.cs (game.mods). 자료형은 ProgressTypes.cs
using static MechaScrap.Parts;
using static MechaScrap.Weapons;
using static MechaScrap.Icons;
namespace MechaScrap;

public static class Progress
{
    // ---- 위협 등급 ----
    //  첫 타이탄 격파 후 열린다. 단계마다 pts 만큼 위협 점수가 오르고, 점수 1마다 고철 +10%
    public static readonly Obj<ThreatDef> THREATS = new()
    {
        ["armor"] =   new() { name = "강화 장갑", max = 3, pts = 1, icon = "frame", desc = (n) => $"적 체력 +{n * 25}%" },
        ["power"] =   new() { name = "과충전 화기", max = 3, pts = 1, icon = "power", desc = (n) => $"적 공격 피해 +{n * 20}%" },
        ["swarm"] =   new() { name = "대군세", max = 2, pts = 1, icon = "t_swarm", desc = (n) => $"적 물량 +{n * 20}%" },
        ["mids"] =    new() { name = "중간 보스 증원", max = 2, pts = 2, icon = "boss", desc = (n) => $"전투 방마다 중간 보스 +{n}" },
        ["nokit"] =   new() { name = "보급 차단", max = 1, pts = 2, icon = "t_nokit", desc = (_) => "수리 키트가 떨어지지 않고, 모든 수리량 -40%" },
        ["long"] =    new() { name = "장기전", max = 2, pts = 1, icon = "t_clock", desc = (n) => $"전투 시간 +{n * 25}%" },
        ["fragile"] = new() { name = "취약 프레임", max = 2, pts = 1, icon = "repair", desc = (n) => $"내 최대 체력 -{n * 20}%" },
        ["titan"] =   new() { name = "각성 거신", max = 2, pts = 1, icon = "elite", desc = (n) => $"수호자와 최종 보스 체력 +{n * 40}%" },
    };
    public static readonly int THREAT_MAX = THREATS.values.reduce((s, T) => s + T.max * T.pts, 0);
    public static double threatScore(Obj<int> sel = null) => THREATS.entries.reduce((s, e) => s + Math.min(e.Value.max, sel?[e.Key] ?? 0) * e.Value.pts, 0);
    public static double threatScrapMul(double score) => 1 + score * 0.1;

    // ---- 파일럿: 장점 하나 + 작은 단점 하나 ----
    //  stats.mul / stats.add 는 플레이어 능력치(computeStats 결과)에 곱하고 더한다
    public static readonly Obj<PilotDef> PILOTS = new()
    {
        ["rookie"] =    new() { name = "레오", role = "신참", icon = "p_rookie", perk = "특별한 장점은 없지만 단점도 없다", flaw = "", stats = new() },
        ["ace"] =       new() { name = "카이", role = "에이스", icon = "p_ace", perk = "기동 +12%, 대시 충전 시간 -25%", flaw = "최대 체력 -15%", stats = new() { mul = new() { ["speed"] = 1.12, ["dashCd"] = 0.75, ["maxHp"] = 0.85 } } },
        ["engineer"] =  new() { name = "미나", role = "정비공", icon = "p_engineer", perk = "출격 때 정비 포인트 +2, 회복량 +35%", flaw = "주는 피해 -8%", stats = new() { mul = new() { ["dmgMul"] = 0.92 } }, chips = 2, healMul = 1.35 },
        ["berserker"] = new() { name = "구로", role = "광전사", icon = "p_berserker", perk = "주는 피해 +18%, 치명 +6%", flaw = "받는 피해 +20%", stats = new() { mul = new() { ["dmgMul"] = 1.18, ["dmgTaken"] = 1.2 }, add = new() { ["crit"] = 0.06 } } },
        ["scav"] =      new() { name = "도크", role = "고물상", icon = "p_scav", perk = "고철 +30%, 회수 범위 +30%", flaw = "경험치 -12%", stats = new() { mul = new() { ["magnet"] = 1.3, ["xpMul"] = 0.88 } }, scrapMul = 1.3 },
    };

    // 이번 런의 규칙 (Runhooks.cs 가 읽는다). 위협 선택 + 파일럿 → 배율/플래그
    public static RunMods runMods(Obj<int> threatSel = null, string pilotId = "rookie")
    {
        int n(string id) => Math.min(THREATS[id].max, threatSel?[id] ?? 0); var P = PILOTS[pilotId] ?? PILOTS["rookie"];
        Obj<double> mul = P.stats.mul.copy(), add = P.stats.add.copy();
        if (n("fragile") != 0) mul["maxHp"] = (mul["maxHp"] != 0 ? mul["maxHp"] : 1) * (1 - n("fragile") * 0.2);
        double threat = threatScore(threatSel);
        return new RunMods
        {
            threat = threat, pilot = pilotId,
            enemyHp = 1 + n("armor") * 0.25, enemyDmg = 1 + n("power") * 0.2, density = 1 + n("swarm") * 0.2,
            bossHp = 1 + n("titan") * 0.4, extraMids = n("mids"), roomTime = 1 + n("long") * 0.25,
            noKits = n("nokit") > 0, healMul = (n("nokit") != 0 ? 0.6 : 1) * (P.healMul != 0 ? P.healMul : 1),
            stats = new() { mul = mul, add = add }, chips = P.chips,
            scrapMul = threatScrapMul(threat) * (P.scrapMul != 0 ? P.scrapMul : 1),
        };
    }

    // ---- 업적 ----
    //  test(r, life): r = 이번 런 요약 (main.js runSummary), life = 누적 기록 (meta.data.life)
    //  reward: pilot / paint (업적 전용) 또는 격납고 부품(이미 샀으면 가격만큼 고철 환급) 또는 고철
    // icon = 목표 그림 ('부위:부품' 이면 그 부품 썸네일), goal = 칸에 쓰는 짧은 목표, desc = 골랐을 때 보이는 설명
    public static readonly List<Achievement> ACHIEVEMENTS =
    [
        new() { id = "firstwin", icon = "boss", goal = "최종 보스 격파", name = "첫 승리", desc = "처음으로 최종 보스 쓰러뜨리기 (위협 등급 해금)", test = (r, L) => r.win, reward = new() { kind = "pilot", id = "ace" } },
        new() { id = "deep5", icon = "i_door", goal = "방 5개", name = "전선 돌파", desc = "한 번에 방 5개 돌파", test = (r, L) => r.rooms >= 5, reward = new() { kind = "legs", id = "hover" } },
        new() { id = "mid5", icon = "elite", goal = "중간 보스 5", name = "중간 보스 사냥꾼", desc = "한 런에서 중간 보스 5기 격파", test = (r, L) => r.mids >= 5, reward = new() { kind = "pilot", id = "berserker" } },
        new() { id = "combo300", icon = "i_dmg", goal = "300 연속", name = "연쇄 반응", desc = "300 연속 처치", test = (r, L) => r.combo >= 300, reward = new() { kind = "head", id = "skull" } },
        new() { id = "kills2k", icon = "i_skull", goal = "2000 처치", name = "고철 폭풍", desc = "한 런에서 2000기 처치", test = (r, L) => r.kills >= 2000, reward = new() { kind = "legs", id = "spider" } },
        new() { id = "evolve", icon = "i_star", goal = "무기 진화", name = "진화", desc = "무기 진화시키기", test = (r, L) => r.evolved, reward = new() { kind = "head", id = "samurai" } },
        new() { id = "transcend", icon = "i_od", goal = "초월 달성", name = "초월자", desc = "세트 3개로 초월 달성", test = (r, L) => r.transcend, reward = new() { kind = "paint", id = "transcend" } },
        new() { id = "jetwin", icon = "legs:jet", goal = "제트로 승리", name = "제트 에이스", desc = "제트 다리로 승리", test = (r, L) => r.win && r.sel.legs == "jet", reward = new() { kind = "paint", id = "skyace" } },
        new() { id = "saberwin", icon = "weapon:saber", goal = "블레이드로 승리", name = "검의 길", desc = "빔 블레이드를 주무장으로 승리", test = (r, L) => r.win && r.sel.weapon == "saber", reward = new() { kind = "paint", id = "blade" } },
        new() { id = "station10", icon = "workshop", goal = "강화 10회", name = "정비의 달인", desc = "정비 기지에서 강화/진화 누적 10회", test = (r, L) => L.stationUps >= 10, reward = new() { kind = "pilot", id = "engineer" } },
        new() { id = "scrap1500", icon = "part", goal = "고철 1500", name = "고철 부자", desc = "고철 누적 1500 획득", test = (r, L) => L.scrap >= 1500, reward = new() { kind = "pilot", id = "scav" } },
        new() { id = "runs10", icon = "i_flag", goal = "출격 10회", name = "베테랑", desc = "출격 10회", test = (r, L) => L.runs >= 10, reward = new() { kind = "paint", id = "veteran" } },
        new() { id = "nokit", icon = "t_nokit", goal = "보급 없이", name = "보급 없이", desc = "보급 차단을 켜고 승리", test = (r, L) => r.win && r.noKits, reward = new() { kind = "scrap", n = 300 } },
        new() { id = "threat5", icon = "i_warn", goal = "위협 5", name = "위협 5", desc = "위협 등급 5 이상으로 승리", test = (r, L) => r.win && r.threat >= 5, reward = new() { kind = "paint", id = "inferno" } },
        new() { id = "threat10", icon = "i_warn", goal = "위협 10", name = "위협 10", desc = "위협 등급 10 이상으로 승리", test = (r, L) => r.win && r.threat >= 10, reward = new() { kind = "paint", id = "boss" } },
        new() { id = "threat15", icon = "i_warn", goal = "위협 15", name = "위협 15", desc = "위협 등급 15 이상으로 승리", test = (r, L) => r.win && r.threat >= 15, reward = new() { kind = "paint", id = "void" } },
        new() { id = "win_striker", icon = "a_striker", goal = "강습 승리", name = "강습의 길", desc = "강습 계열로 승리", test = (r, L) => r.win && (string.IsNullOrEmpty(r.sel.arch) ? "striker" : r.sel.arch) == "striker", reward = new() { kind = "scrap", n = 200 } },
        new() { id = "win_siege", icon = "a_siege", goal = "포격 승리", name = "포격의 길", desc = "포격 계열로 승리", test = (r, L) => r.win && r.sel.arch == "siege", reward = new() { kind = "scrap", n = 250 } },
        new() { id = "win_carrier", icon = "a_carrier", goal = "모함 승리", name = "모함의 길", desc = "모함 계열로 승리", test = (r, L) => r.win && r.sel.arch == "carrier", reward = new() { kind = "scrap", n = 300 } },
        new() { id = "win_bulwark", icon = "a_bulwark", goal = "중장 승리", name = "중장의 길", desc = "중장 계열로 승리", test = (r, L) => r.win && r.sel.arch == "bulwark", reward = new() { kind = "scrap", n = 300 } },
        new() { id = "boss_bastion", icon = "i_shield", goal = "바스티온", name = "요새 함락", desc = "요새 바스티온 격파", test = (r, L) => r.win && r.boss == "bastion", reward = new() { kind = "scrap", n = 300 } },
        new() { id = "boss_ren", icon = "i_duel", goal = "그림자 렌", name = "그림자 사냥", desc = "그림자 렌 격파", test = (r, L) => r.win && r.boss == "ren", reward = new() { kind = "scrap", n = 300 } },
        new() { id = "squad", icon = "p_ace", goal = "파일럿 3명", name = "편대장", desc = "서로 다른 파일럿 3명으로 승리", test = (r, L) => L.pilotWins.keys.length >= 3, reward = new() { kind = "scrap", n = 400 } },
    ];

    // 업적으로만 얻는 것 (고철로 못 산다)
    public static readonly List<string> REWARD_PAINTS = ["transcend", "skyace", "blade", "veteran", "inferno", "boss", "void"];
    public static readonly HashSet<string> REWARD_ONLY = [.. REWARD_PAINTS.map((id) => $"paint:{id}"), .. PILOTS.keys.filter((id) => id != "rookie").map((id) => $"pilot:{id}")];

    static readonly Obj<string> KIND_KO = new() { ["legs"] = "다리", ["frame"] = "프레임", ["head"] = "머리", ["weapon"] = "주무장", ["paint"] = "도색", ["pilot"] = "파일럿" };
    // 원본의 TABLES[kind][id]?.name
    static readonly Obj<Func<string, string>> TABLES = new() { ["legs"] = (id) => LEGS[id]?.name, ["frame"] = (id) => FRAMES[id]?.name, ["head"] = (id) => HEADS[id]?.name, ["weapon"] = (id) => WEAPONS[id]?.name, ["paint"] = (id) => PAINTS[id]?.name, ["pilot"] = (id) => PILOTS[id]?.name };
    public static string rewardText(Reward rw)
    {
        if (rw.kind == "scrap") return $"고철 +{str(rw.n)}";
        string name = TABLES[rw.kind](rw.id);
        return $"{KIND_KO[rw.kind]} {(string.IsNullOrEmpty(name) ? rw.id : name)}";
    }

    /// 원본은 모듈을 읽는 순간 PAINTS / PIX 에 등록한다. 여기서는 Progress 를 처음 쓸 때, 또는 시작할 때 register() 를 불러서
    static Progress() => register();
    public static void register()
    {
        // 업적 전용 도색 (Parts.cs 의 PAINTS 에 등록. transcend / boss 는 원래 있는 것)
        PAINTS.assign(new Obj<Paint>
        {
            ["skyace"] =  new() { name = "스카이 에이스", main = [0.92, 0.94, 0.98], sub = [0.3, 0.62, 0.95], trim = [0.12, 0.15, 0.25], acc = [1, 0.3, 0.25], eye = [0.5, 1, 1] },
            ["blade"] =   new() { name = "검성", main = [0.95, 0.93, 0.9], sub = [0.85, 0.2, 0.4], trim = [0.15, 0.13, 0.18], acc = [0.95, 0.8, 0.4], eye = [1, 0.4, 0.8] },
            ["veteran"] = new() { name = "베테랑", main = [0.5, 0.52, 0.46], sub = [0.3, 0.31, 0.29], trim = [0.92, 0.5, 0.15], acc = [0.95, 0.85, 0.5], eye = [1, 0.55, 0.2] },
            ["inferno"] = new() { name = "인페르노", main = [0.2, 0.17, 0.17], sub = [0.95, 0.35, 0.12], trim = [0.1, 0.09, 0.1], acc = [1, 0.8, 0.25], eye = [1, 0.5, 0.15] },
            ["void"] =    new() { name = "보이드", main = [0.12, 0.1, 0.18], sub = [0.5, 0.25, 0.9], trim = [0.05, 0.05, 0.08], acc = [0.4, 1, 0.9], eye = [0.9, 0.4, 1] },
        });

        // 파일럿 얼굴, 위협/업적 아이콘 (Icons.cs 의 도트 아이콘 표에 등록)
        PIX.assign(new Obj<string[]>
        {
            ["p_rookie"] =    ["..bbbbbb..", ".bbbbbbbb.", ".bccccccb.", ".bccccccb.", ".b######b.", "..#d##d#..", "..######..", "...#dd#...", ".wwwwwwww.", "wwwbwwbwww"],
            ["p_ace"] =       ["..rrrrrr..", ".rrryyrrr.", ".rrryyrrr.", ".r######r.", ".rddddddr.", "..######..", "..##dd##..", "...####...", ".oooooooo.", "ooyooooyoo"],
            ["p_engineer"] =  ["...oooo...", "..oooooo..", ".occoocco.", "pp######pp", "p##d##d##p", "p########p", ".p##pp##p.", "...####...", ".yyyyyyyy.", "yywyyyywyy"],
            ["p_berserker"] = ["w........w", "ww.dddd.ww", ".wddddddw.", ".dddddddd.", ".drrddrrd.", ".dddddddd.", "..d#ww#d..", "...dddd...", ".rrrrrrrr.", "rrdrrrrdrr"],
            ["p_scav"] =      ["...wwww...", "..wwwwww..", ".ww####ww.", ".wgg##ggw.", ".wgg##ggw.", ".w######w.", ".w##dd##w.", ".ww####ww.", "oowwwwwwoo", "owwwwwwwwo"],
            ["t_swarm"] =     ["..........", ".r.r..r.r.", ".rrr..rrr.", ".r.r..r.r.", "..........", "...r.r....", "...rrr....", "...r.r....", "..........", ".........."],
            ["t_nokit"] =     ["r........r", ".r..gg..r.", "..r.gg.r..", ".ggrggrgg.", ".gggrrggg.", "....rr....", "...rggr...", "..r.gg.r..", ".r......r.", "r........r"],
            ["t_clock"] =     ["...####...", "..#....#..", ".#..y...#.", ".#..y...#.", ".#..yyy.#.", ".#......#.", "..#....#..", "...####...", "..........", ".........."],
            ["trophy"] =      [".yyyyyyy..", "yy.yyy.yy.", "y..yyy..y.", ".y.yyy.y..", "..yyyyy...", "...yyy....", "....y.....", "...yyy....", "..ooooo...", ".........."],
            ["lock"] =        ["...www....", "..w...w...", "..w...w...", ".wwwwwww..", ".wdddddw..", ".wddwddw..", ".wddwddw..", ".wdddddw..", ".wwwwwww..", ".........."],
        });
    }
}
