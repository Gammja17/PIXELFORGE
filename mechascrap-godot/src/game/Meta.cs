// 메타 진행: 런마다 고철을 모아 격납고에서 부품 해금 + 영구 연구, 위협 등급, 파일럿, 업적
//  저장: localStorage 'mf-meta' {
//    v: 형식 버전 (META_VERSION, 없으면 0 = 버전 필드 이전 저장),
//    scrap, unlocked: { 'legs:quad': true, 'pilot:ace': true, ... }, research: { hp: 2, ... },
//    threat: { armor: 2, ... }  고른 위협 단계,  bestThreat: 격파한 최고 위협 점수 (-1 = 아직 승리 없음),
//    pilot, ach: { firstwin: 시각 }, life: { runs, wins, scrap, stationUps, pilotWins: { ace: 1 } } }
//  game/meta.js 이식
using static MechaScrap.MetaMod;
using static MechaScrap.Progress;

namespace MechaScrap;

public class ResearchDef { public string name, desc, icon; public int max; public double @base; }

// mf-meta 의 내용. extra / lifeExtra: 모르는 칸 (그대로 되돌려 쓴다)
public class MetaData
{
    public int v = META_VERSION;
    public double scrap;
    public Obj<bool> unlocked = new();
    public Obj<int> research = new(), threat = new();
    public double bestThreat = -1;
    public string pilot = "rookie";
    public Obj<double> ach = new();               // id → 이룬 시각 (ms)
    public LifeStats life = new();
    public Obj<object> extra = new(), lifeExtra = new();

    public Obj<object> toJson()
    {
        var L = new Obj<object>() { ["runs"] = life.runs, ["wins"] = life.wins, ["scrap"] = life.scrap, ["stationUps"] = life.stationUps, ["pilotWins"] = JSON.from(life.pilotWins) }.assign(lifeExtra);
        return new Obj<object>()
        {
            ["v"] = v, ["scrap"] = scrap, ["unlocked"] = JSON.from(unlocked), ["research"] = JSON.from(research), ["threat"] = JSON.from(threat),
            ["bestThreat"] = bestThreat, ["pilot"] = pilot, ["ach"] = JSON.from(ach), ["life"] = L,
        }.assign(extra);
    }
}

public class MetaReward { public string name, reward; }
public class FinishResult { public double gain, bonus; public bool newBest; public List<MetaReward> achieved = []; }
public class SaveSummary { public double scrap, unlocks, research, ach, achTotal, runs, wins; }
public class SaveFile { public string saved; public Obj<string> keys; public SaveSummary summary; }        // parseSave 의 결과

public static class MetaMod
{
    public const string KEY = "mf-meta";

    // 해금 가격 (0 = 처음부터 열림)
    public static readonly Obj<Obj<double>> PRICES = new()
    {
        ["legs"] = new() { ["walker"] = 0, ["reverse"] = 60, ["treads"] = 120, ["quad"] = 150, ["hover"] = 220, ["wheels"] = 140, ["stomper"] = 180, ["spider"] = 200, ["tankbase"] = 240, ["jet"] = 260, ["rotor"] = 230 },
        ["frame"] = new() { ["standard"] = 0, ["light"] = 80, ["heavy"] = 120, ["sniper"] = 160, ["egg"] = 100, ["ninja"] = 140, ["tank"] = 180, ["fighter"] = 200, ["fortress"] = 240, ["drone"] = 190 },
        ["head"] = new() { ["vfin"] = 0, ["mono"] = 50, ["visor"] = 90, ["horned"] = 130, ["dome"] = 70, ["periscope"] = 80, ["canopy"] = 110, ["samurai"] = 150, ["skull"] = 170 },
        ["weapon"] = new() { ["saber"] = 0, ["mg"] = 0, ["shotgun"] = 90, ["laser"] = 150, ["missile"] = 180 },
        ["paint"] = new() { ["rx"] = 0, ["crimson"] = 0, ["olive"] = 30, ["midnight"] = 40, ["sakura"] = 50, ["desert"] = 40, ["ace"] = 60, ["stealth"] = 70, ["toxic"] = 60, ["gold"] = 120,
            ["tiger"] = 250, ["camo"] = 250, ["circuit"] = 400, ["magma"] = 500, ["holo"] = 600, ["galaxy"] = 600 },
    };

    // 연구 (영구 강화): 레벨마다 가격 상승
    public static readonly Obj<ResearchDef> RESEARCH = new()
    {
        ["hp"] =     new() { name = "장갑 연구", desc = "시작 최대 체력 +12", max = 5, @base = 40, icon = "frame" },
        ["dmg"] =    new() { name = "출력 연구", desc = "모든 피해 +6%", max = 5, @base = 50, icon = "power" },
        ["xp"] =     new() { name = "데이터 분석", desc = "경험치 +8%", max = 5, @base = 45, icon = "xp" },
        ["magnet"] = new() { name = "회수 드론", desc = "회수 범위 +20%", max = 3, @base = 35, icon = "field" },
        ["od"] =     new() { name = "오버드라이브 코일", desc = "오버드라이브 게이지 충전 +15%", max = 3, @base = 60, icon = "servo" },
        ["revive"] = new() { name = "비상 재기동", desc = "런마다 1번, 쓰러지면 체력 40%로 재기동", max = 1, @base = 300, icon = "repair" },
    };
    public static double researchCost(string id, int lv) => Math.round(RESEARCH[id].@base * Math.pow(1.6, lv));

    // ---- 저장 형식 버전 + 이전 ----
    // 형식을 바꾸면 META_VERSION 을 올리고 migrateMeta 에 단계를 하나 더 붙인다
    public const int META_VERSION = 1;
    // 아무 버전의 mf-meta (JSON 모델) → 지금 버전. 모르는 칸은 그대로 둔다
    public static MetaData migrateMeta(object raw)
    {
        var d = JSON.obj(raw);
        int v = version(d["v"]) ?? 0;
        double whole(object n) => Math.max(0, Math.floor(JSON.num(n)));
        Obj<int> levels(string k) { var r = new Obj<int>(); foreach (var (id, n) in JSON.obj(d[k])) r[id] = (int)Math.min(whole(n), int.MaxValue); return r; }
        // v0 (버전 필드 이전)에는 scrap/unlocked/research 만 있었다. 빠진 칸을 채우고, 어느 버전이든 깨진 값은 바로잡는다
        var o = new MetaData { scrap = whole(d["scrap"]), research = levels("research"), threat = levels("threat"), bestThreat = d["bestThreat"] is double b ? b : -1, pilot = d["pilot"] as string ?? "rookie" };
        foreach (var (k, q) in JSON.obj(d["unlocked"])) o.unlocked[k] = JSON.truthy(q);
        foreach (var (k, q) in JSON.obj(d["ach"])) if (JSON.truthy(q)) o.ach[k] = JSON.num(q, 1);
        var L = JSON.obj(d["life"]);
        o.life = new LifeStats { runs = Math.max(0, JSON.num(L["runs"])), wins = Math.max(0, JSON.num(L["wins"])), scrap = Math.max(0, JSON.num(L["scrap"])), stationUps = Math.max(0, JSON.num(L["stationUps"])) };
        foreach (var (k, q) in JSON.obj(L["pilotWins"])) o.life.pilotWins[k] = (int)JSON.num(q);
        foreach (var (k, q) in d) if (k is not ("v" or "scrap" or "unlocked" or "research" or "threat" or "bestThreat" or "pilot" or "ach" or "life")) o.extra[k] = q;
        foreach (var (k, q) in L) if (k is not ("runs" or "wins" or "scrap" or "stationUps" or "pilotWins")) o.lifeExtra[k] = q;
        o.v = Math.max(v, META_VERSION);
        return o;
    }
    // Number.isInteger(v) ? v : 없음
    static int? version(object v) => v is double n && n == Math.floor(n) && Math.abs(n) < 1e9 ? (int)n : null;

    // ---- 저장 내보내기 / 가져오기 ----
    // 게임이 쓰는 localStorage 키는 모두 'mf-' 나 'mechaforge.' 로 시작한다:
    //  mf-meta (고철·해금·연구·업적·누적 기록), mf-mute, mf-shake (설정),
    //  mechaforge.tutorial / .tips (튜토리얼·팁), .loadout2 (고른 부품), .best2 (최고 기록),
    //  .archSeen (본 기체 계열), .zones / .boss (지난 런 구역·보스, 겹치지 않게 고를 때 씀)
    // 새 키도 같은 접두어면 저절로 들어간다
    public const int SAVE_FORMAT = 1;
    static bool isOurs(string k) => k.startsWith("mf-") || k.startsWith("mechaforge.");
    static List<string> ourKeys() { var o = new List<string>(); for (int i = 0; i < localStorage.length; i++) { var k = localStorage.key(i); if (!string.IsNullOrEmpty(k) && isOurs(k)) o.push(k); } return o; }

    // 지금 저장 → 파일에 쓸 묶음 (JSON 모델. 글로는 JSON.stringify). 값은 localStorage 문자열 그대로
    public static Obj<object> exportSave()
    {
        var keys = new Obj<object>();
        foreach (var k in ourKeys().sort((a, b) => string.CompareOrdinal(a, b))) keys[k] = localStorage.getItem(k);
        return new() { ["game"] = "mechaforge", ["format"] = SAVE_FORMAT, ["metaVersion"] = META_VERSION, ["saved"] = JsDate.iso(), ["keys"] = keys };
    }

    // 확인 창에 보여 줄 요약
    public static SaveSummary saveSummary(MetaData m) => new()
    {
        scrap = m.scrap,
        unlocks = m.unlocked.values.filter((v) => v).length,
        research = m.research.values.reduce((s, n) => s + n, 0),
        ach = ACHIEVEMENTS.filter((a) => m.ach[a.id] != 0).length, achTotal = ACHIEVEMENTS.length,
        runs = m.life.runs, wins = m.life.wins,
    };

    // 붙여넣거나 파일에서 읽은 글 → 검증·이전된 묶음. 틀리면 Exception (메시지는 화면에 그대로 띄운다)
    public static SaveFile parseSave(string text)
    {
        object raw;
        try { raw = JSON.parse((text ?? "").Trim().TrimStart('\uFEFF')); } catch { throw new Exception("JSON 형식이 아니에요. 내보낸 글 전체를 그대로 붙여 넣어 주세요."); }
        if (raw is not Obj<object> s || s["game"] as string != "mechaforge") throw new Exception("메카스크랩 저장 데이터가 아니에요.");
        if (version(s["format"]) is not { } format || format < 1) throw new Exception("저장 형식 버전(format)이 없거나 잘못됐어요.");
        if (format > SAVE_FORMAT) throw new Exception($"더 새 버전 게임에서 만든 저장이에요 (형식 {format}). 게임을 새로 고친 뒤 다시 해 보세요.");
        if (s["keys"] is not Obj<object> src) throw new Exception("저장 내용(keys)이 없어요.");
        var keys = new Obj<string>();
        foreach (var (k, v) in src)
        {
            if (!isOurs(k)) continue; // 다른 게임 키는 버린다
            if (v is not string q) throw new Exception($"'{k}' 값 형식이 잘못됐어요.");
            keys[k] = q;
        }
        if (!keys.has(KEY)) throw new Exception("메타 진행(mf-meta)이 들어 있지 않아요.");
        object m;
        try { m = JSON.parse(keys[KEY]); } catch { throw new Exception("메타 진행(mf-meta) 데이터가 깨졌어요."); }
        if (m is not Obj<object> mo) throw new Exception("메타 진행(mf-meta) 데이터가 깨졌어요.");
        if (version(mo["v"]) is { } mv && mv > META_VERSION) throw new Exception($"더 새 버전 게임의 진행 데이터예요 (v{mv}). 게임을 새로 고친 뒤 다시 해 보세요.");
        var meta = migrateMeta(mo);
        keys[KEY] = JSON.stringify(meta.toJson());
        return new() { saved = s["saved"] as string ?? "", keys = keys, summary = saveSummary(meta) };
    }

    // 덮어쓰기: 지금 키를 모두 지우고 묶음을 쓴다. 쓰다 실패하면 원래대로 돌린다.
    // 메모리에 든 게임 상태가 다시 쓰지 않게 부른 쪽이 바로 새로 시작한다 (원본은 새로 고침)
    public static void applySave(SaveFile save)
    {
        var before = new Obj<string>();
        foreach (var k in ourKeys()) before[k] = localStorage.getItem(k);
        try
        {
            foreach (var k in before.keys) localStorage.removeItem(k);
            foreach (var (k, v) in save.keys) localStorage.setItem(k, v);
        }
        catch (Exception e)
        {
            foreach (var k in ourKeys()) { try { localStorage.removeItem(k); } catch { /* 무시 */ } }
            foreach (var (k, v) in before) { try { localStorage.setItem(k, v); } catch { /* 무시 */ } }
            throw new Exception($"저장 공간에 쓰지 못했어요 ({e.Message}).");
        }
    }
}

public class Meta
{
    public MetaData data = new();

    public Func<RunSummary, FinishResult> finishRun;      // 갈아끼우는 메서드 (resume)

    public Meta()
    {
        finishRun = _finishRun;
        object raw = null;
        try { raw = JSON.parse(localStorage.getItem(KEY) ?? "null"); } catch { /* 저장 불가 */ }
        if (JSON.truthy(raw)) data = migrateMeta(raw);
        if (!PILOTS.has(data.pilot) || !isUnlocked("pilot", data.pilot)) data.pilot = "rookie";
        if (JSON.truthy(raw) && !(raw is Obj<object> o && o["v"] is double v && v == data.v)) save(); // 이전한 저장은 바로 새 형식으로 써 둔다
    }
    public void save() { try { localStorage.setItem(KEY, JSON.stringify(data.toJson())); } catch { /* 무시 */ } }
    public double scrap => data.scrap;
    // 업적 전용 (파일럿, 특별 도색)은 보상으로만 열린다
    public bool isUnlocked(string kind, string id) { var k = $"{kind}:{id}"; return REWARD_ONLY.Contains(k) ? data.unlocked[k] : price(kind, id) == 0 || data.unlocked[k]; }
    public double price(string kind, string id) => PRICES[kind]?[id] ?? 0;
    public bool unlock(string kind, string id)
    {
        double p = price(kind, id);
        if (isUnlocked(kind, id) || REWARD_ONLY.Contains($"{kind}:{id}") || data.scrap < p) return false;
        data.scrap -= p; data.unlocked[$"{kind}:{id}"] = true; save();
        return true;
    }
    public int level(string id) => data.research[id];
    public bool research(string id)
    {
        int lv = level(id); var R = RESEARCH[id];
        if (lv >= R.max) return false;
        double c = researchCost(id, lv);
        if (data.scrap < c) return false;
        data.scrap -= c; data.research[id] = lv + 1; save();
        return true;
    }
    // 플레이어 능력치에 들어가는 연구 보너스
    public Ups ups() => new() { ["_mhp"] = level("hp"), ["_mdmg"] = level("dmg"), ["_mxp"] = level("xp"), ["_mmag"] = level("magnet"), ["_mod"] = level("od") };

    // ---- 파일럿 ----
    public string pilot => data.pilot;
    public bool setPilot(string id) { if (!isUnlocked("pilot", id)) return false; data.pilot = id; save(); return true; }

    // ---- 위협 등급: 첫 승리 뒤에 열린다 ----
    public bool threatOpen => data.life.wins > 0;
    public int threatRank(string id) => Math.min(THREATS[id].max, data.threat[id]);
    // 누를 때마다 0 → 1 → … → max → 0
    public void cycleThreat(string id) { if (!threatOpen) return; data.threat[id] = (threatRank(id) + 1) % (THREATS[id].max + 1); save(); }
    public Obj<int> threatSel => threatOpen ? data.threat : new();
    public double threat => threatScore(threatSel);
    public double bestThreat => data.bestThreat;

    // ---- 업적 ----
    public void count(string key, double n = 1)
    {
        var L = data.life;
        switch (key)
        {
            case "runs": L.runs += n; break;
            case "wins": L.wins += n; break;
            case "scrap": L.scrap += n; break;
            case "stationUps": L.stationUps += n; break;
            default: data.lifeExtra[key] = JSON.num(data.lifeExtra[key]) + n; break;
        }
        save();
    }
    public bool achieved(string id) => data.ach[id] != 0;
    public int achCount => ACHIEVEMENTS.filter((a) => achieved(a.id)).length;
    public string grant(Reward rw)
    {
        if (rw.kind == "scrap") { data.scrap += rw.n; return rewardText(rw); }
        var k = $"{rw.kind}:{rw.id}";
        // 이미 고철로 산 부품이면 가격만큼 돌려준다
        if (!REWARD_ONLY.Contains(k) && isUnlocked(rw.kind, rw.id)) { double p = price(rw.kind, rw.id); data.scrap += p; return $"{rewardText(rw)} (보유 중: 고철 +{str(p)})"; }
        data.unlocked[k] = true;
        return rewardText(rw);
    }

    // 업적 기능 이전 저장(best2.win)에 승리 기록이 있으면 첫 승리로 쳐 준다
    public void migrateWin()
    {
        var d = data;
        if (d.life.wins != 0) return;
        d.life.wins = 1; d.bestThreat = Math.max(0, d.bestThreat);
        var a = ACHIEVEMENTS.find((q) => q.id == "firstwin");
        if (d.ach[a.id] == 0) { d.ach[a.id] = JsDate.now(); grant(a.reward); }
        save();
    }

    // ---- 런 종료: 고철 계산 + 기록 + 업적. r = GameMain.cs runSummary ----
    FinishResult _finishRun(RunSummary r)
    {
        var d = data; var L = d.life;
        double @base = r.kills * 0.12 + r.depth * 14 + (r.win ? 150 : 0) + r.level * 4;
        double gain = Math.round(@base * r.scrapMul);
        // 위협 신기록 보너스: 이전 최고보다 1점 높을 때마다 40
        bool newBest = r.win && r.threat > d.bestThreat;
        double bonus = newBest ? Math.max(0, r.threat - Math.max(0, d.bestThreat)) * 40 : 0;
        if (newBest) d.bestThreat = r.threat;
        d.scrap += gain + bonus;
        L.runs++; L.scrap += gain + bonus;
        if (r.win) { L.wins++; L.pilotWins[r.pilot]++; }
        var got = new List<MetaReward>();
        foreach (var a in ACHIEVEMENTS) if (d.ach[a.id] == 0 && a.test(r, L)) { d.ach[a.id] = JsDate.now(); got.push(new MetaReward { name = a.name, reward = grant(a.reward) }); }
        save();
        return new() { gain = gain, bonus = bonus, newBest = newBest, achieved = got };
    }
}
