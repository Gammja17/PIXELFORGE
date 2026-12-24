// 플레이테스트 계측. 외부 서버로는 아무것도 보내지 않는다 (기록은 이 브라우저 localStorage 'mechaforge.telemetry' 에만)
//
//  1. 플레이 기록  판 시작/끝, 결과(win / death / quit), 죽은 방(깊이, 구역, 방 종류, 작전), 판 길이, 레벨, 처치, 고른 카드/노획/정비,
//                  몇 번째 판, 튜토리얼 완료/건너뜀, 첫 레벨업까지 걸린 시간, 판마다 FPS 요약(평균, 하위 1%, 최저)과 최대 적/탄 수,
//                  JS 오류(메시지, 스택 앞부분, 그때 상태). 최근 50판, 오류 30건까지
//                  결과 화면 '테스트 기록 복사' → 요약 JSON 을 클립보드로 (테스터가 설문에 붙여넣기). 설문 주소는 SURVEY_URL
//  2. 성능         F3 또는 ?fps=1: FPS, 프레임 시간, 적/탄/파티클 수, 그리기 호출 수 오버레이
//                  ?bench=1: 마지막 구역 수준 물량을 30초 띄우고 FPS 요약을 화면과 document.title 에 (rAF 실측이라 창이 보여야 한다)
//  3. 자동 완주    ?autotest=1: 고정 프레임(1/60)으로 출격 → 방 진행 → 수호자 → 타이탄(MK-II) → 승리. rAF 대신 직접 engine.step,
//                  setTimeout 도 게임 시간으로 돌린다. 결과는 document.title 'AUTOTEST PASS ...' / 'AUTOTEST FAIL <이유>'
//                  (tools/autotest.ps1 이 headless 브라우저로 열어서 읽는다)
//  bench / autotest 는 메모리 저장소를 써서 실제 저장(고철, 업적, 이 기록)을 건드리지 않는다
//
//  main.js 생성자에서 installTelemetry(game, store) 한 줄로 건다. 다른 파일은 고치지 않고 인스턴스 메서드를 감싸기만 한다 (runhooks.js 와 같은 방식)
//  콘솔: game.telemetry.summary(), game.telemetry.db, game.telemetry.clear()
//  game/telemetry.js 이식
namespace MechaScrap;

public class TeleFps { public int n; public double sum, max; public int[] h = new int[201]; }                       // 0.5ms 칸 히스토그램
public class FpsSummary { public double avg, low1, min, ms; public int frames; }
public class TeleBuild { public string arch, legs, frame, head, weapon, paint, pilot; public double threat; }
public class TeleCard { public double t; public int lv; public string src, kind, id, name, act; public double? to; }   // 고른 카드, 노획, 정비소
public class TeleRoom { public int depth; public string reward, op, zone; public double t; }                           // JSON 에서는 배열
public class TeleKill { public double dmg, dist; public string near; public int shots; }
public class TeleRun
{
    public double n; public string at, result, mode; public TeleBuild build; public string boss; public int last;
    public double time, wall, wall0; public double? firstLv; public string tut;
    public List<TeleCard> cards = []; public List<TeleRoom> path = []; public int errors, maxEnemies, maxShots; public bool closed;
    public int depth, level; public string zone, room, op, special, phase; public double kills, combo, chips;
    public List<string> weapons, modules; public FpsSummary fps; public TeleKill killedBy;
}
public class TeleSnap { public string state, room, op, zone; public int depth, lv, enemies; public double t; public double? run; }
public class TeleError { public string at, msg, stack, src; public int n = 1; public TeleSnap state; }
public class TeleDb { public double v = 1, total; public string id, since; public List<TeleRun> runs = []; public List<TeleError> errors = []; public object tutorial, firstLv; }
public class TeleBot { public DoorInfo door; public int room = -2; public double t, tick, spT, chkT, sideT; public Flow flow; public int flowRoom; public double? px, pz; public int side; }
public class TelemetryApi { public TeleDb db; public Func<string> summary; public Action save, clear; public Func<TeleRun> getRun; public Func<bool> getHud; public Action<bool> setHud; public TeleRun run => getRun(); public bool hud { get => getHud(); set => setHud(value); } }

public static class Telemetry
{
    public const bool PLAYTEST = false; public const string SURVEY_URL = "";
    public const int KEEP_RUNS = 50, KEEP_ERRORS = 30; public const double BENCH_SEC = 30;
    // 원본의 주소 뒤 ?bench=1, ?autotest=1 → 실행 인자 `-- bench autotest` (웹에서는 args 로 넘긴다)
    public static bool flag(string k) => Array.IndexOf(Godot.OS.GetCmdlineUserArgs(), k) >= 0;
    public static readonly bool AUTOTEST = flag("autotest"), BENCH = flag("bench");
    static readonly HashSet<string> LIVE = ["play", "levelup", "install", "transition", "station", "dying", "victoryWait"];
    // game.telemetry 를 붙인다. engine.step 과 renderer.render 를 감싸는 자리는 docs/CONTRACT.md 의 '남은 일'
    public static void installTelemetry(Game game, Store store) => throw new NotImplementedException();
}
