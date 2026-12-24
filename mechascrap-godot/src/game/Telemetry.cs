// 플레이테스트 계측. 외부 서버로는 아무것도 보내지 않는다 (기록은 이 브라우저 localStorage 'mechaforge.telemetry' 에만)
//
//  1. 플레이 기록  판 시작/끝, 결과(win / death / quit), 죽은 방(깊이, 구역, 방 종류, 작전), 판 길이, 레벨, 처치, 고른 카드/노획/정비,
//                  몇 번째 판, 튜토리얼 완료/건너뜀, 첫 레벨업까지 걸린 시간, 판마다 FPS 요약(평균, 하위 1%, 최저)과 최대 적/탄 수,
//                  JS 오류(메시지, 스택 앞부분, 그때 상태). 최근 50판, 오류 30건까지
//                  결과 화면 '테스트 기록 복사' → 요약 JSON 을 클립보드로 (테스터가 설문에 붙여넣기). 설문 주소는 SURVEY_URL
//  2. 성능         F3 또는 `-- fps`: FPS, 프레임 시간, 적/탄/파티클 수, 그리기 호출 수 오버레이
//                  `-- bench`: 마지막 구역 수준 물량을 30초 띄우고 FPS 요약을 화면과 document.title 에 (rAF 실측이라 창이 보여야 한다)
//  3. 자동 완주    `-- autotest`: 고정 프레임(1/60)으로 출격 → 방 진행 → 수호자 → 타이탄(MK-II) → 승리. rAF 대신 직접 engine.step,
//                  setTimeout 도 게임 시간으로 돌린다. 결과는 document.title 'AUTOTEST PASS ...' / 'AUTOTEST FAIL <이유>'
//                  (창 제목과 표준 출력에도 같은 줄을 쓴다. `legs=rotor weapon=laser boss=ren` 처럼 덧붙일 수 있다)
//  bench / autotest 는 메모리 저장소를 써서 실제 저장(고철, 업적, 이 기록)을 건드리지 않는다
//
//  main.js 생성자에서 installTelemetry(game, store) 한 줄로 건다. 다른 파일은 고치지 않고 인스턴스 메서드를 감싸기만 한다 (runhooks.js 와 같은 방식)
//  콘솔: game.telemetry.summary(), game.telemetry.db, game.telemetry.clear()
//  game/telemetry.js 이식
//
//  Main.cs 가 부르는 것: Telemetry.boot() 를 _Ready 의 맨 처음(저장소를 읽기 전)에, 잡은 예외는 Telemetry.error(e)
using System.Threading.Tasks;
using Godot;
using static MechaScrap.Dom;

namespace MechaScrap;

public class TeleFps { public int n; public double sum, max; public int[] h = new int[201]; }                       // 0.5ms 칸 히스토그램
public class FpsSummary
{
    public double avg, low1, min, ms; public int frames;
    public Obj<object> toJson() => new() { ["avg"] = avg, ["low1"] = low1, ["min"] = min, ["ms"] = ms, ["frames"] = frames };
    public static FpsSummary from(object j) => j is Obj<object> o ? new() { avg = JSON.num(o["avg"]), low1 = JSON.num(o["low1"]), min = JSON.num(o["min"]), ms = JSON.num(o["ms"]), frames = (int)JSON.num(o["frames"]) } : null;
}
public class TeleBuild
{
    public string arch, legs, frame, head, weapon, paint, pilot; public double threat;
    public Obj<object> toJson() => new() { ["arch"] = arch, ["legs"] = legs, ["frame"] = frame, ["head"] = head, ["weapon"] = weapon, ["paint"] = paint, ["pilot"] = pilot, ["threat"] = threat };
    public static TeleBuild from(object j) => j is Obj<object> o ? new() { arch = o["arch"] as string, legs = o["legs"] as string, frame = o["frame"] as string, head = o["head"] as string, weapon = o["weapon"] as string, paint = o["paint"] as string, pilot = o["pilot"] as string, threat = JSON.num(o["threat"]) } : null;
}
public class TeleCard                                                                                                 // 고른 카드, 노획, 정비소
{
    public double t; public int lv; public string src, kind, id, name, act; public double? to;
    public Obj<object> toJson() { var o = new Obj<object>() { ["t"] = t, ["lv"] = lv, ["src"] = src, ["kind"] = kind, ["id"] = id }; Tele.opt(o, "to", to); Tele.opt(o, "name", name); Tele.opt(o, "act", act); return o; }
    public static TeleCard from(object j) { var o = JSON.obj(j); return new() { t = JSON.num(o["t"]), lv = (int)JSON.num(o["lv"]), src = o["src"] as string, kind = o["kind"] as string, id = o["id"] as string, name = o["name"] as string, act = o["act"] as string, to = Tele.numq(o["to"]) }; }
}
public class TeleRoom                                                                                                 // JSON 에서는 배열
{
    public int depth; public string reward, op, zone; public double t;
    public List<object> toJson() => [depth, reward, op, zone, t];
    public static TeleRoom from(object j) { var a = JSON.arr(j); object at(int i) => i < a.Count ? a[i] : null; return new() { depth = (int)JSON.num(at(0)), reward = at(1) as string, op = at(2) as string, zone = at(3) as string, t = JSON.num(at(4)) }; }
}
public class TeleKill
{
    public double dmg; public double? dist; public string near; public int shots;
    public Obj<object> toJson() => new() { ["dmg"] = dmg, ["near"] = near, ["dist"] = dist, ["shots"] = shots };
    public static TeleKill from(object j) => j is Obj<object> o ? new() { dmg = JSON.num(o["dmg"]), near = o["near"] as string, dist = Tele.numq(o["dist"]), shots = (int)JSON.num(o["shots"]) } : null;
}
public class TeleRun
{
    public double n; public string at, result, mode; public TeleBuild build; public string boss; public int last;
    public double time, wall; public double? wall0, firstLv; public string tut;
    public List<TeleCard> cards = []; public List<TeleRoom> path = []; public int errors, maxEnemies, maxShots; public bool closed;
    // 판이 끝날 때 (depth 는 방에 들어갈 때마다) 채운다. null = 원본의 undefined
    public int? depth, level; public string zone, room, op, special, phase; public double? kills, combo, chips;
    public List<string> weapons, modules; public FpsSummary fps; public TeleKill killedBy;
    public Obj<object> toJson()
    {
        var o = new Obj<object>() { ["n"] = n, ["at"] = at, ["result"] = result };
        Tele.opt(o, "mode", mode);
        o.assign(new Obj<object>() { ["build"] = build?.toJson(), ["boss"] = boss, ["last"] = last, ["time"] = time, ["wall"] = wall, ["firstLv"] = firstLv, ["tut"] = tut,
            ["cards"] = JSON.from(cards.map((c) => c.toJson())), ["path"] = JSON.from(path.map((q) => q.toJson())), ["errors"] = errors, ["maxEnemies"] = maxEnemies, ["maxShots"] = maxShots });
        Tele.opt(o, "wall0", wall0); Tele.opt(o, "depth", depth);
        if (weapons != null) // end() 를 거친 판
            o.assign(new Obj<object>() { ["zone"] = zone, ["room"] = room, ["op"] = op, ["special"] = special, ["phase"] = phase, ["level"] = level, ["kills"] = kills, ["combo"] = combo, ["chips"] = chips,
                ["weapons"] = JSON.from(weapons), ["modules"] = JSON.from(modules), ["fps"] = fps?.toJson() });
        if (closed) o["closed"] = true;
        Tele.opt(o, "killedBy", killedBy?.toJson());
        return o;
    }
    public static TeleRun from(object j)
    {
        var o = JSON.obj(j); List<string> strs(string k) => o[k] is List<object> l ? l.map((q) => q as string) : null; int num(string k) => (int)JSON.num(o[k]);
        return new()
        {
            n = JSON.num(o["n"]), at = o["at"] as string, result = o["result"] as string, mode = o["mode"] as string, build = TeleBuild.from(o["build"]), boss = o["boss"] as string, last = num("last"),
            time = JSON.num(o["time"]), wall = JSON.num(o["wall"]), wall0 = Tele.numq(o["wall0"]), firstLv = Tele.numq(o["firstLv"]), tut = o["tut"] as string,
            cards = JSON.arr(o["cards"]).map(TeleCard.from), path = JSON.arr(o["path"]).map(TeleRoom.from), errors = num("errors"), maxEnemies = num("maxEnemies"), maxShots = num("maxShots"), closed = JSON.truthy(o["closed"]),
            depth = (int?)Tele.numq(o["depth"]), level = (int?)Tele.numq(o["level"]), zone = o["zone"] as string, room = o["room"] as string, op = o["op"] as string, special = o["special"] as string, phase = o["phase"] as string,
            kills = Tele.numq(o["kills"]), combo = Tele.numq(o["combo"]), chips = Tele.numq(o["chips"]), weapons = strs("weapons"), modules = strs("modules"), fps = FpsSummary.from(o["fps"]), killedBy = TeleKill.from(o["killedBy"]),
        };
    }
}
public class TeleSnap
{
    public string state, room, op, zone; public int depth, lv, enemies; public double t; public double? run;
    public Obj<object> toJson() => new() { ["state"] = state, ["depth"] = depth, ["room"] = room, ["op"] = op, ["zone"] = zone, ["t"] = t, ["lv"] = lv, ["enemies"] = enemies, ["run"] = run };
    public static TeleSnap from(object j) => j is Obj<object> o ? new() { state = o["state"] as string, depth = (int)JSON.num(o["depth"]), room = o["room"] as string, op = o["op"] as string, zone = o["zone"] as string, t = JSON.num(o["t"]), lv = (int)JSON.num(o["lv"]), enemies = (int)JSON.num(o["enemies"]), run = Tele.numq(o["run"]) } : null;
}
public class TeleError
{
    public string at, msg, stack, src; public int n = 1; public TeleSnap state;
    public Obj<object> toJson() { var o = new Obj<object>() { ["at"] = at, ["msg"] = msg, ["stack"] = stack, ["src"] = src, ["n"] = n }; Tele.opt(o, "state", state?.toJson()); return o; }
    public static TeleError from(object j) { var o = JSON.obj(j); return new() { at = o["at"] as string, msg = o["msg"] as string ?? "", stack = o["stack"] as string ?? "", src = o["src"] as string, n = (int)JSON.num(o["n"], 1), state = TeleSnap.from(o["state"]) }; }
}
public class TeleDb
{
    public double v = 1, total; public string id, since; public List<TeleRun> runs = []; public List<TeleError> errors = []; public string tutorial; public double? firstLv;
    public Obj<object> toJson()
    {
        var o = new Obj<object>() { ["v"] = v, ["id"] = id, ["since"] = since, ["total"] = total, ["runs"] = JSON.from(runs.map((r) => r.toJson())), ["errors"] = JSON.from(errors.map((e) => e.toJson())) };
        Tele.opt(o, "tutorial", tutorial); Tele.opt(o, "firstLv", firstLv);
        return o;
    }
    public static TeleDb from(Obj<object> o) => o == null ? new() : new()
    {
        id = o["id"] as string, since = o["since"] as string, total = JSON.num(o["total"]), runs = JSON.arr(o["runs"]).map(TeleRun.from), errors = JSON.arr(o["errors"]).map(TeleError.from),
        tutorial = o["tutorial"] as string, firstLv = Tele.numq(o["firstLv"]),
    };
}
static class Tele
{
    public static void opt(Obj<object> o, string k, object v) { if (v != null) o[k] = v; }      // undefined 인 칸은 JSON 에 없다
    public static double? numq(object v) => v is double or int ? JSON.num(v) : null;
}
public class TeleBot { public DoorInfo door; public int room = -2; public double t, tick, spT, chkT, sideT; public Flow flow; public int? flowRoom; public double? px, pz; public int side; }
public class TeleBench { public bool on, hidden, driven; public TeleFps f; public int maxE, maxP; public double sumE, draws, t0, surgeT; }
public class TeleHud { public bool on; public Element el; public int n; public double sum, max, work, t0; }
public class TelemetryApi { public TeleDb db; public Func<string> summary; public Action save, clear; public Func<TeleRun> getRun; public Func<bool> getHud; public Action<bool> setHud; public TeleRun run => getRun(); public bool hud { get => getHud(); set => setHud(value); } }

public static class Telemetry
{
    public const bool PLAYTEST = false;                           // 결과 화면의 '테스트 기록 복사' 버튼 (플레이테스트 때만 true)
    public const string SURVEY_URL = "";                          // 플레이테스트 설문 주소. 비어 있으면 결과 화면에 설문 버튼을 숨긴다
    public const int KEEP_RUNS = 50, KEEP_ERRORS = 30; public const double BENCH_SEC = 30;

    // 원본의 주소 뒤 ?bench=1&legs=rotor → 실행 인자 `-- bench legs=rotor`. 웹에서는 주소 뒤에 그대로 붙여도 된다
    static readonly bool web = OS.HasFeature("web");
    static readonly Obj<string> Q = readArgs();
    static Obj<string> readArgs()
    {
        var r = new Obj<string>();
        foreach (var a in OS.GetCmdlineUserArgs()) { var q = a.TrimStart('-'); int i = q.IndexOf('='); if (i < 0) r[q] = ""; else r[q[..i]] = q[(i + 1)..]; }
        if (web) foreach (var a in js("location.search").TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)) { int i = a.IndexOf('='); var k = Uri.UnescapeDataString(i < 0 ? a : a[..i]); if (!r.has(k)) r[k] = i < 0 ? "" : Uri.UnescapeDataString(a[(i + 1)..]); }
        return r;
    }
    static string js(string code) { try { return JavaScriptBridge.Eval($"String({code})", true).AsString() ?? ""; } catch { return ""; } }
    public static string param(string k) => Q[k];                 // 없으면 null
    public static bool flag(string k) => Q.has(k) && Q[k] != "0";
    public static readonly bool AUTOTEST = flag("autotest"), BENCH = flag("bench");

    // ---- 오류: 게임이 뜨기 전 것도 모아 둔다 ----
    static readonly List<TeleError> early = [];
    static Action<TeleError> onError = early.Add;
    static TeleError errInfo(string msg, string stack, string src) => new()
    {
        at = JsDate.iso(), msg = (msg ?? "").slice(0, 300),
        stack = (stack ?? "").splitJs("\n").slice(0, 6).map((s) => s.trim()).join("\n").slice(0, 900), src = src, n = 1,
    };
    // 브라우저의 error.stack 처럼 첫 줄은 내용, 그다음부터 부른 자리
    static string stackOf(Exception e) => $"{e.GetType().Name}: {e.Message.splitJs("\n")[0]}\n{e.StackTrace}";
    /// 잡히지 않은 예외 (원본의 window 'error'). Main.cs 와 UI 의 이벤트 처리기가 부른다. src 를 비우면 터진 함수 이름
    public static void error(Exception e, string src = null)
    {
        if (src == null)
        {
            var top = (e.StackTrace ?? "").splitJs("\n")[0].trim(); if (top.startsWith("at ")) top = top.slice(3);
            int i = top.IndexOf('('); src = i > 0 ? top[..i] : top;
        }
        onError(errInfo(e.Message, stackOf(e), src));
    }

    /// 결과를 알리는 자리: 문서 제목(원본과 같음), 창 제목, 표준 출력
    static void setTitle(string s, string log = null)
    {
        if (document != null) document.title = s;
        DisplayServer.WindowSetTitle(s.splitJs("\n")[0]);
        GD.Print(log ?? s);
    }
    static bool booted;
    public static string benchResult, autotestResult;             // JSON (원본의 window.benchResult / autotestResult)

    /// 원본 모듈이 불릴 때 하던 일. 게임을 만들기 전, 저장소를 처음 읽기 전에 한 번
    public static void boot()
    {
        // ---- 테스트 모드: 메모리 저장소 (튜토리얼은 끝낸 것으로) ----
        if (AUTOTEST || BENCH) localStorage.useMemory(new() { ["mechaforge.tutorial"] = "1" });
        // 렌더러가 안 뜨면 게임 객체가 안 생긴다
        if (AUTOTEST) realTimeout(() => { if (!booted) setTitle($"AUTOTEST FAIL boot: {document?.getElementById("error-msg")?.textContent ?? (early.Count > 0 ? early[0].msg : "game 없음")}"); }, 8000);
    }

    static double r1(double v) => Math.round(v * 10) / 10;
    static Element D(string id) => document.getElementById(id);   // 원본의 $

    // ---- 프레임 시간 → FPS 요약. 0.5ms 칸 히스토그램 (100ms 넘는 프레임은 마지막 칸) ----
    const double HB = 0.5; const int HN = 200;
    internal static void addFrame(TeleFps f, double ms) { f.n++; f.sum += ms; if (ms > f.max) f.max = ms; f.h[(int)Math.min(HN, Math.floor(ms / HB))]++; }
    // avg: 평균 FPS, low1: 느린 쪽 1% 경계 프레임의 FPS (99 퍼센타일 프레임 시간), min: 가장 느린 프레임
    internal static FpsSummary fpsSummary(TeleFps f)
    {
        if (f == null || f.n == 0) return null;
        int k = Math.max(1, Math.ceili(f.n * 0.01)), i = HN;
        for (; i > 0; i--) if ((k -= f.h[i]) <= 0) break;
        double p99 = Math.min(f.max, (i + 0.5) * HB);
        return new() { avg = r1((1000.0 * f.n) / f.sum), low1 = r1(1000 / p99), min = r1(1000 / f.max), ms = r1(f.sum / f.n), frames = f.n };
    }

    static readonly HashSet<string> LIVE = ["play", "levelup", "install", "transition", "station", "dying", "victoryWait"];

    // game.telemetry 를 붙인다
    public static void installTelemetry(Game game, Store store)
    {
        var g = game; var R = g.rooms; var en = g.enemies; var p = g.player; var eng = g.engine; var shots = g.shots;
        string mode = AUTOTEST ? "autotest" : BENCH ? "bench" : null;

        // ---- 저장 ----
        var db = TeleDb.from(store.obj("telemetry"));
        db.v = 1; if (string.IsNullOrEmpty(db.id)) db.id = randomId(); if (string.IsNullOrEmpty(db.since)) db.since = JsDate.iso();
        foreach (var r in db.runs) if (string.IsNullOrEmpty(r.result)) { r.result = "quit"; r.closed = true; } // 지난번에 창을 닫아 끝을 못 적은 판
        void save()
        {
            if (db.runs.Count > KEEP_RUNS) db.runs.splice(0, db.runs.Count - KEEP_RUNS);
            if (db.errors.Count > KEEP_ERRORS) db.errors.splice(0, db.errors.Count - KEEP_ERRORS);
            store.set("telemetry", db.toJson());
        }
        string orNull(string s) => string.IsNullOrEmpty(s) ? null : s;   // `x || null`

        TeleRun cur = null; TeleFps fps = null; TeleKill lastHurt = null;
        bool open() => cur != null && cur.result == null;         // cur && !cur.result
        TeleSnap snap() => new() { state = g.state, depth = R.depth, room = R.reward, op = orNull(R.op), zone = R.zone, t = r1(g.time), lv = g.level, enemies = en.list.Count, run = open() ? cur.n : null };

        // ---- 오류 ----
        List<Action<TeleError>> errListeners = [];
        onError = (e) =>
        {
            e.state = snap();
            var last = db.errors.Count > 0 ? db.errors[^1] : null;
            if (last != null && last.msg == e.msg && last.src == e.src) { last.n++; last.state = e.state; } else db.errors.push(e);
            if (open()) cur.errors++;
            save();
            foreach (var f in errListeners) f(e);
        };
        foreach (var e in early.splice(0)) onError(e);

        // ---- 판 시작 / 끝 ----
        void begin()
        {
            var s = g.selection; var m = g.mods;
            db.total++;
            cur = new TeleRun
            {
                n = db.total, at = JsDate.iso(), result = null, mode = mode,
                build = new() { arch = g.arch, legs = s.legs, frame = s.frame, head = s.head, weapon = s.weapon, paint = s.paint, pilot = m.pilot, threat = m.threat },
                boss = R.bossKind, last = R.last,
            };
            cur.wall0 = now();
            fps = new();
            db.runs.push(cur);
            if (g.tutorial?.active == true) cur.tut = "on";
            save();
            if (D("rescopytext") != null) D("rescopytext").hidden = true;
            if (D("rescopy") != null) D("rescopy").textContent = "테스트 기록 복사";
        }
        void end(string result, bool closed = false)
        {
            if (!open()) return;
            var lo = p.loadout;
            cur.result = result; cur.time = r1(g.time); cur.wall = Math.round((now() - cur.wall0.Value) / 1000);
            cur.depth = R.depth; cur.zone = R.zone; cur.room = R.reward; cur.op = orNull(R.op); cur.special = orNull(R.special); cur.phase = R.phase;
            cur.level = g.level; cur.kills = g.stats?.kills ?? 0; cur.combo = g.stats?.bestCombo ?? 0; cur.chips = g.chips;
            cur.weapons = g.weapons.list.map((w) => $"{w.id}{(w.evo ? "*" : "")}:{w.level}"); cur.modules = (lo.modules ?? new()).entries.map((q) => $"{q.Key}:{q.Value}");
            cur.fps = fpsSummary(fps);
            if (closed) cur.closed = true;
            if (cur.tut == "on") cur.tut = $"quit:{g.tutorial?.step ?? "?"}";
            if (result == "death" && lastHurt != null) cur.killedBy = lastHurt;
            cur.wall0 = null;
            save();
        }

        { var orig = g.startRun; g.startRun = (S) => { end("quit"); orig(S); begin(); }; }
        { var orig = g.toHangar; g.toHangar = () => { end("quit"); orig(); }; }
        { var orig = g.gameOver; g.gameOver = () => { var was = g.state; orig(); if (was == "play" && g.state == "dying") end("death"); }; }
        { var orig = g.victory; g.victory = () => { orig(); end("win"); }; }
        addEventListener("pagehide", () => end("quit", closed: true));
        document.addEventListener("visibilitychange", () => { if (document.hidden && open()) { cur.time = r1(g.time); cur.depth = R.depth; save(); } });

        // 방 이동 경로: [깊이, 방 종류, 작전, 구역, 들어간 시각(초)]
        { var orig = R.enter; R.enter = (reward, entrySide, op, zone) => { orig(reward, entrySide, op, zone); if (open()) { cur.path.push(new TeleRoom { depth = R.depth, reward = R.reward, op = R.op ?? "", zone = R.zone, t = r1(g.time) }); cur.depth = R.depth; save(); } }; }
        // 고른 카드 / 노획 / 정비
        {
            var orig = g.pick; g.pick = (i) =>
            {
                var c = g.state == "levelup" && g.choices != null && i >= 0 && i < g.choices.Count ? g.choices[i] : null;
                if (c != null && open()) cur.cards.push(new TeleCard { t = r1(g.time), lv = g.level, src = g.cardKind, kind = c.kind, id = c.id, to = c.level, name = c.name });
                orig(i);
            };
        }
        { var orig = g.salvageInstall; g.salvageInstall = (kind, id, from) => { if (open()) cur.cards.push(new TeleCard { t = r1(g.time), lv = g.level, src = "salvage", kind = kind, id = id }); orig(kind, id, from); }; }
        { var orig = g.stationAct; g.stationAct = (act, kind, id) => { bool ok = orig(act, kind, id); if (ok && open()) cur.cards.push(new TeleCard { t = r1(g.time), lv = g.level, src = "station", kind = kind, id = id, act = act }); return ok; }; }
        // 첫 레벨업 (게임 시간, 일시정지/카드 화면 제외)
        {
            var orig = g.addXp; g.addXp = (v) =>
            {
                int L = g.level;
                orig(v);
                if (open() && cur.firstLv == null && g.level > L) { cur.firstLv = r1(g.time); if (db.firstLv == null) db.firstLv = cur.firstLv; }
            };
        }
        // 죽인 것: 치명타가 들어오는 순간 가장 가까운 적
        {
            var orig = p.hurt; p.hurt = (dmg, dx, dz) =>
            {
                if (open() && p.hp > 0 && dmg >= p.hp * 0.5)
                {
                    Enemy best = null; double bd = 1e9;
                    foreach (var e in en.list) { if (e.dead) continue; double d = Math.hypot(e.x - p.x, e.z - p.z) - e.r; if (d < bd) { bd = d; best = e; } }
                    lastHurt = new() { dmg = Math.round(dmg), near = best != null ? (best.boss ? $"boss:{R.bossKind}" : best.guard != null ? "guardian" : best.type) : null, dist = best != null ? r1(bd) : null, shots = shots.enemyList.Count };
                }
                return orig(dmg, dx, dz);
            };
        }

        // ---- 매 프레임: 프레임 시간, 최대 물량, 튜토리얼 ----
        int particles() { int n = 0; foreach (var ps in g.scene.particles) n += ps.list.Count; return n; }
        double drawCalls() => RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame);   // 바로 앞에 그린 프레임 (UI 포함)
        var hud = new TeleHud { on = flag("fps"), t0 = now() };
        double lastNow = 0; bool driving = false; // driving: 자동 테스트가 직접 step 을 부르는 중 (프레임 시간 의미 없음)
        bool stopped = false;                     // 원본의 eng.stop(): Main.cs 가 매 프레임 부르는 step 을 막는다
        TeleBench bench = null;
        {
            var orig = eng.step; eng.step = (dt) =>
            {
                if (stopped && !driving) return;
                double t = now(), ms = lastNow != 0 ? t - lastNow : 0;
                lastNow = t;
                orig(dt);
                double work = now() - t;
                if (open())
                {
                    if (en.list.Count > cur.maxEnemies) cur.maxEnemies = en.list.Count;
                    int ns = shots.enemyList.Count + shots.list.Count;
                    if (ns > cur.maxShots) cur.maxShots = ns;
                }
                if (driving) return;
                bool real = ms > 0 && ms < 250 && !document.hidden;
                if (open())
                {
                    if (real && LIVE.Contains(g.state)) addFrame(fps, ms);
                    if (g.tutorial?.active == true) cur.tut = "on";
                    else if (cur.tut == "on") { cur.tut = D("tut")?.classList.contains("done") == true ? "done" : "skipped"; db.tutorial = cur.tut; save(); }
                }
                if (bench?.on == true && real) { addFrame(bench.f, ms); bench.maxE = Math.max(bench.maxE, en.list.Count); bench.sumE += en.list.Count; bench.maxP = Math.max(bench.maxP, particles()); bench.draws += drawCalls(); }
                if (bench?.on == true && document.hidden) bench.hidden = true;
                if (hud.on && real) { hud.n++; hud.sum += ms; hud.max = Math.max(hud.max, ms); hud.work += work; }
                if (hud.on && t - hud.t0 > 250) drawHud(t);
            };
        }

        // ---- F3 성능 오버레이 ----
        void drawHud(double t)
        {
            if (hud.el == null)
            {
                hud.el = document.createElement("div"); hud.el.id = "perfhud";
                hud.el.style.assign(("position", "fixed"), ("right", "6px"), ("top", "38%"), ("zIndex", 95), ("pointerEvents", "none"), ("whiteSpace", "pre"), ("font", "12px/1.4 ui-monospace, Consolas, monospace"),
                    ("color", "#9dffb0"), ("background", "rgba(5,6,10,.78)"), ("padding", "4px 8px"), ("boxShadow", "0 0 0 1px #2c3a33"));
                document.body.appendChild(hud.el);
            }
            hud.el.hidden = !hud.on;
            int n = hud.n != 0 ? hud.n : 1; var st = eng.renderer;
            hud.el.textContent = ((string[])[
                $"FPS {toFixed((1000.0 * hud.n) / Math.max(1, t - hud.t0), 1)}",
                $"프레임 {toFixed(hud.sum / n, 1)}ms  최대 {toFixed(hud.max, 1)}",
                $"CPU   {toFixed(hud.work / n, 1)}ms",
                $"적    {en.list.Count}",
                $"탄    {shots.list.Count} / 적탄 {shots.enemyList.Count}",
                $"파티클 {particles()}",
                $"그리기 {str(drawCalls())}  {st.lowW}x{st.lowH}×{st.scale}",
                $"{g.state}  d{R.depth} {R.reward ?? ""}{(string.IsNullOrEmpty(R.op) ? "" : $" {R.op}")}",
            ]).join("\n");
            hud.n = 0; hud.sum = hud.max = hud.work = 0; hud.t0 = t;
        }
        addEventListener("keydown", (e) =>
        {
            if (e.key != "F3") return;
            e.preventDefault();
            hud.on = !hud.on; hud.t0 = now(); hud.n = 0; hud.sum = hud.max = hud.work = 0;
            if (hud.el != null) hud.el.hidden = !hud.on;
        });

        // ---- 요약 JSON (설문 붙여넣기용) ----
        string ua() => web ? js("navigator.userAgent") : $"{OS.GetName()} {OS.GetVersion()} {OS.GetModelName()} / Godot {Godot.Engine.GetVersionInfo()["string"].AsString()}";
        Obj<object> summary()
        {
            var runs = db.runs; var fin = runs.filter((r) => !string.IsNullOrEmpty(r.result) && string.IsNullOrEmpty(r.mode)); int cnt(string k) => fin.filter((r) => r.result == k).Count;
            var fpsAll = fin.map((r) => r.fps).filter((f) => f != null);
            var scr = DisplayServer.ScreenGetSize(); double dpr = devicePixelRatio != 0 ? devicePixelRatio : 1;
            return new()
            {
                ["game"] = "메카스크랩", ["v"] = 1, ["tester"] = db.id, ["since"] = db.since, ["at"] = JsDate.iso(), ["page"] = web ? js("location.host + location.pathname") : "app",
                ["ua"] = ua(), ["screen"] = $"{str(Math.round(scr.X / dpr))}x{str(Math.round(scr.Y / dpr))}@{str(r1(dpr))}", ["view"] = $"{str(innerWidth)}x{str(innerHeight)}", ["touch"] = g.touch,
                ["runs"] = db.total, ["wins"] = cnt("win"), ["deaths"] = cnt("death"), ["quits"] = cnt("quit"), ["secondRun"] = db.total >= 2,
                ["tutorial"] = orNull(db.tutorial), ["firstLevelUpSec"] = db.firstLv,
                ["bestDepth"] = fin.reduce((m, r) => Math.max(m, r.depth ?? -1), -1),
                ["fps"] = fpsAll.Count > 0 ? new Obj<object>() { ["avg"] = r1(fpsAll.reduce((s, f) => s + f.avg, 0.0) / fpsAll.Count), ["low1"] = Math.min(fpsAll.map((f) => f.low1)), ["min"] = Math.min(fpsAll.map((f) => f.min)) } : null,
                ["last"] = JSON.from(runs.slice(-10).map((r) =>
                {
                    var o = new Obj<object>() { ["n"] = r.n, ["res"] = orNull(r.result) ?? "playing" }; bool ended = r.weapons != null;
                    Tele.opt(o, "d", r.depth); Tele.opt(o, "room", r.room); if (ended) o["op"] = r.op; Tele.opt(o, "zone", r.zone); o["t"] = r.time; Tele.opt(o, "lv", r.level); Tele.opt(o, "k", r.kills); o["lv1"] = r.firstLv; o["tut"] = r.tut;
                    o["boss"] = r.boss; Tele.opt(o, "by", r.killedBy?.near); o["build"] = $"{r.build?.arch}/{r.build?.weapon}"; Tele.opt(o, "threat", r.build?.threat);
                    o["cards"] = r.cards.filter((c) => c.src != "station").map((c) => c.id).join(",");
                    o["fps"] = r.fps != null ? new List<object>() { r.fps.avg, r.fps.low1, r.fps.min } : null; o["maxE"] = r.maxEnemies; o["err"] = r.errors; if (r.closed) o["closed"] = true; Tele.opt(o, "mode", r.mode);
                    return o;
                })),
                ["errors"] = JSON.from(db.errors.slice(-5).map((e) =>
                {
                    var ls = e.stack.splitJs("\n");
                    var o = new Obj<object>() { ["msg"] = e.msg, ["src"] = e.src, ["n"] = e.n, ["top"] = orNull(ls.Count > 1 ? ls[1] : null) ?? ls[0] };
                    Tele.opt(o, "state", e.state != null ? $"{e.state.state} d{e.state.depth} {e.state.room ?? ""} {e.state.op ?? ""}".trim() : null);
                    return o;
                })),
            };
        }

        // ---- 결과 화면: 테스트 기록 복사 + 설문 ----
        var copyBtn = D("rescopy"); var survey = D("ressurvey");
        if (D("restest") != null) D("restest").hidden = !PLAYTEST;
        if (survey != null) { survey.hidden = string.IsNullOrEmpty(SURVEY_URL); if (!survey.hidden) survey.href = SURVEY_URL; }
        copyBtn?.addEventListener("click", () =>
        {
            var text = JSON.stringify(summary());
            if (!writeClipboard(text))
            {
                // 클립보드가 막힌 환경: 결과 창 안에 선택된 글 상자로 보여 주고 직접 복사하게
                var box = D("rescopytext");
                if (box == null)
                {
                    box = document.createElement("textarea"); box.id = "rescopytext"; box.readOnly = true; box.rows = 4;
                    box.style.assign(("width", "100%"), ("boxSizing", "border-box"), ("font", "11px/1.3 ui-monospace, Consolas, monospace"), ("background", "#05060a"), ("color", "#cfd3dc"), ("border", "1px solid #3b4357"));
                    (D("restest") ?? copyBtn.parentElement).after(box);
                }
                box.value = text; box.hidden = false; box.focus(); box.select();
                copyBtn.textContent = "자동 복사가 막혔어요. 아래 글을 Ctrl+C";
                return;
            }
            var was = copyBtn.textContent;
            copyBtn.textContent = "복사됨! 설문에 붙여넣어 주세요";
            setTimeout(() => { copyBtn.textContent = was; }, 2200);
        });

        g.telemetry = new TelemetryApi
        {
            db = db, summary = () => JSON.stringify(summary()), save = save,
            getRun = () => cur,
            clear = () => { db.runs = []; db.errors = []; db.total = 0; db.tutorial = null; db.firstLv = null; cur = null; save(); },
            getHud = () => hud.on, setHud = (v) => { hud.on = v; if (hud.el != null) hud.el.hidden = !hud.on; },
        };

        // ---- 자동 조종 (벤치, 자동 완주 공용) ----
        var bot = new TeleBot();
        void botFrame(double dt)
        {
            if (g.state == "levelup" && g.choices?.Count > 0) { g.pick((int)(Math.random() * g.choices.Count)); return; }
            if (g.state == "install") { if (g.installer.t > 0.3) g.installer.skip(); return; }
            if (g.state == "station") { g.closeStation(); return; }
            if (g.state == "paused") g.pause(false);
            if (g.state != "play") { g.botAxis = new() { x = 0, z = 0 }; return; }
            if (bot.room != R.depth) { bot.room = R.depth; bot.door = null; bot.t = 0; bot.tick = 0; }
            bot.t += dt;
            double? tx = null, tz = null; bool near = false;
            var P = R.prize;
            if (R.phase == "exits" && R.doors.Count > 0)
            {
                bot.door ??= R.doors[(int)(Math.random() * R.doors.Count)];
                tx = bot.door.x * 1.4; tz = bot.door.z * 1.4; // 문 너머까지
            }
            else if (P != null && !P.taken && P.y == 0) { tx = P.x; tz = P.z; }
            else if (R.phase == "fight" && R.op == "control" && R.points != null && R.cp >= 0 && R.cp < R.points.Count) { tx = R.points[R.cp].x; tz = R.points[R.cp].z; }
            else
            {
                Enemy best = null; double bd = 1e9;
                foreach (var e in en.list) { if (e.dead || e.under) continue; double d = Math.hypot(e.x - p.x, e.z - p.z); if (d < bd) { bd = d; best = e; } }
                if (best != null) { tx = best.x; tz = best.z; near = true; }
            }
            // 나선, 갈림길 방은 직선으로 못 간다: 목표에서 퍼뜨린 길찾기를 따라간다
            if (tx != null && !near && Math.hypot(tx.Value - p.x, tz.Value - p.z) > 3.5)
            {
                if (bot.flowRoom != R.depth) { bot.flowRoom = R.depth; bot.flow = new Flow(); bot.flow.build(R.hx, R.hz, R.colliders); }
                double L(double v, double h) => Math.max(-h + 0.7, Math.min(h - 0.7, v));
                bot.flow.update(dt, L(tx.Value, R.hx), L(tz.Value, R.hz));
                var f = bot.flow.dir(p.x, p.z);
                if (f != null) { tx = p.x + f[0] * 3; tz = p.z + f[1] * 3; }
            }
            double x = 0, z = 0;
            if (tx != null)
            {
                double dx = tx.Value - p.x, dz = tz.Value - p.z, d = Math.hypot(dx, dz); if (d == 0) d = 1;
                if (near)
                {
                    // 적과는 4~6칸 거리를 두고 옆으로 돈다
                    double k = d > 6 ? 1 : d < 4 ? -1 : 0;
                    x = (dx / d) * k + (-dz / d) * 0.8; z = (dz / d) * k + (dx / d) * 0.8;
                }
                else if (d > 0.4) { x = dx / d; z = dz / d; }
            }
            // 엄폐물에 걸려 1.5초 동안 거의 못 움직였으면 1초 동안 옆으로 비켜 간다
            if ((bot.chkT += dt) > 1.5)
            {
                if (tx != null && !near && Math.hypot(p.x - (bot.px ?? 1e9), p.z - (bot.pz ?? 1e9)) < 0.8) { bot.sideT = 1; bot.side = Math.random() < 0.5 ? 1 : -1; }
                bot.chkT = 0; bot.px = p.x; bot.pz = p.z;
            }
            if ((bot.sideT -= dt) > 0) { double ox = x; x = -z * bot.side + x * 0.3; z = ox * bot.side + z * 0.3; }
            double l = Math.hypot(x, z);
            g.botAxis = l > 0.01 ? new() { x = x / l, z = z / l } : new() { x = 0, z = 0 };
            g.btn.attack = true;
            g.btn.attackPressed = (g.frame % 12) == 0;
            if ((bot.spT -= dt) <= 0) { bot.spT = 2.5; g.btn.special = true; }
            if (p.od >= 1) g.btn.overdrive = true;
        }
        void keepAlive() { p.hp = p.stats.maxHp; p.invuln = Math.max(p.invuln, 0.2); }
        // 벤치 중: 자동 조종 + 방 시간을 85% 에 붙잡아 물량 유지 + 4초마다 포위 접근
        {
            var orig = g.update; g.update = (dt) =>
            {
                if (bench?.on == true)
                {
                    botFrame(dt); keepAlive();
                    if (R.phase == "fight" && R.duration > 0) R.roomT = Math.min(R.roomT, R.duration * 0.85);
                    if (g.state == "play" && (bench.surgeT -= dt) <= 0) { bench.surgeT = 4; R.surge(); }
                }
                orig(dt);
            };
        }

        // 실제 시간으로 기다리기 (runTimers 가 깨운다. 0 = 다음 프레임)
        Task realWait(double ms) { var t = new TaskCompletionSource(); realTimeout(() => t.SetResult(), ms); return t.Task; }

        // ---- bench ----
        async Task runBench()
        {
            await realWait(1200);
            g.startRun();
            if (g.tutorial?.active == true) g.tutorial.skip();
            foreach (var id in (string[])["missile", "laser", "shotgun", "saw", "mg", "funnel", "flamer"]) if (Weapons.WEAPONS[id] != null && g.weapons.list.Count < 3) g.debug.weapon(id, evo: true);
            R.depth = R.last - 2; // 다음 방 = 마지막 구역의 전투 방
            g.nextRoom("part", "E", "survive");
            for (int i = 0; i < 100 && !(g.state == "play" && R.depth == R.last - 1); i++) await realWait(50);
            bench = new() { on = true, f = new(), hidden = document.hidden, t0 = now(), surgeT = 4 };
            var label = document.createElement("div");
            label.style.assign(("position", "fixed"), ("left", "50%"), ("top", "12px"), ("transform", "translateX(-50%)"), ("zIndex", 96), ("font", "700 14px/1.5 ui-monospace, Consolas, monospace"),
                ("color", "#ffd86a"), ("background", "rgba(5,6,10,.85)"), ("padding", "6px 12px"), ("whiteSpace", "pre"), ("textAlign", "center"), ("pointerEvents", "none"));
            document.body.appendChild(label);
            hud.on = true;
            // 실측. 처음 1.5초에 프레임이 거의 안 오면 (창이 숨겨졌거나 가려짐) 직접 구동으로 바꾼다
            bool stalled;
            while (true)
            {
                double sec = (now() - bench.t0) / 1000;
                label.textContent = $"BENCH {toFixed(Math.max(0, BENCH_SEC - sec))}s  (창을 가리지 마세요)";
                if (sec > 1.5 && bench.f.n < 20) { stalled = true; break; }
                if (sec >= BENCH_SEC) { stalled = false; break; }
                await realWait(200);
            }
            if (stalled)
            {
                // 숨겨진 창은 프레임이 멈추거나 1초에 1번으로 느려진다 → 직접 프레임을 돌리고 바로 그려서(ForceDraw) 프레임 비용을 잰다
                //  (vsync 상한이 없는 '처리 한계' 값이라 실측과는 다르다. 결과에 driven: true)
                bench.driven = true; bench.hidden = true; bench.f = new(); bench.maxE = 0; bench.sumE = 0; bench.maxP = 0; bench.draws = 0; bench.t0 = now();
                stopped = true;
                while ((now() - bench.t0) / 1000 < BENCH_SEC)
                {
                    double t = now();
                    driving = true; try { eng.step(1 / 60.0); } finally { driving = false; }
                    RenderingServer.ForceDraw(false);
                    addFrame(bench.f, now() - t);
                    bench.maxE = Math.max(bench.maxE, en.list.Count); bench.sumE += en.list.Count; bench.maxP = Math.max(bench.maxP, particles()); bench.draws += drawCalls();
                    label.textContent = $"BENCH {toFixed(Math.max(0, BENCH_SEC - (now() - bench.t0) / 1000))}s  (창 숨김: 직접 구동)";
                    await realWait(0);
                }
                stopped = false;
            }
            bench.on = false;
            g.botAxis = null; g.btn.attack = false;
            var s = fpsSummary(bench.f); var st = eng.renderer; int n = bench.f.n != 0 ? bench.f.n : 1;
            string canvas = $"{eng.canvas.width}x{eng.canvas.height}", low = $"{st.lowW}x{st.lowH}"; double enemiesAvg = Math.round(bench.sumE / n), drawsAvg = Math.round(bench.draws / n);
            var res = (s?.toJson() ?? new()).assign(new Obj<object>()
            {
                ["seconds"] = BENCH_SEC, ["enemiesMax"] = bench.maxE, ["enemiesAvg"] = enemiesAvg, ["particlesMax"] = bench.maxP, ["drawsAvg"] = drawsAvg,
                ["canvas"] = canvas, ["low"] = low, ["dpr"] = r1(devicePixelRatio != 0 ? devicePixelRatio : 1), ["zone"] = R.zone, ["depth"] = R.depth, ["hidden"] = bench.hidden, ["driven"] = bench.driven, ["ua"] = ua(),
            });
            benchResult = JSON.stringify(res);
            var line = s == null ? "BENCH FAIL 프레임 0 (창이 숨겨져 프레임이 돌지 않음)" : $"BENCH avg {str(s.avg)} | 1% {str(s.low1)} | min {str(s.min)} fps | 적 최대 {bench.maxE} 평균 {str(enemiesAvg)} | {canvas}{(bench.driven ? " | 창 숨김: 직접 구동(vsync 없음, 처리 한계)" : bench.hidden ? " | 도중에 창 숨김(프레임 느려짐)" : "")}";
            setTitle(line, $"{line}\nBENCH {benchResult}");
            label.textContent = $"{line}\n파티클 최대 {bench.maxP}, 그리기 평균 {str(drawsAvg)}, 저해상도 {low}";
            label.style.pointerEvents = "auto";
        }

        // ---- autotest ----
        async Task runAutotest()
        {
            // 처음 2.5초는 마우스 조준이 켜진 것으로 치므로 (ui.js mouseT) 그 뒤에, 격납고 한 프레임을 그려 카메라를 잡고 시작
            await realWait(Math.max(600, 2700 - now()));
            eng.step(1 / 60.0);
            List<TeleError> errs = [];
            errListeners.push(errs.Add);
            // setTimeout 을 게임 시간으로: 방 전환(0.26초), 승리 화면(1.6초) 같은 지연이 고정 프레임과 같이 흐른다
            useVirtualTime(true);
            // 렌더는 30프레임에 한 번만 (headless 소프트웨어 렌더러는 느리다)
            bool draw = true;
            { var orig = eng.renderer.render; eng.renderer.render = (scene, camera, w, h, scale, time) => { if (draw || camera != eng.camera) orig(scene, camera, w, h, scale, time); }; }
            stopped = true;
            driving = true;

            const double DT = 1 / 60.0; double wall0 = now();
            List<string> T_rooms = [], T_why = []; int T_guardians = 0, T_forced = 0, T_frames = 0; bool T_mk2 = false;
            string fail = null, phase0 = null; double roomT = 0, exitT = 0, stallT = 0; int roomD = -2, stallD = -2;
            void done(string title)
            {
                autotestResult = JSON.stringify(new Obj<object>() { ["title"] = title, ["rooms"] = JSON.from(T_rooms), ["guardians"] = T_guardians, ["mk2"] = T_mk2, ["forced"] = T_forced, ["why"] = JSON.from(T_why), ["frames"] = T_frames, ["errors"] = JSON.from(errs.map((e) => e.toJson())) });
                setTitle(title, $"{title}\n{autotestResult}"); driving = false;
            }

            { if (Parts.LEGS[param("legs")] != null) { var q = g.selection.copy(); q.legs = param("legs"); g.setSelection(q); } }       // legs=rotor frame=drone
            { if (Parts.FRAMES[param("frame")] != null) { var q = g.selection.copy(); q.frame = param("frame"); g.setSelection(q); } }
            { if (Parts.HEADS[param("head")] != null) { var q = g.selection.copy(); q.head = param("head"); g.setSelection(q); } }
            { if (Weapons.WEAPONS[param("weapon")] != null) { var q = g.selection.copy(); q.weapon = param("weapon"); g.setSelection(q); } } // weapon=laser|mg|...
            g.startRun();
            if (g.tutorial?.active == true) g.tutorial.skip();
            R.bossKind = orNull(param("boss")) ?? "titan"; // boss=bastion|ren
            string opTag() => string.IsNullOrEmpty(R.op) ? "" : $"/{R.op}";
            string where() => $"d{R.depth} {R.reward}{opTag()} {g.state}/{R.phase}";
            while (fail == null)
            {
                for (int i = 0; i < 120 && fail == null; i++)
                {
                    try
                    {
                        botFrame(DT); keepAlive();
                        // 막히지 않게 돕기: 전투가 길어지면 적에게 일정 피해, 너무 길면 방을 끝낸 것으로
                        if (g.state == "play" && R.phase == "fight")
                        {
                            if (roomD != R.depth) { roomD = R.depth; roomT = 0; T_rooms.push($"{R.depth}:{R.reward}{opTag()}"); }
                            roomT += DT;
                            bool big = R.reward == "boss" || R.reward == "guardian";
                            if (roomT > (big ? 6 : R.op == "horde" ? 8 : 18) && (bot.tick -= DT) <= 0)
                            {
                                bot.tick = 0.5; g.dmgSrc = "autotest";
                                foreach (var e in en.list.ToArray()) if (!e.dead && !e.prop) en.hit(e, e.maxHp * (e.boss ? 0.07 : e.guard != null ? 0.1 : 0.45) + 1, 0, 0, 0, quiet: true, noNum: true);
                                g.dmgSrc = null;
                            }
                            if (!big && roomT > 120) { T_forced++; T_why.push($"방 {R.depth} {R.zone} {R.layout ?? ""} {R.op} 120초 초과, 적 {en.list.Count}, 기체 {toFixed(p.x, 1)},{toFixed(p.z, 1)}"); roomT = -1e9; R.phase = "reward"; en.detonateAll(); R.spawnPrize(); }
                            if (roomT > 240) fail = $"stuck {where()}";
                        }
                        // 문으로 못 걸어가면 12초 뒤 문을 지난 것으로 (rooms.update 문 통과와 같은 호출)
                        if (g.state == "play" && R.phase == "exits")
                        {
                            if ((exitT += DT) > 12 && bot.door != null) { T_forced++; T_why.push($"방 {R.depth} {R.zone} {R.layout ?? ""} 문 12초, 기체 {toFixed(p.x, 1)},{toFixed(p.z, 1)} 문 {toFixed(bot.door.x, 1)},{toFixed(bot.door.z, 1)}"); exitT = 0; var d = bot.door; g.nextRoom(d.reward, d.side == "W" ? "E" : "N", d.op, d.zone); }
                        }
                        else exitT = 0;
                        if (R.depth != stallD) { stallD = R.depth; stallT = g.time; }
                        if (g.time - stallT > 400) fail = $"stall {where()}";
                        if (R.reward == "guardian" && phase0 == "fight" && R.phase == "reward") T_guardians++;
                        if (en.boss != null && en.boss.reborn && !en.boss.inv) T_mk2 = true;
                        phase0 = R.phase;
                        draw = T_frames % 30 == 0;
                        eng.step(DT);
                        advanceVirtual(DT * 1000, (e) => error(e, "timer"));
                        T_frames++;
                    }
                    catch (Exception e) { error(e, "autotest"); }
                    if (errs.Count > 0) { var e = errs[0]; var ls = e.stack.splitJs("\n"); fail = $"error: {e.msg} @ {orNull(e.src) ?? (ls.Count > 1 ? ls[1] : "")} ({where()})"; }
                    else if (g.state == "over") fail = $"died {where()}";
                    else if (g.state == "victory") break;
                }
                if (fail != null || g.state == "victory") break;
                if ((now() - wall0) / 1000 > 240) fail = $"timeout {where()}";
                if (g.time > 3600) fail = $"sim timeout {where()}";
                await realWait(0); // 잠깐 양보
            }
            var run = db.runs.Count > 0 ? db.runs[^1] : null;
            if (fail == null && !T_mk2) fail = "MK-II 를 못 봄";
            if (fail == null && T_guardians < 2) fail = $"수호자 {T_guardians}/2";
            if (fail == null && run?.result != "win") fail = $"기록 결과 {run?.result}";
            string mmss(double t) => $"{str(Math.floor(t / 60))}:{str(Math.floor(t % 60)).padStart(2, "0")}";
            if (fail != null) done($"AUTOTEST FAIL {fail}");
            else done($"AUTOTEST PASS rooms {R.last + 1}/{R.last + 1}, guardians {T_guardians}, {R.bossKind}+MK-II, lv {g.level}, kills {str(g.stats.kills)}, sim {mmss(g.time)}, wall {str(Math.round((now() - wall0) / 1000))}s, frames {T_frames}, forced {T_forced}{(T_why.Count > 0 ? $" [{T_why.join(" / ")}]" : "")}, errors 0");
        }

        if (AUTOTEST) go(runAutotest, (e) => setTitle($"AUTOTEST FAIL crash: {e.Message}", $"AUTOTEST FAIL crash: {e}"));
        else if (BENCH) go(runBench, (e) => { error(e, "bench"); setTitle($"BENCH FAIL {e.Message}", $"BENCH FAIL {e}"); });
        booted = true;
    }
    static async void go(Func<Task> f, Action<Exception> fail) { try { await f(); } catch (Exception e) { fail(e); } }

    // Math.random().toString(36).slice(2, 10): 난수는 한 번만 뽑는다
    static string randomId()
    {
        double v = Math.random(); var s = "";
        for (int i = 0; i < 8; i++) { v *= 36; int d = (int)v; v -= d; s += "0123456789abcdefghijklmnopqrstuvwxyz"[d]; }
        return s;
    }
}
