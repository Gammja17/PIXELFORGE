// 진행 자료형 (progress.js / meta.js / main.js 의 즉석 객체): 위협, 파일럿, 런 규칙, 업적과 업적 판정에 넘기는 값
namespace MechaScrap;

/// THREATS 항목. pts: 단계마다 오르는 위협 점수, desc(n): n 단계의 설명
public class ThreatDef { public string name, icon; public int max, pts; public Func<int, string> desc; }

/// 능력치에 곱하고(mul) 더하는(add) 값. 열쇠는 computeStats 결과의 칸 이름 (speed, dashCd, maxHp, dmgMul, dmgTaken, magnet, xpMul, crit ...)
public class StatMods { public Obj<double> mul = new(), add = new(); }

/// PILOTS 항목. 원본에 없는 healMul / scrapMul 은 0 (원본도 `|| 1` 로 읽는다)
public class PilotDef { public string name, role, icon, perk, flaw; public StatMods stats = new(); public int chips; public double healMul, scrapMul; }

/// 이번 런의 규칙 (game.mods). 새로 만들면 원본 runhooks.js 의 NO_MODS 와 같다 (pilot 은 null)
public class RunMods
{
    public double threat; public string pilot;
    public double enemyHp = 1, enemyDmg = 1, density = 1, bossHp = 1; public int extraMids; public double roomTime = 1;
    public bool noKits; public double healMul = 1;
    public StatMods stats = new(); public int chips;
    public double scrapMul = 1;
}

/// 격납고에서 고른 것 (main.js selection)
public class Selection
{
    public string legs = "walker", frame = "standard", head = "vfin", weapon = "saber", paint = "rx", arch;
    /// { ...sel }
    public Selection copy() => (Selection)MemberwiseClone();
    /// sel[k] (k: legs | frame | head | weapon | paint | arch)
    public string this[string k]
    {
        get => k switch { "legs" => legs, "frame" => frame, "head" => head, "weapon" => weapon, "paint" => paint, "arch" => arch, _ => null };
        set { switch (k) { case "legs": legs = value; break; case "frame": frame = value; break; case "head": head = value; break; case "weapon": weapon = value; break; case "paint": paint = value; break; case "arch": arch = value; break; } }
    }
    static readonly string[] KEYS = ["legs", "frame", "head", "weapon", "paint", "arch"];
    public Obj<object> toJson() { var o = new Obj<object>(); foreach (var k in KEYS) if (this[k] != null) o[k] = this[k]; return o; }
    /// { ...base, ...json }. json 에 없는 칸은 base 의 것 (base 가 null 이면 null 로 둔다)
    public static Selection from(Obj<object> json, Selection @base = null)
    {
        var s = @base?.copy() ?? new Selection { legs = null, frame = null, head = null, weapon = null, paint = null };
        if (json != null) foreach (var k in KEYS) if (json.has(k)) s[k] = json[k] as string;
        return s;
    }
    /// { ...this, ...o }
    public Selection with(Selection o) { var s = copy(); foreach (var k in KEYS) if (o[k] != null) s[k] = o[k]; return s; }
}

/// 이번 런 요약 (main.js resultData → meta.finishRun)
public class RunSummary
{
    public bool win, evolved, transcend, noKits;
    public double kills, depth, rooms, level, combo, mids, threat, scrapMul = 1;
    public Selection sel; public string boss, pilot;
}

/// 누적 기록 (meta.data.life)
public class LifeStats { public double runs, wins, scrap, stationUps; public Obj<int> pilotWins = new(); }

/// 보상. kind: pilot | paint | legs | frame | head | weapon (id) 또는 scrap (n)
public class Reward { public string kind, id; public double n; }

/// ACHIEVEMENTS 항목. test(r, life)
public class Achievement { public string id, icon, goal, name, desc; public Func<RunSummary, LifeStats, bool> test; public Reward reward; }
