// 아무것도 하지 않는 화면 쪽 (IUi). 창 없이 돌리는 비교(Sim.cs)와, UI 없이 게임만 띄워 볼 때 쓴다
namespace MechaScrap;

public class NullUi : IUi
{
    public void banner(string text, bool warn = false, string ic = null) { }
    public void toast(string text, string ic = null) { }
    public void enemyIntro(string type, bool boss = false) { }
    public void hurtFlash() { }
    public void fade(bool on) { }
    public void bossBar(double k, string name = null) { }
    public void roomInfo(Rooms rooms) { }
    public void onStart() { }
    public void onTitle() { }
    public void onHangar() { }
    public void levelUp(List<Choice> choices, string title) { }
    public void closeLevelUp() { }
    public void pause(bool v) { }
    public void result(ResultData data) { }
    public void launch() { }
    public void comboMilestone(double m) { }
    public void comboEnd(double n) { }
    public void station(bool open) { }
    public void cutin(string eng, string ko, string img, string kind) { }
    public void frame(Game g) { }
}
