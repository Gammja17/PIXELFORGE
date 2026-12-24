// 첫 실행 튜토리얼 + 처음 겪는 일마다 한 번만 뜨는 팁. DOM 은 여기서 만들고 모양은 page.html 의 '훈련, 팁'
//
//  첫 출격(또는 격납고 '튜토리얼' 버튼): 출격 지점 방에서 문을 닫아 두고 단계별 훈련
//    이동 → 공격 → 대시 → 성장(결정 줍기 + 카드) → 특수기 (→ 변형 → 오버드라이브: 이미 열린 경우만) → 문 개방
//    단계 중에는 고철 벌레만 천천히 나오고, 체력은 절반 밑으로 안 떨어진다
//  평소 플레이: 노획 부품, 부품 상자, 중간 보스, 출구 문, 진화 카드, 오버드라이브 충전을 처음 볼 때 팁
//
//  기능 단계적 해금 (처음 하는 사람은 조작을 줄인다): 오버드라이브는 깊이 2(첫 수호자), 변형은 깊이 3 에 들어설 때
//  '새 기능' 알림과 함께 열린다. 격납고 고급 탭(계열/파일럿/위협/연구)은 첫 출격을 마치면 (ui.js 가 game.featOn('hangar') 를 본다).
//  진행 기록이 있던 저장은 처음부터 전부 열림. 세 번째 출격부터는 못 본 기능도 전부 연다.
//  첫 두 판(rookie)은 rooms.js 가 첫 구역과 첫 방 작전을 쉬운 것으로 고르고 깊이 2 까지 적 피해를 줄인다
//
//  rooms / pickups / enemies / player / weapons 파일은 고치지 않고 인스턴스 메서드를 감싸기만 한다 (runhooks.js 와 같은 방식)
//  저장: store 'tutorial' (끝냈거나 건너뜀), store 'tips' ({ id: 1 }), store 'feat' ({ od, mode, hangar: 1 = 열림 })
//  game/tutorial.js 이식
namespace MechaScrap;

// 단계, 카드, 팁이 같은 모양을 쓴다. touch: null = 없음, "" = 단추 그림만
public class TutCard { public string id, title, text, mouse, touch, btn, feat, icon, tag; public string[] keys; public double need, t; public bool warn; }
public class FeatDef { public int depth; public string tip; }
// 지금 진행 중인 튜토리얼
public class TutState { public List<TutCard> steps; public int i, dash; public double t, n, spawnT, lastX, lastZ, doneT; public double kills; public bool cardDone, mode, special; }
public class TutorialApi { public Func<bool> isActive; public Func<string> getStep; public bool active => isActive(); public string step => getStep(); public Action replay, reset, skip; public Obj<double> feat; }

public static class Tutorial
{
    // keys: 키보드/마우스, touch: 폰 버튼, btn: 반짝일 터치 버튼 id, feat: 그 기능이 열려 있을 때만 나오는 단계
    public static readonly List<TutCard> STEPS = [
      new() { id = "move", title = "이동", text = "움직여 보기", keys = ["W", "A", "S", "D"], touch = "왼쪽 화면 드래그", need = 8 },
      new() { id = "attack", title = "공격", text = "벌레 5마리 처치", keys = ["J"], mouse = "마우스로 조준 + 왼쪽 클릭", touch = "공격 버튼 (자동 조준)", btn = "atkbtn", need = 5 },
      new() { id = "dash", title = "대시", text = "대시 중엔 무적. 2번!", keys = ["Space", "Shift"], touch = "대시 버튼", btn = "dashbtn", need = 2 },
      new() { id = "grow", title = "성장", text = "결정을 모아 카드 고르기", keys = ["1", "2", "3"], mouse = "카드 클릭", touch = "카드 터치", need = 5 },
      new() { id = "special", title = "특수기", text = "큰 한 방!", keys = ["K"], mouse = "오른쪽 클릭", touch = "특수 버튼", btn = "spbtn" },
      new() { id = "mode", feat = "mode", title = "변형", text = "모드 바꾸기", keys = ["E", "Tab"], touch = "초록 변형 버튼", btn = "modebtn" },
      new() { id = "od", feat = "od", title = "오버드라이브", text = "8초간 거대화!", keys = ["Q"], touch = "OD 버튼", btn = "odbtn" },
    ];
    public static readonly TutCard CARD = new() { title = "레벨 업!", text = "카드 1장 고르기", keys = ["1", "2", "3"], mouse = "카드 클릭", touch = "카드 터치" };
    public static readonly Obj<TutCard> TIPS = new() {
      ["salvage"] = new() { icon = "i_pick", title = "부품 줍기", text = "빛기둥으로 다가가기" },
      ["crate"] = new() { icon = "supply", title = "부품 상자", text = "3장 중 1장 고르기" },
      ["mid"] = new() { icon = "boss", title = "중간 보스", text = "쓰러뜨려야 방이 끝나요", warn = true },
      ["door"] = new() { icon = "i_door", title = "출구 고르기", text = "문 위 그림이 다음 보상" },
      ["evo"] = new() { icon = "i_star", title = "진화!", text = "최대 레벨 무기 + 맞는 부품" },
      ["od"] = new() { icon = "i_od", title = "오버드라이브", text = "8초간 거대화", keys = ["Q"], touch = "" },
      // 새 기능 해금 알림 (feat 이 열리는 순간)
      ["newOd"] = new() { tag = "NEW", icon = "i_od", title = "오버드라이브", text = "8초간 거대화", keys = ["Q"], touch = "", btn = "odbtn", t = 6 },
      ["newMode"] = new() { tag = "NEW", icon = "i_fly", title = "변형", text = "누를 때마다 모드 전환", keys = ["E"], touch = "", btn = "modebtn", t = 6 },
    };
    // 기능 → 열리는 깊이, 잠겨 있을 때 숨기는 HUD
    public static readonly Obj<FeatDef> FEATS = new() { ["od"] = new() { depth = 2, tip = "newOd" }, ["mode"] = new() { depth = 3, tip = "newMode" } };

    // game.featOn, game.tutorial 을 붙인다
    public static void installTutorial(Game game, Store store) => throw new NotImplementedException();
}
