// 업적, 크레딧, 저장 관리, 소리/설정, 단추와 키, 손가락 단추, 마우스 조준, 도트 크기. game/ui.js 이식 (Ui.cs 참고)
using Godot;
using static MechaScrap.Dom;
using static MechaScrap.Icons;
using static MechaScrap.MetaMod;
using static MechaScrap.Progress;

namespace MechaScrap;

public partial class Ui
{
    // ---- 업적 목록 ----
    void renderAch()
    {
        var M = game.meta;
        S("achcount").textContent = $"{M.achCount}/{ACHIEVEMENTS.length}";
        // 칸 하나 = 목표 그림 + 짧은 목표 → 보상 그림. 자세한 말은 고른 칸만 위 한 줄에
        static string im(string src) => $"<img class=\"px-img\" alt=\"\" src=\"{src}\">";
        string goalPic(Achievement a) { var q = a.icon.Split(':'); return im(q.Length > 1 && q[1] != "" ? thumb(q[0], q[1]) : pixURL(q[0], 3)); }
        string prize(Reward rw) => rw.kind == "scrap" ? $"{im(pixURL("part", 2))}<u class=\"px\">{str(rw.n)}</u>" : rw.kind == "paint" ? $"<i class=\"sw\" style=\"background:{swatch(rw.id)}\"></i>" : im(rw.kind == "pilot" ? pixURL(PILOTS[rw.id].icon, 3) : thumb(rw.kind, rw.id));
        void say(Achievement a) { S("achnote").innerHTML = $"<b>{a.desc}</b><span>{icon(M.achieved(a.id) ? "i_ok" : "supply")}{rewardText(a.reward)}</span>"; }
        var list = S("achlist"); list.innerHTML = "";
        foreach (var a in ACHIEVEMENTS)
        {
            bool done = M.achieved(a.id); var b = document.createElement("button");
            b.type = "button"; b.className = $"achrow{(done ? " done" : "")}";
            b.setAttribute("aria-label", $"{a.name}: {a.desc}. 보상 {rewardText(a.reward)}{(done ? ". 달성" : "")}");
            b.innerHTML = $"{goalPic(a)}<b>{a.goal}</b><em>{(done ? im(pixURL("i_ok", 3)) : prize(a.reward))}</em>";
            void pick() { foreach (var q in list.children) q.classList.toggle("sel", q == b); say(a); }
            b.addEventListener("click", pick); b.addEventListener("focus", pick); b.addEventListener("pointerenter", (e) => { if (e.pointerType == "mouse") pick(); });
            list.appendChild(b);
        }
        S("achnote").innerHTML = "<b>목표를 이루면 보상이 열려요</b>";
    }
    double achClosedAt;
    void showAch(bool v) { S("achv").hidden = !v; if (!v) achClosedAt = now(); if (v) { renderAch(); setTimeout(() => focus(S("achclose")), 30); } }

    // ---- 크레딧 (격납고, 일시정지) ----
    void showCred(bool v) { S("credits").hidden = !v; if (v) setTimeout(() => focus(S("credclose")), 30); else achClosedAt = now(); }

    // ---- 저장 관리 (격납고): 내보내기 → 파일/클립보드, 가져오기 → 검증 → 확인 → 덮어쓰고 새로 고침 ----
    SaveFile pendingSave;
    static void saveMsg(string t, string cls = "") { S("savemsg").textContent = t; S("savemsg").className = $"note {cls}"; }
    static string sumText(SaveSummary s) => $"고철 {str(s.scrap)} · 해금 {str(s.unlocks)} · 업적 {str(s.ach)}/{str(s.achTotal)}";
    void showSave(bool v)
    {
        S("savebox").hidden = !v; pendingSave = null; S("saveconfirm").hidden = true; saveMsg("");
        if (!v) { achClosedAt = now(); return; }
        game.meta.save();
        S("savesum").textContent = sumText(saveSummary(game.meta.data));
        setTimeout(() => focus(S("saveclose")), 30);
    }
    void offerSave(string text)
    {
        S("saveconfirm").hidden = true; pendingSave = null;
        try { pendingSave = parseSave(text); } catch (Exception e) { saveMsg(e.Message, "bad"); return; }
        var s = pendingSave.summary; var when = !string.IsNullOrEmpty(pendingSave.saved) ? localeDate(pendingSave.saved) : "날짜 모름";
        S("saveconfirmtext").textContent = $"이 저장으로 덮어쓸까요? ({when})\n{sumText(s)} · 출격 {str(s.runs)}회, 승리 {str(s.wins)}회\n지금 진행({S("savesum").textContent})은 지워지고 게임이 다시 시작돼요.";
        saveMsg(""); S("saveconfirm").hidden = false;
        setTimeout(() => focus(S("saveno")), 30);
    }
    /// new Date(iso).toLocaleString() (한국어 꼴: 2026. 1. 2. 오후 3:04:05)
    static string localeDate(string iso)
    {
        if (!DateTime.TryParse(iso, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var d)) return "Invalid Date";
        d = d.AddMinutes((double)Time.GetTimeZoneFromSystem()["bias"]);
        return $"{d.Year}. {d.Month}. {d.Day}. {(d.Hour < 12 ? "오전" : "오후")} {(d.Hour + 11) % 12 + 1}:{d.Minute:00}:{d.Second:00}";
    }
    /// JSON.stringify(v, null, 1)
    static string pretty(object v, string pad = "")
    {
        var q = pad + " ";
        if (v is Obj<object> o) return o.Count == 0 ? "{}" : $"{{\n{o.entries.map((e) => $"{q}{JSON.stringify(e.Key)}: {pretty(e.Value, q)}").join(",\n")}\n{pad}}}";
        if (v is List<object> l) return l.Count == 0 ? "[]" : $"[\n{l.map((e) => q + pretty(e, q)).join(",\n")}\n{pad}]";
        return JSON.stringify(v);
    }
    static readonly bool web = OS.HasFeature("web");
    // 파일로 내보내기. 앱(안드로이드): 공유 창, 웹: 내려받기, 그 밖: 문서 폴더에 쓴다. 돌려주는 값 = 저장된 곳 (웹과 앱은 "")
    static string exportFile(string name, string text)
    {
        if (web) { JavaScriptBridge.DownloadBuffer(System.Text.Encoding.UTF8.GetBytes(text), name, "application/json"); return ""; }
        if (OS.HasFeature("android"))
        {
            // 원본은 Capacitor 의 Filesystem + Share. 고도에는 파일 공유 창이 없어서 글을 그대로 보낸다
            var Intent = JavaClassWrapper.Wrap("android.content.Intent"); var act = Godot.Engine.GetSingleton("AndroidRuntime").Call("getActivity").AsGodotObject();
            var it = Intent.Call("Intent").AsGodotObject();
            it.Call("setAction", Intent.Get("ACTION_SEND")); it.Call("setType", "text/plain");
            it.Call("putExtra", Intent.Get("EXTRA_SUBJECT"), name); it.Call("putExtra", Intent.Get("EXTRA_TEXT"), text);
            act.Call("startActivity", Intent.Call("createChooser", it, "메카스크랩 저장"));
            return "";
        }
        var path = $"{OS.GetSystemDir(OS.SystemDir.Documents)}/{name}";
        using var f = FileAccess.Open(path, FileAccess.ModeFlags.Write) ?? throw new Exception(FileAccess.GetOpenError().ToString());
        f.StoreString(text);
        return path;
    }
    // ---- location.reload() 자리 ----
    /// Main 이 넣는다: 게임과 화면을 버리고 처음부터 다시 만든다 (window 리스너, 관찰자, 타이머까지 비워야 한다)
    /// 없으면 웹은 페이지를, PC 는 프로그램을 다시 열고, 폰은 장면을 다시 연다
    public Action reload;
    void Reload()
    {
        running = false; // 메모리에 든 진행이 새 저장을 덮어쓰지 않게 게임부터 세운다
        if (reload != null) { reload(); return; }
        if (web) { realTimeout(() => JavaScriptBridge.Eval("location.reload()", true), 600); return; } // user:// 가 브라우저 저장소에 옮겨 적힐 시간을 준다
        var tree = Godot.Engine.GetMainLoop() as SceneTree;
        if (OS.HasFeature("mobile")) { tree?.ReloadCurrentScene(); return; }
        OS.SetRestartOnExit(true, OS.GetCmdlineArgs()); tree?.Quit();
    }

    // 하던 판이 있으면 '이어하기'가 큰 단추가 되고, 새로 시작하는 단추는 옆으로 물러난다
    void showResume()
    {
        var s = game.resume.load(); var go = $"이어하기<small>{game.resume.label(s)}</small>";
        S("tstart").innerHTML = s != null ? go : "출격"; S("tnew").hidden = s == null;
        S("hresume").textContent = "이어하기"; S("hresume").title = game.resume.label(s); S("hresume").hidden = s == null;
        S("launch").classList.toggle("primary", s == null);
    }

    // ---- 소리 ----
    // 메뉴 버튼은 그림으로: 이름은 말풍선(title)과 화면 읽기 이름으로만
    static void iconBtn(string id, string ic, string label, string text = "") { var b = S(id); b.innerHTML = $"{icon(ic, 2)}{(text != "" ? $"<span>{text}</span>" : "")}"; b.title = label; b.setAttribute("aria-label", label); b.classList.add("icb"); }
    static readonly string[] SND = ["sndhangar", "sndpause", "sndtitle"];
    void sndLabel() { foreach (var id in SND) iconBtn(id, game.sfx.muted ? "i_mute" : "i_snd", game.sfx.muted ? "소리 꺼짐" : "소리 켜짐"); }
    // 화면 흔들림 설정: 약하게(기본) → 끔 → 강하게
    static readonly (string name, double k, string ic)[] SHAKE = [("약하게", 0.45, "i_shake1"), ("끔", 0, "i_shake0"), ("강하게", 1, "i_shake2")];
    int shakeI;
    void applyShake() { game.fx.shakeScale = SHAKE[shakeI].k; try { localStorage.setItem("mf-shake", SHAKE[shakeI].name); } catch { /* 무시 */ } }

    // ---- 설정 창 ----
    void setRows()
    {
        string vol(string k, string ic, string name) => $"<div class=\"setrow\">{icon(ic, 2)}<span>{name}</span><button type=\"button\" class=\"mini\" data-vol=\"{k},-1\" aria-label=\"{name} 줄이기\">−</button><span class=\"vol\" role=\"img\" aria-label=\"{str(game.sfx.vols[k])}/5\">{rep(5, (i) => $"<i class=\"{(i < game.sfx.vols[k] ? "on" : "")}\"></i>")}</span><button type=\"button\" class=\"mini\" data-vol=\"{k},1\" aria-label=\"{name} 키우기\">+</button></div>";
        string tog(string k, string ic, string name, string val, bool on, string hint = "") => $"<div class=\"setrow\">{icon(ic, 2)}<span>{name}{(hint != "" ? $"<small>{hint}</small>" : "")}</span><button type=\"button\" class=\"btn {(on ? "on" : "")}\" data-set=\"{k}\" aria-label=\"{name} {val}\">{val}</button></div>";
        S("setrows").innerHTML = vol("sfx", "i_snd", "효과음") + vol("music", "i_music", "음악")
          + tog("auto", "i_burst", "자동 공격", game.autoAtk ? "켬" : "끔", game.autoAtk, "적이 가까우면 알아서 공격")
          + (game.canBuzz ? tog("vib", "i_vib", "진동", game.vib ? "켬" : "끔", game.vib) : "")
          + tog("shake", SHAKE[shakeI].ic, "화면 흔들림", SHAKE[shakeI].name, shakeI != 1);
    }
    void showSet(bool v)
    {
        S("setbox").hidden = !v; if (!v) { achClosedAt = now(); return; }
        setRows(); setTimeout(() => focus(S("setclose")), 30);
    }

    // ---- 도트 크기 ----
    //  0 = 자동 (화면 높이에 맞춤 + 느린 기기면 스스로 한 단계 굵게), 1~8 = 고정
    void showDots() { S("dot-val").textContent = engine.pixelScale != 0 ? $"×{str(engine.pixelScale)}" : "자동"; }
    void setDots(double v) { engine.pixelScale = Math.max(0, Math.min(8, v)); try { localStorage.setItem("mechaforge.dots", JSON.stringify(engine.pixelScale)); } catch { /* 무시 */ } showDots(); }

    sealed class Lock { public double t, until; }

    // start() 의 뒤쪽 절반: 단추마다 할 일을 붙인다
    void startMenus()
    {
        S("achbtn").addEventListener("click", () => showAch(true));
        S("achclose").addEventListener("click", () => showAch(false));

        foreach (var id in new[] { "credhangar", "credpause" }) S(id).addEventListener("click", () => showCred(true));
        S("credclose").addEventListener("click", () => showCred(false));

        S("savehangar").addEventListener("click", () => showSave(true));
        S("saveclose").addEventListener("click", () => showSave(false));
        foreach (var (id, ic) in new[] { ("savefile", "i_out"), ("savecopy", "i_out"), ("loadfile", "i_in"), ("loadtext", "i_in") }) S(id).insertAdjacentHTML("afterbegin", icon(ic, 2));
        S("savefile").addEventListener("click", () =>
        {
            var d = Time.GetDatetimeDictFromSystem(); string p2(string k) => ((int)d[k]).ToString("00");
            var name = $"mechascrap-save-{(int)d["year"]}{p2("month")}{p2("day")}-{p2("hour")}{p2("minute")}.json";
            try
            {
                var at = exportFile(name, pretty(exportSave()));
                saveMsg(OS.HasFeature("mobile") ? "저장 파일을 보냈어요. 잘 보관해 두세요." : web ? "저장 파일을 내려받았어요. 잘 보관해 두세요." : $"저장 파일을 만들었어요. 잘 보관해 두세요.\n{at}", "ok");
            }
            catch (Exception e) { GD.Print("저장 내보내기: ", e.Message); saveMsg("파일을 보내지 못했어요. 복사를 써 보세요.", "bad"); }
        });
        S("savecopy").addEventListener("click", () =>
        {
            var text = JSON.stringify(exportSave());
            if (writeClipboard(text)) { saveMsg("클립보드에 복사했어요. 메모장 같은 곳에 붙여 넣어 보관하세요.", "ok"); return; }
            var t = S("savetext"); t.value = text; t.select();
            saveMsg("자동 복사가 막혀 있어요. 위 칸에 든 글을 직접 복사해 두세요.", "bad"); // execCommand('copy') 자리는 없다
        });
        S("loadtext").addEventListener("click", () => offerSave(S("savetext").value));
        S("loadfile").addEventListener("click", () => S("loadinput").click());
        S("loadinput").addEventListener("change", (e) =>
        {
            var t = S("loadinput"); var f = t.files?.Count > 0 ? t.files[0] : null; t.value = "";
            if (f == null) return;
            if (f.size > 4e6) { saveMsg("파일이 너무 커요. 메카스크랩 저장 파일이 맞는지 확인하세요.", "bad"); return; }
            offerSave(f.text());
        });
        S("saveno").addEventListener("click", () => { pendingSave = null; S("saveconfirm").hidden = true; saveMsg("가져오기를 취소했어요."); });
        S("saveyes").addEventListener("click", () =>
        {
            if (pendingSave == null) return;
            try { applySave(pendingSave); } catch (Exception e) { saveMsg(e.Message, "bad"); return; }
            Reload(); // 메모리에 든 진행이 새 저장을 덮어쓰지 않게 바로 다시 읽는다
        });

        renderHangar();
        S("dots").hidden = coarse;
        S("launch").addEventListener("click", () => game.startRun());
        S("hresume").addEventListener("click", () => { game.resume.start(); });
        S("tstart").addEventListener("click", () => game.prologue.start());
        S("tnew").addEventListener("click", () => { game.resume.clear(); game.prologue.start(); });
        S("tbuild").addEventListener("click", () => game.toHangar());

        foreach (var id in new[] { "credhangar", "credpause" }) iconBtn(id, "i_info", "크레딧");
        iconBtn("savehangar", "i_save", "저장 관리");
        iconBtn("quit", "i_home", "격납고로", "격납고"); iconBtn("tohangar", "i_home", "격납고로", "격납고");
        S("dots").querySelector(".dots-label").innerHTML = icon("i_dots", 2); S("dots").title = "도트 크기";
        foreach (var id in SND) S(id).addEventListener("click", () => { game.sfx.setMuted(!game.sfx.muted); sndLabel(); });
        sndLabel();
        shakeI = 0;
        try { var v = localStorage.getItem("mf-shake"); shakeI = Math.max(0, SHAKE.findIndex((s) => s.name == v)); } catch { /* 무시 */ }
        applyShake();

        S("setrows").addEventListener("click", (e) =>
        {
            var b = e.el?.closest("button"); if (b == null) return;
            string dv = b.dataset["vol"], ds = b.dataset["set"], key = !string.IsNullOrEmpty(dv) ? $"[data-vol=\"{dv}\"]" : $"[data-set=\"{ds}\"]";
            if (!string.IsNullOrEmpty(dv))
            {
                var kd = dv.Split(','); var k = kd[0];
                game.sfx.setVol(k, game.sfx.vols[k] + int.Parse(kd[1]));
                if (game.sfx.muted) { game.sfx.setMuted(false); sndLabel(); } // 음량을 만졌으면 듣고 싶다는 뜻
            }
            else if (ds == "auto") game.setAuto(!game.autoAtk);
            else if (ds == "vib") game.setVib(!game.vib);
            else { shakeI = (shakeI + 1) % SHAKE.Length; applyShake(); }
            setRows(); S("setrows").querySelector(key)?.focus(preventScroll: true);
        });
        foreach (var id in new[] { "sethangar", "setpause" }) { iconBtn(id, "i_set", "설정"); S(id).addEventListener("click", () => showSet(true)); }
        S("setclose").addEventListener("click", () => showSet(false));
        Element lastHover = null;
        document.addEventListener("click", (e) => { var b = e.el?.closest("button"); if (b != null && b.closest("#pad") == null && !b.classList.contains("card")) game.sfx.play(b.id is "launch" or "tstart" ? "select" : "click"); }, true);
        document.addEventListener("pointerover", (e) => { var b = e.el?.closest(".opt, .tab, .card"); if (b != null && e.pointerType == "mouse" && b != lastHover) { lastHover = b; game.sfx.play("hover"); } });

        // ---- 버튼 ----
        S("strepair").innerHTML = $"<span>수리</span>{icon("i_hp", 2)}<span>+40%</span>{icon("i_gear", 2)}<span>−1</span>"; S("strepair").classList.add("icb");
        S("strepair").addEventListener("click", () => { game.stationAct("repair", null, null); renderStation(); });
        S("stleave").addEventListener("click", () => game.closeStation());
        S("pausebtn").addEventListener("click", () => game.pause(true));
        S("resume").addEventListener("click", () => game.pause(false));
        S("quit").addEventListener("click", () => game.toHangar());
        S("retry").addEventListener("click", () => game.restart());
        S("tohangar").addEventListener("click", () => game.toHangar());
        // 크레딧/저장 창이 위에 떠 있으면 Esc 는 그 창만 닫는다 (캡처 단계: 엔진 입력과 일시정지 해제까지 안 가게)
        addEventListener("keydown", (e) =>
        {
            if (e.key != "Escape") return;
            Action<bool> open = !S("setbox").hidden ? showSet : !S("credits").hidden ? showCred : !S("savebox").hidden ? showSave : null;
            if (open != null) { open(false); e.stopImmediatePropagation(); }
        }, true);
        addEventListener("keydown", (e) =>
        {
            if (game.state == "levelup" && e.key is "1" or "2" or "3" && document.activeElement?.tagName == "BUTTON") game.pick(e.key[0] - '1');
            if (game.state == "paused" && e.key is "Escape" or "p" && document.activeElement?.tagName == "BUTTON") game.pause(false);
            if (!S("achv").hidden && e.key == "Escape") showAch(false);
        });
        // 싸우다 갑자기 뜨는 창(카드, 정비, 결과): 뜬 직후의 연타와 누르고 있던 키로는 골라지지 않게 한다
        // 잠긴 동안 또 누르면 0.35초씩 늘어난다 (뜬 뒤 1.5초까지만)
        var locks = new Dictionary<Element, Lock>(); string[] SUDDEN = ["levelup", "station", "result"];
        foreach (var id in SUDDEN) observe(S(id), "hidden", () => { if (!S(id).hidden) { double t = now(); locks[S(id)] = new Lock { t = t, until = t + 420 }; } });
        game.freshScreen = (el, press) =>
        {
            var scr = el?.closest(".screen"); var L = scr != null && locks.TryGetValue(scr, out var q) ? q : null; double t = now();
            if (L == null || t >= L.until) return false;
            if (press) L.until = Math.min(L.t + 1500, Math.max(L.until, t + 350));
            return true;
        };
        foreach (var ev in new[] { "keydown", "pointerdown" }) addEventListener(ev, (e) => { if (e.isTrusted && !e.repeat) foreach (var id in SUDDEN) if (!S(id).hidden) game.freshScreen(S(id), true); }, true);
        addEventListener("click", (e) => { if (e.isTrusted && game.freshScreen(e.el)) { e.preventDefault(); e.stopImmediatePropagation(); } }, true);
        addEventListener("keydown", (e) => { if (e.repeat && e.key is " " or "Enter" && e.el?.tagName == "BUTTON") e.preventDefault(); }, true);
        document.addEventListener("visibilitychange", () => { if (document.hidden) game.pause(true); });
        if (!Telemetry.flag("autotest")) addEventListener("blur", () => game.pause(true)); // 다른 창을 누르면 멈춘다
        // 그래픽 장치가 끊기면(폰에서 앱을 오래 바꿔 뒀을 때 등) 검은 화면 대신 다시 여는 버튼을 보여 준다
        S("view").addEventListener("webglcontextlost", (e) =>
        {
            e.preventDefault(); game.pause(true); running = false; // engine.stop()
            foreach (var q in document.querySelectorAll(".screen")) if (q.id != "error") q.hidden = true;
            S("error").querySelector("h2").textContent = "화면이 끊겼어요";
            S("error").querySelectorAll(".note").forEach((q) => { q.hidden = true; });
            S("error").hidden = false; S("errreload").hidden = false; S("errreload").focus();
        });
        S("errreload").addEventListener("click", () => Reload());

        startPad();
        startMouse();

        S("dot-minus").addEventListener("click", () => setDots(engine.scale - 1));
        S("dot-plus").addEventListener("click", () => setDots(engine.scale + 1));
        addEventListener("keydown", (e) => { if (e.el?.tagName == "TEXTAREA") return; if (e.key is "[" or "-") setDots(engine.scale - 1); if (e.key is "]" or "=") setDots(engine.scale + 1); });
        showDots();
    }

    // ---- 터치 버튼 (누르고 있으면 계속 공격) ----
    //  엄지를 떼지 않고 옆 단추로 밀어도 눌리고, 단추를 살짝 빗나간 터치(SLOP 안)는 가장 가까운 단추로 친다
    void startPad()
    {
        const double SLOP = 18; var B = game.btn;
        var PAD = new Obj<Action[]>()
        {
            ["atkbtn"] = [() => { B.attack = true; B.attackPressed = true; }, () => { B.attack = false; }],
            ["spbtn"] = [() => { B.special = true; }], ["dashbtn"] = [() => { B.dash = true; }], ["odbtn"] = [() => { B.overdrive = true; }], ["modebtn"] = [() => { B.mode = true; }],
        };
        var held = new Dictionary<int, string>(); // 손가락 → 누르고 있는 단추
        void press(int id, string key) { release(id); held[id] = key; S(key).classList.add("on"); PAD[key][0](); }
        void release(int id) { if (!held.Remove(id, out var key)) return; if (held.ContainsValue(key)) return; S(key).classList.remove("on"); if (PAD[key].Length > 1) PAD[key][1](); }
        string nearPad(double x, double y, double slop)
        {
            string best = null; double d0 = slop;
            foreach (var key in PAD.keys)
            {
                var el = S(key); if (el.hidden) continue;
                var r = el.getBoundingClientRect(); if (r.width == 0 || getComputedStyle(el).visibility == "hidden") continue;
                double d = Math.hypot(x - r.left - r.width / 2, y - r.top - r.height / 2) - r.width / 2;
                if (d < d0) { d0 = d; best = key; }
            }
            return best;
        }
        void slide(DomEvent e) { if (!held.TryGetValue(e.pointerId, out var cur)) return; var to = nearPad(e.clientX, e.clientY, 0); if (to != null && to != cur) press(e.pointerId, to); }
        void lift(DomEvent e) => release(e.pointerId);
        foreach (var key in PAD.keys)
        {
            var el = S(key);
            el.addEventListener("pointerdown", (e) => { e.preventDefault(); el.setPointerCapture(e.pointerId); press(e.pointerId, key); });
            el.addEventListener("pointermove", slide);
            foreach (var t in new[] { "pointerup", "pointercancel", "lostpointercapture" }) el.addEventListener(t, lift);
            el.addEventListener("contextmenu", (e) => e.preventDefault()); // 오래 눌러도 메뉴가 안 뜨게
        }
        S("view").addEventListener("pointerdown", (e) => { if (e.pointerType == "mouse" || game.state != "play" || game.attract || engine.input.stick.id == e.pointerId) return; var key = nearPad(e.clientX, e.clientY, SLOP); if (key != null) press(e.pointerId, key); });
        S("view").addEventListener("pointermove", slide);
        foreach (var t in new[] { "pointerup", "pointercancel" }) S("view").addEventListener(t, lift);
        addEventListener("blur", () => { foreach (var id in new List<int>(held.Keys)) release(id); });
    }

    // ---- 마우스: 커서 방향 조준, 왼쪽 버튼 공격, 오른쪽 버튼 특수기 ----
    // 게임 중 커서: 어느 배경에서도 보이는 굵은 조준경 (흰 테 + 검은 외곽 + 주황 중심)
    static readonly string CROSS = cross();
    static string cross()
    {
        static string ring(string c, int w) => $"<circle cx=\"16\" cy=\"16\" r=\"9\" fill=\"none\" stroke=\"{c}\" stroke-width=\"{w}\"/><path d=\"M16 1v8M16 23v8M1 16h8M23 16h8\" stroke=\"{c}\" stroke-width=\"{w}\"/>";
        var svg = $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"32\" height=\"32\" shape-rendering=\"crispEdges\">{ring("#000", 5)}{ring("#fff", 2)}<rect x=\"14\" y=\"14\" width=\"4\" height=\"4\" fill=\"#ff8a1e\" stroke=\"#000\"/></svg>";
        return $"url(\"data:image/svg+xml,{Uri.EscapeDataString(svg)}\") 16 16, crosshair";
    }
    void startMouse()
    {
        var canvas = S("view");
        double mx = 0, my = 0, mouseT = -10; bool mouseMode = false, inside = false; string lastCur = null;
        void updateAim()
        {
            var cam = engine.camera; var p = game.player;
            var ray = cam.screenRay(mx, my, canvas.clientWidth, canvas.clientHeight, engine.scale, engine.dpr);
            double t = (1 - ray.origin[1]) / ray.dir[1];
            double hx = ray.origin[0] + ray.dir[0] * t, hz = ray.origin[2] + ray.dir[2] * t;
            p.mouseYaw = Math.atan2(hx - p.x, hz - p.z);
        }
        canvas.addEventListener("pointermove", (e) => { if (e.pointerType == "mouse") { mx = e.offsetX; my = e.offsetY; mouseT = now(); inside = true; } });
        canvas.addEventListener("pointerdown", (e) =>
        {
            if (game.state == "install") { game.installer.skip(); return; }
            if (e.pointerType != "mouse") return;
            mx = e.offsetX; my = e.offsetY; mouseT = now(); inside = true; mouseMode = true;
            if (e.button == 0) { game.btn.attack = true; game.btn.attackPressed = true; }
            if (e.button == 2) game.btn.special = true;
        });
        addEventListener("pointerup", (e) => { if (e.pointerType == "mouse" && e.button == 0) game.btn.attack = false; });
        canvas.addEventListener("pointerleave", () => { mouseT = -10; inside = false; });
        // 자동 도트: 전투 중 2.5초 넘게 42fps 를 밑돌면 한 단계 굵게 (최대 2단계)
        double slowT = 0;
        void watchFps(double dt)
        {
            if (engine.pixelScale != 0 || engine.coarser >= 2 || game.state != "play" || document.hidden) { slowT = 0; return; }
            slowT = engine.fps < 42 ? slowT + dt : Math.max(0, slowT - dt * 2);
            if (slowT > 2.5) { engine.coarser++; slowT = -4; }
        }
        Gamepad.installGamepad(game);
        var prevUpdate = engine.onUpdate;
        engine.onUpdate = (dt) =>
        {
            var p = game.player; var inp = engine.input;
            // 마우스로 공격하면 커서가 화면 안에 있는 동안 계속 마우스 조준 (가만히 쏘고 있어도 방향이 안 튐).
            // 키보드(J/K)로 공격하면 자동 조준으로 돌아가고, 그때는 최근에 마우스를 움직였을 때만 마우스 조준
            if (inp.pressed("j") || inp.pressed("k")) mouseMode = false;
            p.mouseActive = !coarse && game.state == "play" && !game.attract && (mouseMode ? inside : now() - mouseT < 2500);
            var cur = game.pad.on ? "none" : !coarse && !game.attract && game.state is "play" or "install" ? CROSS : "";
            if (cur != lastCur) { canvas.style.cursor = lastCur = cur; } // 격납고(grab)는 CSS 커서 그대로
            if (p.mouseActive) updateAim();
            game.pad.poll(dt);
            if (game.pad.on) { p.mouseActive = game.pad.aim != null; if (p.mouseActive) p.mouseYaw = game.pad.aim.Value; }
            watchFps(dt);
            prevUpdate(dt);
        };
    }
}
