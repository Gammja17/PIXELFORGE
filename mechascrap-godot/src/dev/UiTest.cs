// UI 비교: tools/uicmp/ref.mjs 가 진짜 브라우저로 만든 기준 (자리와 그림) 과 같은 장면을 우리 엔진으로 만들어 남긴다
//  tools/run.sh 1280x720 -- uitest build/uicmp [화면...] [장면...]
using Godot;
using static MechaScrap.Dom;

namespace MechaScrap;

public partial class UiTest : Godot.Node
{
    readonly string dir; readonly int at; readonly string[] only; Godot.Collections.Dictionary scenes; Godot.Collections.Array views; int vi = -1; List<string> names; int si; SubViewport vp; UiRoot ui; int wait; string cur;
    public UiTest(string[] a) { dir = a[0]; only = a[1..]; if (int.TryParse(OS.GetEnvironment("AT"), out at)) { } }
    static string Read(string p) => FileAccess.GetFileAsString(p);
    public override void _Ready()
    {
        var j = (Godot.Collections.Dictionary)Json.ParseString(Read(dir + "/ref/scenes.json")); scenes = (Godot.Collections.Dictionary)j["scenes"]; views = (Godot.Collections.Array)j["views"];
        foreach (var f in DirAccess.GetFilesAt(dir + "/ref/tex")) if (f.EndsWith(".png")) ImageUrl.register(Image.LoadFromFile(dir + "/ref/tex/" + f), "tex:" + f[..^4]);
        names = [.. scenes.Keys.Select((q) => (string)q)]; if (only.Any(names.Contains)) names = names.FindAll((q) => only.Contains(q)); DirAccess.MakeDirRecursiveAbsolute(dir + "/out"); si = names.Count;
    }
    bool Wanted(string v) => !views.Any((q) => only.Contains((string)((Godot.Collections.Array)q)[0])) || only.Contains(v);
    public override void _Process(double dt)
    {
        if (wait > 0) { if (--wait == 0) { vp.GetTexture().GetImage().SavePng($"{dir}/out/{cur}.png"); vp.QueueFree(); } return; }
        if (si >= names.Count) { do vi++; while (vi < views.Count && !Wanted((string)((Godot.Collections.Array)views[vi])[0])); si = 0; if (vi >= views.Count) { GD.Print("끝"); GetTree().Quit(); return; } }
        var v = (Godot.Collections.Array)views[vi]; var sn = names[si++]; cur = $"{v[0]}.{sn}{(at > 0 ? "@" + at : "")}"; double w = (double)v[1], h = (double)v[2], dpr = (double)v[3]; bool coarse = (double)v[4] != 0;
        vp = new SubViewport { Size = new Vector2I((int)System.Math.Round(w * dpr), (int)System.Math.Round(h * dpr)), RenderTargetUpdateMode = SubViewport.UpdateMode.Always, CanvasItemDefaultTextureFilter = Viewport.DefaultCanvasItemTextureFilter.Nearest }; AddChild(vp);
        vp.AddChild(new ColorRect { Color = new Color("#35506a"), Size = vp.Size });
        Engine.forceTouch = coarse; ulong t0 = Time.GetTicksUsec(); ui = new UiRoot(Read("res://assets/ui/page.html")); ui.fix(vp.Size.X, vp.Size.Y, dpr); ui.clock = 1000; vp.AddChild(ui); ulong t1 = Time.GetTicksUsec();
        if (OS.GetEnvironment("RESIZE") != "") { ui.fix(1000, 500, 1); Setup((Godot.Collections.Array)scenes[sn], w, h, coarse); Sizes(1000, 500, coarse); document.Flush(); document.Paint(ui.GetCanvasItem()); ui.fix(vp.Size.X, vp.Size.Y, dpr); Sizes(w, h, coarse); } /* RESIZE=1: 다른 크기로 만들었다가 바꾼다 */ else Setup((Godot.Collections.Array)scenes[sn], w, h, coarse); ulong t2 = Time.GetTicksUsec(); document.Flush(); ulong t3 = Time.GetTicksUsec();
        document.time = 0; foreach (var e in document.moving) if (e.anims != null) foreach (var a in e.anims) a.start = at > 0 ? 1000 - at / 1000.0 : double.IsInfinity(a.d.iter) ? 1000 - a.d.delay : -1000; document.Tick(1000); document.Flush();
        foreach (var q in (Godot.Collections.Array)scenes[sn]) { var o = (Godot.Collections.Array)q; if ((string)o[0] == "scroll") E((string)o[1]).scrollTop = (double)o[2]; }
        var b = new System.Text.StringBuilder(); Walk(document.body, 0, b); using (var f = FileAccess.Open($"{dir}/out/{cur}.txt", FileAccess.ModeFlags.Write)) f.StoreString(b.ToString());
        b.Clear(); foreach (var e in document.body.querySelectorAll("*")) if (e.closest("svg") == null && e.tagName.ToUpperInvariant() is not ("STYLE" or "SCRIPT" or "META" or "TITLE" or "LINK") && e.getClientRects().Count > 0) { string N(Element z) => z == null ? "null" : z.tagName.ToLowerInvariant() + (z.id != "" ? "#" + z.id : ""); b.Append($"{N(e)}.{e.className} | {N(e.offsetParent)} | {str(e.offsetLeft)} | {str(e.offsetTop)} | {str(e.offsetWidth)} | {str(e.offsetHeight)} | {str(e.clientWidth)} | {str(e.clientHeight)} | {str(e.scrollHeight)}\n"); }
        using (var f = FileAccess.Open($"{dir}/out/{cur}.off", FileAccess.ModeFlags.Write)) f.StoreString(b.ToString());
        Element.laidCount = 0; ulong t4 = Time.GetTicksUsec(); document.documentElement.MarkLayout(); document.Flush(); if (si == 1 || only.Length > 0) GD.Print($"{cur}: 읽기 {(t1 - t0) / 1000.0:0.0}ms, 꾸미기 {(t2 - t1) / 1000.0:0.0}, 계산 {(t3 - t2) / 1000.0:0.0}, 다시 {(Time.GetTicksUsec() - t4) / 1000.0:0.00} ({Element.laidCount})");
        wait = 4;
    }
    static Element E(string q) => q == "body" ? document.body : q[0] is '#' or '.' ? document.querySelector(q) : document.getElementById(q);
    static double Sizes(double w, double h, bool coarse)
    {
        double s = Math.min(w / 800, h / 450), uiz = System.Math.Floor(Math.min(1.8, s <= 1 ? 1 : 1 + (s - 1) * 0.55) * 10 + 0.5) / 10, lw = w / uiz, lh = h / uiz; var r = document.documentElement; var cl = r.classList;
        r.style.setProperty("--uiz", uiz); r.style.setProperty("--hz", Math.max(1, System.Math.Floor(uiz * 0.8 * 10 + 0.5) / 10));
        cl.toggle("ui-short", lh <= 520); cl.toggle("ui-vshort", lh <= 410); cl.toggle("ui-narrow", lw <= 760); cl.toggle("ui-tiny", lw <= 520); cl.toggle("ui-portrait", h > w); cl.toggle("ui-touch", coarse); return uiz;
    }
    internal static void Setup(Godot.Collections.Array ops, double w, double h, bool coarse)
    {
        double uiz = Sizes(w, h, coarse);
        foreach (var q in ops)
        {
            var o = (Godot.Collections.Array)q; string op = (string)o[0], id = (string)o[1], a = o.Count > 2 ? o[2].AsString() : "", b = o.Count > 3 ? o[3].AsString() : ""; string X(string z) => z.Replace("UIZ", str(uiz));
            if (op == "body") { document.body.insertAdjacentHTML("beforeend", X(id)); continue; }
            var e = E(id);
            switch (op)
            {
                case "show": e.hidden = false; break; case "hide": e.hidden = true; break; case "touch": e.hidden = !coarse; break; case "mouse": e.hidden = coarse; break;
                case "cls": e.classList.toggle(a[1..], a[0] == '+'); break; case "html": e.innerHTML = X(a); break; case "text": e.textContent = a; break; case "last": e.lastChild.textContent = a; break; case "attr": e.setAttribute(a, X(b)); break; case "style": e.style.setProperty(a, b); break;
                case "prepend": e.insertAdjacentHTML("afterbegin", X(a)); break; case "before": e.insertAdjacentHTML("beforebegin", X(a)); break;
            }
        }
    }
    static string F(double v) => (System.Math.Round(v * 100) / 100 + 0.0).ToString("0.##"); static string F(DomRect r) => $"{F(r.left)} {F(r.top)} {F(r.width)} {F(r.height)}";
    static void Walk(Element e, int d, System.Text.StringBuilder b)
    {
        b.Append($"{d} {e.tag}{(e.id != "" ? "#" + e.id : "")}{(e.cls.Length > 0 ? "." + string.Join('.', e.cls) : "")} | "); bool vis = e.Rendered && e.cs.display != Disp.Contents; b.Append(vis ? F(e.getBoundingClientRect()) : "-").Append('\n'); if (!e.Rendered || e.tag == "svg") return;
        foreach (var c in e.kids) if (c.nodeType == 1) Walk(c, d + 1, b); else if (c.data.Trim() != "") { var t = System.Text.RegularExpressions.Regex.Replace(string.Concat(c.data.Trim().Take(24)), "\\s+", " "); b.Append($"{d + 1} \"{t}\" | {F(c.TextRect())}\n"); }
    }
}
