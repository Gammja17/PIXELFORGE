// Ctx2D 를 진짜 canvas 와 비교 (tools/uicmp/ctx.mjs 가 같은 것을 브라우저로 그린다)
//  tools/run.sh 600x400 -- uictx 출력.png
using Godot;

namespace MechaScrap;

public partial class UiCtxTest(string[] a) : Node2D
{
    readonly string path = a[0]; int n;
    public override void _Ready()
    {
        AddChild(new ColorRect { Color = new Color("#35506a"), Size = new Vector2(600, 400) }); var h = new Node2D(); AddChild(h); var c = new Ctx2D(h.GetCanvasItem());
        c.clearRect(0, 0, 600, 400); double y = 10; foreach (int px in (int[])[12, 24, 15, 36]) { double x = 10; foreach (var b in (string[])["top", "middle", "bottom", "alphabetic"]) { c.font = $"{px}px Galmuri, sans-serif"; c.textBaseline = b; c.fillStyle = "#c33"; c.fillRect(x, y + 20, 120, 1); c.fillStyle = "#fff"; c.fillText("가AV 17.", x, y + 20); x += 145; } y += 50; }
        c.textAlign = "center"; c.textBaseline = "bottom"; c.font = "24px Galmuri, sans-serif"; c.fillStyle = "#ffd86a"; c.fillText("고철 71", 100, 260); c.textAlign = "right"; c.fillText("고철 71", 250, 260);
        c.fillStyle = "rgba(255, 0, 0, .5)"; c.beginPath(); c.arc(320, 250, 30, 0, 7); c.fill(); c.strokeStyle = "#fff"; c.lineWidth = 3; c.setLineDash(8, 6); c.beginPath(); c.moveTo(380, 230); c.lineTo(560, 270); c.stroke(); c.setLineDash(); c.beginPath(); c.arc(420, 330, 30, 0, 4); c.stroke();
        c.globalAlpha = 0.5; c.fillRect(20, 300, 60, 40); c.globalAlpha = 1; c.strokeRect(100, 300, 60, 40); c.save(); c.translate(250, 330); c.rotate(0.4); c.scale(1.5, 1); c.fillRect(-20, -10, 40, 20); c.restore(); c.fillRect(300, 320, 10, 10);
        c.flush();
    }
    public override void _Process(double dt) { if (++n == 4) { GetViewport().GetTexture().GetImage().SavePng(path); GetTree().Quit(); } }
}
