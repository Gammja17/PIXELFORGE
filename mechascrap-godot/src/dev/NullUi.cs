// 아무것도 하지 않는 화면 쪽 (IUi). 창 없이 돌리는 비교(Sim.cs)와, UI 없이 게임만 띄워 볼 때 쓴다
namespace MechaScrap;

public class NullUi : IUi
{
    // 게임 쪽 코드(Tutorial, Prologue, Telemetry …)가 찾는 화면 요소들. page.html 의 body 만 읽고 꾸미기(style)는 버린다
    public static void makeDocument(double w, double h)
    {
        var html = Godot.FileAccess.GetFileAsString("res://assets/ui/page.html");
        int i; while ((i = html.IndexOf("<style")) >= 0) html = html.Remove(i, html.IndexOf("</style>", i) + 8 - i);
        while ((i = html.IndexOf("<script")) >= 0) html = html.Remove(i, html.IndexOf("</script>", i) + 9 - i);
        var d = Dom.document = new Document { vw = w, vh = h };
        if (d.body.parentElement == null) d.documentElement.append(d.body);
        d.body.innerHTML = html;
    }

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
