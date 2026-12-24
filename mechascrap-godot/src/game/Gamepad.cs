// 게임패드 (표준 배치). 브라우저의 Gamepad API 만 쓴다
//  전투: 왼쪽 스틱/십자 = 이동, 오른쪽 스틱 = 조준 + 사격, A = 대시, X/RT = 공격, B/RB = 특수기, Y = 변형, LB/LT = 오버드라이브, Start = 일시정지
//  메뉴: 십자/왼쪽 스틱 = 옮기기, A = 고르기, B = 닫기, Start = 출격/계속하기
//  마지막으로 만진 입력이 패드면 <html> 에 ui-pad 를 달고, 화면의 키 글자를 패드 글자로 바꾼다
//  game/gamepad.js 이식
namespace MechaScrap;

public class PadState
{
    public bool on, fire; public double? aim; public List<bool> prev = []; public string nav = "", screen; public double navT; public Element el; public double[] at;
    public Action<double> poll;                                   // ui 가 매 프레임 부른다
}
public static class Gamepad
{
    public const double DEAD = 0.22;
    static readonly Obj<string> HUD_KEYS = new() { ["dashline"] = "A", ["spline"] = "B", ["modeline"] = "Y", ["odline"] = "LB" };
    // 튜토리얼에서 쓰는 키 → 패드 글자
    public static readonly Obj<string> PAD_KEY = new() { ["1"] = "A", ["W"] = "L", ["J"] = "X", ["K"] = "B", ["SPACE"] = "A", ["Space"] = "A", ["E"] = "Y", ["Q"] = "LB" };
    // 위에 뜬 창부터
    static readonly string[] SCREENS = ["setbox", "savebox", "credits", "achv", "paused", "station", "levelup", "result", "story", "title", "hangar"];
    // 창마다 처음 고를 버튼, 닫기 버튼
    static readonly Obj<string> FIRST = new() { ["setbox"] = "setclose", ["title"] = "tstart", ["story"] = "storygo", ["hangar"] = "launch", ["paused"] = "resume", ["station"] = "stleave", ["result"] = "retry", ["achv"] = "achclose", ["credits"] = "credclose", ["savebox"] = "saveclose" };
    static readonly Obj<string> BACK = new() { ["setbox"] = "setclose", ["paused"] = "resume", ["achv"] = "achclose", ["credits"] = "credclose", ["savebox"] = "saveclose", ["station"] = "stleave" };
    // game.pad 를 붙인다 (ui 가 Game 을 만든 뒤에 부른다). 'mf-pad' 이벤트는 document 로 보낸다
    public static void installGamepad(Game game) => throw new NotImplementedException();
}
