// 화면 글(HTML) 비교, 이식 쪽: Ui 를 시드와 시계를 고정해 돌리고, 정한 순간마다 body 의 HTML 을 남긴다. 갈래는 tools/uidump/drive.js 와 한 줄씩 짝이다
//  tools/run.sh 1280x720 -- uidump <시나리오>  → build/uidump/cs/<이름>.json   (한 번에 하나. 여러 개와 비교: tools/uidump.sh)
using System.IO;
using static MechaScrap.Dom;
namespace MechaScrap;

public static class UiDump
{
    const double DT = 1 / 60.0;
    class Rng : Random { public uint s = 777; public int calls; public override double NextDouble() { s = unchecked(s * 1664525u + 1013904223u); calls++; return s / 4294967296.0; } }

    public static async void run(Godot.Node parent, Func<(Godot.Control world, Overlay overlay)> layers, string[] args)
    {
        var root = Godot.ProjectSettings.GlobalizePath("res://");
        Directory.CreateDirectory(root + "build/uidump/cs");
        var sc = (JSON.parse(File.ReadAllText(root + "tools/uidump/scenarios.json")) as List<object>).Select(JSON.obj).First((q) => (string)q["name"] == args[0]);
        double vt = 10000; var rng = new Rng();
        Js.clock = () => vt; Math.coarse = true; Math.Rnd = rng;
        var size = JSON.arr(sc["size"]); void resize(object w, object h) => parent.GetTree().Root.Size = new Godot.Vector2I((int)JSON.num(w), (int)JSON.num(h));
        resize(size[0], size[1]);
        Engine.forceTouch = JSON.truthy(sc["touch"]); Engine.forceDpr = 1;
        localStorage.path = $"user://uidump_{args[0]}.json";
        foreach (var f in new[] { localStorage.path, localStorage.path + ".tmp" }) if (Godot.FileAccess.FileExists(f)) Godot.DirAccess.RemoveAbsolute(f);
        localStorage.reload();
        foreach (var (k, v) in sc["storage"] is string ? JSON.obj(JSON.parse(File.ReadAllText(root + "tools/uidump/full.json"))) : JSON.obj(sc["storage"])) localStorage.setItem(k, (string)v);

        var (world, overlay) = layers();
        var html = Godot.FileAccess.GetFileAsString("res://assets/ui/page.html").Replace("</style>", "*,*::before,*::after{animation:none!important;transition:none!important}</style>");
        var uiRoot = new UiRoot(html); parent.AddChild(uiRoot);
        var ui = new Ui(world, overlay); var g = ui.game;
        if (g == null) { Godot.GD.Print("uidump ERR game 없음"); return; }
        uiRoot.attach(g.engine);
        bool SHOT = Godot.OS.GetEnvironment("SHOT") != ""; var shots = root + "build/uidump/shot/cs"; if (SHOT) Directory.CreateDirectory(shots);
        var real = g.engine.renderer.render; Action last = null;
        g.engine.renderer.render = (scene, cam, cw, ch, scale, time) => { last = () => real(scene, cam, cw, ch, scale, time); cam.update((int)Math.ceil((double)cw / scale) + 2, (int)Math.ceil((double)ch / scale) + 2, (double)ch / scale); scene.updateWorld(); };
        g.sfx.play = (_, _, _, _) => { };
        bool god = false; var outp = new List<object>();
        Element Q(string q) => document.querySelector(q) ?? throw new Exception("없음 " + q);
        void settle() => uiRoot._Process(DT); // 관찰자, 배치, 안 보이게 된 요소의 포커스 풀기, 그리기까지 진짜와 같이
        void frame() { vt += 1000 / 60.0; Js.runTimers(); Dom.Microtasks(); if (god) { g.player.hp = g.player.stats.maxHp; g.player.invuln = Math.max(g.player.invuln, 0.2); } if (ui.running) g.engine.step(DT); settle(); }
        string url(string u) { if (!u.StartsWith("tex:")) return u; foreach (var (k, v) in g.thumbs.cache) if (v == u) return "thumb:" + k; return "thumb:render"; }
        string bs(bool v) => v ? "true" : "false";
        Obj<object> dump(string name)
        {
            var h = System.Text.RegularExpressions.Regex.Replace(document.body.outerHTML, "src=\"([^\"]*)\"", (m) => $"src=\"{url(m.Groups[1].Value)}\"");
            var a = document.activeElement; var b = g.btn; var s = g.selection; var de = document.documentElement;
            return new() { ["name"] = name, ["html"] = h, ["root"] = $"{de.className} | {de.getAttribute("style")}", ["active"] = a == null ? null : a.id != "" ? a.id : a.className != "" ? a.className : a.tagName,
                ["scroll"] = "{" + new[] { "#opts", "#stparts", "#achlist" }.Select((q) => $"\"{q}\":{str(Math.round(Q(q).scrollTop))}").ToList().join(",") + "}", ["value"] = Q("#savetext").value,
                ["game"] = $"{g.state} {g.rooms.phase} rng {rng.calls} {rng.s} turn {(g.turn is { } t ? str(t) : "null")} attack {bs(b.attack)} {bs(b.attackPressed)} {bs(b.special)} {bs(b.dash)} {bs(b.overdrive)} {bs(b.mode)} sel {s["arch"]} {s["head"]} {s["frame"]} {s["legs"]} {s["weapon"]} {s["paint"]} dots {str(g.engine.pixelScale)} {g.engine.scale}",
                ["store"] = JSON.stringify(Enumerable.Range(0, localStorage.length).Select(localStorage.key).Where((k) => !k.Contains("telemetry")).OrderBy((k) => k, StringComparer.Ordinal).Select((k) => (object)new List<object> { k, localStorage.getItem(k) }).ToList()) };
        }
        void ptr(Element el, string t, string type, double x, double y, int button, int id) => el.dispatchEvent(new DomEvent(t) { pointerId = id, pointerType = type, clientX = x, clientY = y, button = button });
        void step(List<object> st)
        {
            var R = g.rooms; var p = g.player; object at(int i) => i < st.Count ? st[i] : null; string S(int i) => at(i) as string; double N(int i, double d = 0) => at(i) == null ? d : JSON.num(at(i));
            switch (S(0))
            {
                case "run": for (int i = 0; i < N(1); i++) frame(); break;
                case "dump":
                    settle(); if (!SHOT) { outp.Add(dump(S(1))); break; }
                    last?.Invoke(); g.octx?.flush(); Godot.RenderingServer.ForceDraw(false); Godot.RenderingServer.ForceDraw(false);
                    parent.GetViewport().GetTexture().GetImage().SavePng($"{shots}/{args[0]}-{S(1)}.png"); outp.Add(S(1)); break;
                case "click": Q(S(1)).click(); break;
                case "hover": Q(S(1)).dispatchEvent(new DomEvent("pointerenter") { pointerType = "mouse", bubbles = false }); break;
                case "leave": Q(S(1)).dispatchEvent(new DomEvent("pointerleave") { pointerType = "mouse", bubbles = false }); break;
                case "key": foreach (var t in new[] { "keydown", "keyup" }) (document.activeElement ?? document.body).dispatchEvent(new DomEvent(t) { key = S(1), code = "" }); break;
                case "value": Q(S(1)).value = S(2); break;
                case "ptr": ptr(Q("#view"), S(1), S(2), N(3), N(4), (int)N(5), (int)N(6, 1)); break;
                case "pad": { var r = Q(S(2)).getBoundingClientRect(); ptr(Q(S(1) == "pointerdown" ? S(2) : "#atkbtn"), S(1), "touch", r.left + r.width / 2, r.top + r.height / 2, 0, (int)N(3)); break; }
                case "hangar": g.toHangar(); break;
                case "title": g.prologue.title(); break;
                case "sel": { var q = g.selection.copy(); q[S(1)] = S(2); g.setSelection(q); break; }
                case "start": g.startRun(null); break;
                case "god": god = true; break;
                case "weapon": if (at(2) is string) g.debug.weapon(S(1), evo: true); else g.debug.weapon(S(1), (int)N(2)); break;
                case "mod": p.loadout.modules[S(1)] = (int)N(2); p.rebuild(true); p.refreshStats(); break;
                case "level": g.debug.level((int)N(1)); break;
                case "cards": g.debug.cards(S(1)); break;
                case "pick": g.pick((int)N(1)); break;
                case "chips": g.chips = (int)N(1); break;
                case "pause": g.pause((bool)at(1)); break;
                case "hp": god = false; p.hp = p.stats.maxHp * N(1); break;
                case "od": god = true; g.debug.od(); break;
                case "combo": g.combo = (int)N(1); g.comboT = 1.6; break;
                case "clear": g.debug.clear(); break;
                case "goto": R.depth = (int)N(1); g.nextRoom(S(2), "E", S(3), S(4)); break;
                case "boss": g.debug.boss(); break;
                case "flush": for (int i = 0; i < 12 && g.state == "levelup"; i++) { g.pick(0); for (int k = 0; k < 40; k++) frame(); } break;
                case "station": g.openStation(); break;
                case "close": g.closeStation(); break;
                case "force": R.force = new RoomForce { special = JSON.obj(at(1))["special"] as string }; break;
                case "bossis": R.bossKind = S(1); break;
                case "mid": g.enemies.spawnMid(S(1), p.x + 5, p.z - 4); break;
                case "guard": g.enemies.spawnGuardian(S(1)); break;
                case "spawn": g.debug.spawn(S(1), (int)N(2)); break;
                case "strip": g.weapons.list.Clear(); break;
                case "victory": g.victory(); break;
                case "over": god = false; if (g.state == "levelup") g.pick(0); g.state = "play"; g.gameOver(); break;
                case "ui":
                    switch (S(1))
                    {
                        case "banner": g.ui.banner(S(2), at(3) is true, S(4)); break; case "toast": g.ui.toast(S(2), S(3)); break; case "enemyIntro": g.ui.enemyIntro(S(2), at(3) is true); break;
                        case "cutin": g.ui.cutin(S(2), S(3), S(4), S(5)); break; case "station": g.ui.station(at(2) is true); break;
                    }
                    break;
                case "resize": resize(st[1], st[2]); uiRoot.fix((int)N(1), (int)N(2), 1); break;
                default: throw new Exception("모르는 단계 " + S(0));
            }
            settle();
        }
        // 화면을 찍을 때는 게임 화면 판(ColorRect)이 한 번 그려지도록 진짜 프레임을 넘긴다
        async System.Threading.Tasks.Task real2() { if (SHOT) { g.engine.resize(); for (int i = 0; i < 3; i++) await parent.ToSignal(parent.GetTree(), Godot.SceneTree.SignalName.ProcessFrame); } }
        await real2();
        foreach (var q in JSON.arr(sc["steps"])) { if (((List<object>)q)[0] is "dump") await real2(); var st = (List<object>)q; try { step(st); } catch (Exception e) { Godot.GD.Print($"uidump ERR {JSON.stringify(st)}: {e}"); } }
        if (!SHOT) File.WriteAllText(root + $"build/uidump/cs/{args[0]}.json", JSON.stringify(outp));
        Godot.GD.Print($"cs {args[0]} {outp.Count}"); parent.GetTree().Quit();
    }
}
