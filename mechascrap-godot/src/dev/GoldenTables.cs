// 게임플레이 파일의 모든 데이터 표 비교. tools/golden/tables.golden.mjs 와 짝 (리플렉션으로 끝까지 푼다)
using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
namespace MechaScrap;

public static class GoldenTables
{
    static readonly (string f, Type t, string names)[] TABLES = [
        ("weapons", typeof(Weapons), "WEAPONS MAX_LEVEL EVOLUTIONS FIST SPECIAL_NAMES ARCS ARC_FREE SWIVEL CHARGE"),
        ("enemies", typeof(Enemies), "ENEMY_TYPES AFFIXES NO_BLINK MK1_STATES MK2_STATES HOT FINAL_BOSSES"),
        ("rooms", typeof(Rooms), "ZONES RUN_ZONES REWARDS SPECIALS ZONE_GIMMICK CURVE ROOKIE FIRST TROOPS FACTIONS DOOR_HALF SIDE"),
        ("player", typeof(Player), "STAT_UPS MODES MODE_ORDER"), ("hazards", typeof(RoomHazards), "PROPS ZONE_SPECIAL"), ("guardians", typeof(Guardian), "GUARDIAN_PARTS LEG_ANG HEAD_KIND HEAD_TINT"),
        ("midbosses", typeof(MidBoss), "MIDBOSS_TYPES MIDBOSS_KINDS HP"), ("troops", typeof(Troops), "TROOP_TYPES"), ("pickups", typeof(Pickups), "GEM_TIERS ITEM_COLORS PART_COLORS"),
        ("fx", typeof(Fx), "FIRE SMOKE GLYPHS"), ("upgrades", typeof(Upgrades), "CARD_STEP MAX_WEAPONS SLOT_ORDER SLOT_NAMES"), ("ops", typeof(Ops), "OPS OP_TYPES CP_R"),
        ("meta", typeof(MetaMod), "PRICES RESEARCH META_VERSION SAVE_FORMAT"), ("runhooks", typeof(Runhooks), "NO_MODS"), ("archetypes", typeof(Archetypes), "ARCHETYPES ARCH_IDS"), ("resume", typeof(Resume), "V"),
        ("mobile", typeof(Mobile), "BACK"), ("tutorial", typeof(Tutorial), "STEPS CARD TIPS FEATS"), ("prologue", typeof(Prologue), "HERO SOLO"),
        ("telemetry", typeof(Telemetry), "PLAYTEST SURVEY_URL KEEP_RUNS KEEP_ERRORS BENCH_SEC LIVE"), ("gamepad", typeof(Gamepad), "DEAD HUD_KEYS PAD_KEY SCREENS"), ("sound", typeof(Sound), "DEF MUSIC_VOL"),
    ];
    const BindingFlags ST = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static string T(string s) => s == null ? "null" : $"\"{s.Replace(' ', '_').Replace("\n", "\\n")}\"";
    static bool Dict(object v, out List<(string k, object v)> e)
    {
        e = null; var t = v.GetType(); while (t != null && !(t.IsGenericType && (t.GetGenericTypeDefinition() == typeof(Obj<>) || t.GetGenericTypeDefinition() == typeof(Dictionary<,>)))) t = t.BaseType;
        if (t == null) return false;
        e = []; foreach (var q in (IEnumerable)v) { var K = q.GetType(); e.Add((K.GetProperty("Key").GetValue(q).ToString(), K.GetProperty("Value").GetValue(q))); }
        return true;
    }
    static bool Num(object v) => v is double or int or float;
    static void Dump(Obj<string> o, string p, object v)
    {
        switch (v)
        {
            case null: case false: case 0: case 0.0: case "": return;
            case true: o[p] = "true"; return;
            case double or int or float: o[p] = Golden.num(Convert.ToDouble(v)); return;
            case string s: o[p] = T(s); return;
            case Delegate: o[p] = "fn"; return;
        }
        if (Dict(v, out var e)) { foreach (var (k, q) in e) Dump(o, $"{p}.{k}", q); return; }
        List<object> a = null;
        if (v is V3 c) a = [c.x, c.y, c.z]; else if (v is ITuple tu) { a = []; for (int i = 0; i < tu.Length; i++) a.Add(tu[i]); } else if (v is IEnumerable en) a = [.. en.Cast<object>()];
        if (a != null)
        {
            if (a.Count > 0 && a.All(Num)) { var n = a.Select(Convert.ToDouble).ToList(); if (n.Exists((q) => q != 0)) o[p] = string.Join(' ', n.Select(Golden.num)); return; }
            if (a.Count > 0) o[p + "#"] = a.Count.ToString(); for (int i = 0; i < a.Count; i++) Dump(o, $"{p}.{i}", a[i]); return;
        }
        foreach (var f in v.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public)) Dump(o, $"{p}.{f.Name}", f.GetValue(v));
    }
    [GoldenDump] static Obj<string> tables()
    {
        var o = new Obj<string>();
        foreach (var (f, t, names) in TABLES) foreach (var n in names.Split(' '))
        {
            var v = t.GetField(n, ST) is { } F ? F.GetValue(null) : t.GetMethod(n, ST, []).Invoke(null, null);
            if (Dict(v, out var e) && n != "PAD_KEY") o[$"{f}.{n}#keys"] = string.Join(' ', e.Select((q) => q.k));
            Dump(o, $"{f}.{n}", v);
        }
        foreach (var (k, q) in Tutorial.TIPS) o[$"tips.{k}.touch"] = T(q.touch);
        string chips(List<string[]> a) => string.Join(" | ", a.Select((c) => string.Join(' ', c.Select(T))));
        foreach (var (k, U) in Player.STAT_UPS) for (int n = 1; n <= 5; n++) o[$"fx.{k}.{n}"] = chips(U.fx(n));
        for (int d = -1; d <= 10; d++) o[$"curveAt.{d}"] = Golden.num(Rooms.curveAt(d).hp) + " " + Golden.num(Rooms.curveAt(d + 0.6).swarm);
        foreach (var k in MetaMod.RESEARCH.keys) for (int l = 0; l < 6; l++) o[$"researchCost.{k}.{l}"] = Golden.num(MetaMod.researchCost(k, l));
        for (int l = 1; l <= 30; l++) o[$"xpNeedFor.{l}"] = Golden.num(Game.xpNeedFor(l));
        foreach (var id in Weapons.WEAPONS.keys)
        {
            var w = new WeaponInst { id = id, slot = "armR", level = 3 }; o["weaponName." + id] = T(Weapons.weaponName(w)); o["lvOf." + id] = Golden.num(Weapons.lvOf(w).dmg);
            if (Weapons.EVOLUTIONS.has(id)) { w.evo = true; o["evoName." + id] = T(Weapons.weaponName(w)); }
        }
        foreach (var id in Archetypes.ARCH_IDS) for (int i = 0; i < 6; i++)
        {
            var g = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game)); g.meta = (Meta)RuntimeHelpers.GetUninitializedObject(typeof(Meta)); g.meta.data = new MetaData();
            g.meta.data.life.runs = i > 0 ? i - 1 : 0; g.best = i > 0 ? new BestRecord { depth = i + 2 } : null;
            var p = (Player)RuntimeHelpers.GetUninitializedObject(typeof(Player)); p.siege = i % 2 == 1; p.hp = i * 25; p.stats = new Stats { maxHp = 110 };
            var m = Archetypes.archStatMods(id, i > 0 ? p : null); string q(Obj<double> x) => string.Join(' ', x.Select((e) => $"{e.Key} {Golden.num(e.Value)}"));
            o[$"arch.{id}.{i}"] = $"{(Archetypes.archUnlocked(g, id) ? "true" : "false")} | {q(m.mul)} | {q(m.add)}";
        }
        int j = 0;
        foreach (var legs in Parts.LEGS.keys) foreach (var frame in Parts.FRAMES.keys.concat(["?"])) foreach (var head in Parts.HEADS.keys.concat(["?"]))
        {
            j++; var ups = new Ups { ["power"] = j % 6, ["cooling"] = j % 4, ["servo"] = j % 3, ["frame"] = j % 5, ["focus"] = j % 4, ["field"] = j % 3, ["chain"] = j % 5, ["_lv"] = j % 13, ["_od"] = j % 7 == 0 ? 1 : 0, ["_mhp"] = j % 4, ["_mdmg"] = j % 6, ["_mmag"] = j % 3, ["_mxp"] = j % 5 };
            ups._mode = new[] { null, "walk", "fly", "snipe", "storm" }[j % 5];
            var lo = new Loadout { legs = legs, frame = frame, head = head, modules = new() { ["armor"] = j % 4, ["booster"] = j % 3, ["spike"] = j % 3, ["reactor"] = j % 4, ["antenna"] = j % 3, ["shield"] = j % 4 }, sets = j % 3 != 0 ? [] : ["railgun"], transcend = j % 11 == 0 };
            var st = Player.computeStats(lo, ups); string n(string k) => $"{k} {Golden.num(st[k])}"; string b(string k, bool v) => $"{k} {(v ? "true" : "false")}";
            o[$"stats.{j}"] = string.Join(' ', n("maxHp"), n("speed"), n("accel"), n("armor"), n("dashCharges"), n("dashCd"), n("dashSpeed"), n("knockResist"), n("ram"), n("dmgMul"), n("rateMul"), "sets " + (st.sets.Count > 0 ? string.Join(',', st.sets) : "-"), b("transcend", st.transcend),
                n("rangeMul"), n("pierce"), n("dmgTaken"), b("autoFire", st.autoFire), b("flying", st.flying), n("chain"), n("areaMul"), n("crit"), n("magnet"), n("xpMul"), n("shieldCd"), n("specialCd"));
        }
        return o;
    }
}
