// 무기 외형 / 소품 / 세트 / 도감 / 진행 / 칩을 원본과 비교하는 덤프. tools/golden/{weaponmodels,evomodels,propmodels,sets,bestiary,progress,chips}.golden.mjs 와 짝
using System.IO;
using static MechaScrap.Golden;
namespace MechaScrap;

public static class GoldenWeap
{
    static string T(string s) => s == null ? "null" : $"\"{s.Replace(' ', '_')}\"";
    static string V(V3? a) => a == null ? "null" : v(a.Value);
    static string B(bool b) => b ? "true" : "false";
    static readonly Obj<Paint> TEST_PAINTS = new()
    {
        ["rx"] = new() { name = "rx", main = [0.88, 0.86, 0.8], sub = [0.2, 0.22, 0.29], trim = [0.95, 0.42, 0.12], acc = [0.95, 0.42, 0.12], eye = [1, 0.6, 0.2] },
        ["sakura"] = new() { name = "sakura", main = [0.96, 0.87, 0.9], sub = [0.9, 0.42, 0.6], trim = [0.36, 0.3, 0.46], acc = [1, 0.95, 0.6], eye = [0.5, 1, 0.8] },
        ["gold"] = new() { name = "gold", main = [0.96, 0.76, 0.3], sub = [0.38, 0.26, 0.15], trim = [0.26, 0.21, 0.18], acc = [1, 0.95, 0.7], eye = [0.4, 1, 0.9] },
        ["odd"] = new() { name = "odd", main = [0.11, 0.52, 0.93], sub = [0.74, 0.35, 0.16], trim = [0.27, 0.88, 0.49], acc = [0.61, 0.12, 0.83], eye = [0.05, 0.36, 0.77] },
    };
    static void weapon(Obj<string> o, string k, WeaponModel m)
    {
        o[k + ".geo"] = geo(m.geo); o[k + ".glow"] = geo(m.glow); o[k + ".muzzle"] = v(m.muzzle); o[k + ".blade"] = B(m.blade); o[k + ".parts"] = $"{m.parts.length}";
        m.parts.forEach((q, i) =>
        {
            o[$"{k}.p{i}.geo"] = geo(q.geo); o[$"{k}.p{i}.glow"] = geo(q.glow);
            o[$"{k}.p{i}"] = $"pos {v(q.pos)} rot {V(q.rot)} spin {q.spin ?? "null"} idle {num(q.idle)} fire {num(q.fire)} slide {num(q.slide)} recoilY {num(q.recoilY)} bob {num(q.bob)} drop {num(q.drop)} scan {num(q.scan)}";
        });
    }
    [GoldenDump] static Obj<string> weaponmodels()
    {
        var o = new Obj<string>();
        o["ids"] = Weaponmodels.WEAPON_MODELS.keys.join(" "); o["sig"] = Weaponmodels.SIG.keys.join(" ");
        foreach (var (k, c) in Weaponmodels.SIG) o["SIG." + k] = v(c);
        o["saw1"] = geo(Weaponmodels.sawBlade(0.34, 12, [0.5, 0.6, 0.7], [1, 0.9, 0.8])); o["saw2"] = geo(Weaponmodels.sawBlade(0.8, 7, [0.9, 0.2, 0.7], [0.1, 0.9, 0.8], 0.11));
        foreach (var (p, P) in TEST_PAINTS) foreach (var (k, f) in Weaponmodels.WEAPON_MODELS) weapon(o, $"{p}.{k}", f(P));
        return o;
    }
    [GoldenDump] static Obj<string> evomodels()
    {
        var o = new Obj<string> { ["ids"] = Evomodels.EVO_ADD.keys.join(" ") };
        foreach (var (p, P) in TEST_PAINTS) foreach (var k in Weaponmodels.WEAPON_MODELS.keys) weapon(o, $"{p}.{k}", Evomodels.evoModel(k, P));
        return o;
    }
    [GoldenDump] static Obj<string> propmodels()
    {
        var o = new Obj<string> { ["props"] = Propmodels.PROP_MODELS.keys.join(" "), ["items"] = Propmodels.ITEM_MODELS.keys.join(" ") };
        foreach (var (k, f) in Propmodels.PROP_MODELS) { var m = f(); o[$"prop.{k}.g"] = geo(m.g); o[$"prop.{k}.glow"] = geo(m.glow); }
        foreach (var (k, f) in Propmodels.ITEM_MODELS) o[$"item.{k}"] = geo(f());
        o["gem"] = geo(Propmodels.gemGeo());
        return o;
    }
    [GoldenDump] static Obj<string> sets()
    {
        var o = new Obj<string>(); var S = Sets.SETS;
        o["ids"] = S.keys.join(" ");
        foreach (var (k, s) in S) o["SETS." + k] = $"{T(s.name)} {T(s.tag)} {v(s.color)} {s.parts.map((p) => p.kind + ":" + p.id).join(" ")} {T(s.desc)}";
        o["TRANSCEND"] = $"{T(Sets.TRANSCEND.name)} {T(Sets.TRANSCEND.desc)}";
        static string gp(GeoPair q) => geo(q.geo) + " / " + geo(q.glow);
        foreach (var (p, P) in TEST_PAINTS) foreach (var k in S.keys.concat(["none"])) { o[$"geo.{p}.{k}.d"] = gp(Sets.setGeo(k, P)); foreach (var top in new[] { 0.56, 1.06 }) o[$"geo.{p}.{k}.{str(top)}"] = gp(Sets.setGeo(k, P, top)); }
        o["transcend.d"] = gp(Sets.transcendGeo()); foreach (var top in new[] { 0.56, 0.68, 1.06 }) o[$"transcend.{str(top)}"] = gp(Sets.transcendGeo(top));
        foreach (var id in new[] { "cannon", "missile", "spike", "saber", "shield", "booster", "laser", "antenna", "armor", "funnel", "mg", "reactor", "saw", "" }) foreach (var kind in new[] { "weapon", "module", "" }) o[$"setOf.{kind}.{id}"] = Sets.setOf(kind, id) ?? "null";
        string[] W = ["cannon", "missile", "saber", "laser", "funnel", "mg"], D = ["spike", "shield", "booster", "antenna", "armor", "reactor"];
        for (int n = 0; n < 4096; n += 7)
        {
            var ws = W.filter((_, i) => (n >> i & 1) != 0).map((id, i) => new WeaponInst { id = id, evo = (n >> (i + 3) & 1) == 1 }); var lo = new Loadout();
            D.forEach((id, i) => { if ((n >> (i + 6) & 1) != 0) lo.modules[id] = 1 + (i % 3); else if (i % 2 != 0) lo.modules[id] = 0; });
            o["combo." + n] = $"[{Sets.activeSets(lo, ws).join(" ")}] {Sets.setProgress(lo, ws).entries.map((e) => e.Key + ":" + e.Value.map(B).join(":")).join(" ")} {B(Sets.canTranscend(lo, ws))}";
        }
        List<WeaponInst> one = [new() { id = "cannon" }]; var no = new Loadout { modules = null };
        o["nomod"] = Sets.activeSets(no, one).join(" ") + "|" + Sets.setProgress(no, one).values.flatMap((q) => q).map(B).join(" ");
        return o;
    }
    [GoldenDump] static Obj<string> bestiary()
    {
        var o = new Obj<string> { ["ids"] = Bestiary.BESTIARY.keys.join(" "), ["hints"] = Bestiary.HINTS.keys.join(" ") };
        foreach (var (k, b) in Bestiary.BESTIARY) o[k] = $"{T(b.name)} {T(b.role)} {T(b.what)} {T(b.how)} {(b.drop is { } d ? d.kind + ":" + d.id : "null")} {V(b.tint)}";
        foreach (var (k, h) in Bestiary.HINTS) o["hint." + k] = $"{T(h.Value.icon)} {T(h.Value.text)}";
        return o;
    }
    static string nums(Obj<double> q) => q.entries.map((e) => $"{e.Key}:{num(e.Value)}").join(",");
    static string mods(RunMods m) => $"{num(m.threat)} {m.pilot} {new[] { m.enemyHp, m.enemyDmg, m.density, m.bossHp, m.extraMids, m.roomTime }.map(num).join(" ")} {B(m.noKits)} {num(m.healMul)} mul {nums(m.stats.mul)} | add {nums(m.stats.add)} | {num(m.chips)} {num(m.scrapMul)}";
    [GoldenDump] static Obj<string> progress()
    {
        var o = new Obj<string>();
        o["threats"] = Progress.THREATS.keys.join(" "); o["pilots"] = Progress.PILOTS.keys.join(" "); o["THREAT_MAX"] = num(Progress.THREAT_MAX);
        foreach (var (k, t) in Progress.THREATS) o["threat." + k] = $"{T(t.name)} {t.max} {t.pts} {t.icon} {new[] { 0, 1, 2, 3 }.map((n) => T(t.desc(n))).join(" ")}";
        foreach (var (k, p) in Progress.PILOTS) o["pilot." + k] = $"{T(p.name)} {T(p.role)} {p.icon} {T(p.perk)} {T(p.flaw)} mul {nums(p.stats.mul)} | add {nums(p.stats.add)} | {num(p.chips)} {num(p.healMul)} {num(p.scrapMul)}";
        for (int s = 0; s <= 20; s++) o["scrapMul." + s] = num(Progress.threatScrapMul(s));
        o["mods.none"] = mods(Progress.runMods()); o["mods.bad"] = mods(Progress.runMods(new(), "nobody")); o["score.none"] = num(Progress.threatScore());
        var ids = Progress.THREATS.keys;
        foreach (var p in Progress.PILOTS.keys)
        {
            foreach (var id in ids) for (int n = 0; n <= 5; n++) { var sel = new Obj<int> { [id] = n }; o[$"mods.{p}.{id}.{n}"] = $"{num(Progress.threatScore(sel))} {mods(Progress.runMods(sel, p))}"; }
            for (int i = 0; i < 40; i++) { var sel = new Obj<int>(); ids.forEach((id, j) => { sel[id] = (i * (j + 3) + j * 5 + (i >> 2)) % 5; }); o[$"mods.{p}.mix.{i}"] = $"{num(Progress.threatScore(sel))} {mods(Progress.runMods(sel, p))}"; }
        }
        var A = Progress.ACHIEVEMENTS; o["ach"] = A.map((a) => a.id).join(" ");
        foreach (var a in A) o["ach." + a.id] = $"{a.icon} {T(a.goal)} {T(a.name)} {T(a.desc)} {a.reward.kind} {T(a.reward.id)} {num(a.reward.n)} {T(Progress.rewardText(a.reward))}";
        string[] legs = ["walker", "jet"], weps = ["mg", "saber"], arch = [null, "striker", "siege", "carrier", "bulwark"], boss = ["titan", "bastion", "ren"], who = ["rookie", "ace", "scav", "engineer"];
        for (int i = 0; i < 240; i++)
        {
            var r = new RunSummary { win = i % 3 != 0, kills = new[] { 0, 1999, 2000, 3000 }[i % 4], depth = i % 9, rooms = i % 8, level = i, combo = new[] { 0, 299, 300, 500 }[(i >> 1) % 4], mids = (i >> 2) % 7, evolved = (i >> 3 & 1) == 1, transcend = (i >> 4 & 1) == 1, sel = new() { legs = legs[i % 2], weapon = weps[(i >> 1) % 2], arch = arch[i % 5] }, boss = boss[(i >> 1) % 3], threat = i % 19, noKits = i % 5 == 1, pilot = "ace" };
            var L = new LifeStats { runs = i % 13, scrap = new[] { 0, 1499, 1500, 9000 }[i % 4], stationUps = (i >> 1) % 13 }; foreach (var k in who.slice(0, i % 5)) L.pilotWins[k] = 1;
            o["test." + i] = A.map((a) => a.test(r, L) ? 1 : 0).join("");
        }
        o["REWARD_PAINTS"] = Progress.REWARD_PAINTS.join(" "); o["REWARD_ONLY"] = Progress.REWARD_ONLY.join(" ");
        foreach (var (kind, t) in new Obj<List<string>> { ["legs"] = Parts.LEGS.keys, ["frame"] = Parts.FRAMES.keys, ["head"] = Parts.HEADS.keys, ["weapon"] = Weapons.WEAPONS.keys, ["paint"] = Parts.PAINTS.keys, ["pilot"] = Progress.PILOTS.keys })
            foreach (var id in t.concat(["없는것"])) o[$"reward.{kind}.{id}"] = T(Progress.rewardText(new() { kind = kind, id = id }));
        foreach (var n in new[] { 0, 200, 1500, 12.5 }) o["reward.scrap." + str(n)] = T(Progress.rewardText(new() { kind = "scrap", n = n }));
        foreach (var k in new[] { "transcend", "skyace", "blade", "veteran", "inferno", "boss", "void" }) { var p = Parts.PAINTS[k]; o["paint." + k] = p == null ? "null" : $"{T(p.name)} {v(p.main)} {v(p.sub)} {v(p.trim)} {v(p.acc)} {v(p.eye)} {(p.fx != null ? 1 : 0)}"; }
        foreach (var k in new[] { "p_rookie", "p_ace", "p_engineer", "p_berserker", "p_scav", "t_swarm", "t_nokit", "t_clock", "trophy", "lock" }) o["pix." + k] = Icons.PIX[k].join("|");
        return o;
    }
    [GoldenDump] static Obj<string> chips()
    {
        var o = new Obj<string>();
        static string show(List<string[]> c) { var s = c.map((q) => q.map((v, i) => i == 3 ? num(double.Parse(v)) : T(v)).join(" ")).join(" | "); return s == "" ? "-" : s; }
        // 글은 원본 표에서 모은 목록 그대로 (원본 쪽 덤프의 text.N) 를 읽어서 나눠 본다
        foreach (var l in File.ReadAllLines(Godot.ProjectSettings.GlobalizePath("res://build/golden/js/chips.txt")))
            if (l.StartsWith("text.")) { var q = l.Split(" = ", 2); var t = q[1][1..^1].Replace('_', ' '); o[q[0]] = T(t); o["chipify." + q[0][5..]] = show(Chips.chipify(t)); }
        foreach (var id in Weapons.WEAPONS.keys)
            for (int a = 1; a <= 5; a++)
            {
                for (int b = 1; b <= 5; b++) { o[$"weapon.{id}.{a}.{b}.d"] = show(Chips.weaponChips(id, a, b)); foreach (var max in new[] { 1, 9 }) o[$"weapon.{id}.{a}.{b}.{max}"] = show(Chips.weaponChips(id, a, b, max)); }
                if (Weapons.EVOLUTIONS[id] != null) { o[$"weapon.{id}.{a}.evo.d"] = show(Chips.weaponChips(id, a, "evo")); o[$"weapon.{id}.{a}.evo.9"] = show(Chips.weaponChips(id, a, "evo", 9)); }
            }
        o["short"] = Chips.SHORT.keys.join(" "); o["evoShort"] = Chips.EVO_SHORT.keys.join(" ");
        foreach (var (k, q) in Chips.SHORT) o["SHORT." + k] = T(q);
        foreach (var (k, q) in Chips.EVO_SHORT) o["EVO_SHORT." + k] = T(q);
        return o;
    }
}
