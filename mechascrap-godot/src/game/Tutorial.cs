// 첫 실행 튜토리얼 + 처음 겪는 일마다 한 번만 뜨는 팁. DOM 은 여기서 만들고 모양은 page.html 의 '훈련, 팁'
//
//  첫 출격(또는 격납고 '튜토리얼' 버튼): 출격 지점 방에서 문을 닫아 두고 단계별 훈련
//    이동 → 공격 → 대시 → 성장(결정 줍기 + 카드) → 특수기 (→ 변형 → 오버드라이브: 이미 열린 경우만) → 문 개방
//    단계 중에는 고철 벌레만 천천히 나오고, 체력은 절반 밑으로 안 떨어진다
//  평소 플레이: 노획 부품, 부품 상자, 중간 보스, 출구 문, 진화 카드, 오버드라이브 충전을 처음 볼 때 팁
//
//  기능 단계적 해금 (처음 하는 사람은 조작을 줄인다): 오버드라이브는 깊이 2(첫 수호자), 변형은 깊이 3 에 들어설 때
//  '새 기능' 알림과 함께 열린다. 격납고 고급 탭(계열/파일럿/위협/연구)은 첫 출격을 마치면 (ui.js 가 game.featOn('hangar') 를 본다).
//  진행 기록이 있던 저장은 처음부터 전부 열림. 세 번째 출격부터는 못 본 기능도 전부 연다.
//  첫 두 판(rookie)은 rooms.js 가 첫 구역과 첫 방 작전을 쉬운 것으로 고르고 깊이 2 까지 적 피해를 줄인다
//
//  rooms / pickups / enemies / player / weapons 파일은 고치지 않고 인스턴스 메서드를 감싸기만 한다 (runhooks.js 와 같은 방식)
//  저장: store 'tutorial' (끝냈거나 건너뜀), store 'tips' ({ id: 1 }), store 'feat' ({ od, mode, hangar: 1 = 열림 })
//  game/tutorial.js 이식
using static MechaScrap.Dom;
using static MechaScrap.Gamepad;
using static MechaScrap.Icons;

namespace MechaScrap;

// 단계, 카드, 팁이 같은 모양을 쓴다. touch: null = 없음, "" = 단추 그림만
public class TutCard { public string id, title, text, mouse, touch, btn, feat, icon, tag; public string[] keys; public double need, t; public bool warn; }
public class FeatDef { public int depth; public string tip; }
// 지금 진행 중인 튜토리얼
public class TutState { public List<TutCard> steps; public int i, dash; public double t, n, spawnT, lastX, lastZ, doneT; public double kills; public bool cardDone, special; public string mode; }
public class TutorialApi { public Func<bool> isActive; public Func<string> getStep; public bool active => isActive(); public string step => getStep(); public Action replay, reset, skip; public Obj<double> feat; }

public static class Tutorial
{
    // keys: 키보드/마우스, touch: 폰 버튼, btn: 반짝일 터치 버튼 id, feat: 그 기능이 열려 있을 때만 나오는 단계
    public static readonly List<TutCard> STEPS = [
      new() { id = "move", title = "이동", text = "움직여 보기", keys = ["W", "A", "S", "D"], touch = "왼쪽 화면 드래그", need = 8 },
      new() { id = "attack", title = "공격", text = "벌레 5마리 처치", keys = ["J"], mouse = "마우스로 조준 + 왼쪽 클릭", touch = "공격 버튼 (자동 조준)", btn = "atkbtn", need = 5 },
      new() { id = "dash", title = "대시", text = "대시 중엔 무적. 2번!", keys = ["Space", "Shift"], touch = "대시 버튼", btn = "dashbtn", need = 2 },
      new() { id = "grow", title = "성장", text = "결정을 모아 카드 고르기", keys = ["1", "2", "3"], mouse = "카드 클릭", touch = "카드 터치", need = 5 },
      new() { id = "special", title = "특수기", text = "큰 한 방!", keys = ["K"], mouse = "오른쪽 클릭", touch = "특수 버튼", btn = "spbtn" },
      new() { id = "mode", feat = "mode", title = "변형", text = "모드 바꾸기", keys = ["E", "Tab"], touch = "초록 변형 버튼", btn = "modebtn" },
      new() { id = "od", feat = "od", title = "오버드라이브", text = "8초간 거대화!", keys = ["Q"], touch = "OD 버튼", btn = "odbtn" },
    ];
    public static readonly TutCard CARD = new() { title = "레벨 업!", text = "카드 1장 고르기", keys = ["1", "2", "3"], mouse = "카드 클릭", touch = "카드 터치" };
    public static readonly Obj<TutCard> TIPS = new() {
      ["salvage"] = new() { icon = "i_pick", title = "부품 줍기", text = "빛기둥으로 다가가기" },
      ["crate"] = new() { icon = "supply", title = "부품 상자", text = "3장 중 1장 고르기" },
      ["mid"] = new() { icon = "boss", title = "중간 보스", text = "쓰러뜨려야 방이 끝나요", warn = true },
      ["door"] = new() { icon = "i_door", title = "출구 고르기", text = "문 위 그림이 다음 보상" },
      ["evo"] = new() { icon = "i_star", title = "진화!", text = "최대 레벨 무기 + 맞는 부품" },
      ["od"] = new() { icon = "i_od", title = "오버드라이브", text = "8초간 거대화", keys = ["Q"], touch = "" },
      // 새 기능 해금 알림 (feat 이 열리는 순간)
      ["newOd"] = new() { tag = "NEW", icon = "i_od", title = "오버드라이브", text = "8초간 거대화", keys = ["Q"], touch = "", btn = "odbtn", t = 6 },
      ["newMode"] = new() { tag = "NEW", icon = "i_fly", title = "변형", text = "누를 때마다 모드 전환", keys = ["E"], touch = "", btn = "modebtn", t = 6 },
    };
    // 기능 → 열리는 깊이, 잠겨 있을 때 숨기는 HUD
    public static readonly Obj<FeatDef> FEATS = new() { ["od"] = new() { depth = 2, tip = "newOd" }, ["mode"] = new() { depth = 3, tip = "newMode" } };


    // 터치 버튼과 같은 역할의 데스크톱 스킬 슬롯도 같이 반짝임
    static readonly Obj<string> SLOT = new() { ["dashbtn"] = "dashline", ["spbtn"] = "spline", ["modebtn"] = "modeline", ["odbtn"] = "odline" };
    static Element S(string id) => document.getElementById(id);   // 원본의 $
    static bool has(string s) => !string.IsNullOrEmpty(s);
    static double parseFloat(string s)                            // 못 읽으면 0 (부르는 쪽이 `|| 1`)
    {
        s = (s ?? "").Trim(); int i = 0;
        while (i < s.Length && (char.IsAsciiDigit(s[i]) || s[i] == '.' || (i == 0 && s[i] is '-' or '+'))) i++;
        return double.TryParse(s[..i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 0;
    }

    // game.featOn, game.tutorial 을 붙인다
    public static void installTutorial(Game game, Store store)
    {
        var g = game; var p = g.player; var en = g.enemies; var rooms = g.rooms;
        var tips = store.nums("tips");
        LifeStats life() => g.meta.data.life;
        TutState tut = null;                                      // 진행 중인 튜토리얼 { i, t, n, ... }
        bool replay = false;                                      // 격납고 버튼으로 다시 보기
        List<string> tipQ = []; double tipT = 0; string tipNow = null; int frameN = 0;
        // 기능 해금 상태. 처음 켤 때 진행 기록(런, 고철, 최고 기록)이 있으면 전부 열린 채로 시작
        Obj<double> feat = store.obj("feat") != null ? store.nums("feat") : null; // 깨진 저장이면 null
        if (feat == null)
        {
            var L = life(); bool old = L.runs > 0 || L.wins > 0 || g.meta.data.scrap > 0 || JSON.num(store.obj("best2")?["depth"]) > 0;
            feat = old ? new() { ["od"] = 1, ["mode"] = 1, ["hangar"] = 1 } : new();
            store.set("feat", feat);
        }
        g.featOn = (id) => feat[id] != 0 || (id == "hangar" && life().runs > 0);
        // 첫 두 판은 초반을 쉽게 (rooms.js 가 본다). startRun 바로 전에 정한다
        g.rookieRun = false;
        void applyLocks() { foreach (var id in FEATS.keys) document.body.classList.toggle("lock-" + id, feat[id] == 0); }
        void unlock(string id, bool quiet = false)
        {
            if (feat[id] != 0) return;
            feat[id] = 1; store.set("feat", feat);
            applyLocks();
            if (id == "od") { tips["od"] = 1; store.set("tips", tips); p.od = 1; } // 열리자마자 한 번 써 보게 게이지를 채워 준다
            if (quiet || FEATS[id] == null) return;
            tipQ = tipQ.filter((t) => t != "od");
            tipQ.unshift(FEATS[id].tip);
            g.sfx.play("ready");
        }

        // ---- DOM ----
        var panel = document.createElement("div"); panel.id = "tut"; panel.className = ""; panel.hidden = true;
        panel.innerHTML = "<div class=\"th\"><span class=\"ts\"></span><button type=\"button\" class=\"tx\">건너뛰기</button></div><b class=\"tt\"></b><p></p><div class=\"tk\"></div><span class=\"tb\"><i></i></span>";
        var tipEl = document.createElement("div"); tipEl.id = "tuttip"; tipEl.hidden = true;
        document.body.append(panel, tipEl);
        Element q(string s) => panel.querySelector(s);
        q(".tx").addEventListener("click", (e) => { e.stopPropagation(); finish(true); });

        string kbd(string k) => $"<kbd>{k}</kbd>";
        // 지금 쓰는 조작 장치 것만 보여 준다. 마우스는 그림으로
        string mouse(TutCard S) => has(S.mouse) ? $"<img class=\"px-img\" alt=\"{S.mouse}\" src=\"{pixURL(S.mouse == "오른쪽 클릭" ? "i_mouseR" : "i_mouseL", 2)}\">" : "";
        // 패드로 놀면 첫 키만 패드 글자로 (나머지 키와 마우스 그림은 뺀다)
        string keyLine(TutCard S) => g.pad?.on == true ? $"<span>{kbd(PAD_KEY[S.keys?[0]] ?? S.keys?[0] ?? "")}</span>" : g.touch ? (has(S.touch) ? $"<span>{S.touch}</span>" : "") : $"<span>{(S.keys ?? []).map(kbd).join("")}{mouse(S)}</span>";

        // 격납고: 출격 버튼 줄에 '튜토리얼' 버튼 (없으면 격납고 화면 아래에)
        var replayBtn = document.createElement("button");
        replayBtn.type = "button"; replayBtn.className = "btn"; replayBtn.id = "tutbtn"; replayBtn.innerHTML = $"<img class=\"px-img\" alt=\"\" src=\"{pixURL("i_help", 2)}\">"; replayBtn.title = "튜토리얼"; replayBtn.setAttribute("aria-label", "튜토리얼"); replayBtn.classList.add("icb");
        replayBtn.addEventListener("click", () => { if (g.state == "hangar") { replay = true; g.startRun(); } });
        var ach = S("achbtn");
        if (ach != null) ach.before(replayBtn);
        else { replayBtn.style.assign(("position", "fixed"), ("left", "12px"), ("bottom", "12px"), ("zIndex", 30)); (S("hangar") ?? document.body).appendChild(replayBtn); }

        // ---- 튜토리얼 진행 ----
        TutCard cur() => tut != null && tut.i >= 0 && tut.i < tut.steps.Count ? tut.steps[tut.i] : null;   // tut?.steps[tut.i]
        void glow(string id) { foreach (var b in document.querySelectorAll(".tut-glow")) b.classList.remove("tut-glow"); if (has(id)) { S(id)?.classList.add("tut-glow"); S(SLOT[id])?.classList.add("tut-glow"); } }
        void show(TutCard S, int i)
        {
            panel.classList.remove("done", "low", "pop"); _ = panel.offsetWidth; panel.classList.add("pop");
            q(".ts").textContent = $"훈련 {i + 1}/{tut.steps.Count}";
            q(".tt").textContent = S.title; q("p").textContent = S.text;
            q(".tk").innerHTML = keyLine(S);
            q(".tb").hidden = S.need == 0; q(".tb i").style.width = "0%";
            glow(g.touch ? S.btn : null);
        }
        addEventListener("mf-pad", () => { var S = panel.classList.contains("low") ? CARD : cur(); if (S != null) q(".tk").innerHTML = keyLine(S); });
        void begin()
        {
            // 아직 안 열린 기능(변형, 오버드라이브)은 훈련에서 빼고, 열리는 순간 따로 알려 준다
            tut = new TutState { steps = STEPS.filter((S) => !has(S.feat) || feat[S.feat] != 0), i = -1, t = 0, n = 0, spawnT = 0, cardDone = false, lastX = p.x, lastZ = p.z };
            rooms.phase = "tut"; // 'clear' 가 아니면 출격 지점 문이 열리지 않는다
            layout();
            next();
        }
        void next()
        {
            tut.i++; tut.t = 0; tut.n = 0;
            var S = cur();
            if (S == null) { finish(false); return; }
            if (S.id == "grow" && tut.cardDone) { next(); return; } // 벌레를 잡다가 이미 레벨 업 카드를 골랐으면 넘어감
            tut.kills = g.stats.kills; tut.dash = p.dashId; tut.mode = p.mode; tut.special = false;
            if (S.id == "grow") dropGems(S.need);
            if (S.id == "od") p.od = 1;
            show(S, tut.i);
            g.sfx.play("ready");
        }
        void finish(bool skipped)
        {
            if (tut == null) return;
            tut = null; replay = false;
            store.set("tutorial", 1);
            glow(null);
            if (g.state == "hangar") { panel.hidden = true; return; }
            if (rooms.phase == "tut") { rooms.phase = "clear"; en.detonateAll(); }
            if (skipped) { panel.hidden = true; return; }
            if (feat["od"] != 0) { tips["od"] = 1; store.set("tips", tips); } // 훈련에서 이미 배움
            panel.classList.remove("pop"); _ = panel.offsetWidth; panel.classList.add("done", "pop");
            q(".tt").textContent = "훈련 완료!"; q("p").textContent = "문을 지나 적을 쓸어버리고 기체를 키우세요";
            q(".tk").innerHTML = ""; q(".tb").hidden = true; q(".tx").hidden = true;
            g.sfx.play("clear");
            setTimeout(() => { if (tut == null) panel.hidden = true; q(".tx").hidden = false; }, 2600);
        }
        // 경험치 결정: n 개를 모두 주우면 딱 레벨 업 하는 양
        void dropGems(double n)
        {
            double v = Math.max(0.5, (g.xpNeed - g.xp) / (n * (p.stats.xpMul != 0 ? p.stats.xpMul : 1)) + 0.05);
            for (int k = 0; k < n; k++)
            {
                double a = (k / n) * Math.PI * 2 + Math.random() * 0.4, r = 3.6 + Math.random() * 1.2;
                double x = Math.max(-rooms.hx + 1.5, Math.min(rooms.hx - 1.5, p.x + Math.cos(a) * r)), z = Math.max(-rooms.hz + 1.5, Math.min(rooms.hz - 1.5, p.z + Math.sin(a) * r));
                g.pickups.gem(x, z, v);
            }
        }
        // 연습 상대: 고철 벌레를 천천히, 몇 마리만
        void spawnMites(double dt, int keep)
        {
            tut.spawnT -= dt;
            if (tut.spawnT > 0 || en.list.Count + en.pending.Count >= keep) return;
            tut.spawnT = 1.4;
            var pt = rooms.spawnSpot(5);
            if (pt != null) en.pack("mite", pt[0], pt[1], 2 + (Math.random() < 0.5 ? 1 : 0), 1.2);
        }
        void step(double dt)
        {
            var S = cur();
            if (S == null) return;
            tut.t += dt;
            // 안전 장치: 체력 절반 밑으로 안 떨어짐
            if (p.hp < p.stats.maxHp * 0.5) p.hp = p.stats.maxHp * 0.5;
            double k = 0;
            if (S.id == "move")
            {
                tut.n += Math.hypot(p.x - tut.lastX, p.z - tut.lastZ);
                k = tut.n / S.need;
            }
            else if (S.id == "attack")
            {
                spawnMites(dt, 5);
                k = (g.stats.kills - tut.kills) / S.need;
            }
            else if (S.id == "dash")
            {
                k = (p.dashId - tut.dash) / S.need;
            }
            else if (S.id == "grow")
            {
                // 결정 줍기 → 레벨 업 카드 → 고르면 끝. 다 주웠는데 모자라면 채워 준다
                k = tut.cardDone ? 1 : Math.min(0.9, (tut.n / S.need) * 0.9);
                if (!tut.cardDone && g.pickups.gems.Count == 0 && g.pendingLevels <= 0) { if (tut.n >= S.need) g.addXp(g.xpNeed - g.xp + 0.01); else dropGems(S.need - tut.n); }
                if (tut.t > 6) foreach (var gem in g.pickups.gems) gem.pull = true; // 못 찾으면 끌어당겨 줌
            }
            else if (S.id == "special")
            {
                spawnMites(dt, 4);
                k = tut.special ? 1 : 0;
            }
            else if (S.id == "mode")
            {
                spawnMites(dt, 4);
                k = p.mode != tut.mode ? 1 : 0;
            }
            else if (S.id == "od")
            {
                spawnMites(dt, 6);
                if (p.od < 1 && p.odT <= 0) p.od = 1;
                k = p.odT > 0 ? 1 : 0;
            }
            tut.lastX = p.x; tut.lastZ = p.z;
            q(".tb i").style.width = $"{str(Math.min(1, k) * 100)}%";
            if (k >= 1) { if ((tut.doneT += dt) > (S.id == "mode" || S.id == "od" ? 1.2 : 0.5)) { tut.doneT = 0; next(); } }
        }

        // ---- 팁 (처음 한 번만) ----
        void tip(string id)
        {
            if (tips[id] != 0 || tut != null) return; // 훈련 중에는 팁 대신 훈련 안내
            tips[id] = 1; store.set("tips", tips);
            tipQ.push(id);
        }
        void showTip(string id)
        {
            var T = TIPS[id];
            tipNow = id; tipT = T.t != 0 ? T.t : 4.5;
            if (has(T.btn)) glow(T.btn); // 새 기능: 그 버튼/슬롯을 반짝여서 어디 있는지 보여 준다
            tipEl.className = "" + (T.warn ? " warn" : "") + (T.tag == "NEW" ? " new" : "") + (g.state == "levelup" ? " low" : "") + (panel.classList.contains("compact") ? " compact" : "");
            tipEl.innerHTML = $"<img class=\"px-img\" alt=\"\" src=\"{pixURL(T.icon, 4)}\"><div><b>{T.title}</b><p>{T.text}</p></div>{(T.keys != null && (g.pad?.on == true || !g.touch) ? $"<span class=\"tk\">{keyLine(T)}</span>" : "")}";
            tipEl.hidden = false;
            tipEl.style.animation = "none"; _ = tipEl.offsetWidth; tipEl.style.animation = "";
        }

        // 자리 잡기: 보통은 HUD 가운데 방 정보(와 보스 체력) 바로 밑.
        //  낮은 화면(폰 가로)은 기체를 가리지 않게 맨 위 체력 상자와 처치 수 사이 빈칸에 작게
        void layout()
        {
            DomRect? box(string id) { var el = S(id); return el != null && !el.hidden && el.offsetParent != null ? el.getBoundingClientRect() : (DomRect?)null; }
            var st = document.body.style; bool compact = innerHeight < 520;
            panel.classList.toggle("compact", compact); tipEl.classList.toggle("compact", compact);
            // 데스크톱: 아래 줄(무기 슬롯, 스킬 슬롯, 오버드라이브 안내) 바로 위. 패널은 zoom(--uiz) 이 걸려 있어서 화면 px 를 zoom 으로 나눈다
            double z = parseFloat(getComputedStyle(document.documentElement).getPropertyValue("--uiz")); if (z == 0) z = 1;
            double bot = innerHeight;
            foreach (var id in (string[])["rack", "skills"]) { var el = S(id); if (el != null && !el.hidden && el.getClientRects().Count > 0) bot = Math.min(bot, el.getBoundingClientRect().top); } // 고정 위치라 offsetParent 가 없다
            // 무기 슬롯과 스킬 슬롯 사이 가운데가 비어 있으면 그 줄까지 내려서 기체 발밑을 가리지 않는다
            var rk = S("rack")?.getBoundingClientRect(); var sk = S("skills")?.getBoundingClientRect(); double pw = panel.offsetWidth, need = (pw != 0 ? pw : 220) * z / 2 + 14;
            if (bot < innerHeight && sk is { width: not 0 } s && s.left - innerWidth / 2 > need && innerWidth / 2 - (rk?.right ?? 0) > need) st.setProperty("--tut-bot", "10px");
            else if (bot < innerHeight) st.setProperty("--tut-bot", $"{str(Math.round((innerHeight - bot + 10) / z))}px"); else st.removeProperty("--tut-bot");
            var hp = box("hpbox"); var side = box("side"); var xp = box("xprow");
            if (compact && hp is { } H && side is { } D && D.left - H.right > 280)
            {
                st.setProperty("--tut-top", $"{str(Math.round((xp?.bottom ?? 0) + 4))}px");
                st.setProperty("--tut-x", $"{str(Math.round((H.right + D.left) / 2))}px");
                st.setProperty("--tut-w", $"{str(Math.round(D.left - H.right - 12))}px");
                return;
            }
            double top = 0;
            foreach (var id in (string[])["roombox", "boss"]) { var r = box(id); if (r != null) top = Math.max(top, r.Value.bottom); }
            foreach (var k in (string[])["--tut-x", "--tut-w"]) st.removeProperty(k);
            if (top != 0) st.setProperty("--tut-top", $"{str(Math.round(top + 10))}px"); else st.removeProperty("--tut-top");
        }

        // ---- 게임에 걸기 ----
        {
            var orig = g.startRun; g.startRun = (S) =>
            {
                g.rookieRun = life().runs < 2;
                g.trainingRun = replay;
                orig(S);
                tipQ = []; tipNow = null; tipEl.hidden = true; panel.hidden = true; glow(null);
                if (life().runs >= 2) foreach (var id in FEATS.keys) unlock(id); // 세 번째 출격부터는 아직 못 본 기능도 전부
                if (replay) begin(); // 처음 하는 사람은 훈련 대신 오프닝(prologue.js)에서 손으로 익힌다
            };
        }
        {
            var orig = g.toHangar; g.toHangar = () =>
            {
                tut = null; replay = false; glow(null); panel.hidden = tipEl.hidden = true; tipQ = []; tipNow = null;
                orig();
                // 첫 출격을 마치고 돌아오면 격납고 고급 탭이 열린다
                if (feat["hangar"] == 0 && life().runs > 0) { feat["hangar"] = 1; store.set("feat", feat); g.ui.toast("새 탭 4개 열림", "i_star"); }
            };
        }
        // 깊이에 맞춰 기능 해금 (방에 들어선 순간)
        { var orig = rooms.enter; rooms.enter = (reward, entrySide, op, zone) => { orig(reward, entrySide, op, zone); foreach (var id in FEATS.keys) if (feat[id] == 0 && rooms.depth >= FEATS[id].depth) unlock(id); }; }
        { var orig = rooms.update; rooms.update = (dt) => { orig(dt); if (tut != null && g.state == "play") step(dt); }; }
        { var orig = g.addXp; g.addXp = (v) => { orig(v); if (cur()?.id == "grow") tut.n++; }; }
        { var orig = g.pick; g.pick = (i) => { bool ok = g.state == "levelup" && g.choices != null && i >= 0 && i < g.choices.Count && g.choices[i] != null; orig(i); if (tut != null && ok) tut.cardDone = true; }; }
        { var orig = g.weapons.special; g.weapons.special = () => { orig(); if (tut != null) tut.special = true; }; }
        { var orig = g.offerCards; g.offerCards = (kind, title) => { orig(kind, title); if (g.choices?.some((c) => c.kind == "evolve" || c.isEvo) == true) tip("evo"); }; }
        // 원본의 감싼 함수는 돌려주는 값이 없다 (undefined). 그래서 부르는 쪽(enemies 의 정예 정비 포인트, midbosses 의 상자)은 떨어뜨렸어도 늘 '못 떨어뜨림' 으로 본다. 그대로 둔다
        { var orig = g.pickups.salvage; g.pickups.salvage = (kind, id, x, z, src, big) => { int n = g.pickups.parts.Count; orig(kind, id, x, z, src, big); if (g.pickups.parts.Count > n) tip("salvage"); return false; }; }
        { var orig = g.pickups.drop; g.pickups.drop = (kind, x, z) => { orig(kind, x, z); if (kind == "crate") tip("crate"); }; }
        { var orig = en.spawnMid; en.spawnMid = (kind, x, z) => { var m = orig(kind, x, z); tip("mid"); return m; }; }
        { var orig = rooms.openDoors; rooms.openDoors = () => { orig(); tip("door"); }; }
        { var orig = p.addOd; p.addOd = (v) => { bool was = p.od >= 1; orig(v); if (!was && p.od >= 1) tip("od"); }; }

        // 매 프레임: 보일지 말지, 팁 시간
        {
            var orig = g.update; g.update = (dt) =>
            {
                orig(dt);
                bool live = g.state == "play" || g.state == "levelup" || g.state == "install" || g.state == "transition";
                if (tut != null)
                {
                    panel.hidden = !live;
                    // 레벨 업 카드가 떠 있으면 카드 안내로 바꾸고 아래로 내림
                    bool card = g.state == "levelup";
                    if (card != panel.classList.contains("low"))
                    {
                        panel.classList.toggle("low", card);
                        if (card) { q(".tt").textContent = CARD.title; q("p").textContent = CARD.text; q(".tk").innerHTML = keyLine(CARD); q(".tb").hidden = true; glow(null); }
                        else if (cur() != null) show(cur(), tut.i);
                    }
                }
                replayBtn.hidden = g.state != "hangar";
                if (live && ++frameN % 20 == 1) layout();
                if (!live) { tipEl.hidden = true; if (tut == null) panel.hidden = true; return; }
                // 팁은 한 번에 하나, 훈련 안내(완료 표시 포함)가 떠 있으면 기다린다
                //  카드 화면에서는 진화 팁만 (카드 아래에), 나머지는 카드를 고른 뒤로 미룬다
                bool cards = g.state == "levelup";
                tipEl.classList.toggle("low", cards);
                if (cards)
                {
                    if (tipNow != "evo" && tipQ.includes("evo")) { if (tipNow != null) tipQ.unshift(tipNow); tipQ = tipQ.filter((t) => t != "evo"); showTip("evo"); }
                    tipEl.hidden = tipNow != "evo";
                    if (tipNow == "evo" && (tipT -= dt) <= 0) tipNow = null;
                    return;
                }
                if (tipNow == "door" && g.rooms.phase == "fight") tipT = 0; // 다음 방 싸움이 시작되면 출구 안내는 치운다
                if (tipNow != null && (tipT -= dt) <= 0) { if (has(TIPS[tipNow].btn)) glow(null); tipNow = null; }
                if (tipNow == null && tipQ.Count > 0 && panel.hidden && S("intro").hidden) showTip(tipQ.shift());
                tipEl.hidden = tipNow == null;
            };
        }

        // 테스트용: game.tutorial.reset() 후 출격하면 처음부터
        g.tutorial = new TutorialApi
        {
            isActive = () => tut != null,
            getStep = () => cur()?.id,
            replay = () => { replay = true; g.startRun(); },
            reset = () => { store.set("tutorial", 0); store.set("tips", new Obj<double>()); tips.clear(); },
            skip = () => finish(true),
            feat = feat, // 해금 상태 (읽기용). 새로 시작하는 사람으로 보려면 저장을 지우고 다시 켜기
        };
        applyLocks();
    }
}
