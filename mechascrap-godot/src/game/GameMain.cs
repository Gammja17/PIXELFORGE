// 게임 본체: 상태 머신, 방 진행, 카메라, 히트스톱, 장착 연출, 오버레이
//
//  hangar → play ⇄ (levelup → install) → transition(다음 방) … → boss → victory
//                      ↘ dying → over
//  game/main.js 이식
using static MechaScrap.MathUtil;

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
public delegate void FreshFn(Element el, bool press = false);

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
        throw new NotImplementedException();
    }

    // ---- 격납고 ----
    void buildHangarProps() => throw new NotImplementedException();
    void hangarLighting() => throw new NotImplementedException();
    public void setSelection(Selection sel, string tryPaint = null) => throw new NotImplementedException();
    void _startRun(SavedRun S = null) => throw new NotImplementedException();
    void _toHangar() => throw new NotImplementedException();
    public void nextRoom(string reward, string entry, string op = null, string zone = null) => throw new NotImplementedException();
    public void zoneMusic() => throw new NotImplementedException();

    // ---- 성장 ----
    public double power => 1 + (level - 1) * 2;                   // 전투력: 적 규모와 기체 크기의 기준
    void _addXp(double v) => throw new NotImplementedException();
    void _offerCards(string kind = "any", string title = null) => throw new NotImplementedException();
    void _pick(int i) => throw new NotImplementedException();
    public void refreshSets() => throw new NotImplementedException();
    public void bigFlare(V3 col) => throw new NotImplementedException();
    public void openStation() => throw new NotImplementedException();
    public void closeStation() => throw new NotImplementedException();
    public void addChips(int n, string why = null) { chips += n; if (!string.IsNullOrEmpty(why)) ui.toast($"+{n}", "i_gear"); }
    public List<StationItem> stationParts() => throw new NotImplementedException();
    bool _stationAct(string act, string kind = null, string id = null) => throw new NotImplementedException();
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
    void _salvageInstall(string kind, string id, V3 from) => throw new NotImplementedException();
    public void endInstall() => throw new NotImplementedException();

    // ---- 타격감 ----
    public void hitStop(double t, bool force = false) => throw new NotImplementedException();
    public void slowMo(double t) => slowT = Math.max(slowT, t);
    public void onKill() => throw new NotImplementedException();
    void updateCombo(double dt) => throw new NotImplementedException();

    // ---- 상태 ----
    void _pause(bool v) => throw new NotImplementedException();
    void _gameOver() => throw new NotImplementedException();
    void _victory() => throw new NotImplementedException();
    void saveBest(bool win) => throw new NotImplementedException();
    ResultData resultData(bool win) => throw new NotImplementedException();
    public void restart() => throw new NotImplementedException();
    void _update(double dt) => throw new NotImplementedException();

    // ---- 카메라와 오버레이 ----
    void updateCamera(double dt) => throw new NotImplementedException();
    public double[] project(V3 pt) => throw new NotImplementedException();                         // 오버레이 좌표 [x, y]. 화면 뒤면 null
    void drawOverlay() => throw new NotImplementedException();
    public string srcName(string id) => throw new NotImplementedException();
    void drawEnemyBars(Ctx2D ctx, double px) => throw new NotImplementedException();
    void drawPlayerGauge(Ctx2D ctx, double px) => throw new NotImplementedException();

    // ---- 테스트/디버그용 (원본 game.debug) ----
    public GameDebug debug => new(this);
}

public class GameDebug(Game g)
{
    public void spawn(string type, int n = 10, double d = 6) => throw new NotImplementedException();
    public void xp(double v) => g.addXp(v);
    public void cards(string kind = "part") => g.offerCards(kind, "테스트");
    public void room(string reward = "part", string op = null) => g.nextRoom(reward, "E", op);
    public void clear() => throw new NotImplementedException();
    public void od() => g.player.od = 1;
    public void level(int n) { for (int i = 0; i < n; i++) g.addXp(g.xpNeed - g.xp + 0.01); }
    public void boss() { g.rooms.depth = g.rooms.last - 1; g.nextRoom("boss", "E"); }
    public void guardian(int depth = 1) { g.rooms.depth = depth; g.nextRoom("guardian", "E"); }
    public string weapon(string id, int lv = 1, bool evo = false) => throw new NotImplementedException();   // 달린 슬롯. 원본의 weapon(id, 'evo') = evo: true
}
