// Fx, Pickups, Meta 를 원본과 같은 씨앗, 같은 순서로 돌려 본다. tools/golden/fxmeta.golden.mjs 와 짝
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
namespace MechaScrap;

// 화면 대신 부른 것을 적는다
public class UiLog : DispatchProxy { public Action<string, object[]> log; protected override object Invoke(MethodInfo m, object[] a) { log?.Invoke(m.Name, a); return null; } }

public static class GoldenFxMeta
{
    static string num(double v) => Golden.num(v);
    static string sum<T>(List<T> L, Func<T, double> f) { double s = 0; for (int i = 0; i < L.Count; i++) s += f(L[i]) * (1 + (i % 13) / 13.0); return num(s); }
    static string inst(InstancedMesh m)
    {
        double a = 0, b = 0;
        for (int i = 0; i < m.count; i++) { int o = i * 16; for (int c = 0; c < 4; c++) for (int r = 0; r < 3; r++) a += m.buf[o + r * 4 + c] * (c * 4 + r + 1); for (int k = 0; k < 4; k++) b += m.buf[o + 12 + k] * (k + 1); }
        return $"{m.count} {num(a)} {num(b)}";
    }
    static string fxState(Fx fx)
    {
        string ps(string n, ParticleSystem p) { var L = p.list; return $"{n} {L.Count} {sum(L, (q) => q.p.x + 2 * q.p.y + 3 * q.p.z)} {sum(L, (q) => q.size + q.sizeEnd + q.life + q.emissive + q.gravity)} {sum(L, (q) => q.ramp != null ? q.ramp.Sum((c) => c.x + 2 * c.y + 3 * c.z) : q.color.x + q.colorEnd.z)}"; }
        return string.Join(' ', ps("sparks", fx.sparks), ps("smoke", fx.smoke), ps("trail", fx.trail), ps("px", fx.px), ps("pxr", fx.pxr),
            $"lights {fx.lights.Count} {sum(fx.lights, (l) => l.position.x + l.radius + l.intensity * 3 + l.age)}", $"trauma {num(fx.trauma)}", $"num {fx.numbers.Count} {sum(fx.numbers, (q) => q.p.x + q.p.y + q.p.z + q.sum + q.life + (q.big ? 5 : 0))} {(fx.numbers.Count > 0 ? string.Join(',', fx.numbers.Select((q) => q.text)) : "-")}",
            $"debris {inst(fx.debrisMesh)}", $"scorch {inst(fx.scorch)}", "flash " + string.Join(' ', fx.flashMesh.values.Select(inst)), $"shock {inst(fx.shockMesh)}");
    }
    static void runFx(Obj<string> o)
    {
        Golden.seed(7); var s = new Scene(); var fx = new Fx(s); var cam = new PixelCamera { yaw = Math.PI / 4, pitch = 0.78, distance = 60, viewHeight = 9 }; cam.update(480, 270, 270); fx.camera = cam; int late = 0; object[] keys = [new(), new(), new()];
        V3[] C = [[1, 0.6, 0.2], [0.4, 0.8, 1], [1, 1, 1], [0.9, 0.2, 0.7]]; string[] kinds = ["cross", "fan", "blast", "ring", "star", "vent"], shapes = ["star4", "star8", "burst", "hex", "streak"];
        for (int f = 0; f < 420; f++)
        {
            var c = C[f % 4]; double x = Math.sin(f * 0.7) * 6, z = Math.cos(f * 0.31) * 6; V3 P = [x, 1 + (f % 3) * 0.3, z];
            if (f == 100) fx.shakeScale = 1; if (f == 200) { fx.floor = [0.5, 0.3, 0.2]; fx.extraLights = [new Light()]; } if (f == 300) fx.clearMarks(); if (f == 330) fx.timeScale = 0.3;
            if (f < 380) switch (f % 21)
            {
                case 0: fx.flash(P, x, kinds[(f / 21) % 6], c, 1 + (f % 5) * 0.2, 0.1); break; case 1: fx.shock(x, z, 2 + (f % 4), c); break; case 2: fx.ring(x, 0.1, z, 1 + (f % 6), c, 0.1 + (f % 4) * 0.1); break;
                case 3: fx.shrapnel(P, 5, [c, [0, 0, 0]], speed: [3, 4], dir: (1, -0.5), spread: 1); break; case 4: fx.fireball(P, 0.5 + (f % 4) * 0.4); break; case 5: fx.starPx(P, f % 2 != 0 ? 8 : 4, c, 1.5, 0.2, 0.3); break;
                case 6: fx.impact(P, c, 1 + (f % 3)); break; case 7: fx.slashArc(x, 1, z, 2.5, 0.4, -1.9, c, 0.16, -1, 3); break; case 8: fx.rise(x, z, 1.2, c, 12); break; case 9: fx.gather(P, 2, c); break;
                case 10: fx.explosion(x, 0.5, z, 0.5 + (f % 5) * 0.6, color: c, debris: [0.2, 0.3, 0.4]); break; case 11: fx.explosion(3, 0.5, 3, 1); fx.explosion(3, 0.5, 3.4, 1); fx.explosion(3.2, 0.5, 3, 1); fx.explosion(3, 0.5, 3, 1); break;
                case 12: fx.pop(x, 0.4, z); fx.pop(x, 0.4, z, c); break; case 13: fx.muzzle(P, [0.6, 0, 0.8]); fx.muzzle(P, [0, 0, 1], c, 2.5); break; case 14: fx.flare(P, shapes[(f / 21) % 5], c, 2.6, 0.3); fx.flare(P, "star8", c, 1, 0.1, rot: 0.5); break;
                case 15: fx.streaks(P, 4, c, dir: (0.3, 0.9), spread: 0.6, speed: [8, 9]); fx.streaks(P, 3, c); break; case 16: fx.hitSpark(P); fx.hitSpark(P, c, 9, (1, 0)); break; case 17: fx.dust(x, z, 3); break; case 18: fx.chunk(x, 1, z, c); fx.addTrauma(0.3); break;
                case 19: fx.after(0.2, () => { late++; fx.ring(0, 0, 0, 1, c); }); break; case 20: fx.scorchMark(x, z, 2); fx.scorchMark(x + 0.1, z, 2); break;
            }
            if (f < 380) { fx.number(P, 3 + (f % 40), color: c, big: f % 3 == 0, key: f % 5 != 0 ? keys[f % 3] : null, pin: f % 31 == 0); fx.number(P, 0.3); }
            fx.update(1 / 60.0 * fx.timeScale, 1 / 60.0); foreach (var q in s.particles) q.update(1 / 60.0);
            if (f % 6 == 0) o[$"fx.{f}"] = $"{late} {s.lights.Count} {fxState(fx)}";
        }
    }
    static T blank<T>() => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
    static void runPickups(Obj<string> o)
    {
        Golden.seed(11); var s = new Scene(); var log = new List<string>(); void w(params object[] a) => log.Add(string.Join(':', a.Select((v) => v is string or null ? $"{v}".Replace(' ', '_') : num(Convert.ToDouble(v)))));
        var g = blank<Game>(); g.scene = s; g.state = "play"; g.xp = 5; g.xpNeed = 56; var p = g.player = blank<Player>(); p.r = 0.65; p.stats = new Stats { magnet = 2.4, maxHp = 100 }; p.loadout = new Loadout { paint = "rx", modules = new() { ["armor"] = 1 } }; p.heal = (v) => w("heal", v);
        g.weapons = blank<WeaponSystem>(); g.weapons.list = [new WeaponInst { id = "saw", level = 4, slot = "back" }, new WeaponInst { id = "mine", level = 5, slot = "hpR" }]; g.salvageInstall = (k, id, q) => w("install", k, id, q.x, q.y, q.z); g.addXp = (v) => w("xp", v);
        var ui = DispatchProxy.Create<IUi, UiLog>(); ((UiLog)(object)ui).log = (n, a) => { if (n == "toast") w("toast", a[0], a[1]); else if (n == "banner") w("banner", a[0], a[2]); }; g.ui = ui;
        g.sfx = blank<Sound>(); g.sfx.play = (n, vol, pitch, _) => w("sfx", n, vol, pitch);
        
        var fx = g.fx = new Fx(s); var P = new Pickups(g); string[] kinds = ["kit", "magnet", "core", "crate"];
        int nodes() => s.children.Count;
        for (int f = 0; f < 900; f++)
        {
            p.x = Math.sin(f * 0.01) * 7; p.z = Math.cos(f * 0.013) * 7;
            if (f < 200) for (int i = 0; i < 3; i++) P.gem(Math.sin(f * 1.7 + i) * 9, Math.cos(f * 0.9 + i * 2) * 9, 1 + ((f + i) % 11) * 3);
            if (f % 40 == 0) P.drop(kinds[(f / 40) % 4], Math.sin(f) * 5, Math.cos(f) * 5);
            if (f % 90 == 30) foreach (var (k, id) in new[] { ("weapon", "saw"), ("module", "armor"), ("weapon", "mine"), ("module", "booster"), ("weapon", "mg"), ("weapon", "saw") }) w("salv", P.salvage(k, id, Math.sin(f * 3 + id.Length) * 6, Math.cos(f * 2) * 6, "elite", f % 180 == 30) ? "true" : "false");
            if (f == 700) g.pendingCrates = 0; if (f == 500) g.state = "install"; if (f == 560) g.state = "play";
            P.update(1 / 60.0); fx.update(1 / 60.0, 1 / 60.0); foreach (var q in s.particles) q.update(1 / 60.0);
            if (f % 10 == 0) { o[$"pick.{f}"] = $"{nodes()} {g.chips} {num(g.slowT)} {g.pendingCrates} gems {P.gems.Count} {sum(P.gems, (q) => q.x + q.y + q.z + q.value + q.t)} items {P.items.Count} {sum(P.items, (q) => q.x + q.y + q.z + q.t)} parts {P.parts.Count} {sum(P.parts, (q) => q.x + q.y + q.z + q.t + q.spin)} {(P.parts.Count > 0 ? string.Join(',', P.parts.Select((q) => (q.label + q.badge).Replace(' ', '_'))) : "-")} {inst(P.gemMesh)} {inst(P.frameMesh)} {string.Join(' ', P.itemMesh.values.Select(inst))} {(log.Count > 0 ? string.Join(' ', log) : "-")} {sum(fx.sparks.list, (q) => q.p.x + q.p.y)} {fx.trail.list.Count}"; log.Clear(); }
        }
        P.clear(); o["pick.clear"] = $"{nodes()} {P.gems.Count} {P.items.Count} {P.parts.Count}";
    }
    // 칸 순서를 맞춘 JSON
    static object sorted(object v) { if (v is Obj<object> b) { var r = new Obj<object>(); foreach (var k in b.keys.OrderBy((q) => q, StringComparer.Ordinal)) r[k] = sorted(b[k]); return r; } return v is List<object> a ? a.Select(sorted).ToList() : v; }
    static string T(object v) => Regex.Replace(JSON.stringify(sorted(v)), "\"[^\"]*\"|\\d{13}", (m) => char.IsDigit(m.Value[0]) ? "T" : m.Value).Replace(' ', '_');
    static Obj<object> js(FinishResult f) => new() { ["gain"] = f.gain, ["bonus"] = f.bonus, ["newBest"] = f.newBest, ["achieved"] = f.achieved.Select((a) => (object)new Obj<object> { ["name"] = a.name, ["reward"] = a.reward }).ToList() };
    static Obj<object> js(SaveSummary s) => new() { ["scrap"] = s.scrap, ["unlocks"] = s.unlocks, ["research"] = s.research, ["ach"] = s.ach, ["achTotal"] = s.achTotal, ["runs"] = s.runs, ["wins"] = s.wins };
    static void runMeta(Obj<string> o)
    {
        string[] RAW = ["{}", "[]", "3", "\"x\"", "{\"scrap\":120.7,\"unlocked\":{\"legs:quad\":true,\"head:mono\":false},\"research\":{\"hp\":2,\"dmg\":\"3\",\"xp\":-4,\"od\":1.9}}", "{\"v\":0,\"scrap\":\"77\",\"bestThreat\":\"3\",\"pilot\":5,\"threat\":[1],\"ach\":null,\"life\":{\"runs\":\"4\",\"wins\":-2,\"scrap\":null,\"pilotWins\":[1],\"foo\":{\"a\":[1,2,{\"b\":null}]}},\"extra\":\"그대로 둔다\"}",
            "{\"v\":7,\"scrap\":-5,\"bestThreat\":4,\"pilot\":\"ace\",\"unlocked\":{\"pilot:ace\":true},\"life\":{\"runs\":3,\"wins\":1,\"scrap\":900,\"stationUps\":2,\"pilotWins\":{\"rookie\":1}},\"ach\":{\"firstwin\":5}}", "{\"v\":1.5,\"scrap\":1e21,\"threat\":{\"armor\":9,\"nope\":2}}", "{\"scrap\":0,\"pilot\":\"ace\"}", "{\"scrap\":0,\"pilot\":\"nobody\",\"life\":{\"wins\":2}}"];
        object stored() => JSON.parse(localStorage.getItem("mf-meta"));
        for (int i = 0; i < RAW.Length; i++) { o[$"migrate.{i}"] = T(MetaMod.migrateMeta(JSON.parse(RAW[i])).toJson()); localStorage.clear(); localStorage.setItem("mf-meta", RAW[i]); localStorage.reload(); var q = new Meta(); o[$"load.{i}"] = $"{T(q.data.toJson())} {num(q.threat)} {q.achCount} {q.pilot} {T(stored())}"; }
        localStorage.clear(); localStorage.setItem("mf-meta", "{broken"); var m = new Meta(); o["load.broken"] = T(m.data.toJson());
        localStorage.clear(); m = new Meta(); m.cycleThreat("armor"); o["meta.locked"] = T(m.data.toJson());
        for (int i = 0; i < 40; i++)
        {
            var r = new RunSummary { win = i % 4 == 3, kills = i * 97, depth = i % 9, rooms = i % 9, level = i, combo = i * 17, mids = i % 8, evolved = i % 3 == 0, transcend = i % 7 == 6, sel = new Selection { legs = i % 2 != 0 ? "jet" : "walker", weapon = i % 2 != 0 ? "mg" : "saber", arch = new[] { "striker", "siege", "carrier", "bulwark" }[i % 4] }, boss = new[] { "titan", "bastion", "ren" }[i % 3], threat = (i * 5) % 17, noKits = i % 5 == 0, pilot = m.pilot, scrapMul = 1 + (i % 3) * 0.25 };
            var f = m.finishRun(r); var kinds = MetaMod.PRICES.keys; var k = kinds[i % kinds.Count]; var ids = MetaMod.PRICES[k].keys; var id = ids[(i * 3) % ids.Count];
            bool[] a = [m.unlock(k, id), m.unlock(k, id), m.research(MetaMod.RESEARCH.keys[i % 6]), m.setPilot(new[] { "ace", "scav", "engineer", "rookie", "berserker" }[i % 5]), m.unlock("pilot", "ace")]; m.cycleThreat(new[] { "armor", "swarm" }[i % 2]); m.count("stationUps", 2); m.count("novel");
            o[$"run.{i}"] = $"{T(js(f))} {string.Join(',', a.Select((b) => b ? "true" : "false"))} {num(m.threat)} {m.achCount} {T(JSON.from(m.ups()))} {T(m.data.toJson())}";
        }
        localStorage.clear(); m = new Meta(); m.migrateWin(); m.migrateWin(); o["migrateWin"] = T(m.data.toJson());
        localStorage.setItem("other", "x"); localStorage.setItem("mf-mute", "1"); localStorage.setItem("mechaforge.best2", "{\"depth\":4,\"win\":false}"); localStorage.setItem("mechaforge.boss", "titan");
        var e = MetaMod.exportSave(); var txt = JSON.stringify(e); e["saved"] = ""; var ks = (Obj<object>)e["keys"]; var mm = T(JSON.parse((string)ks["mf-meta"])); ks["mf-meta"] = ""; o["export"] = T(e) + " " + mm;
        string[] bad = ["", "x", "3", "{}", "{\"game\":\"mechaforge\"}", "{\"game\":\"mechaforge\",\"format\":1.5}", "{\"game\":\"mechaforge\",\"format\":2}", "{\"game\":\"mechaforge\",\"format\":1}", "{\"game\":\"mechaforge\",\"format\":1,\"keys\":[]}", "{\"game\":\"mechaforge\",\"format\":1,\"keys\":{\"mf-mute\":1}}", "{\"game\":\"mechaforge\",\"format\":1,\"keys\":{\"zz\":1}}", "{\"game\":\"mechaforge\",\"format\":1,\"keys\":{\"mf-meta\":\"{\"}}", "{\"game\":\"mechaforge\",\"format\":1,\"keys\":{\"mf-meta\":\"[]\"}}", "{\"game\":\"mechaforge\",\"format\":1,\"keys\":{\"mf-meta\":\"{\\\"v\\\":9}\"}}",
            "  {\"game\":\"mechaforge\",\"format\":1,\"saved\":4,\"keys\":{\"zz\":1,\"mf-meta\":\"{\\\"scrap\\\":50,\\\"research\\\":{\\\"hp\\\":2}}\",\"mechaforge.tips\":\"{\\\"a\\\":1}\"}} \n", txt];
        for (int i = 0; i < bad.Length; i++) { string r; try { var s = MetaMod.parseSave(bad[i]); if (i == bad.Length - 1) s.saved = ""; r = $"{T(s.saved)} {T(js(s.summary))} {string.Join(',', s.keys.keys)} {T(JSON.parse(s.keys["mf-meta"]))}"; } catch (Exception err) { r = "ERR " + err.Message.Replace(' ', '_'); } o[$"parse.{i}"] = r; }
        MetaMod.applySave(MetaMod.parseSave(bad[^2])); var L = new List<string>(); for (int i = 0; i < localStorage.length; i++) L.Add(localStorage.key(i)); L.Sort(StringComparer.Ordinal); o["apply"] = string.Join(' ', L);
    }
    [GoldenDump] static Obj<string> fxmeta()
    {
        var o = new Obj<string>(); runFx(o); runPickups(o);
        for (int i = 0; i < 200; i++) { string[] all = ["armR", "armL", "shR", "shL", "back", "hpR", "hpL"]; o[$"slot.{i}"] = Upgrades.freeSlot(all.Where((_, j) => ((i >> j) & 1) != 0).Select((slot) => new WeaponInst { slot = slot }), new[] { "arm", "shoulder", "hip", "back", "x" }[i % 5]) ?? "null"; }
        var path = localStorage.path; localStorage.path = "user://golden-storage.json"; localStorage.reload();      // 진짜 저장은 건드리지 않는다
        try { runMeta(o); } finally { Godot.DirAccess.RemoveAbsolute(localStorage.path); localStorage.path = path; localStorage.reload(); }
        return o;
    }
}
