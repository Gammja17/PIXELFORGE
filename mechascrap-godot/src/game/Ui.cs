// UI 연결: HUD, 방 정보/문 표지, 격납고(부품 썸네일), 업그레이드 카드(그림), 결과 화면, 터치 버튼 (진입점)
//
//  파일 나누기: Ui.cs (시작, 알림, IUi 의 짧은 것), Ui.Hud.cs (매 프레임, 무기 칸, 문/목표 표지), Ui.Screens.cs (카드, 정비, 일시정지, 결과),
//              Ui.Hangar.cs (격납고), Ui.Menus.cs (업적, 크레딧, 저장, 설정, 단추, 키, 손가락, 마우스, 도트)
//
//  쓰는 법 (Main.cs):  root = new UiRoot(page.html);  ui = new Ui(world, overlay);  game = ui.game (못 만들었으면 null, 오류 창이 떠 있다);  root.attach(game.engine)
//    타이틀 띄우기와 패드(installGamepad)까지 여기서 한다. 매 프레임: runTimers(); if (ui.running) game.engine.step(dt);
//    입력은 root.input(ev) 로만 준다 (엔진 입력은 attach 가 DOM 이벤트로 이어 준다). 창 이벤트(resize, blur, visibilitychange)는 UiRoot 가 보낸다
//  game/ui.js 이식
using static MechaScrap.Archetypes;
using static MechaScrap.Bestiary;
using static MechaScrap.Chips;
using static MechaScrap.Dom;
using static MechaScrap.Icons;
using static MechaScrap.MetaMod;
using static MechaScrap.Ops;
using static MechaScrap.Parts;
using static MechaScrap.Player;
using static MechaScrap.Progress;
using static MechaScrap.Rooms;
using static MechaScrap.Sets;
using static MechaScrap.Upgrades;
using static MechaScrap.Weapons;

namespace MechaScrap;

public partial class Ui : IUi
{
    // 도트 글꼴 (UI 를 게임 화면의 픽셀 느낌과 맞춘다): FontSet.Galmuri 가 이미 붙어 있다 (src/ui/Atlas.cs)

    static Element S(string id) => document.getElementById(id);      // 원본의 $
    static string fmt(double t) => $"{str(Math.floor(t / 60)).padStart(2, "0")}:{str(Math.floor(t % 60)).padStart(2, "0")}";
    static string css(V3 c) => $"rgb({c.map((v) => Math.round(v * 255)).join(",")})";
    // KIND_KO 는 원본에서도 쓰이지 않는다
    internal static readonly Obj<string> KIND_KO = new() { ["weapon"] = "무기", ["module"] = "몸통 부품", ["stat"] = "시스템", ["heal"] = "정비" };
    // 격납고 주무장 = 시작 무기 (런 중에는 고른 것만 강화 카드로 나온다)
    static readonly string[] HANGAR_WEAPONS = ["saber", "mg", "shotgun", "laser", "missile", "flamer", "rod"];

    // 잠김 자물쇠 (격납고 가격표)
    const string LOCK_SVG = "<svg viewBox=\"0 0 9 10\" shape-rendering=\"crispEdges\" aria-hidden=\"true\"><path fill=\"currentColor\" d=\"M2 0h5v1h1v3h1v6H0V4h1V1h1zm1 2v2h3V2z\"/></svg>";

    /// 게임. 렌더러를 못 만들었으면 null
    public Game game;
    Engine engine;
    /// engine.start() / engine.stop() 자리. false 면 Main 이 engine.step 을 부르지 않는다
    public bool running;
    readonly bool coarse;
    // UI 크기: 800x450 을 기준으로 큰 화면은 zoom 으로 키운다. 분기 클래스는 zoom 을 뺀 논리 크기 기준
    double uiz = 1;
    void layout()
    {
        double W = innerWidth, H = innerHeight;
        double s = Math.min(W / 800, H / 450);
        uiz = Math.round(Math.min(1.8, s <= 1 ? 1 : 1 + (s - 1) * 0.55) * 10) / 10;
        double lw = W / uiz, lh = H / uiz; var cl = document.documentElement.classList;
        document.documentElement.style.setProperty("--uiz", uiz);
        cl.toggle("ui-short", lh <= 520); cl.toggle("ui-vshort", lh <= 410);
        cl.toggle("ui-narrow", lw <= 760); cl.toggle("ui-tiny", lw <= 520);
        cl.toggle("ui-portrait", H > W); cl.toggle("ui-touch", coarse);
    }
    double bannerT, toastT; int frameN, cutT; double cutBusy; bool lowOn;
    sealed class Intro { public BestiaryDef B; public bool boss; public string type; }
    readonly List<Intro> introQ = []; bool introOn;
    static string icon(string name, int u = 2) => !string.IsNullOrEmpty(name) ? $"<img class=\"px-img\" alt=\"\" src=\"{pixURL(name, u)}\">" : "";
    // [아이콘 + 짧은 값] 줄 (chips.js)
    static string chipRow(List<string[]> chips, int u = 2) => chips?.length > 0 ? $"<span class=\"chips\">{chips.map((c) => $"<span class=\"ch2 {(c.Length > 2 ? c[2] : "")}\">{icon(c[0], u)}{c[1]}</span>").join("")}</span>" : "";
    // 적 모습 썸네일: 게임 속 모델을 그대로 그린다
    static readonly Obj<string> THUMB_OF = new() { ["worm"] = "wormHead", ["crane"] = "craneCore", ["spider"] = "spiderBody", ["hydra"] = "hydraHead" };
    string enemyThumb(string type)
    {
        // 수호자는 몸통 부위로, 최종 보스는 조립된 기체로 그린다
        type = THUMB_OF[type] ?? type;
        var boss = Enemies.FINAL_BOSSES[type];
        if (boss != null) return game.thumbs.get("boss-" + type, () => { var n = buildMech(boss.build).root; n.previewYaw = 0.6; return n; }, size: 56, dots: 56);
        var M = game?.enemies.meshes[type];
        if (M == null) return pixURL("boss", 5);
        return game.thumbs.get("en-" + type, () =>
        {
            var n = new Node(); V3 tint = BESTIARY[type]?.tint ?? [1.1, 1.05, 1.1];
            n.add(new Mesh(M.body.geometry, new Material { color = tint }), new Mesh(M.glow.geometry, new Material { emissive = 1 }));
            foreach (var q in M.limbs) foreach (var a in q.at) { var c = n.add(new Mesh(q.geo, new Material { color = tint })); c.position = a.p; c.rotation = [0, a.yaw, 0]; if (q.mirror && a.s < 0) c.scale = [-1, 1, 1]; }
            n.previewYaw = 0.6;
            return n;
        }, size: 56, dots: 56);
    }
    void nextIntro()
    {
        var el = S("intro");
        // 팁이 떠 있으면 같은 자리라 기다린다. 전투가 아니면 버린다
        if (introQ.length > 0 && S("tuttip") != null && !S("tuttip").hidden) { introOn = true; el.hidden = true; setTimeout(nextIntro, 600); return; }
        var q = introQ.shift();
        if (q == null) { introOn = false; el.hidden = true; return; }
        introOn = true;
        var B = q.B; bool boss = q.boss; string type = q.type; var H = HINTS[type];
        el.className = boss ? "boss" : "";
        el.innerHTML = $"<img class=\"px-img face\" alt=\"\" src=\"{enemyThumb(type)}\"><div><b>{B.name}</b>{(H is { } h ? $"<span class=\"hint\">{icon(h.icon)}{h.text}</span>" : "")}</div>";
        el.hidden = false; el.classList.remove("in"); _ = el.offsetWidth; el.classList.add("in");
        setTimeout(nextIntro, boss ? 4200 : 3000);
    }
    // ---- 알림 줄 (왼쪽 위, 체력 밑): 아이콘 + 짧은 말. 최대 3줄, 같은 말은 횟수만 올린다. 기체를 절대 가리지 않는다 ----
    sealed class FeedLine { public string text; public Element el; public double t; public int n; }
    readonly List<FeedLine> feed = [];
    double feedPush;
    void pushFeed(string text, string ic)
    {
        var same = feed.find((f) => f.text == text);
        if (same != null) { same.n++; same.t = 2.6; same.el.lastChild.textContent = $"×{same.n}"; same.el.classList.remove("in"); _ = same.el.offsetWidth; same.el.classList.add("in"); return; }
        var el = document.createElement("div");
        el.className = "fl in"; el.innerHTML = $"{icon(!string.IsNullOrEmpty(ic) ? ic : "i_star")}<span></span><em></em>"; el.children[1].textContent = text;
        S("feed").appendChild(el);
        feed.push(new FeedLine { text = text, el = el, t = 2.6, n = 1 });
        while (feed.length > 3) feed.shift().el.remove();
    }
    void tickFeed(double dt)
    {
        for (int i = feed.length - 1; i >= 0; i--) { var f = feed[i]; f.t -= dt; f.el.classList.toggle("out", f.t < 0.3); if (f.t <= 0) { f.el.remove(); feed.splice(i, 1); } }
    }
    // 위쪽에 있는 판(HUD, 폰의 무기 칸과 훈련/팁 판) 중 가로로 [x0, x1] 과 겹치는 것들의 아래 끝 (화면 px)
    static double topEdge(string[] ids, double x0 = -1e9, double x1 = 1e9)
    {
        double t = S("hud").hidden ? 0 : S("hud").getBoundingClientRect().bottom;
        foreach (var id in ids) { var el = S(id); if (el == null || el.hidden) continue; var r = el.getBoundingClientRect(); if (r.height != 0 && r.top < innerHeight * 0.5 && r.right > x0 && r.left < x1) t = Math.max(t, r.bottom); }
        return t;
    }
    // 보스 체력 막대: 좁은 가로 화면에서 내 체력/오른쪽 단추와 겹치면 그 사이 빈자리에 맞춘다
    void fitBoss()
    {
        var el = S("boss"); el.style.left = el.style.width = "";
        DomRect b = el.getBoundingClientRect(), h = S("hpbox").getBoundingClientRect(), r = S("side").getBoundingClientRect();
        double L = h.right + 6, R = r.left - 6;
        if (b.top >= Math.max(h.bottom, r.bottom) - 2 || (b.left >= L && b.right <= R) || R - L < 90) return; // 아래 줄에 있거나 안 겹침
        double w = Math.min(b.width, R - L), x = Math.max(L + w / 2, Math.min(R - w / 2, innerWidth / 2));
        el.style.left = $"{str(x / uiz)}px"; el.style.width = $"{str(w / uiz)}px";
    }
    void clearFeed() { foreach (var f in feed) f.el.remove(); feed.Clear(); bannerQ.Clear(); }
    static readonly HashSet<string> FIELD = ["play", "install", "levelup", "transition", "dying"];
    // ---- 띠 배너 (위쪽): 한 번에 하나, 적어도 0.9초는 보이고 다음 것으로 ----
    sealed class Banner { public string text, ic; public bool warn; }
    readonly List<Banner> bannerQ = [];
    void showBanner(Banner q)
    {
        var b = S("banner");
        b.innerHTML = $"{icon(q.ic, 3)}<span></span>"; b.lastChild.textContent = q.text;
        b.classList.toggle("warn", q.warn); b.hidden = false;
        b.style.animation = "none"; _ = b.offsetWidth; b.style.animation = "";
        bannerT = q.warn ? 2.2 : 1.7; bannerAge = 0;
    }
    double bannerAge = 9;
    readonly List<(string eng, string ko, string img, string kind)> cutQueue = [];
    readonly Obj<Element> doorEls = new();

    /// focus({ preventScroll: true, focusVisible: false })
    static void focus(Element el) => el?.focus(preventScroll: true, focusVisible: false);

    // 원본의 start(). world: 3D 화면을 붙일 자리, overlay: 그 위의 2D 그림판 (Game 생성자로 간다)
    public Ui(Godot.Control world, Overlay overlay)
    {
        coarse = matchMedia("(pointer: coarse)");
        layout();
        addEventListener("resize", () => { layout(); if (!S("boss").hidden) fitBoss(); });
        S("hpicon").src = pixURL("heart", 2); S("killicon").src = pixURL("i_skull", 2); S("chipicon").src = pixURL("i_gear", 2);
        foreach (var (id, ic) in new[] { ("dashicon", "i_dash"), ("skipicon", "i_dash"), ("spicon", "i_burst"), ("odicon", "i_od") }) S(id).src = pixURL(ic, 3);
        foreach (var (id, ic) in new[] { ("bdash", "i_dash"), ("bsp", "i_burst"), ("bod", "i_od"), ("batk", "i_dmg") }) S(id).src = pixURL(ic, 4);

        try
        {
            game = new Game(world, overlay, this);
        }
        catch (Exception e)
        {
            game = null;
            S("error").hidden = false; S("hangar").hidden = true;
            S("error-msg").textContent = e.Message;
            Godot.GD.PushError(e.ToString());
            return;
        }
        engine = game.engine;
        setTimeout(prewarm, 1200);
        game.partPreview = (kind, id, paint) => partPreview(kind, id, paint ?? "rx"); // 디버그: 부품 썸네일

        startHangar();
        startMenus();

        if (!Telemetry.flag("autotest") && !Telemetry.flag("bench")) game.prologue.title();
        running = true; // engine.start()
    }
    // 카드/무기 슬롯 썸네일을 격납고에서 미리 조금씩 만들어 둔다 (전투 중 처음 보는 부품 카드가 뜰 때 끊기지 않게)
    void prewarm()
    {
        if (game.state != "hangar") { setTimeout(prewarm, 1500); return; }
        List<Choice> todo = [.. WEAPONS.keys.flatMap((id) => new Choice[] { new() { kind = "weapon", id = id }, new() { kind = "evolve", id = id } }), .. MODULES.keys.map((id) => new Choice { kind = "module", id = id })];
        void step() { if (game.state != "hangar") { setTimeout(prewarm, 1500); return; } var c = todo.shift(); if (c == null) return; var L = game.player.loadout; var worn = L.paint; try { L.paint = game.selection.paint; cardImage(game, c); } catch { /* 무시 */ } L.paint = worn; setTimeout(step, 90); }
        step();
    }

    // ---- IUi: 짧은 것들 ----
    public void banner(string text, bool warn = false, string ic = null)
    {
        if (string.IsNullOrEmpty(text)) return;
        var q = new Banner { text = text, warn = warn, ic = ic };
        if (bannerT > 0 && bannerAge < 0.9) { bannerQ.push(q); if (bannerQ.length > 3) bannerQ.shift(); } else showBanner(q);
    }
    public void toast(string text, string ic = null) { if (game != null && FIELD.Contains(game.state)) { pushFeed(text, ic); return; } var t = S("toast"); t.textContent = text; t.hidden = false; toastT = 1.6; }
    // 적 소개 카드: 처음 만난 적/보스의 컨셉, 공략, 노획 부품 (차례로 하나씩)
    public void enemyIntro(string type, bool boss = false)
    {
        var B = BESTIARY[type];
        if (B == null) return;
        if (introQ.length > 2) introQ.shift();
        introQ.push(new Intro { B = B, boss = boss, type = type });
        if (!introOn) nextIntro();
    }
    public void hurtFlash() { var h = S("hurt"); h.classList.add("on"); setTimeout(() => h.classList.remove("on"), 200); }
    public void fade(bool on) { S("fade").classList.toggle("on", on); if (on) introQ.Clear(); } // 지난 방의 적 소개가 다음 방까지 밀리지 않게
    public void bossBar(double k, string name = null)
    {
        bool was = S("boss").hidden; S("boss").hidden = k <= 0;
        S("hud").classList.toggle("bossing", k > 0); document.body.classList.toggle("bossing", k > 0);
        if (!string.IsNullOrEmpty(name)) S("bossname").textContent = name;
        if (k > 0 && was) fitBoss();
        S("bossfill").style.width = $"{str(Math.max(0, k) * 100)}%";
    }
    public void roomInfo(Rooms rooms)
    {
        // 조작 안내 막대는 처음 두 방까지만 (그 뒤엔 화면만 가림)
        var Z = ZONES[rooms.zone];
        var O = OPS[rooms.op];
        S("roomname").textContent = $"{Z.name} {O?.name ?? REWARDS[rooms.reward]?.name ?? ""}"; // 화면 낭독기용
        bool boss = rooms.reward == "boss" || rooms.reward == "guardian";
        S("opicon").src = pixURL(O?.icon ?? (boss ? "boss" : REWARDS[rooms.reward]?.icon ?? "part"), 2); S("opicon").dataset["base"] = O?.icon ?? "";
        S("oprow").style.setProperty("--oc", O?.color ?? (boss ? "var(--pink)" : "var(--accent)"));
        S("rwicon").hidden = O == null; if (O != null) S("rwicon").src = pixURL(REWARDS[rooms.reward]?.icon ?? "part", 2);
        S("optext").textContent = "";
        var path = S("roompath");
        path.innerHTML = "";
        for (int i = 0; i <= rooms.last; i++)
        {
            var el = document.createElement("i");
            if (i < rooms.depth) el.className = "done";
            else if (i == rooms.depth) el.className = "now";
            else if (i == rooms.last) el.className = "boss";
            path.appendChild(el);
        }
        foreach (var el in doorEls.values) el.remove();
        doorEls.clear();
    }
    public void onStart()
    {
        foreach (var id in new[] { "hangar", "result", "paused", "levelup", "achv", "credits", "savebox", "setbox", "bayframe", "title", "story", "station" }) S(id).hidden = true;
        S("hud").hidden = false; S("boss").hidden = true;
        S("pad").hidden = !coarse; S("skills").hidden = coarse;
        S("view").focus();
    }
    // 타이틀: 뒤에서는 자동 전투가 돈다 (prologue.js)
    public void onTitle()
    {
        onStart(); S("hangar").hidden = true; S("title").hidden = false; showResume();
        setTimeout(() => focus(S("tstart")), 50);
    }
    public void onHangar()
    {
        showResume();
        foreach (var id in new[] { "hud", "result", "paused", "setbox", "credits", "levelup", "pad", "skills", "banner", "skip", "combo", "cutin", "station", "rack", "intro" }) S(id).hidden = true;
        S("title").hidden = S("story").hidden = true; S("hangar").hidden = false; S("bayframe").hidden = false;
        foreach (var el in doorEls.values) el.remove();
        doorEls.clear();
        renderHangar();
    }
    // Enter 출격: 업적 창이 열려 있거나 방금 Enter 로 닫았으면 무시
    public void launch() { if (new[] { "achv", "credits", "savebox", "setbox" }.every((id) => S(id).hidden) && now() - achClosedAt > 300) { if (!game.resume.start()) game.startRun(); } }
    public void comboMilestone(double m) { /* 숫자만 크게 */ var c = S("combo"); c.classList.remove("pop"); _ = c.offsetWidth; c.classList.add("pop", "big"); setTimeout(() => c.classList.remove("big"), 600); }
    public void comboEnd(double n) { S("combo").classList.add("fade"); }
    // 컷인: 화면을 가로지르는 띠 + 큰 글자 (진화, 오버드라이브)
    public void cutin(string eng, string ko, string img, string kind)
    {
        // 여러 개가 겹치면 순서대로 보여 준다
        if (now() < cutBusy) { cutQueue.push((eng, ko, img, kind)); return; }
        cutBusy = now() + 1350;
        setTimeout(() => { cutBusy = 0; if (cutQueue.length > 0) { var n = cutQueue.shift(); cutin(n.eng, n.ko, n.img, n.kind); } }, 1350);
        var el = S("cutin");
        el.className = kind; el.hidden = false;
        el.innerHTML = $"{(!string.IsNullOrEmpty(img) ? $"<img class=\"px-img\" alt=\"\" src=\"{img}\">" : "")}<b>{ko}</b>";
        _ = el.offsetWidth; el.classList.add("go");
        clearTimeout(cutT); cutT = setTimeout(() => { el.hidden = true; }, 1300);
    }
}
