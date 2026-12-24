// UI 프레임 비용: 전투 화면을 매 프레임 게임처럼 흔들면서 UiRoot 한 프레임에 드는 시간과 그리기 호출 수
//  tools/run.sh 1280x720 -- uibench build/uicmp
using Godot;
using static MechaScrap.Dom;

namespace MechaScrap;

public partial class UiBench(string[] a) : Godot.Node
{
    readonly string dir = a[0]; UiRoot ui; int n; readonly string[] cases = ["가만히", "막대 두 개", "글자 네 개", "표식 옮기기", "전부"]; double sum, max; long mem; int frames; ulong s0, s1, s2, s3;
    public override void _Ready()
    {
        var j = (Godot.Collections.Dictionary)Json.ParseString(FileAccess.GetFileAsString(dir + "/ref/scenes.json")); foreach (var f in DirAccess.GetFilesAt(dir + "/ref/tex")) if (f.EndsWith(".png")) ImageUrl.register(Image.LoadFromFile(dir + "/ref/tex/" + f), "tex:" + f[..^4]);
        ui = new UiRoot(FileAccess.GetFileAsString("res://assets/ui/page.html")); AddChild(ui); ui.fix(1280, 720, 1); ui.SetProcess(false); UiTest.Setup((Godot.Collections.Array)((Godot.Collections.Dictionary)j["scenes"])["hud"], 1280, 720, false);
        foreach (var e in document.moving) if (e.anims != null) foreach (var a in e.anims) if (!double.IsInfinity(a.d.iter)) a.start = -1000;
    }
    static Element E(string s) => document.querySelector(s);
    public override void _Process(double dt)
    {
        int c = n / 240, k = n % 240; n++; if (c >= cases.Length) { GetTree().Quit(); return; }
        ulong t0 = Time.GetTicksUsec(); long m0 = GC.GetAllocatedBytesForCurrentThread(); double p = k % 100;
        if (c is 1 or 4) { E("#hpfill").style.width = $"{str(p)}%"; E("#xpfill").style.width = $"{str(100 - p)}%"; }
        if (c is 2 or 4) { E("#hptext").textContent = $"{k} / 150"; E("#kills").lastChild.textContent = k.ToString(); E("#chipline").lastChild.textContent = (k / 7).ToString(); E("#combo b")?.textContent = k.ToString(); }
        if (c is 3 or 4) foreach (var d in document.querySelectorAll(".door")) { d.style.transform = $"translate({str(200 + p)}px, {str(200 + p * 0.5)}px) scale(var(--uiz))"; }
        ulong q0 = Time.GetTicksUsec(); if (document.styleWork) { document.styleWork = false; document.documentElement.Recalc(null, false, false, document.time); } ulong q1 = Time.GetTicksUsec(); document.LayoutAll(); ulong q2 = Time.GetTicksUsec(); document.Paint(ui.GetCanvasItem()); ulong q3 = Time.GetTicksUsec(); if (k >= 60) { s0 += q0 - t0; s1 += q1 - q0; s2 += q2 - q1; s3 += q3 - q2; } if (k == 239) { GD.Print($"  세터 {s0 / 180.0:0} 스타일 {s1 / 180.0:0} 배치 {s2 / 180.0:0} 그리기 {s3 / 180.0:0} us"); s0 = s1 = s2 = s3 = 0; }
        ui._Process(dt); double ms = (Time.GetTicksUsec() - t0) / 1000.0; if (k >= 60) { sum += ms; max = Math.max(max, ms); mem += GC.GetAllocatedBytesForCurrentThread() - m0; frames++; }
        if (k == 239) { GD.Print($"{cases[c]}: 평균 {sum / frames:0.000}ms, 최대 {max:0.00}ms, 할당 {mem / frames / 1024.0:0.0}KB, 그리기 호출 {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)}, 요소 {document.order.Count}"); sum = max = mem = frames = 0; }
    }
}
