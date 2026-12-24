// 게임 본체: 상태 머신, 방 진행, 카메라, 히트스톱, 장착 연출, 오버레이
//
//  hangar → play ⇄ (levelup → install) → transition(다음 방) … → boss → victory
//                      ↘ dying → over
//  game/main.js 이식
using static MechaScrap.MathUtil;
using static MechaScrap.Rooms;
using static MechaScrap.Weapons;

namespace MechaScrap;

// 화면 쪽이 구현한다 (src/ui). icon(ic)은 Icons.PIX 이름
public interface IUi
{
    void banner(string text, bool warn = false, string ic = null);
    void toast(string text, string ic = null);
    void enemyIntro(string type, bool boss = false);
    void hurtFlash();
    void fade(bool on);
    void bossBar(double k, string name = null);                   // k 0 = 숨김
    void roomInfo(Rooms rooms);
    void onStart(); void onTitle(); void onHangar();
    void levelUp(List<Choice> choices, string title); void closeLevelUp();
    void pause(bool v);
    void result(ResultData data);
    void launch();
    void comboMilestone(double m); void comboEnd(double n);
    void station(bool open);
    void cutin(string eng, string ko, string img, string kind);
    void frame(Game g);
}

// 이번 프레임의 조작 (game.ctl) 과 화면 단추가 눌린 상태 (game.btn). mode 는 변형 단추
public class Ctl { public bool attack, attackPressed, special, dash, overdrive, mode; }
public class ViewSize { public double hw = 10, hh = 10; }           // 화면에 보이는 땅의 반 크기
public class BestRecord { public int depth; public bool win; }      // store 'best2'
public class RunStats { public double kills, dealt, taken, bestCombo, mids; public Obj<double> byWeapon = new(); }   // 이번 판 통계
public class Axis2 { public double x, z; }
public class Overlay { public Ctx2D ctx; public double width, height; }   // 게임 화면 위의 2D 그림판
public class DpsRow { public string id, name; public double dmg, dps, share; }
public class ResultData
{
    public double scrap, bonus, total, threat, bestThreat, scrapMul, mids, combo, time, kills, dealt, taken; public int depth, last, level;
    public bool newBest, win; public List<MetaReward> achieved; public string pilot, zone, bossName;
    public List<DpsRow> dps; public List<string> weapons, modules;
}
public class StationItem { public string kind, id, name, need; public int level, max; public bool evo, canEvolve; }

public delegate void StartRunFn(SavedRun S = null);
public delegate void OfferFn(string kind = "any", string title = null);
public delegate void BuzzFn(params double[] ms);
public delegate bool FreshFn(Element el, bool press = false);    // true = 방금 뜬 창이라 아직 눌러도 무시할 때

public class Game
{
    public static readonly Store store = new();
    // 카드는 방마다 한 번쯤: 레벨 하나의 값이 예전의 두 배인 대신 경험치도 그만큼 든다 (Upgrades.cs CARD_STEP, 레벨 능력치 _lv)
    public static double xpNeedFor(double L) => Math.floor(56 + (L - 1) * 92 + Math.pow(L - 1, 2) * 6);

    public IUi ui; public Engine engine; public Scene scene; public Overlay overlay; public Ctx2D octx; public bool touch;
    public Fx fx; public Shots shots; public WeaponSystem weapons; public Rooms rooms; public Enemies enemies; public Pickups pickups; public Player player;
    public Installer installer; public Sound sfx; public Thumbs thumbs; public HangarProps hangar; public List<Light> hangarLights;
    public Meta meta;

    // hangar | play | levelup | install | transition | station | paused | dying | over | victoryWait | victory
    public string state = "hangar";
    public double time, hitStopT, slowT, slowCd, dyingT; public int frame;
    public ViewSize view = new();
    public Ctl ctl = new(), btn = new();
    public RunMods mods = Runhooks.NO_MODS;                       // 위협 등급 + 파일럿 규칙 (startRun 에서 정함, Runhooks.cs)
    public Selection selection; public Loadout loadout; public string arch; public BestRecord best;
    // ---- 이번 판 ----
    public RunStats stats; public HashSet<string> seen = [];
    public double combo, comboT, xp, xpNeed; public int level, pendingLevels, pendingCrates, chips;
    public double? cardT; public double installT = -99; public string cardKind; public int cardMul = 1; public List<Choice> choices;
    public double lastStop, burst, burstT;
    public bool rookieRun, trainingRun, lowGrav; public string dmgSrc;   // 저중력 방, 지금 피해를 주는 무기 id (Runhooks.cs)
    // ---- 카메라, 격납고 회전 ----
    public double[] camLead; public int? camRoom; public double? lagHp;
    public double? turn; public double turnVel; public bool turnDrag; public double? hangarInset;
    // ---- 다른 모듈이 붙이는 것 ----
    public List<Escort> escorts = []; public int escortKills; public Action<double> archUpdate; public Action archStart;   // Archetypes
    public bool attract;                                          // 타이틀 뒤 자동 전투 중 (Prologue)
    public Axis2 botAxis;                                         // 자동 조종의 이동 방향 (Prologue, Telemetry)
    public bool autoAtk, canBuzz, vib = true; public Action<bool> setAuto, setVib; public BuzzFn buzz = (_) => { }; public Func<bool> back;   // Mobile
    public Func<string, bool> featOn = (_) => true;               // Tutorial
    public Action<SavedRun> restoreRun; public ResumeApi resume;  // Resume
    public TutorialApi tutorial; public PrologueApi prologue; public TelemetryApi telemetry; public PadState pad;
    public Func<string, string, string, Node> partPreview; public FreshFn freshScreen;   // ui
    public string debugGuardian; public bool _leechTold;

    // 갈아끼우는 메서드
    public StartRunFn startRun;                                   // tutorial, prologue, resume, telemetry
    public Action toHangar;                                       // tutorial, prologue, telemetry
    public Action gameOver;                                       // prologue, resume, telemetry
    public Action victory;                                        // telemetry
    public Action<double> addXp;                                  // tutorial, prologue, telemetry
    public Action<bool> pause;                                    // prologue
    public Action<double> update;                                 // tutorial, prologue, telemetry. engine.onUpdate 는 (dt) => update(dt)
    public Action<int> pick;                                      // tutorial, telemetry
    public OfferFn offerCards;                                    // tutorial
    public Action<string, string, V3> salvageInstall;             // telemetry
    public Func<string, string, string, bool> stationAct;         // telemetry

    // root: 3D 화면을 붙일 Control. overlay: 그 위의 2D 그림판
    public Game(Godot.Control root, Overlay overlay, IUi ui)
    {
        this.ui = ui; this.overlay = overlay; octx = overlay?.ctx;
        startRun = _startRun; toHangar = _toHangar; gameOver = _gameOver; victory = _victory; addXp = _addXp; pause = _pause; update = _update;
        pick = _pick; offerCards = _offerCards; salvageInstall = _salvageInstall; stationAct = _stationAct;
        Progress.register(); Archetypes.register();
        engine = new Engine(root, lines: 360, pixelScale: store.num("dots"), stick: true); // 도트 크기: 기본은 자동 (세로 약 360줄), 도트 버튼으로 고정
        scene = engine.scene;
        touch = Engine.touchDevice;
        var st = engine.renderer.settings;
        st.bloomStrength = 1.25; st.vignette = 0.32; st.clouds = false; st.shadowSize = 22; st.saturation = 1.15;
        var cam = engine.camera;
        cam.yaw = Math.PI / 4; cam.pitch = 0.78; cam.distance = 60; cam.viewHeight = 9;
        scene.fog.near = cam.distance + 10; scene.fog.far = cam.distance + 45;

        fx = new Fx(scene);
        fx.camera = engine.camera;
        shots = new Shots(this);
        weapons = new WeaponSystem(this);
        rooms = new Rooms(this);
        enemies = new Enemies(this);
        pickups = new Pickups(this);
        player = new Player(this);
        installer = new Installer(this);
        sfx = new Sound();
        sfx.music("title");
        thumbs = new Thumbs(engine);
        buildHangarProps();

        time = 0;
        state = "hangar";
        hitStopT = 0; slowT = 0;
        view = new ViewSize();
        pendingLevels = 0;
        ctl = new Ctl();
        btn = new Ctl();
        meta = new Meta();
        mods = Runhooks.NO_MODS; // 위협 등급 + 파일럿 규칙 (startRun 에서 정함, Runhooks.cs 참고)
        Runhooks.installRunHooks(this);
        Archetypes.installArchetypes(this); // 기체 계열 규칙 (Archetypes.cs)
        Tutorial.installTutorial(this, store); // 첫 실행 튜토리얼 + 처음 겪는 일 팁 (Tutorial.cs)
        selection = Selection.from(store.obj("loadout2"), new Selection());
        // 잠긴 부품이 선택돼 있으면 기본값으로
        foreach (var k in MetaMod.PRICES.keys) if (!meta.isUnlocked(k, selection[k])) selection[k] = MetaMod.PRICES[k].keys[0];
        foreach (var (k, T) in new (string, List<string>)[] { ("legs", Parts.LEGS.keys), ("frame", Parts.FRAMES.keys), ("head", Parts.HEADS.keys), ("weapon", WEAPONS.keys), ("paint", Parts.PAINTS.keys) }) if (!T.Contains(selection[k])) selection[k] = T[0];
        if (!WEAPONS[selection.weapon].starter) selection.weapon = "saber";
        var b = store.obj("best2");
        best = new BestRecord { depth = (int)JSON.num(b?["depth"]), win = JSON.truthy(b?["win"]) };
        if (Archetypes.ARCHETYPES[selection.arch] == null || !Archetypes.archUnlocked(this, selection.arch)) selection.arch = "striker";
        if (best.win) meta.migrateWin();
        setSelection(selection);
        hangarLighting();
        Prologue.installPrologue(this, store); // 타이틀 뒤 자동 전투 + 첫 출격 오프닝 (Prologue.cs)
        engine.onUpdate = (dt) => update(dt);
        Resume.installResume(this, store); // 이어하기 (Resume.cs)
        Mobile.installMobile(this); // 자동 공격, 진동, 뒤로 가기, 화면 꺼짐 (Mobile.cs)
        Telemetry.installTelemetry(this, store); // 플레이 기록, F3 성능 표시, bench, autotest (Telemetry.cs). 맨 바깥에서 감싸도록 마지막에
    }

    // ---- 격납고 ----
    void buildHangarProps() { hangar = Hangar.buildHangar(scene); hangarLights = hangar.lights; }
    void hangarLighting()
    {
        var sc = scene;
        sc.sun.direction = [0.4, 0.8, 0.5]; sc.sun.color = [1, 0.92, 0.85]; sc.sun.intensity = 0.65;
        sc.ambientSky = [0.3, 0.32, 0.45]; sc.ambientGround = [0.18, 0.16, 0.2]; sc.skyColor = sc.fog.color = [0.07, 0.07, 0.1];
    }

    // { ...w, level: 1, cd: 0.4 } (loadout.weapons → weapons.list)
    static List<WeaponInst> freshWeapons(List<WeaponInst> list) => list.map((w) => new WeaponInst { id = w.id, slot = w.slot, evo = w.evo, level = 1, cd = 0.4 });

    // 격납고 선택 → 미리보기 메카
    // tryPaint: 아직 없는 도색을 입어만 본다 (저장하지 않고, 다음 setSelection 에서 원래 도색으로)
    public void setSelection(Selection sel, string tryPaint = null)
    {
        selection = sel.copy();
        store.set("loadout2", selection.toJson());
        var W = WEAPONS[sel.weapon];
        loadout = new Loadout { legs = sel.legs, frame = sel.frame, head = sel.head, paint = !string.IsNullOrEmpty(tryPaint) ? tryPaint : sel.paint, weapons = [new WeaponInst { id = sel.weapon, slot = Upgrades.freeSlot([], W.prefer) }], modules = new() };
        // 계열 시작 장비
        arch = !string.IsNullOrEmpty(sel.arch) ? sel.arch : "striker";
        foreach (var q in Archetypes.ARCHETYPES[arch]?.kit ?? [])
        {
            string kind = q[0], id = q[1];
            if (kind == "weapon" && !loadout.weapons.some((w) => w.id == id)) { var slot = Upgrades.freeSlot(loadout.weapons, WEAPONS[id].prefer); if (slot != null) loadout.weapons.push(new WeaponInst { id = id, slot = slot }); }
            if (kind == "module") loadout.modules[id] = 1;
        }
        weapons.list = freshWeapons(loadout.weapons);
        player.reset(loadout);
        weapons.syncBits();
        player.buildFlash = 0.3;
        player.yaw = player.aimYaw = turn is double t && t != 0 ? t : 0.6;
    }

    // S: 이어하기로 되살릴 판 (Resume.cs). 없으면 새 판
    void _startRun(SavedRun S = null)
    {
        mods = S != null ? S.mods : Progress.runMods(meta.threatSel, meta.pilot);
        setSelection(S != null ? selection.with(S.selection) : selection);
        weapons.reset(); weapons.list = freshWeapons(loadout.weapons);
        time = 0;
        stats = new RunStats();
        seen = ["mite", "drone"]; // 이번 런에 만난 적 (처음 만나면 소개 카드)
        combo = 0; comboT = 0;
        level = 1; xp = 0; xpNeed = xpNeedFor(1); pendingLevels = 0; pendingCrates = 0; cardT = -99; installT = -99; chips = 1 + mods.chips;
        enemies.clear(); shots.clear(); pickups.clear();
        hangar.show(false);
        player.mech.root.visible = true;
        rooms.newRun();
        if (S != null) restoreRun(S);
        else
        {
            rooms.enter("start", "E");
            if (!trainingRun) rooms.enter("part", "E"); // 빈 출격 지점은 건너뛰고 바로 첫 싸움 (훈련만 거기서 한다)
        }
        zoneMusic();
        player.invuln = 1.2;
        state = "play";
        if (S == null) archStart();
        fx.ring(player.x, 0.15, player.z, 4, [0.5, 0.9, 1], 0.5);
        ui.onStart();
    }

    void _toHangar()
    {
        state = "hangar";
        enemies.clear(); shots.clear(); pickups.clear();
        rooms.clear();
        mods = Runhooks.NO_MODS;
        escorts = []; archUpdate?.Invoke(0);
        weapons.hideSwings(); weapons.hideOrbitals(); fx.clearMarks(); fx.debris = [];
        fx.extraLights = hangarLights;
        hangar.show(true);
        hangarLighting();
        player.mech.root.visible = true;
        setSelection(selection);
        sfx.music("title");
        ui.onHangar();
    }

    // ---- 방 이동 ----
    public void nextRoom(string reward, string entry, string op = null, string zone = null)
    {
        if (state != "play") return;
        state = "transition";
        // 남은 경험치 결정은 자동 회수
        for (int i = 0; i < pickups.gems.Count; i++) addXp(pickups.gems[i].value);
        ui.fade(true);
        setTimeout(() =>
        {
            enemies.clear(); shots.clear(); pickups.clear();
            rooms.enter(reward, entry, op, zone);
            zoneMusic();
            player.invuln = 0.8;
            state = "play";
            ui.fade(false);
            var Z = ZONES[rooms.zone];
            ui.banner(rooms.reward == "boss" ? $"{Enemies.FINAL_BOSSES[rooms.bossKind]?.@short ?? "타이탄"}의 방" : $"{Z.name} {rooms.depth}/{rooms.last}", rooms.reward == "boss");
        }, 260);
    }

    public void zoneMusic()
    {
        var R = rooms;
        if (R.reward == "boss") sfx.music("level2", 1.08);
        else { var (name, rate) = ZONES[R.zone]?.music ?? ("level1", 1.0); sfx.music(name, rate); }
    }

    // ---- 진행 ----
    // 능력치와 적 체력 계산에 쓰는 레벨 (레벨 하나 = 두 단계)
    public double power => 1 + (level - 1) * 2;
    void _addXp(double v)
    {
        xp += v * player.stats.xpMul;
        while (xp >= xpNeed)
        {
            xp -= xpNeed;
            level++;
            pendingLevels++;
            xpNeed = xpNeedFor(level);
            player.ups["_lv"] = power - 1; player.refreshStats();
        }
    }
    // 카드 3장 제시 (레벨업 / 부품 캐시 / 시스템 튜닝 / 작업장)
    void _offerCards(string kind = "any", string title = null)
    {
        state = "levelup";
        cardKind = kind; cardT = time;
        cardMul = kind == "any" && pendingLevels > 1 ? 2 : 1; // 밀린 레벨 업은 한 번에 (Upgrades.cs)
        choices = Upgrades.rollChoices(this, kind);
        foreach (var c in choices) c.img = Upgrades.cardImage(this, c);
        fx.light([player.x, 2, player.z], [0.6, 0.9, 1], 5, 0.8, 0.5);
        sfx.play(kind == "part" && title != "레벨 업!" ? "crate" : "levelup"); sfx.duck(true);
        ui.levelUp(choices, !string.IsNullOrEmpty(title) ? title : cardMul > 1 ? "레벨 업 ×2!" : $"레벨 업! LV {level - pendingLevels + 1}");
    }
    void _pick(int i)
    {
        if (state != "levelup" || choices == null || i < 0 || i >= choices.Count || choices[i] == null) return;
        var c = choices[i];
        if (cardKind == "level") pendingLevels -= Math.min(pendingLevels, cardMul != 0 ? cardMul : 1);
        ui.closeLevelUp();
        sfx.play(c.kind == "evolve" ? "evolve" : "select"); sfx.duck(false);
        if (c.kind == "evolve") ui.cutin("EVOLUTION", c.name, c.img, "evo");
        var r = Upgrades.applyChoice(this, c);
        state = "install";
        installer.start(r.mode, r.key, c.name);
    }
    // ---- 세트 각성 / 초월 검사 (부품 구성이 바뀔 때마다) ----
    public void refreshSets()
    {
        var p = player; var lo = p.loadout; var ws = weapons.list;
        var sets = Sets.activeSets(lo, ws); var before = lo.sets ?? [];
        var gained = sets.filter((s) => !before.includes(s)); var lost = before.filter((s) => !sets.includes(s));
        bool tr = !lo.transcend && Sets.canTranscend(lo, ws);
        if (gained.length == 0 && lost.length == 0 && !tr) return;
        lo.sets = sets;
        if (tr) lo.transcend = true;
        p.rebuild(true);
        foreach (var s in gained) ui.cutin("SET AWAKEN", $"세트 각성: {Sets.SETS[s].name}", null, "evo");
        if (gained.length > 0) { ui.banner(Sets.SETS[gained[0]].desc, false, "i_star"); sfx.play("evolve"); }
        if (lost.length > 0) ui.toast($"세트 해제: {lost.map((s) => Sets.SETS[s].name).join(", ")}", "i_break");
        if (tr)
        {
            ui.cutin("TRANSCEND", Sets.TRANSCEND.name, null, "od");
            setTimeout(() => ui.banner(Sets.TRANSCEND.desc, false, "i_star"), gained.length * 1350 + 200);
            sfx.play("overdrive"); sfx.play("bigboom");
            slowMo(1.2);
            enemies.blast(p.x, p.z, 8, 200 * p.stats.dmgMul, false, 0.1);
            fx.ring(p.x, 0.15, p.z, 10, [1, 0.9, 0.5], 0.8);
            fx.light([p.x, 3, p.z], [1, 0.9, 0.6], 12, 2.5, 0.8);
            bigFlare([1, 0.9, 0.5]);
        }
        if (gained.length > 0) bigFlare(Sets.SETS[gained[0]].color);
    }
    // 각성, 초월, 오버드라이브용 큰 섬광: 8갈래 섬광 + 육각 고리 3겹 + 사방 줄기
    public void bigFlare(V3 col)
    {
        // 모으기(0.12초) → 한 번 번쩍 + 기둥으로 솟구침 → 고리 두 겹. 크기는 기체 주변으로 한정
        var p = player; var fx = this.fx; V3 C = [p.x, 1.4, p.z];
        fx.gather(C, 2.2, col, 26, 0.12);
        fx.after(0.12, () =>
        {
            V3 C2 = [p.x, 1.4, p.z];
            fx.starPx(C2, 8, col, 1.6, 0.2, 0.39);
            fx.impact(C2, col, 1.2);
            fx.rise(p.x, p.z, 1.3, col, 34, [7, 12]);
            fx.ring(p.x, 0.12, p.z, 3.2, col, 0.24);
            fx.after(0.08, () => fx.ring(p.x, 0.12, p.z, 4.6, col, 0.3));
            fx.light(C2, col, 4, 1, 0.16);
            fx.addTrauma(0.3);
        });
    }

    // ---- 정비 드론 기지 (덱 관리): 부품 강화, 진화, 분해, 수리 ----
    public void openStation()
    {
        state = "station";
        sfx.play("drone"); sfx.duck(true);
        ui.station(true);
    }
    public void closeStation()
    {
        if (state != "station") return;
        state = "play"; sfx.duck(false);
        ui.station(false);
        refreshSets();
        player.invuln = Math.max(player.invuln, 0.8);
    }
    public void addChips(int n, string why = null) { chips += n; if (!string.IsNullOrEmpty(why)) ui.toast($"+{n}", "i_gear"); }
    // 기지에서 할 수 있는 일 목록
    public List<StationItem> stationParts()
    {
        var lo = player.loadout; List<StationItem> @out = [];
        foreach (var w in weapons.list)
        {
            var W = WEAPONS[w.id]; var E = EVOLUTIONS[w.id];
            @out.push(new StationItem
            {
                kind = "weapon", id = w.id, level = w.level, max = W.levels.length, evo = w.evo, name = w.evo ? E.name : W.name,
                canEvolve = !w.evo && E != null && w.level >= MAX_LEVEL && lo.modules[E.need] != 0, need = E?.need,
            });
        }
        foreach (var (id, lv) in lo.modules) if (lv != 0) @out.push(new StationItem { kind = "module", id = id, level = lv, max = Parts.MODULES[id].max, name = Parts.MODULES[id].name });
        return @out;
    }
    bool _stationAct(string act, string kind = null, string id = null)
    {
        var p = player; var lo = p.loadout;
        int cost = act == "up" ? 1 : act == "evo" ? 2 : act == "repair" ? 1 : 0;
        if (chips < cost) { sfx.play("hurt", vol: 0.4); ui.toast("포인트 부족", "i_gear"); return false; }
        chips -= cost;
        if (act is "up" or "evo") meta.count("stationUps");
        if (act == "repair") { p.heal(p.stats.maxHp * 0.4); sfx.play("tune"); return true; }
        if (kind == "weapon")
        {
            var w = weapons.get(id);
            if (act == "up") w.level = Math.min(WEAPONS[id].levels.length, w.level + 1);
            else if (act == "evo") w.evo = true;
            else if (act == "scrap") { weapons.list = weapons.list.filter((q) => q != w); addChips(w.level + (w.evo ? 2 : 0)); }
            lo.weapons = Upgrades.loadoutWeapons(weapons.list);
        }
        else
        {
            if (act == "up") lo.modules[id] = Math.min(Parts.MODULES[id].max, lo.modules[id] + 1);
            else if (act == "scrap") { addChips(lo.modules[id]); lo.modules.delete(id); }
        }
        p.rebuild(true); weapons.syncBits(); p.refreshStats();
        sfx.play(act == "scrap" ? "boom" : act == "evo" ? "evolve" : "clank");
        fx.ring(p.x, 0.15, p.z, 2.4, act == "scrap" ? [1, 0.5, 0.3] : [0.5, 0.9, 1], 0.3);
        return true;
    }

    // 노획 부품 줍기 → 무기/모듈로 장착 (이미 있으면 레벨 업, 못 달면 경험치로 분해)
    // 노획 부품을 장착할 수 있으면 카드 정보, 꽉 찼으면 null. pending: 바닥에 이미 떨어져 있는 같은 부품 수
    public Choice salvageChoice(string kind, string id, int pending = 0)             // 붙일 수 없으면 null
    {
        var p = player; var ws = weapons.list;
        if (kind == "weapon")
        {
            var W = Weapons.WEAPONS[id]; var own = ws.find((w) => w.id == id);
            if (own != null) return !own.evo && own.level + pending < W.levels.Length ? new Choice { kind = "weapon", id = id, level = own.level + 1, name = W.name } : null;
            var slot = Upgrades.freeSlot(ws, W.prefer);
            return pending == 0 && slot != null && ws.Count < Upgrades.MAX_WEAPONS ? new Choice { kind = "weapon", id = id, level = 1, isNew = true, slot = slot, name = W.name } : null;
        }
        var M = Parts.MODULES[id]; int lv = p.loadout.modules[id];
        return lv + pending < M.max ? new Choice { kind = "module", id = id, level = lv + 1, isNew = lv == 0, name = M.name } : null;
    }
    void _salvageInstall(string kind, string id, V3 from)
    {
        var p = player;
        var c = salvageChoice(kind, id);
        if (c == null) { addXp(xpNeed * 0.35); p.heal(p.stats.maxHp * 0.15); ui.toast("자리 없음, 분해해서 경험치로", "xp"); sfx.play("crate"); return; }
        var r = Upgrades.applyChoice(this, c);
        // 이미 가진 부품은 게임을 멈추지 않고 바로 용접한다. 새 부품의 장착 연출(멈춤)도 전투 중에는 40초에 한 번만
        if (!c.isNew || (rooms.phase == "fight" && time - installT < 40))
        {
            refreshSets(); sfx.play("tune");
            fx.ring(p.x, 0.15, p.z, 2.2, [1, 0.85, 0.35], 0.3); fx.starPx([p.x, 1.6, p.z], 5, [1, 0.85, 0.35], 0.9, 0.2, 0);
            ui.toast(c.isNew ? $"노획: {c.name}" : $"{c.name} +1", "i_pick"); return;
        }
        installT = time;
        state = "install";
        installer.start(r.mode, r.key, $"{c.name}{(c.isNew ? "" : $" Lv{c.level}")}", from: from);
        ui.toast($"노획: {c.name}", "i_pick");
    }

    public void endInstall()
    {
        state = "play";
        refreshSets();
        var p = player;
        // 숨 돌릴 틈: 주변 적을 밀어내고 잠깐 무적
        enemies.each(p.x, p.z, 4.5, (e) => { double dx = e.x - p.x, dz = e.z - p.z, d = Math.hypot(dx, dz); if (d == 0) d = 1; e.kx += (dx / d) * 14; e.kz += (dz / d) * 14; });
        p.invuln = Math.max(p.invuln, 0.8);
    }

    // ---- 타격감 ----
    // 짧은 멈춤: 자잘한 건 0.5초에 한 번만 (계속 끊기는 느낌 방지)
    public void hitStop(double t, bool force = false)
    {
        double now = engine.time;
        if (!force && t < 0.1 && now - (lastStop != 0 ? lastStop : -9) < 0.5) return;
        lastStop = now;
        hitStopT = Math.max(hitStopT, Math.min(t, 0.18));
    }
    public void slowMo(double t) { slowT = Math.max(slowT, t); }

    // ---- 연속 처치 ----
    //  1.6초 안에 다음 처치가 이어지면 콤보 유지. 짧은 순간 대량 처치 → 잠깐 슬로모션
    public void onKill()
    {
        if (state != "play") return;
        combo = comboT > 0 ? combo + 1 : 1;
        comboT = 1.6;
        burst++;
        if (combo > stats.bestCombo) stats.bestCombo = combo;
        foreach (var m in new[] { 50, 100, 200, 300, 500 }) if (combo == m) { ui.comboMilestone(m); sfx.play("ready"); }
    }
    void updateCombo(double dt)
    {
        if (comboT > 0 && (comboT -= dt) <= 0) { ui.comboEnd(combo); combo = 0; }
        burstT += dt;
        if (burstT > 0.3)
        {
            if (burst >= 25 && slowCd <= 0) { slowMo(0.45); slowCd = 12; }
            burst = 0; burstT = 0;
        }
        slowCd -= dt;
    }

    // ---- 상태 ----
    void _pause(bool v)
    {
        if (v && state == "play") { state = "paused"; ui.pause(true); }
        else if (!v && state == "paused") { state = "play"; ui.pause(false); }
    }
    void _gameOver()
    {
        if (state != "play") return;
        sfx.play("bigboom"); sfx.stopMusic(); setTimeout(() => sfx.play("lose"), 900);
        var p = player;
        state = "dying";
        dyingT = 0;
        fx.explosion(p.x, 1.2, p.z, 2.4, color: [0.6, 0.85, 1]);
        for (int i = 0; i < 10; i++) fx.chunk(p.x, 1.2, p.z, p.mech.paint.main, 9);
        p.mech.root.visible = false;
        foreach (var b in weapons.bits) b.mesh.visible = false;
        weapons.hideOrbitals();
        slowMo(1.6);
        saveBest(false);
    }
    void _victory()
    {
        state = "victoryWait";
        sfx.play("win"); sfx.music("ending");
        slowMo(0.7);
        saveBest(true);
        setTimeout(() => { state = "victory"; ui.result(resultData(true)); }, 3400); // 보스가 터지는 연출(Enemies.updateWreck)이 끝난 뒤
    }
    void saveBest(bool win)
    {
        int d = rooms.depth;
        if (win || d > best.depth) { best = new BestRecord { depth = Math.max(d, best.depth), win = win || best.win }; store.set("best2", new Obj<object>() { ["depth"] = best.depth, ["win"] = best.win }); }
    }
    ResultData resultData(bool win)
    {
        var lo = player.loadout; var S = stats; var m = mods; var R = rooms;
        var run = meta.finishRun(new RunSummary
        {
            win = win, kills = S.kills, depth = R.depth, rooms = win ? R.last + 1 : R.depth, level = level, combo = S.bestCombo, mids = S.mids,
            evolved = weapons.list.some((w) => w.evo), transcend = lo.transcend, sel = selection, boss = R.bossKind,
            threat = m.threat, noKits = m.noKits, pilot = m.pilot, scrapMul = m.scrapMul,
        });
        // 무기별 피해 (실제로 깎은 체력) → 초당 피해
        double t = Math.max(1, time), total = S.byWeapon.values.reduce((a, b) => a + b, 0.0); if (total == 0) total = 1;
        return new ResultData
        {
            scrap = run.gain, bonus = run.bonus, newBest = run.newBest, achieved = run.achieved, total = meta.scrap,
            threat = m.threat, bestThreat = meta.bestThreat, scrapMul = m.scrapMul, pilot = m.pilot, mids = S.mids,
            win = win, combo = S.bestCombo, time = time, depth = R.depth, last = R.last, kills = S.kills, level = level, dealt = S.dealt, taken = S.taken,
            zone = ZONES[R.zone]?.name ?? "", bossName = Enemies.FINAL_BOSSES[R.bossKind]?.@short,
            dps = S.byWeapon.entries.sorted((a, b) => b.Value - a.Value).map((q) => new DpsRow { id = q.Key, name = srcName(q.Key), dmg = q.Value, dps = q.Value / t, share = q.Value / total }),
            weapons = weapons.list.map((w) => w.evo ? weaponName(w) : $"{weaponName(w)} Lv{w.level}"),
            modules = lo.modules.entries.map((q) => $"{Parts.MODULES[q.Key].name} Lv{q.Value}"),
        };
    }
    public void restart() { player.mech.root.visible = true; startRun(); }

    // ---- 매 프레임 ----
    void _update(double dt)
    {
        var input = engine.input; var p = player;
        // 조작 모으기 (키보드 + 마우스 + 화면 버튼)
        var b = btn;
        var ctl = this.ctl = new Ctl
        {
            attack = input.down("j") || b.attack,
            attackPressed = input.pressed("j") || b.attackPressed,
            special = input.pressed("k") || b.special,
            dash = input.pressed("jump") || input.pressed("Shift") || b.dash,
            overdrive = input.pressed("l") || input.pressed("q") || b.overdrive,
            mode = input.pressed("e") || input.pressed("Tab") || b.mode,
        };
        b.attackPressed = b.special = b.dash = b.overdrive = b.mode = false;
        if (state == "play" && ctl.mode) p.switchMode();
        frame++;
        if (state == "play" && ctl.overdrive && p.overdrive()) { sfx.play("overdrive"); sfx.play("bigboom"); ui.cutin("OVERDRIVE", "오버드라이브", null, "od"); bigFlare([1, 0.4, 0.75]); }

        if (input.pressed("Escape") || input.pressed("p")) pause(state == "play");
        if (state == "levelup") { for (int k = 1; k <= 3; k++) if (input.pressed(k.ToString())) pick(k - 1); }
        if (state == "hangar" && input.pressed("Enter")) ui.launch();
        if (state == "install" && installer.t > 0.25 && (ctl.attackPressed || ctl.special || ctl.dash || input.pressed("Enter"))) installer.skip();

        double simDt = 0;
        if (state is "play" or "dying" or "victoryWait")
        {
            if (hitStopT > 0) { hitStopT -= dt; simDt = 0; }
            else
            {
                double s = 1;
                if (slowT > 0) { slowT -= dt; s = slowT > 0.4 ? 0.3 : 0.3 + (0.4 - slowT) * 1.75; }
                simDt = dt * s;
            }
        }
        fx.timeScale = state is "hangar" or "install" ? 1 : dt > 0 ? simDt / dt : 0;

        if (simDt > 0)
        {
            if (state == "play") { updateCombo(simDt); time += simDt; p.update(simDt, input, ctl); archUpdate(simDt); weapons.update(simDt, ctl); rooms.update(simDt); }
            if (state == "victoryWait") { p.animate(simDt, 0); weapons.updateSmears(simDt); } // 휘두르던 자세를 풀고 선다
            enemies.update(simDt);
            shots.update(simDt);
            pickups.update(simDt);
        }
        if (state == "install") { installer.update(dt); p.animate(dt, 0); weapons.updateBits(dt); weapons.updateOrbitals(dt, false); }
        if (state == "dying") { dyingT += dt; if (dyingT > 1.8) { state = "over"; ui.bossBar(0); ui.result(resultData(false)); } }
        // 전투 중에는 카드가 연달아 뜨지 않게 간격을 둔다 (방을 정리하면 밀린 카드를 바로 받는다)
        bool calm = rooms.phase != "fight" || tutorial?.active == true || time - (cardT ?? -99) > 28;
        // 부품 상자는 싸움이 끝난 뒤, 방 보상과 겹치지 않을 때만 연다
        if (state == "play" && calm && rooms.phase == "exits" && pendingCrates > 0 && hitStopT <= 0) { pendingCrates--; offerCards("part", "정예 부품 노획"); cardKind = "crate"; }
        if (state == "play" && calm && pendingLevels > 0 && hitStopT <= 0) { cardKind = "level"; offerCards("any"); cardKind = "level"; }

        if (state == "hangar")
        {
            // 직접 돌려 보기: 드래그(ui) 또는 ←/→, A/D. 손을 떼면 관성으로 조금 돌다 멈춘다
            if (turn == null) { turn = 0.6; turnVel = 0; }
            int kx = (input.down("ArrowRight") || input.down("d") ? 1 : 0) - (input.down("ArrowLeft") || input.down("a") ? 1 : 0);
            if (kx != 0) turnVel = kx * 2.6;
            else if (!turnDrag) turnVel *= Math.pow(0.03, dt);
            if (!turnDrag) turn += turnVel * dt;
            p.x = 0; p.z = 0; p.yaw = turn.Value; p.aimYaw = turn.Value;
            p.buildFlash = Math.max(0, p.buildFlash - dt);
            p.animate(dt, 0);
            fx.extraLights = hangarLights;
            hangar.update(engine.time, dt, fx);
        }
        fx.update(simDt, dt);
        updateCamera(dt);
        drawOverlay();
        ui.frame(this);
    }

    // ---- 카메라와 오버레이 ----
    void updateCamera(double dt)
    {
        var cam = engine.camera; var c = engine.canvas; var p = player;
        double w = c.clientWidth != 0 ? c.clientWidth : 1, h = c.clientHeight != 0 ? c.clientHeight : 1, @short = Math.min(w, h);
        bool hangar = state == "hangar";
        bool install = state == "install";
        // 줌: 장착 연출이나 오버드라이브로는 바뀌지 않고, 레벨 성장에 따라 아주 천천히만 물러난다
        double worldShort = hangar ? (h > w ? 5.7 : 6.3) : clamp(@short / 34, 13, 17) * (1 + (p.baseSize - 1) * 0.35) * (h < 480 && enemies.boss != null ? 1.14 : 1) * (attract ? 0.6 : 1); // 낮은 화면의 보스전은 조금 더 멀리
        double goal = worldShort * (h / @short);
        cam.viewHeight = Math.abs(cam.viewHeight - goal) < 0.01 ? goal : damp(cam.viewHeight, goal, hangar ? 5 : 1.2, dt);
        double sinP = Math.sin(cam.pitch);
        view = new ViewSize { hw = (cam.viewHeight * (w / h)) / 2, hh = cam.viewHeight / 2 / sinP };
        double tr = fx.trauma * fx.trauma, amp = tr * 0.4;
        double ox = (Math.random() * 2 - 1) * amp, oy = (Math.random() * 2 - 1) * amp;
        V3 r = cam.right, u = cam.up;
        // 격납고: 메카를 판(왼쪽, 화면 폭의 hangarInset 만큼)이 가리지 않은 공간 가운데로
        double lift = hangar ? (h > w ? -cam.viewHeight * 0.435 : 0) : 0;
        double side = hangar && w > h ? cam.viewHeight * (w / h) * (hangarInset ?? 0.32) / 2 : 0;
        double ty = damp(cam.target[1], hangar ? 1.12 : install ? 1.2 : 0.8, 4, dt);
        // 전투: 벽에 붙으면 방 안쪽으로, 큰 적이 있으면 그쪽으로 화면을 조금 옮긴다 (기체는 화면 가운데 40% 안에 남는다)
        double lx = 0, lz = 0;
        var L = camLead ??= [0, 0]; var R = rooms;
        if (!hangar && !install && R != null)
        {
            double mx = R.hx * 0.3, mz = R.hz * 0.3;
            lx = (clamp(p.x, -mx, mx) - p.x) * 0.6; lz = (clamp(p.z, -mz, mz) - p.z) * 0.6;
            var boss = enemies.boss; var guardian = boss == null ? enemies.guardian : null;
            bool big = boss != null ? !boss.dead : guardian != null && !guardian.dead;
            // 샌드웜은 머리 위치 (Guardian 의 x, z 를 웜은 쓰지 않는다: 원본은 undefined)
            double bx = boss != null ? boss.x : guardian == null ? 0 : guardian.kind == "worm" ? guardian.hx : guardian.x, bz = boss != null ? boss.z : guardian == null ? 0 : guardian.kind == "worm" ? guardian.hz : guardian.z;
            if (big) { lx += (bx - p.x) * 0.22; lz += (bz - p.z) * 0.22; }
            // 화면 좌표로 바꿔 한도를 건다
            double fl = Math.hypot(r[0], r[2]); if (fl == 0) fl = 1; double rx = r[0] / fl, rz = r[2] / fl;
            double sx = clamp(lx * rx + lz * rz, -view.hw * 0.35, view.hw * 0.35);
            double sy = clamp(-lx * rz + lz * rx, -view.hh * 0.35, view.hh * 0.35);
            // 위쪽(-)에 있는 큰 적의 머리가 상단 HUD 뒤로 들어가지 않게 그만큼 더 올린다
            if (big)
            {
                double up = (bx - p.x) * rz - (bz - p.z) * rx, tall = (boss != null ? 5 : 3) * Math.cos(cam.pitch);
                double free = cam.viewHeight * (0.5 - (h > w ? 170 : 90) / h);
                if (up > 0) sy = Math.max(-view.hh * 0.42, Math.min(sy, -(up * sinP + tall - free) / sinP));
            }
            if (attract) { double ax = w > h ? -view.hw * 0.2 : 0, ay = w > h ? 0 : view.hh * 0.2; lx = ax * rx - ay * rz; lz = ax * rz + ay * rx; } // 타이틀: 글자 옆(폰은 위)에 기체가 크게
            else { lx = sx * rx - sy * rz; lz = sx * rz + sy * rx; }
        }
        // 격납고로 돌아가거나 방을 건너뛰면 바로, 전투 중에는 천천히
        if (hangar || camRoom != R?.depth) { camRoom = R?.depth; L[0] = lx; L[1] = lz; } else { L[0] = damp(L[0], lx, 2.2, dt); L[1] = damp(L[1], lz, 2.2, dt); }
        cam.target = [p.x + L[0] + r[0] * (ox - side) + u[0] * (oy + lift), ty + u[1] * oy, p.z + L[1] + r[2] * (ox - side) + u[2] * (oy + lift)];
    }

    // 월드 좌표 → 오버레이 캔버스 디바이스 픽셀 [x, y]. 카메라가 아직 없으면 null
    public double[] project(V3 pt)
    {
        var cam = engine.camera; var c = engine.canvas;
        if (!cam.ready || cam.pixelWorld == 0) return null;
        var d = v3.sub(pt, cam.target); double s = engine.scale / cam.pixelWorld;
        double x = c.width / 2.0 + v3.dot(d, cam.right) * s, y = c.height / 2.0 - v3.dot(d, cam.up) * s;
        return [x, y];
    }
    void drawOverlay()
    {
        var o = overlay; var c = engine.canvas; var ctx = octx;
        if (o == null) return;
        if (o.width != c.width || o.height != c.height) { o.width = c.width; o.height = c.height; }
        ctx.clearRect(0, 0, o.width, o.height);
        double px = Math.max(2, Math.round(2 * engine.dpr));
        pickups.drawLabels(ctx, project, px);
        if (state == "play") drawEnemyBars(ctx, px);
        if (state is "play" or "dying") drawPlayerGauge(ctx, px);
        fx.drawNumbers(ctx, (q) => { var s = project(q); return s != null && s[0] > -50 && s[1] > -50 && s[0] < c.width + 50 && s[1] < c.height + 50 ? s : null; }, px);
    }

    public string srcName(string id) { var w = weapons.get(id); return id == "fist" ? "주먹" : id == "other" ? "기타 (연쇄/세트)" : id == "dash" ? "돌파 대시" : id == "escort" ? "호위 드론" : id == "counter" ? "반격 충격파" : w != null ? weaponName(w) : WEAPONS[id]?.name ?? id; }

    // 적 머리 위: 맞은 적은 체력 막대 (떼거리 제외), 정예는 항상 금색 막대 + 특성 이름
    void drawEnemyBars(Ctx2D ctx, double px)
    {
        double dpr = engine.dpr, u = Math.max(1, Math.round(dpr)), fs = 12 * Math.max(1, Math.round(px / 2)), now = time;
        ctx.font = $"{str(fs)}px Galmuri, sans-serif"; ctx.textBaseline = "bottom"; ctx.textAlign = "center";
        // 정예가 아닌 적은 방금 맞은 가까운 6기만 (떼로 몰려오는 종류는 빼고)
        var kin = enemies.kin; var P = player; List<Enemy> near = [];
        var show = enemies.list.filter((e) =>
        {
            if (e.dead || e.under || e.guard != null || e.T.mine || e.T.inert) return false;
            if (e.elite) return true;
            if (!e.T.swarm && kin != null && kin.has(e.type) && kin[e.type] < 7 && e.hp < e.maxHp && now - (e.hitT != 0 ? e.hitT : -9) < 2) near.push(e);
            return false;
        });
        double D(Enemy e) => (e.x - P.x) * (e.x - P.x) + (e.z - P.z) * (e.z - P.z);
        foreach (var e in near.sort((a, b) => D(a) - D(b)).slice(0, 6).concat(show))
        {
            var s = project([e.x, e.y + e.r * 2.3 + 0.5, e.z]);
            if (s == null) continue;
            double W = Math.round((28 + Math.min(48, e.r * 30)) * dpr), H = Math.round((e.elite ? 7 : 5) * dpr), x0 = Math.round(s[0] - W / 2), y0 = Math.round(s[1]);
            double k = Math.max(0, e.hp / e.maxHp);
            ctx.fillStyle = "#05060a"; ctx.fillRect(x0 - u, y0 - u, W + 2 * u, H + 2 * u);
            ctx.fillStyle = "#3a1218"; ctx.fillRect(x0, y0, W, H);
            ctx.fillStyle = e.elite ? "#ffcf4a" : "#ff4a5e"; ctx.fillRect(x0, y0, Math.round(W * k), H);
            if (e.shield > 0) { ctx.fillStyle = "#7fd8ff"; ctx.fillRect(x0, y0 - 2 * u, Math.round(W * e.shield / e.shieldMax), u * 2); }
            if (e.elite && e.affixes?.Count > 0)
            {
                var txt = e.affixes.map((a) => Enemies.AFFIXES[a]?.name).join(" ");
                ctx.fillStyle = "#05060a"; foreach (var (dx, dy) in new (double, double)[] { (-u, 0), (u, 0), (0, -u), (0, u * 2) }) ctx.fillText(txt, s[0] + dx, y0 - 3 * u + dy);
                ctx.fillStyle = "#ffd86a"; ctx.fillText(txt, s[0], y0 - 3 * u);
            }
        }
        ctx.textAlign = "left";
    }

    // 다리가 넓게 벌어진 기체의 앞발이 화면 아래로 나오는 만큼
    static readonly Obj<double> GAUGE_LEG = new() { ["quad"] = 0.62, ["spider"] = 0.62, ["treads"] = 0.4, ["tankbase"] = 0.5, ["stomper"] = 0.3, ["rotor"] = 0.4 };

    // 기체 발밑 게이지: 체력 바 + 대시 칸 + 특수기, 그리고 탄이 가까우면 판정 코어
    void drawPlayerGauge(Ctx2D ctx, double px)
    {
        if (attract) return;
        var p = player; var st = p.stats; double dpr = engine.dpr, sz = p.size != 0 ? p.size : 1;
        // 다리가 넓게 벌어진 기체는 앞발이 화면 아래로 나오므로 막대를 그만큼 카메라 쪽(+x, +z)으로 내린다
        double legR = GAUGE_LEG[p.mech?.legs] * p.size; var cf = engine.camera.forward; double cl = Math.hypot(cf[0], cf[2]); if (cl == 0) cl = 1;
        var @base = project([p.x - (cf[0] / cl) * legR * 1.4, 0, p.z - (cf[2] / cl) * legR * 1.4]);
        if (@base == null) return;
        // 사격 방향 표시: 어깨(전방), 등(후방) 무기가 있으면 발밑에 그 범위를 점선 호로. 쏠 준비가 되면 밝게
        Obj<(V3 c, bool ready)> arcs = new();
        foreach (var w in weapons.list)
        {
            var W0 = WEAPONS[w.id];
            if ((W0.prefer == "arm" && w.slot.startsWith("arm")) || ARC_FREE.Contains(w.id)) continue;
            var a = slotArc(w.slot);
            if (a != "fwd" && a != "rear") continue;
            bool ready = w.cd <= 0.05;
            if (!arcs.has(a) || ready) arcs[a] = (W0.color, ready);
        }
        foreach (var (a, q) in arcs)
        {
            double half = ARCS[a].half, mid = p.yaw + (a == "rear" ? Math.PI : 0), R = 3.4 * sz;
            ctx.beginPath();
            for (double t = -half; t <= half + 1e-6; t += half / 10)
            {
                var s = project([p.x + Math.sin(mid + t) * R, 0.05, p.z + Math.cos(mid + t) * R]);
                if (s != null) { if (t == -half) ctx.moveTo(s[0], s[1]); else ctx.lineTo(s[0], s[1]); }
            }
            ctx.setLineDash(4 * dpr, 4 * dpr); ctx.lineWidth = Math.round(2 * dpr);
            ctx.strokeStyle = $"rgba({str(Math.round(q.c.x * 255))},{str(Math.round(q.c.y * 255))},{str(Math.round(q.c.z * 255))},{(q.ready ? "0.85" : "0.3")})"; ctx.stroke(); ctx.setLineDash();
        }
        double u = Math.round(dpr), W = Math.round(64 * dpr), H = Math.round(7 * dpr);
        double x0 = Math.round(@base[0] - W / 2), y0 = Math.round(@base[1] + 12 * dpr);
        double k = Math.max(0, p.hp / st.maxHp);
        lagHp = lagHp == null ? k : Math.max(k, lagHp.Value - 0.6 / 60);
        // 바탕 + 지연 바(흰색) + 체력
        ctx.fillStyle = "#05060a"; ctx.fillRect(x0 - 2 * u, y0 - 2 * u, W + 4 * u, H + 4 * u);
        ctx.fillStyle = "#2a1018"; ctx.fillRect(x0, y0, W, H);
        ctx.fillStyle = "#fff2c2"; ctx.fillRect(x0, y0, Math.round(W * lagHp.Value), H);
        ctx.fillStyle = k < 0.3 ? (Math.floor(engine.time * 8) % 2 != 0 ? "#ff2a48" : "#ff8a9a") : k < 0.6 ? "#ffb13d" : "#4dff88";
        ctx.fillRect(x0, y0, Math.round(W * k), H);
        ctx.fillStyle = "rgba(255,255,255,.55)"; ctx.fillRect(x0, y0, Math.round(W * k), u);
        // 25 단위 눈금
        ctx.fillStyle = "#05060a";
        for (double v = 25; v < st.maxHp; v += 25) ctx.fillRect(x0 + Math.round(W * v / st.maxHp), y0, u, H);
        // 대시 칸
        int n = st.dashCharges; double pw = Math.round(9 * dpr), ph = Math.round(3 * dpr), gy = y0 + H + 4 * u;
        for (int i = 0; i < n; i++)
        {
            double xx = x0 + i * (pw + 2 * u);
            ctx.fillStyle = "#05060a"; ctx.fillRect(xx - u, gy - u, pw + 2 * u, ph + 2 * u);
            double f = i < p.charges ? 1 : i == p.charges ? p.chargeT / st.dashCd : 0;
            ctx.fillStyle = "#5fe0ff"; ctx.fillRect(xx, gy, Math.round(pw * f), ph);
        }
        // 특수기 (오른쪽 정렬)
        double sk = 1 - Math.min(1, weapons.specialT / st.specialCd), sw = Math.round(24 * dpr);
        ctx.fillStyle = "#05060a"; ctx.fillRect(x0 + W - sw - u, gy - u, sw + 2 * u, ph + 2 * u);
        ctx.fillStyle = sk >= 1 ? "#ff6bc8" : "#8a3a6e"; ctx.fillRect(x0 + W - sw, gy, Math.round(sw * sk), ph);
        // 판정 코어: 적 탄이 가까울 때 또렷하게. 적 탄이 흰 심이라 하늘색으로 구분한다
        double dg = shots.danger;
        shots.danger = Math.max(0, dg - 0.08);
        if (dg > 0.02)
        {
            var c = project([p.x, 0.9 * sz, p.z]);
            if (c != null)
            {
                double r = Math.max(3 * u, (p.hit / (engine.camera.pixelWorld != 0 ? engine.camera.pixelWorld : 0.05)) * engine.scale);
                ctx.globalAlpha = Math.min(1, dg * 1.6);
                ctx.fillStyle = "#05060a"; ctx.beginPath(); ctx.arc(c[0], c[1], r + 3 * u, 0, 6.29); ctx.fill();
                ctx.fillStyle = "#ffffff"; ctx.beginPath(); ctx.arc(c[0], c[1], r + 1.5 * u, 0, 6.29); ctx.fill();
                ctx.fillStyle = "#19d3ff"; ctx.beginPath(); ctx.arc(c[0], c[1], r, 0, 6.29); ctx.fill();
                ctx.globalAlpha = 1;
            }
        }
    }

    // ---- 테스트/디버그용 (원본 game.debug) ----
    public GameDebug debug => new(this);
}

public class GameDebug(Game g)
{
    public void spawn(string type, int n = 10, double d = 6)
    {
        for (int i = 0; i < n; i++) { double a = ((double)i / n) * Math.PI * 2; var e = g.enemies.spawn(type, g.player.x + Math.cos(a) * d, g.player.z + Math.sin(a) * d); if (e != null) e.spawnT = 1; }
    }
    public void xp(double v) => g.addXp(v);
    public void cards(string kind = "part") => g.offerCards(kind, "테스트");
    public void room(string reward = "part", string op = null) => g.nextRoom(reward, "E", op);
    public void clear()
    {
        for (int i = 0; i < g.enemies.list.Count; i++) { var e = g.enemies.list[i]; e.hp = 0; g.enemies.kill(e); }
        g.enemies.list = []; g.enemies.pending = []; g.rooms.roomT = g.rooms.duration;
    }
    public void od() => g.player.od = 1;
    public void level(int n) { for (int i = 0; i < n; i++) g.addXp(g.xpNeed - g.xp + 0.01); }
    public void boss() { g.rooms.depth = g.rooms.last - 1; g.nextRoom("boss", "E"); }
    public void guardian(int depth = 1) { g.rooms.depth = depth; g.nextRoom("guardian", "E"); }
    // 무기 바로 달기/올리기: weapon("saw", 5), weapon("saw", evo: true) (원본의 weapon('saw', 'evo')). 달린 슬롯을 돌려준다
    public string weapon(string id, int lv = 1, bool evo = false)
    {
        var w = g.weapons.get(id);
        if (w == null) { var slot = Upgrades.freeSlot(g.weapons.list, WEAPONS[id].prefer); if (slot == null) return "no slot"; w = new WeaponInst { id = id, level = 1, slot = slot, cd = 0.3 }; g.weapons.list.push(w); }
        if (evo) { w.level = MAX_LEVEL; w.evo = EVOLUTIONS[id] != null; } else w.level = Math.min(MAX_LEVEL, lv);
        g.player.loadout.weapons = Upgrades.loadoutWeapons(g.weapons.list);
        g.player.rebuild(true); g.weapons.syncBits();
        return w.slot;
    }
}
