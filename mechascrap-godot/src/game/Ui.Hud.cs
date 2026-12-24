// 매 프레임의 화면: 알림, HUD, 무기 칸, 문과 작전 목표 표지. game/ui.js 이식 (Ui.cs 참고)
using static MechaScrap.Dom;
using static MechaScrap.Icons;
using static MechaScrap.Ops;
using static MechaScrap.Parts;
using static MechaScrap.Player;
using static MechaScrap.Rooms;
using static MechaScrap.Upgrades;
using static MechaScrap.Weapons;

namespace MechaScrap;

public partial class Ui
{
    static readonly string[] EDGE3 = ["rack", "tut", "tuttip"], EDGE2 = ["rack", "tuttip"], LOW5 = ["rack", "skills", "tut", "tuttip", "dashbtn"];

    public void frame(Game g)
    {
        const double dt = 1 / 60.0;
        tickFeed(dt);
        if (g.frame % 60 == 0 && !S("boss").hidden && document.documentElement.classList.contains("ui-narrow")) fitBoss(); // 처치 수 자릿수가 늘면 다시
        bannerAge += dt;
        if (bannerT > 0 && (bannerT -= dt) <= 0) S("banner").hidden = true;
        if (bannerQ.length > 0 && (bannerT <= 0 || bannerAge > 0.9)) showBanner(bannerQ.shift());
        // 배너는 HUD(보스 체력 막대 포함) 바로 밑. banner 는 zoom 이 걸려 있어서 px 를 uiz 로 나눈다
        if (bannerT > 0) { var bw = S("banner").getBoundingClientRect(); double hb = topEdge(EDGE3, bw.left, bw.right); S("banner").style.top = $"{str((hb + 8) / uiz)}px"; }
        if (toastT > 0 && (toastT -= dt) <= 0) S("toast").hidden = true;
        // 알림은 아래 줄(무기/스킬 슬롯, 오버드라이브 안내, 튜토리얼/팁) 위에 쌓는다. 없으면 CSS 기본 자리
        if (toastT > 0)
        {
            double b = innerHeight;
            foreach (var id in LOW5) { var el = S(id); if (el != null && !el.hidden && el.getClientRects().length > 0) { double t = el.getBoundingClientRect().top; if (t > innerHeight * 0.5) b = Math.min(b, t); } } // 폰은 무기 칸이 위에 있다
            S("toast").style.bottom = b < innerHeight ? $"{str((innerHeight - b + 8) / uiz)}px" : "";
        }
        // 알림 줄: 위쪽 판(보스 체력, 무기 칸이 위에 있는 폰)과 겹치지 않게 그 아래로
        if (feed.length > 0)
        {
            double ft = topEdge(EDGE3) + 6;
            // 띠 배너와 겹치면 배너 아래로 (배너가 사라져도 줄이 남아 있는 동안은 자리를 유지해 덜컹거리지 않게)
            if (bannerT > 0) { DomRect b = S("banner").getBoundingClientRect(), fr = S("feed").getBoundingClientRect(); if (fr.right > b.left && ft < b.bottom && ft + fr.height > b.top) feedPush = b.bottom + 4; }
            ft = Math.max(ft, feedPush);
            S("feed").style.top = $"{str(ft / uiz)}px";
        }
        else feedPush = 0;
        S("skip").hidden = g.state != "install";
        var s = g.engine.input.stick;
        S("stick").hidden = !s.active || g.state != "play";
        if (s.active)
        {
            S("stick").style.transform = $"translate({str(s.ox - 56)}px, {str(s.oy - 56)}px)";
            S("knob").style.transform = $"translate({str(s.x * 40)}px, {str(-s.y * 40)}px)";
        }
        S("callouts").hidden = g.state != "hangar";
        S("view").classList.toggle("grab", g.state == "hangar");
        var p = g.player;
        // 체력 30% 미만: 체력 막대 깜빡임 + 화면 가장자리 붉게
        bool low = g.state is "play" or "install" && p.hp > 0 && p.hp < p.stats.maxHp * 0.3;
        if (low != lowOn) { lowOn = low; S("hpbox").classList.toggle("low", low); S("lowhp").classList.toggle("on", low); }
        if (g.state == "hangar") { if (feed.length > 0) clearFeed(); drawCallouts(g); return; }
        drawDoors(g); drawPins(g); drawRack(g);
        var cb = S("combo");
        if (g.combo >= 5 && g.comboT > 0)
        {
            cb.hidden = false; cb.classList.remove("fade");
            if (cb.dataset["n"] != str(g.combo)) { cb.dataset["n"] = str(g.combo); cb.firstChild.textContent = str(g.combo); cb.classList.remove("pop"); _ = cb.offsetWidth; cb.classList.add("pop"); }
            cb.lastChild.style.width = $"{str(g.comboT / 1.6 * 100)}%";
            cb.style.setProperty("--heat", Math.min(1, g.combo / 150));
        }
        else if (!cb.classList.contains("fade")) cb.hidden = true;
        var hpW = $"{str(Math.max(0, p.hp / p.stats.maxHp) * 100)}%";
        S("hpfill").style.width = hpW; S("hplag").style.width = hpW;
        S("xpfill").style.width = $"{str(Math.min(1, g.xp / g.xpNeed) * 100)}%";
        double sp = g.weapons.specialT / p.stats.specialCd;
        S("sppip").style.height = $"{str(Math.max(0, sp) * 100)}%";
        S("spline").classList.toggle("ready", sp <= 0);
        S("spbtn").querySelector("i").style.height = $"{str(sp * 100)}%";
        var md = p.mode;
        if (S("modeline").dataset["m"] != md) { S("modeline").dataset["m"] = md; S("modeline").className = "sk " + md; S("modeicon").src = pixURL("i_" + md, 3); S("modebtnicon").src = pixURL("i_" + md, 3); S("modeline").title = MODES[md].name; }
        bool odOn = p.odT > 0, odFull = p.od >= 1 && !odOn;
        S("odpip").firstChild.style.height = $"{str((odOn ? p.odT / 8 : p.od) * 100)}%";
        S("odline").classList.toggle("full", odFull); S("odline").classList.toggle("on", odOn);
        S("odbtn").hidden = !coarse || !odFull || g.state != "play";
        var R = g.rooms; var oi = R.opInfo(); bool timed = oi == null && R.phase == "fight" && R.duration > 0;
        S("roomtime").hidden = !timed && oi == null;
        if (oi is { } o1) S("roomtime").firstChild.style.width = $"{str(o1.k * 100)}%";
        else if (timed) S("roomtime").firstChild.style.width = $"{str(Math.min(1, R.roomT / R.duration) * 100)}%";
        if ((frameN & 7) == 0)
        {
            bool done = oi == null && R.phase != "fight" && !string.IsNullOrEmpty(S("opicon").dataset["base"]);
            S("optext").textContent = oi is { } o2 ? o2.text : "";
            if (oi != null || done) { var want = pixURL(done ? "i_ok" : !string.IsNullOrEmpty(oi.Value.icon) ? oi.Value.icon : S("opicon").dataset["base"], 2); if (S("opicon").src != want) S("opicon").src = want; }
        }
        if (++frameN % 6 != 0) return;
        S("chipline").lastChild.textContent = g.chips.ToString(); S("chipline").hidden = !(g.chips > 0);
        S("hptext").textContent = $"{str(Math.max(0, Math.ceil(p.hp)))} / {str(Math.round(p.stats.maxHp))}";
        S("odkey").textContent = odOn ? str(Math.ceil(p.odT)) : "";
        S("xplv").textContent = $"LV {g.level}";
        S("kills").lastChild.textContent = str(g.stats.kills);
        S("spline").title = g.weapons.specialName;
        var wrap = S("pipwrap");
        if (wrap.children.length != p.stats.dashCharges) wrap.innerHTML = "<span class=\"pip\"><i></i></span>".repeat((int)p.stats.dashCharges);
        wrap.children.forEach((el, i) => { el.firstChild.style.width = i < p.charges ? "100%" : i == p.charges ? $"{str(p.chargeT / p.stats.dashCd * 100)}%" : "0%"; el.classList.toggle("full", i < p.charges); });
        S("shieldpip").hidden = p.stats.shieldCd == 0;
        S("shieldpip").classList.toggle("off", !p.shieldReady);
        S("dashline").classList.toggle("ready", p.charges > 0);
    }

    // 출구 문 위의 보상 표지 (하데스처럼 다음 방 보상을 미리 보여줌)
    // ---- 무기 슬롯 (아머드코어식): 장착 자리, 무기 그림, 레벨, 재장전 막대. 쏘는 순간 그 칸이 번쩍 ----
    static readonly List<string> MORDER = ["armR", "armL", "shR", "shL", "back", "hpR", "hpL"];
    sealed class RackEl { public Element el, bar, evo; public WeaponInst w; public string et; }
    string rackKey = ""; List<RackEl> rackEls = [];
    static readonly WeaponStats NOSTATS = new();
    void drawRack(Game g)
    {
        var box = S("rack"); bool on = g.state is "play" or "install";
        box.hidden = !on;
        if (!on) return;
        var ws = g.weapons.list.sorted((a, b) => MORDER.indexOf(a.slot) - MORDER.indexOf(b.slot));
        var key = ws.map((w) => $"{w.id}{w.level}{(w.evo ? "E" : "")}{w.slot}").join("|");
        if (key != rackKey)
        {
            rackKey = key; box.innerHTML = "";
            rackEls = ws.map((w) =>
            {
                var W = WEAPONS[w.id]; var c = W.color; var el = document.createElement("div");
                el.className = "rslot"; el.style.setProperty("--c", css(c));
                bool man = W.prefer == "arm" && w.slot.startsWith("arm");
                el.title = $"{weaponName(w)} Lv {w.level}";
                el.innerHTML = $"<div class=\"in\"><img class=\"px-img\" alt=\"{W.name}\" src=\"{cardImage(g, new Choice { kind = w.evo ? "evolve" : "weapon", id = w.id })}\">{(man ? $"<img class=\"px-img man\" alt=\"직접 조작\" src=\"{pixURL("i_mouseL", 1)}\">" : "")}"
                  + $"<span class=\"lvp\">{(w.evo ? icon("i_star", 1) : rep(MAX_LEVEL, (k) => $"<i class=\"{(k < w.level ? "on" : "")}\"></i>"))}</span><span class=\"cd\"><i></i></span><span class=\"evo\"></span></div>";
                box.appendChild(el);
                return new RackEl { el = el, w = w, bar = el.querySelector(".cd i"), evo = el.querySelector(".evo") };
            });
        }
        foreach (var r in rackEls)
        {
            var w = r.w; var W = WEAPONS[w.id]; int li = Math.min(W.levels.length, w.level) - 1; var L = li >= 0 ? W.levels[li] : NOSTATS;
            double k = W.passive ? 1 : w.id == "funnel" ? 1 : L.cd != 0 ? Math.max(0, Math.min(1, 1 - w.cd / L.cd)) : 1;
            r.bar.style.width = $"{str(Math.round(k * 100))}%";
            r.el.classList.toggle("fire", g.time - (w.fireT ?? -9) < 0.12);
            r.el.classList.toggle("ready", k >= 1);
            r.el.classList.toggle("oc", g.time - (w.ocT ?? -9) < 0.15);
            // 최대 레벨: 진화에 필요한 모듈 (있으면 진화 대기)
            var E = EVOLUTIONS[w.id]; var need = E != null && !w.evo && w.level >= MAX_LEVEL ? E.need : null; bool has = need != null && g.player.loadout.modules != null && g.player.loadout.modules[need] != 0;
            var et = need != null ? (has ? "EVO" : need) : "";
            if (r.et != et)
            {
                r.et = et; r.el.classList.toggle("evoready", has); r.el.classList.toggle("evowant", need != null && !has);
                // 최대 레벨: 진화에 필요한 부품 그림 (+ 부품), 있으면 별
                r.evo.innerHTML = et == "" ? "" : has ? icon("i_star", 1) : $"+<img class=\"px-img\" alt=\"{MODULES[need]?.name}\" src=\"{cardImage(g, new Choice { kind = "module", id = need })}\">";
            }
        }
    }

    // 작전 목표 표지 (거점, 비콘, 황금 드론): 화면 밖이면 가장자리에 화살표로
    static readonly List<Pin> NOPINS = [];
    readonly List<Element> pinEls = [];
    void drawPins(Game g)
    {
        var list = g.state == "play" ? g.rooms.pins() ?? NOPINS : NOPINS; double dpr = g.engine.dpr, W = innerWidth, H = innerHeight;
        while (pinEls.length < list.length) { var el = document.createElement("div"); el.className = "pin"; S("doors").appendChild(el); pinEls.push(el); }
        for (int i = 0; i < pinEls.length; i++)
        {
            var el = pinEls[i]; var q = i < list.length ? list[i] : null;
            el.hidden = q == null;
            if (q == null) continue;
            var s = g.project([q.x, q.y, q.z]);
            if (s == null) { el.hidden = true; continue; }
            double x = s[0] / dpr, y = s[1] / dpr, m = 22, cx = Math.min(W - m, Math.max(m, x)), cy = Math.min(H - m, Math.max(m + 60, y));
            bool edge = cx != x || cy != y;
            el.style.setProperty("--c", q.color);
            el.textContent = edge ? (Math.abs(cy - y) > Math.abs(cx - x) ? (y < cy ? "▲" : "▼") : (x < cx ? "◀" : "▶")) : (!string.IsNullOrEmpty(q.label) ? $"▼ {q.label}" : "▼");
            el.classList.toggle("edge", edge);
            el.style.transform = $"translate({str(Math.round(cx))}px, {str(Math.round(cy))}px) translate(-50%, -100%)";
        }
    }
    void drawDoors(Game g)
    {
        var R = g.rooms; double dpr = g.engine.dpr;
        bool show = g.state is "play" or "install" or "levelup" && R.doors?.length > 0 && R.phase != "fight" && g.tutorial?.active != true; // 훈련 중엔 아직 못 가는 문을 감춘다
        var seen = new HashSet<string>();
        // 표지가 HUD(위쪽 패널) 밑으로만 오게: HUD 아래 끝을 위쪽 한계로
        double hudB = show && !S("hud").hidden ? S("hud").getBoundingClientRect().bottom : 0;
        // 배너(출구 개방 등)가 떠 있는 동안 겹치는 표지는 옅게 (자리를 옮기면 기체를 가린다)
        DomRect? bn = show && !S("banner").hidden ? S("banner").getBoundingClientRect() : null;
        if (show) foreach (var d in R.doors)
        {
            bool far = d.side is "W" or "S";
            var s = g.project([d.x, far ? 3.8 : 1.8, d.z]);
            if (s == null) continue;
            var key = R.depth + d.side;
            seen.Add(key);
            var el = doorEls[key];
            if (el == null)
            {
                var rw = REWARDS[d.reward];
                el = document.createElement("div");
                el.className = "door" + (d.reward == "boss" ? " boss" : "");
                var O = OPS[d.op];
                var ZN = !string.IsNullOrEmpty(d.zone) ? ZONES[d.zone] : null;
                // 보상 그림 크게 + 작전 그림. 글은 이름만 (구역이 바뀌는 문은 구역 이름)
                var nm = d.reward == "boss" ? Enemies.FINAL_BOSSES[R.bossKind]?.@short ?? rw.name : rw.name;
                el.title = $"{nm}: {rw.desc}";
                el.innerHTML = $"<img class=\"px-img big\" alt=\"\" src=\"{pixURL(rw.icon, 4)}\"><b>{nm}</b>{(O != null ? $"<em class=\"opt\" style=\"--c:{O.color}\">{icon(O.icon, 2)}{O.name}</em>" : "")}{(ZN != null ? $"<i class=\"zonetag\">{ZN.name}</i>" : "")}";
                S("doors").appendChild(el);
                doorEls[key] = el;
            }
            // 화면 밖이면 가장자리에 붙여서 방향을 알려준다
            double W = innerWidth, H = innerHeight, hw = el.offsetWidth * uiz / 2 + 6, top = hudB + el.offsetHeight * uiz + 8;
            double x = s[0] / dpr, y = s[1] / dpr;
            double cx = Math.min(W - hw, Math.max(hw, x)), low = coarse ? topEdge(EDGE2, cx - hw, cx + hw) + el.offsetHeight * uiz + 8 : 0, cy = Math.min(H - 8, Math.max(top, low, y));
            bool edge = cx != x || cy != y;
            el.classList.toggle("edge", edge);
            el.dataset["dir"] = edge ? (Math.abs(cy - y) > Math.abs(cx - x) ? (y < cy ? "▲" : "▼") : (x < cx ? "◀" : "▶")) : "";
            el.style.transform = $"translate({str(Math.round(cx))}px, {str(Math.round(cy))}px) scale({str(uiz)}) translate(-50%, -100%)";
            double ew = el.offsetWidth * uiz, eh = el.offsetHeight * uiz;
            bool under = bn is { } b && cx + ew / 2 > b.left && cx - ew / 2 < b.right && cy > b.top && cy - eh < b.bottom;
            el.style.opacity = under ? 0.15 : d.open ? 1 : 0.55;
        }
        if (doorEls.Count > 0) foreach (var (k, el) in doorEls.entries) if (!seen.Contains(k)) { el.remove(); doorEls.delete(k); }
    }
}
