// 격납고: 부위 탭, 부품 칸(3D 썸네일), 능력치 막대, 설명 칸, 드래그로 돌리기, 기록 줄. game/ui.js 이식 (Ui.cs 참고)
using static MechaScrap.Archetypes;
using static MechaScrap.Chips;
using static MechaScrap.Dom;
using static MechaScrap.Icons;
using static MechaScrap.MetaMod;
using static MechaScrap.Parts;
using static MechaScrap.Player;
using static MechaScrap.Progress;
using static MechaScrap.Runhooks;
using static MechaScrap.Weapons;

namespace MechaScrap;

public partial class Ui
{
    // ---- 격납고: 부품마다 3D 썸네일 ----
    string thumb(string kind, string id) => game.thumbs.get($"h-{kind}-{id}-{game.selection.paint}", () => partPreview(kind, id, game.selection.paint), size: 52, dots: 26, yaw: kind == "weapon" ? Math.PI / 2 + 0.4 : null);
    // 도색 칸: 색 견본 대신 그 색을 칠한 어깨와 가슴을 보여 준다
    string paintPic(string id) => game.thumbs.get($"h-coat-{id}", () => partPreview("frame", "standard", id), size: 60, dots: 30);
    static string swatch(string id) { var P = PAINTS[id]; return $"linear-gradient(135deg, {css(P.main)} 50%, {css(P.sub)} 50%)"; }
    // 부품 칸: 그림 + 이름(두 줄까지). chip = 그림 위 왼쪽 위 표시 (잠김 가격, 업적)
    static Element opt(string name, bool pressed, Action onClick, string img, string sw, Action<bool> onHover, string chip = "")
    {
        var b = document.createElement("button");
        b.type = "button"; b.className = "opt";
        b.setAttribute("aria-pressed", pressed ? "true" : "false");
        b.innerHTML = $"{(!string.IsNullOrEmpty(img) ? $"<img class=\"px-img\" alt=\"\" src=\"{img}\">" : $"<i class=\"sw\" style=\"background:{sw}\"></i>")}<b>{name}</b>{chip}";
        b.addEventListener("click", onClick);
        if (onHover != null) { b.addEventListener("pointerenter", (e) => { if (e.pointerType == "mouse") onHover(true); }); b.addEventListener("pointerleave", () => onHover(false)); }
        return b;
    }
    // 부위 탭 (부품이 많아져서 머리/프레임도 5열)
    sealed class Tab { public string key, label; public Func<string, string> name, desc; public List<string> ids; public bool arch, pilot, threat, research; }   // name, desc: table[id].name / .desc
    static readonly List<Tab> TABS =
    [
        new() { key = "arch", label = "계열", name = (id) => ARCHETYPES[id].name, ids = ARCH_IDS, arch = true },
        new() { key = "head", label = "머리", name = (id) => HEADS[id].name, desc = (id) => HEADS[id].desc, ids = HEADS.keys },
        new() { key = "frame", label = "프레임", name = (id) => FRAMES[id].name, desc = (id) => FRAMES[id].desc, ids = FRAMES.keys },
        new() { key = "legs", label = "다리", name = (id) => LEGS[id].name, desc = (id) => LEGS[id].desc, ids = LEGS.keys },
        new() { key = "weapon", label = "주무장", name = (id) => WEAPONS[id].name, desc = (id) => WEAPONS[id].desc, ids = [.. HANGAR_WEAPONS] },
        new() { key = "paint", label = "도색", name = (id) => PAINTS[id].name, ids = [.. HANGAR_PAINTS, .. SPECIAL_PAINTS, .. REWARD_PAINTS] },
        new() { key = "pilot", label = "파일럿", name = (id) => PILOTS[id].name, ids = PILOTS.keys, pilot = true },
        new() { key = "threat", label = "위협", name = (id) => THREATS[id].name, ids = THREATS.keys, threat = true },
        new() { key = "research", label = "연구", name = (id) => RESEARCH[id].name, desc = (id) => RESEARCH[id].desc, ids = RESEARCH.keys, research = true },
    ];
    // 첫 출격 전에는 고를 게 적게: 고급 탭은 첫 출격을 마치면 열린다 (tutorial.js game.featOn)
    static readonly Obj<string> ADV_TABS = new() { ["arch"] = "기체 계열마다 시작 장비와 규칙이 달라요", ["pilot"] = "파일럿마다 장점과 단점이 있어요", ["threat"] = "적을 강하게 만들고 고철을 더 받는 설정", ["research"] = "모은 고철로 기체를 영구 강화해요" };
    bool tabLocked(string key) => ADV_TABS.has(key) && game.featOn?.Invoke("hangar") == false;
    string tab, confirmKey;
    // 업적 보상으로만 열리는 것: 어느 업적인지
    static Achievement achFor(string kind, string id) => ACHIEVEMENTS.find((a) => a.reward.kind == kind && a.reward.id == id);
    static string pips(int max, int lv) => rep(max, (i) => $"<i class=\"{(i < lv ? "on" : "")}\"></i>");
    static string descOf(Tab T, string id) => T.key == "weapon" ? (id == "missile" ? "어깨 자동 사격 + 주먹 3단 콤보" : WEAPONS[id].desc) : T.key == "paint" ? "기체 색상" : T.desc(id);
    // 능력치 막대: 모든 조합의 최소~최대 기준
    static readonly (string name, string ic, Func<Stats, double> get, Func<double, Stats, string> fmtv)[] STAT_DEFS =
    [
        ("내구", "i_hp", (s) => s.maxHp, (v, s) => str(v)),
        ("기동", "i_speed", (s) => s.speed, (v, s) => toFixed(v, 1)),
        ("장갑", "i_shield", (s) => s.armor, (v, s) => str(v)),
        ("화력", "i_dmg", (s) => s.dmgMul, (v, s) => $"×{toFixed(v, 2)}"),
        ("치명", "i_range", (s) => s.crit, (v, s) => $"{str(Math.round(v * 100))}%"),
        ("대시", "i_dash", (s) => s.dashCharges + 1 / s.dashCd, (v, s) => $"×{str(s.dashCharges)}"),
    ];
    readonly double[][] range = [.. STAT_DEFS.map((_) => new double[] { double.PositiveInfinity, double.NegativeInfinity })];
    // 파일럿과 위협(취약 프레임)까지 반영한 출격 능력치
    Stats statsOf(Selection sel, string pilot = null) => applyStatMods(applyStatMods(computeStats(new Loadout { legs = sel.legs, frame = sel.frame, head = sel.head }, new Ups()), runMods(game.meta.threatSel, pilot ?? game.meta.pilot).stats), archStatMods(sel.arch));
    void renderStats(Selection preview, string previewPilot = null)
    {
        var cur = statsOf(game.selection); var pv = preview != null || !string.IsNullOrEmpty(previewPilot) ? statsOf(preview ?? game.selection, !string.IsNullOrEmpty(previewPilot) ? previewPilot : game.meta.pilot) : null;
        S("statline").innerHTML = STAT_DEFS.map((D, i) =>
        {
            double lo = range[i][0], hi = range[i][1]; double k(double v) => Math.max(4, Math.min(100, 15 + 85 * ((v - lo) / (hi - lo != 0 ? hi - lo : 1))));
            double v = D.get(cur), w = pv != null ? D.get(pv) : v;
            string cls = pv != null && w > v + 1e-6 ? "up" : pv != null && w < v - 1e-6 ? "down" : "";
            // 바뀌면: 겹치는 만큼은 평소 색, 늘거나 줄어드는 몫만 초록/빨강 칸으로
            double @base = Math.min(k(v), k(w)); string bar = cls != "" ? $"<em style=\"width:{str(@base)}%\"></em><em class=\"d {cls}\" style=\"left:{str(@base)}%;width:{str(Math.max(3, Math.abs(k(w) - k(v))))}%\"></em>" : $"<em style=\"width:{str(k(w))}%\"></em>";
            return $"<div class=\"sbar{(cls != "" ? " ch" : "")}\"><span>{icon(D.ic, 1)}{D.name}</span><i>{bar}</i><b class=\"{cls}\">{D.fmtv(w, pv ?? cur)}{(cls == "up" ? "▲" : cls == "down" ? "▼" : "")}</b></div>";
        }).join("");
    }
    // ---- 부위 이름표: 기체 오른쪽에 세로로 늘어놓고 선으로 연결 ----
    //  (원본의 CALL, callEls 는 표만 남아 있고 쓰는 곳이 없다. 자리 계산은 그대로 옮겨 둔다)
    internal static readonly (string key, string lbl, int side, Func<Mech, Player, V3> at)[] CALL =
    [
        ("head", "머리", 1, (m, p) => m.head.worldPosition()),
        ("weapon", "주무장", 1, (m, p) => m.slotNodes[(p.loadout.weapons.length > 0 ? p.loadout.weapons[0].slot : null) ?? "armR"].worldPosition()),
        ("frame", "몸통", -1, (m, p) => v3add(m.upper.worldPosition(), [0, 0.25, 0])),
        ("legs", "다리", -1, (m, p) => { var r = m.root.worldPosition(); return [r[0], r[1] + m.hip * 0.45, r[2]]; }),
    ];
    static V3 v3add(V3 a, V3 b) => [a[0] + b[0], a[1] + b[1], a[2] + b[2]];
    // 격납고 배율: 다른 화면(uiz)보다 덜 키운다 (1600x900 → 1.3). page.html 의 --hz
    double hz = 1; DomRect? hangRect; // 격납고 판 위치 (화면 크기나 탭이 바뀌면 다시 잰다)
    void hangLayout() { hz = Math.max(1, Math.round(uiz * 0.8 * 10) / 10); document.documentElement.style.setProperty("--hz", hz); hangRect = null; }
    void drawCallouts(Game g)
    {
        var m = g.player.mech; double dpr = g.engine.dpr;
        if (m == null) return;
        double[] P(V3 pt) { var s = g.project(pt); return s != null ? [s[0] / dpr, s[1] / dpr] : null; }
        var c0 = P([0, 0, 0]);
        if (c0 == null) return;
        // 카메라가 기체를 판 오른쪽 남은 공간 가운데로 옮길 수 있게 판이 가린 몫을 알려 준다
        if (hangRect == null && !S("hangar").hidden) hangRect = S("hangar").querySelector(".modal").getBoundingClientRect();
        g.hangarInset = hangRect is { } h0 ? Math.min(0.6, h0.right / innerWidth) : 0;
        // 돌려 보기 안내: 발밑과 받침 고리(반지름 2) 앞쪽 끝 사이. 세로 화면이면 아래쪽 판에 가리지 않게 (turnhint 는 zoom 이 걸려 있어서 px 를 hz 로 나눈다)
        double foot = c0[1];
        for (int i = 0; i < 8; i++) { var r = P([Math.cos(i * Math.PI / 4) * 2.1, 0, Math.sin(i * Math.PI / 4) * 2.1]); if (r != null) foot = Math.max(foot, r[1]); }
        var th = S("turnhint"); bool tall = hangRect != null && innerHeight > innerWidth; var hr = hangRect ?? default;
        if (th.firstChild == null) th.innerHTML = $"{icon("i_turn", 2)}돌려 보기";
        // 세로 화면은 받침이 판에 가려 자리가 없으니 판 왼쪽 위 모서리에
        th.style.left = $"{str(Math.round((tall ? hr.left : c0[0]) / hz))}px";
        th.style.top = $"{str(Math.round(tall ? (hr.top - 34 * hz) / hz : Math.min(c0[1] + (foot - c0[1]) * 0.62, innerHeight - 36 * hz) / hz))}px";
    }
    string trying; // 입어보는 중인 잠긴 도색
    void tryOn(string id) { trying = id; game.setSelection(game.selection, id); game.sfx.play("clank"); }
    void setTab(string key) { tab = key; if (trying != null) { trying = null; game.setSelection(game.selection); } renderHangar(); }

    sealed class Drag { public int id; public double x, turn, lx, lt, v; }
    void startHangar()
    {
        tab = tabLocked("arch") ? "weapon" : "arch"; confirmKey = null;
        foreach (var l in LEGS.keys) foreach (var f in FRAMES.keys) foreach (var h in HEADS.keys)
        {
            var st = computeStats(new Loadout { legs = l, frame = f, head = h }, new Ups());
            for (int i = 0; i < STAT_DEFS.Length; i++) { double v = STAT_DEFS[i].get(st); range[i][0] = Math.min(range[i][0], v); range[i][1] = Math.max(range[i][1], v); }
        }
        hangLayout();
        addEventListener("resize", hangLayout);

        // ---- 격납고에서 드래그로 기체 돌리기 ----
        {
            var cv = S("view");
            Drag drag = null;
            cv.addEventListener("pointerdown", (e) =>
            {
                if (game.state != "hangar") return;
                drag = new Drag { id = e.pointerId, x = e.clientX, turn = game.turn ?? 0.6, lx = e.clientX, lt = now(), v = 0 };
                game.turnDrag = true; game.turnVel = 0; S("turnhint").hidden = true;
                cv.setPointerCapture(e.pointerId); cv.classList.add("grabbing");
            });
            cv.addEventListener("pointermove", (e) =>
            {
                if (drag == null || e.pointerId != drag.id) return;
                game.turn = drag.turn + (e.clientX - drag.x) * 0.012;
                double t = now(), dtm = Math.max(1, t - drag.lt);
                drag.v = drag.v * 0.6 + ((e.clientX - drag.lx) * 0.012 / (dtm / 1000)) * 0.4;
                drag.lx = e.clientX; drag.lt = t;
            });
            void end(DomEvent e)
            {
                if (drag == null || e.pointerId != drag.id) return;
                game.turnDrag = false; game.turnVel = now() - drag.lt < 80 ? Math.max(-8, Math.min(8, drag.v)) : 0;
                drag = null; cv.classList.remove("grabbing");
            }
            cv.addEventListener("pointerup", end); cv.addEventListener("pointercancel", end);
        }
    }

    // 다시 그려도 부품 목록의 스크롤 위치는 그대로, 탭을 바꾸면 고른 부품이 보이게 가운데로
    string shownTab;
    void renderHangar()
    {
        var box = S("opts"); bool same = tab == shownTab; double top = box.scrollTop;
        buildHangar();
        hangRect = null;
        // 칸에는 이름 글자를 안 보이니 title/aria-label 로
        foreach (var b in box.querySelectorAll(".opt")) { b.dataset["n"] = box.dataset["n"]; var n = b.querySelector("b")?.textContent; if (!string.IsNullOrEmpty(n)) { b.setAttribute("aria-label", n); if (b.title == "") b.title = n; } }
        if (same) { box.scrollTop = top; return; }
        shownTab = tab;
        var on = box.querySelector("[aria-pressed=\"true\"]");
        box.scrollTop = on != null ? Math.max(0, on.offsetTop - (box.clientHeight - on.offsetHeight) / 2) : 0;
    }
    void buildHangar()
    {
        var sel = game.selection;
        renderRecord();
        void set(string k, string v) { trying = null; var s = game.selection.copy(); s[k] = v; game.setSelection(s); renderHangar(); }
        // 탭: 지금 장착한 부품 그림 + 부위 이름 (장착 부품 이름은 아래 설명 칸에)
        var tabs = S("tabs"); tabs.innerHTML = "";
        var M = game.meta;
        foreach (var T0 in TABS)
        {
            var b = document.createElement("button");
            b.type = "button"; b.className = "tab"; b.setAttribute("role", "tab"); b.setAttribute("aria-selected", T0.key == tab ? "true" : "false");
            var id = sel[T0.key];
            void face(string img, string text) { b.innerHTML = $"{img}<span>{T0.label}</span>"; b.setAttribute("aria-label", $"{T0.label}: {text}"); b.title = $"{T0.label}: {text}"; }
            static string im(string src) => $"<img class=\"px-img\" alt=\"\" src=\"{src}\">";
            if (tabLocked(T0.key)) { face(im(pixURL("lock", 4)), "잠김: 첫 출격을 마치면 열려요"); b.classList.add("locked"); }
            else if (T0.arch) face(im(pixURL(ARCHETYPES[archOf(sel)].icon, 4)), ARCHETYPES[archOf(sel)].name);
            else if (T0.research) face(im(pixURL("power", 4)), $"고철 {str(M.scrap)}");
            else if (T0.pilot) face(im(pixURL(PILOTS[M.pilot].icon, 4)), PILOTS[M.pilot].name);
            else if (T0.threat) face(im(pixURL(M.threatOpen ? "elite" : "lock", 4)), M.threatOpen ? $"{str(M.threat)}점" : "잠김");
            else if (T0.key == "paint") face($"<i class=\"sw\" style=\"background:{swatch(id)}\"></i>", PAINTS[id].name);
            else face(im(thumb(T0.key, id)), T0.name(id));
            b.addEventListener("click", () => { if (tabLocked(T0.key)) toast($"{T0.label} 탭은 첫 출격을 마치면 열려요"); setTab(T0.key); });
            tabs.appendChild(b);
        }
        var T = TABS.find((t) => t.key == tab); var box = S("opts");
        box.className = "opts"; box.dataset["n"] = ((char)(65 + TABS.indexOf(T))).ToString();
        box.innerHTML = "";
        S("scrapline").innerHTML = $"{icon("i_gear", 2)}{str(M.scrap)}"; S("scrapline").title = "고철";
        // 설명 칸: 제목 + 아이콘 칩 (전체 글은 툴팁으로)
        void desc(string title, string text, List<string[]> chips = null) { chips ??= chipify(text); S("tabdesc").firstChild.textContent = title; S("tabdesc").lastChild.innerHTML = chipRow(chips); S("tabdesc").title = text; }
        if (tabLocked(T.key)) { desc($"{T.label}: 잠김", "첫 출격 뒤에 열림"); renderStats(null); return; }
        List<string[]> lockText(string kind, string id) { var a = achFor(kind, id); return a != null ? [["lock", a.desc, "bad"]] : [["lock", $"고철 {str(M.price(kind, id))}", "bad"]]; }
        void showDesc(string id)
        {
            if (T.research) { int lv = M.level(id); var R = RESEARCH[id]; desc(R.name, R.desc, [.. chipify(R.desc), lv >= R.max ? ["i_ok", "완료"] : ["i_gear", str(researchCost(id, lv))]]); return; }
            if (T.pilot) { var P = PILOTS[id]; bool flaw = !string.IsNullOrEmpty(P.flaw); var t = $"{P.perk}{(flaw ? $", {P.flaw}" : "")}"; desc($"{P.role} {P.name}", t, [.. M.isUnlocked("pilot", id) ? [] : lockText("pilot", id), .. flaw ? chipify(t) : [["i_ok", "균형형"]]]); return; }
            if (T.threat)
            {
                var best = M.bestThreat >= 0 ? $"최고 격파 {str(M.bestThreat)}점" : "아직 격파 기록 없음";
                if (!M.threatOpen) { desc("위협 등급", "최종 보스를 한 번 격파하면 열려요. 적을 강하게 만들수록 고철 보상이 늘어나요.", [["lock", "최종 보스 1회 격파", "bad"], ["i_gear", "고철 증가"]]); return; }
                if (string.IsNullOrEmpty(id)) { desc($"위협 {str(M.threat)}점", $"누를 때마다 단계가 올라가요. {best}", [["i_gear", $"×{toFixed(threatScrapMul(M.threat), 1)}"], ["trophy", best]]); return; }
                var H = THREATS[id]; int lv = M.threatRank(id);
                desc($"{H.name} {lv}/{H.max}", best, [[H.icon, H.desc(Math.max(1, lv)), "bad"], ["i_warn", $"위협 +{H.pts}"], ["i_gear", $"×{toFixed(threatScrapMul(M.threat), 1)}"]]);
                return;
            }
            List<string[]> tail = T.key == "weapon" ? [["i_dmg", SHORT[id]], .. EVOLUTIONS[id] != null ? new string[][] { ["i_star", EVO_SHORT[id]] } : []]
                : T.key == "paint" ? (PAINTS[id].fx != null ? [["i_star", PAINTS[id].fx.id > 2 ? "움직이는 무늬" : "특수 무늬"]] : []) : chipify(descOf(T, id));
            desc(T.name(id), descOf(T, id), [.. M.isUnlocked(T.key, id) ? [] : lockText(T.key, id), .. tail]);
        }
        if (T.arch)
        {
            var cur = archOf(sel);
            void showA(string id) { var A = ARCHETYPES[id]; bool lck = !archUnlocked(game, id); desc($"{A.name} 계열: {A.rule}", $"{A.ruleDesc}. 시작 장비: {A.kitText}. 단점: {A.flaw}", [.. lck ? new string[][] { ["lock", A.unlock.text, "bad"] } : [], .. A.chips, .. chipify(A.flaw)]); }
            foreach (var id in T.ids)
            {
                var A = ARCHETYPES[id]; bool locked = !archUnlocked(game, id);
                var el = opt(A.name, cur == id, () =>
                {
                    if (locked) { showA(id); toast($"{A.unlock.text}하면 열려요"); return; }
                    set("arch", id);
                }, pixURL(A.icon, 5), null, (on) => showA(on ? id : cur), locked ? $"<span class=\"chip\">{LOCK_SVG}{A.unlock.chip}</span>" : $"<span class=\"chip rule\">{A.rule}</span>");
                if (locked) el.classList.add("locked", "reward");
                box.appendChild(el);
            }
            showA(cur);
            renderStats(null);
            return;
        }
        if (T.pilot)
        {
            foreach (var id in T.ids)
            {
                var P = PILOTS[id]; bool locked = !M.isUnlocked("pilot", id);
                var el = opt(P.name, M.pilot == id, () =>
                {
                    if (locked) { showDesc(id); toast($"업적 '{achFor("pilot", id).name}'을 달성하면 합류해요"); return; }
                    M.setPilot(id); renderHangar();
                }, pixURL(P.icon, 5), null, (on) => { renderStats(null, on ? id : null); showDesc(on ? id : M.pilot); }, locked ? $"<span class=\"chip\">{LOCK_SVG}업적</span>" : "");
                if (locked) el.classList.add("locked", "reward");
                box.appendChild(el);
            }
            showDesc(M.pilot);
            renderStats(null);
            return;
        }
        if (T.threat)
        {
            foreach (var id in T.ids)
            {
                var H = THREATS[id]; int lv = M.threatRank(id);
                var b = document.createElement("button");
                b.type = "button"; b.className = "opt lv" + (M.threatOpen ? "" : " locked cant");
                b.setAttribute("aria-pressed", lv > 0 ? "true" : "false");
                b.innerHTML = $"<img class=\"px-img\" alt=\"\" src=\"{pixURL(H.icon, 4)}\"><span class=\"rlv\">{pips(H.max, lv)}</span><b>{H.name}</b><span class=\"chip{(lv != 0 ? " on" : "")}\">{(M.threatOpen ? (lv != 0 ? $"+{lv * H.pts}점" : "끔") : LOCK_SVG)}</span>";
                b.addEventListener("click", () =>
                {
                    if (!M.threatOpen) { showDesc(id); toast("최종 보스를 한 번 격파하면 열려요"); return; }
                    M.cycleThreat(id); game.sfx.play("clank"); renderHangar(); showDesc(id);
                });
                b.addEventListener("pointerenter", () => showDesc(id));
                box.appendChild(b);
            }
            showDesc(null);
            renderStats(null);
            return;
        }
        if (T.research)
        {
            box.className = "opts";
            foreach (var id in T.ids)
            {
                var R = RESEARCH[id]; int lv = M.level(id); bool done = lv >= R.max; double cost = researchCost(id, lv);
                var b = document.createElement("button");
                b.type = "button"; b.className = "opt lv" + (done ? "" : M.scrap < cost ? " cant" : "");
                b.setAttribute("aria-pressed", done ? "true" : "false");
                b.innerHTML = $"<img class=\"px-img\" alt=\"\" src=\"{pixURL(R.icon, 4)}\"><span class=\"rlv\">{pips(R.max, lv)}</span><b>{R.name}</b><span class=\"chip{(done ? " on" : "")}\">{(done ? "완료" : str(cost))}</span>";
                b.addEventListener("click", () =>
                {
                    if (!done && confirmKey != "r" + id) { confirmKey = "r" + id; showDesc(id); toast(M.scrap >= cost ? $"한 번 더 누르면 연구 (고철 {str(cost)})" : $"고철이 부족해요 ({str(cost)} 필요)"); return; }
                    confirmKey = null;
                    if (M.research(id)) { game.sfx.play("clank"); game.setSelection(game.selection); } else game.sfx.play("hurt", vol: 0.4);
                    renderHangar(); showDesc(id);
                });
                b.addEventListener("pointerenter", () => showDesc(id));
                box.appendChild(b);
            }
            showDesc(T.ids[0]);
            renderStats(null);
            return;
        }
        // 잠긴 부품: 회색 + 가격. 누르면 고철로 해금
        Action pick(string id) => () =>
        {
            if (T.key == "paint" && !M.isUnlocked("paint", id) && trying != id) tryOn(id);
            var ach = M.price(T.key, id) == 0 ? achFor(T.key, id) : null;
            if (!M.isUnlocked(T.key, id) && ach != null) { showDesc(id); toast($"업적 '{ach.name}'을 달성하면 열려요"); return; }
            if (!M.isUnlocked(T.key, id))
            {
                // 실수로 쓰지 않게: 처음 누르면 안내, 한 번 더 누르면 해금
                if (confirmKey != T.key + id) { confirmKey = T.key + id; showDesc(id); toast(T.key == "paint" && M.scrap < M.price(T.key, id) ? "입어보는 중" : M.scrap >= M.price(T.key, id) ? $"한 번 더 누르면 해금 (고철 {str(M.price(T.key, id))})" : $"고철이 부족해요 ({str(M.price(T.key, id))} 필요)"); return; }
                confirmKey = null;
                if (!M.unlock(T.key, id)) { game.sfx.play("hurt", vol: 0.4); toast($"고철이 부족해요 ({str(M.price(T.key, id))} 필요)"); return; }
                game.sfx.play("clank"); toast($"{T.name(id)} 해금!");
            }
            set(T.key, id);
        };
        foreach (var id in T.ids)
        {
            void hover(bool on) { Selection s = null; if (on) { s = sel.copy(); s[T.key] = id; } renderStats(s); showDesc(on ? id : sel[T.key]); }
            bool locked = !M.isUnlocked(T.key, id); double price = M.price(T.key, id); string chip = locked ? $"<span class=\"chip\">{LOCK_SVG}{(price != 0 ? str(price) : "업적")}</span>" : "";
            var el = T.key == "paint"
                ? opt(PAINTS[id].name, sel.paint == id, pick(id), paintPic(id), null, (on) => showDesc(on ? id : sel.paint), chip)
                : opt(T.name(id), sel[T.key] == id, pick(id), thumb(T.key, id), null, T.key == "weapon" ? (on) => showDesc(on ? id : sel.weapon) : hover, chip);
            if (T.key == "paint") el.classList.add("coat");
            if (locked) { el.classList.add("locked", price != 0 ? "buy" : "reward"); if (M.scrap < price) el.classList.add("cant"); el.title = $"{T.name(id)}: {(price != 0 ? $"고철 {str(price)}으로 해금" : "업적 보상")}"; }
            box.appendChild(el);
        }
        showDesc(sel[T.key]);
        renderStats(null);
    }
    /// sel.arch || 'striker'
    static string archOf(Selection sel) => !string.IsNullOrEmpty(sel.arch) ? sel.arch : "striker";
    // 격납고 아랫줄: 최고 기록 + 업적 버튼 + 출격 버튼의 위협 표시
    void renderRecord()
    {
        var b = game.best; var M = game.meta;
        // 최고 기록: 그림 + 숫자만 (위협 등급 > 보스 격파 > 돌파한 방)
        string[] best = M.bestThreat > 0 ? ["i_warn", $"위협 {str(M.bestThreat)}"] : b.win ? ["i_skull", "보스 격파"] : b.depth != 0 ? ["i_door", $"방 {b.depth}"] : null;
        S("besttext").innerHTML = best != null ? $"<span title=\"최고 기록\">최고 {icon(best[0], 2)}{best[1]}</span>" : "";
        S("achbtn").innerHTML = $"{icon("trophy", 2)}<span>{M.achCount}/{ACHIEVEMENTS.length}</span>"; S("achbtn").title = "업적"; S("achbtn").setAttribute("aria-label", $"업적 {M.achCount}/{ACHIEVEMENTS.length}"); S("achbtn").classList.add("icb");
        var go = game.resume.load() != null ? "새 판" : "출격";
        S("launch").innerHTML = M.threat != 0 ? $"{go}<small>위협 {str(M.threat)}</small>" : go;
    }
}
