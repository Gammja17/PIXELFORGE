// 이어하기: 방에 들어설 때마다 판 상태를 저장하고, 앱이 꺼지거나 격납고로 나가도 그 방 처음부터 다시 시작한다
//  저장: store 'run' (localStorage 'mechaforge.run'). 지는 순간과 결과 정산 때 지운다. 새로 출격하면 덮어쓴다.
//  방 배치와 갈림길은 rooms.seed 로 정해지므로, 들어가기 직전의 방 상태(pre)와 enter 인자(args)만 있으면 같은 방이 나온다.
//  오프닝/타이틀(prologue.js), 훈련, 자동 테스트는 저장하지 않는다.
//  game/resume.js 이식
namespace MechaScrap;

// 방에 들어가기 직전의 Rooms 상태
public class SavedRooms { public int depth, seed; public bool shopped; public List<PathStep> path; public List<string> zones; public string lastLayout, lastSpecial, lastOp, bossKind, lastZone; }
// store 'run' 의 모양 (JSON 칸 이름 = 아래 이름. pre, args 와 나머지가 한 층에 있다)
public class SavedRun
{
    public double v; public SavedRooms pre; public string[] args; // args: rooms.enter 의 인자 [reward, entrySide, op, zone]
    public double time, xp, xpNeed; public int level, pendingLevels, pendingCrates, chips, escortKills; public bool rookieRun;
    public Selection selection; public RunMods mods; public RunStats stats; public List<string> seen; public int escorts;
    public Loadout loadout;                                       // legs, frame, head, paint, modules, sets, transcend 만
    public List<WeaponInst> weapons;                              // id, slot, level, evo 만
    public Ups ups; public double hp, od; public bool revived;

    static List<object> strs(IEnumerable<string> l) { var r = new List<object>(); foreach (var v in l) r.Add(v); return r; }
    static List<string> strs(object v) { var r = new List<string>(); foreach (var q in JSON.arr(v)) if (q is string s) r.Add(s); return r; }
    static Obj<double> nums(object v) { var r = new Obj<double>(); foreach (var (k, q) in JSON.obj(v)) r[k] = JSON.num(q); return r; }

    public Obj<object> toJson()
    {
        var P = new List<object>();
        foreach (var s in pre.path) P.Add(new Obj<object>() { ["reward"] = s.reward, ["zone"] = s.zone, ["layout"] = s.layout, ["special"] = s.special, ["op"] = s.op });
        var W = new List<object>();
        foreach (var w in weapons) W.Add(new Obj<object>() { ["id"] = w.id, ["slot"] = w.slot, ["level"] = w.level, ["evo"] = w.evo });
        var U = JSON.from(ups); if (ups._mode != null) U["_mode"] = ups._mode;
        var m = mods;
        return new Obj<object>()
        {
            ["v"] = v,
            ["pre"] = new Obj<object>() { ["depth"] = pre.depth, ["shopped"] = pre.shopped, ["path"] = P, ["seed"] = pre.seed, ["zones"] = pre.zones != null ? strs(pre.zones) : null, ["lastLayout"] = pre.lastLayout, ["lastSpecial"] = pre.lastSpecial, ["lastOp"] = pre.lastOp, ["bossKind"] = pre.bossKind, ["lastZone"] = pre.lastZone },
            ["args"] = strs(args),
            ["time"] = time, ["level"] = level, ["xp"] = xp, ["xpNeed"] = xpNeed, ["pendingLevels"] = pendingLevels, ["pendingCrates"] = pendingCrates, ["chips"] = chips, ["rookieRun"] = rookieRun, ["escortKills"] = escortKills,
            ["selection"] = selection.toJson(),
            ["mods"] = new Obj<object>()
            {
                ["threat"] = m.threat, ["pilot"] = m.pilot, ["enemyHp"] = m.enemyHp, ["enemyDmg"] = m.enemyDmg, ["density"] = m.density, ["bossHp"] = m.bossHp, ["extraMids"] = m.extraMids, ["roomTime"] = m.roomTime,
                ["noKits"] = m.noKits, ["healMul"] = m.healMul, ["stats"] = new Obj<object>() { ["mul"] = JSON.from(m.stats.mul), ["add"] = JSON.from(m.stats.add) }, ["chips"] = m.chips, ["scrapMul"] = m.scrapMul,
            },
            ["stats"] = new Obj<object>() { ["kills"] = stats.kills, ["dealt"] = stats.dealt, ["taken"] = stats.taken, ["bestCombo"] = stats.bestCombo, ["mids"] = stats.mids, ["byWeapon"] = JSON.from(stats.byWeapon) },
            ["seen"] = strs(seen), ["escorts"] = escorts,
            ["loadout"] = new Obj<object>() { ["legs"] = loadout.legs, ["frame"] = loadout.frame, ["head"] = loadout.head, ["paint"] = loadout.paint, ["modules"] = JSON.from(loadout.modules), ["sets"] = strs(loadout.sets ?? []), ["transcend"] = loadout.transcend },
            ["weapons"] = W, ["ups"] = U, ["hp"] = hp, ["od"] = od, ["revived"] = revived,
        };
    }

    // 모양이 틀리면 null (원본의 valid 검사 + 읽기)
    public static SavedRun from(object json)
    {
        try
        {
            static bool num(object q) => q is double d && double.IsFinite(d);
            static double n(object q) => (double)q;
            var s = (Obj<object>)json; var L = (Obj<object>)s["loadout"]; var R = (Obj<object>)s["pre"];
            var ws = s["weapons"] as List<object>; var zs = R["zones"] as List<object>; var ar = s["args"] as List<object>; var sel = (Obj<object>)s["selection"];
            bool ok = num(s["v"]) && n(s["v"]) == Resume.V && new[] { s["time"], s["level"], s["xp"], s["xpNeed"], s["chips"], s["hp"], R["depth"], R["seed"] }.every(num) && n(s["hp"]) > 0 && n(s["xpNeed"]) > 0
                && Parts.LEGS[L["legs"] as string] != null && Parts.FRAMES[L["frame"] as string] != null && Parts.HEADS[L["head"] as string] != null && Parts.PAINTS[L["paint"] as string] != null
                && ws != null && ws.every((q) => { var w = (Obj<object>)q; var W = Weapons.WEAPONS[w["id"] as string]; return W != null && num(w["level"]) && n(w["level"]) >= 1 && n(w["level"]) <= W.levels.Length && w["slot"] is string; })
                && ((Obj<object>)L["modules"]).keys.every((k) => Parts.MODULES[k] != null)
                && zs != null && zs.Count > 0 && zs.every((z) => Rooms.ZONES[z as string] != null) && Enemies.FINAL_BOSSES[R["bossKind"] as string] != null && R["path"] is List<object>
                && ar != null && ar.Count > 0 && ar[0] is string && Archetypes.ARCHETYPES[JSON.truthy(sel["arch"]) ? sel["arch"] as string : "striker"] != null
                && ((Obj<object>)((Obj<object>)s["mods"])["stats"])["mul"] is Obj<object> && JSON.truthy(s["stats"]) && JSON.truthy(s["ups"]);
            if (!ok) return null;
            var M = JSON.obj(s["mods"]); var MS = JSON.obj(M["stats"]); var S = JSON.obj(s["stats"]);
            var mods = new Obj<int>(); foreach (var (k, q) in (Obj<object>)L["modules"]) mods[k] = (int)JSON.num(q);
            var ups = new Ups(); foreach (var (k, q) in JSON.obj(s["ups"])) if (k == "_mode") ups._mode = q as string; else ups[k] = JSON.num(q);
            string arg(int i) => i < ar.Count ? ar[i] as string : null;
            return new SavedRun
            {
                v = n(s["v"]),
                pre = new SavedRooms
                {
                    depth = (int)n(R["depth"]), seed = (int)n(R["seed"]), shopped = JSON.truthy(R["shopped"]),
                    path = JSON.arr(R["path"]).map((q) => { var o = JSON.obj(q); return new PathStep { reward = o["reward"] as string, zone = o["zone"] as string, layout = o["layout"] as string, special = o["special"] as string, op = o["op"] as string }; }),
                    zones = strs(zs), lastLayout = R["lastLayout"] as string, lastSpecial = R["lastSpecial"] as string, lastOp = R["lastOp"] as string, bossKind = R["bossKind"] as string, lastZone = R["lastZone"] as string,
                },
                args = [arg(0), arg(1), arg(2), arg(3)],
                time = n(s["time"]), xp = n(s["xp"]), xpNeed = n(s["xpNeed"]), level = (int)n(s["level"]), pendingLevels = (int)JSON.num(s["pendingLevels"]), pendingCrates = (int)JSON.num(s["pendingCrates"]), chips = (int)n(s["chips"]), escortKills = (int)JSON.num(s["escortKills"]), rookieRun = JSON.truthy(s["rookieRun"]),
                selection = Selection.from(sel),
                mods = new RunMods
                {
                    threat = JSON.num(M["threat"]), pilot = M["pilot"] as string, enemyHp = JSON.num(M["enemyHp"], 1), enemyDmg = JSON.num(M["enemyDmg"], 1), density = JSON.num(M["density"], 1), bossHp = JSON.num(M["bossHp"], 1), extraMids = (int)JSON.num(M["extraMids"]), roomTime = JSON.num(M["roomTime"], 1),
                    noKits = JSON.truthy(M["noKits"]), healMul = JSON.num(M["healMul"], 1), stats = new StatMods { mul = nums(MS["mul"]), add = nums(MS["add"]) }, chips = (int)JSON.num(M["chips"]), scrapMul = JSON.num(M["scrapMul"], 1),
                },
                stats = new RunStats { kills = JSON.num(S["kills"]), dealt = JSON.num(S["dealt"]), taken = JSON.num(S["taken"]), bestCombo = JSON.num(S["bestCombo"]), mids = JSON.num(S["mids"]), byWeapon = nums(S["byWeapon"]) },
                seen = strs(s["seen"]), escorts = (int)JSON.num(s["escorts"]),
                loadout = new Loadout { legs = L["legs"] as string, frame = L["frame"] as string, head = L["head"] as string, paint = L["paint"] as string, modules = mods, sets = strs(L["sets"]), transcend = JSON.truthy(L["transcend"]) },
                weapons = ws.map((q) => { var w = (Obj<object>)q; return new WeaponInst { id = w["id"] as string, slot = w["slot"] as string, level = (int)n(w["level"]), evo = JSON.truthy(w["evo"]) }; }),
                ups = ups, hp = n(s["hp"]), od = JSON.num(s["od"]), revived = JSON.truthy(s["revived"]),
            };
        }
        catch { return null; }
    }
}
public class ResumeApi { public Func<SavedRun> load; public Action clear; public Func<bool> start; public Func<SavedRun, string> label; }   // label(null) = 저장된 판을 읽어서

public static class Resume
{
    public const double V = 1;                                    // 판 상태 형식. 바꾸면 올린다 (다른 버전의 저장은 버린다)

    // game.resume, game.restoreRun 을 붙인다
    public static void installResume(Game game, Store store)
    {
        var g = game; var p = g.player; var R = g.rooms;
        bool off = Telemetry.AUTOTEST || Telemetry.BENCH;
        SavedRooms lastPre = null; string[] lastArgs = null;      // 마지막 enter 의 { pre, args }

        { var orig = R.enter; R.enter = (reward, entrySide, op, zone) => {
            lastPre = new SavedRooms
            {
                depth = R.depth, shopped = R.shopped, path = R.path.map((q) => new PathStep { reward = q.reward, zone = q.zone, layout = q.layout, special = q.special, op = q.op }), seed = R.seed, zones = R.zones?.slice(),
                lastLayout = R.lastLayout, lastSpecial = R.lastSpecial, lastOp = R.lastOp, bossKind = R.bossKind, lastZone = R.lastZone,
            };
            lastArgs = [reward, entrySide, op, zone];
            orig(reward, entrySide, op, zone);
            if (g.state == "transition") save(); // 문을 지나 들어온 방. 첫 방은 startRun 이 끝난 뒤에 저장한다
        }; }

        void save()
        {
            if (off || lastPre == null || !string.IsNullOrEmpty(g.prologue?.state) || g.trainingRun && R.reward == "start") return;
            var lo = p.loadout; var ups = p.ups.copy(); ups["_od"] = 0;
            store.set("run", new SavedRun
            {
                v = V, pre = lastPre, args = lastArgs,
                time = g.time, level = g.level, xp = g.xp, xpNeed = g.xpNeed, pendingLevels = g.pendingLevels, pendingCrates = g.pendingCrates, chips = g.chips, rookieRun = g.rookieRun, escortKills = g.escortKills,
                selection = g.selection, mods = g.mods, stats = g.stats, seen = [.. g.seen], escorts = g.escorts.length,
                loadout = lo, weapons = g.weapons.list,
                ups = ups, hp = p.hp, od = p.odT > 0 ? 0 : p.od, revived = p.revived,
            }.toJson());
        }
        void clear() => store.set("run", (object)null);
        SavedRun load() { var s = store.get("run"); if (!JSON.truthy(s)) return null; if (SavedRun.from(s) is { } r) return r; clear(); return null; }

        // 저장한 판을 되살린다 (GameMain.cs startRun 이 첫 방 대신 부른다)
        g.restoreRun = (s) =>
        {
            g.time = s.time; g.level = s.level; g.xp = s.xp; g.xpNeed = s.xpNeed; g.pendingLevels = s.pendingLevels; g.pendingCrates = s.pendingCrates; g.chips = s.chips; g.escortKills = s.escortKills;
            g.rookieRun = s.rookieRun; g.stats = s.stats; g.seen = [.. s.seen];
            var lo = g.loadout = new Loadout { legs = s.loadout.legs, frame = s.loadout.frame, head = s.loadout.head, paint = s.loadout.paint, modules = s.loadout.modules, sets = s.loadout.sets, transcend = s.loadout.transcend, weapons = s.weapons.map((w) => new WeaponInst { id = w.id, slot = w.slot, evo = w.evo }) };
            g.weapons.list = s.weapons.map((w) => new WeaponInst { id = w.id, slot = w.slot, level = w.level, evo = w.evo, cd = 0.4 });
            p.reset(lo); p.ups = s.ups.copy(); p.rebuild();
            R.depth = s.pre.depth; R.shopped = s.pre.shopped; R.path = s.pre.path; R.seed = s.pre.seed; R.zones = s.pre.zones; R.lastLayout = s.pre.lastLayout; R.lastSpecial = s.pre.lastSpecial; R.lastOp = s.pre.lastOp; R.bossKind = s.pre.bossKind; R.lastZone = s.pre.lastZone;
            R.enter(s.args[0], s.args[1] ?? "E", s.args[2], s.args[3]);
            g.archStart(); // 계열 규칙 켜기 (체력과 호위 드론은 처음 값이 되므로 뒤에서 되돌린다)
            if (g.escorts.length > 0 || s.escorts > 0) { g.escorts = []; for (int i = 0; i < Math.min(5, s.escorts); i++) g.escorts.push(new Escort { a = i * 1.26, cd = 0.3 + i * 0.1, x = p.x, z = p.z, y = 1.6, t = 0 }); }
            g.escortKills = s.escortKills;
            p.revived = s.revived; p.od = s.od;
            p.hp = Math.min(p.stats.maxHp, s.hp); p.refreshStats();
            p.size = p.sizeGoal;
        };

        { var orig = g.startRun; g.startRun = (S) => { orig(S); save(); }; }
        { var orig = g.gameOver; g.gameOver = () => { orig(); if (g.state == "dying") clear(); }; }
        { var orig = g.meta.finishRun; g.meta.finishRun = (q) => { var r = orig(q); clear(); return r; }; }

        g.resume = new ResumeApi
        {
            load = load, clear = clear,
            start = () => { var s = load(); if (s == null) return false; g.startRun(s); return true; },
            // 버튼에 붙이는 짧은 설명: '사막 4/9'
            label = (s) => { s ??= load(); if (s == null) return ""; int d = s.pre.depth + 1; return $"{(s.args[0] == "boss" ? "최종 보스" : Rooms.ZONES[s.pre.zones[Math.min(s.pre.zones.length - 1, d / 3)]].name)} {d}/{R.last}"; },
        };
    }
}
