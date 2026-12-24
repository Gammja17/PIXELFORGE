// 폰에서 앱처럼 굴러가게 하는 것들
//  설정(저장 'mf-auto', 'mf-vib'): 자동 공격, 진동
//  화면을 벗어나면 소리도 끄기, 싸우는 동안 화면 꺼짐 막기, 뒤로 가기 = 창 닫기/일시정지
//  game/mobile.js 이식
namespace MechaScrap;

public static class Mobile
{
    // 뒤로 가기로 닫는 창: 위에 뜬 것부터 [화면, 누를 버튼]
    public static readonly string[][] BACK = [["setbox", "setclose"], ["savebox", "saveclose"], ["credits", "credclose"], ["achv", "achclose"], ["paused", "resume"], ["station", "stleave"], ["result", "tohangar"]];
    // game.autoAtk, setAuto, canBuzz, vib, setVib, buzz, back 을 붙인다. native() 자리는 OS.HasFeature("mobile")
    public static void installMobile(Game game) => throw new NotImplementedException();
}
