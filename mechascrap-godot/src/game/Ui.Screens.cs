// 카드 고르기, 정비 기지, 일시정지, 결과 창. game/ui.js 이식 (Ui.cs 참고)
using static MechaScrap.Archetypes;
using static MechaScrap.Chips;
using static MechaScrap.Dom;
using static MechaScrap.Icons;
using static MechaScrap.Parts;
using static MechaScrap.Player;
using static MechaScrap.Rooms;
using static MechaScrap.Sets;
using static MechaScrap.Upgrades;
using static MechaScrap.Weapons;

namespace MechaScrap;

public partial class Ui
{
    /// Array.from({ length: n }, (_, k) => f(k)).join('')
    static string rep(int n, Func<int, string> f) { var b = new System.Text.StringBuilder(); for (int k = 0; k < n; k++) b.Append(f(k)); return b.ToString(); }

    public void levelUp(List<Choice> choices, string title)
    {
        S("luttl").textContent = title;
        var box = S("cards");
        box.innerHTML = "";
        choices.forEach((c, i) =>
        {
            var b = document.createElement("button");
            b.type = "button"; b.className = "card"; b.dataset["kind"] = c.kind;
            // 무기 카드는 그 무기의 대표 색 (게임 속 탄 색과 같다)
            var wc = c.kind is "weapon" or "evolve" ? WEAPONS[c.id]?.color : null;
            if (wc is { } col) b.style.setProperty("--cc", css(col));
            // 그림 → 이름 → 효과(아이콘 + 값) → 레벨 칸. 글은 새 부품일 때만 한 줄
            int max = c.kind == "weapon" ? MAX_LEVEL : c.kind == "module" ? MODULES[c.id]?.max ?? 0 : c.kind == "stat" ? STAT_UPS[c.id]?.max ?? 0 : 0, from = c.from;
            string badge = c.isEvo ? "<span class=\"badge evo\">진화</span>" : c.isNew ? "<span class=\"badge\">새 부품</span>" : max != 0 && c.level >= max ? "<span class=\"badge max\">최대</span>" : "";
            string pipsHtml = max != 0 ? $"<span class=\"lvpips\">{rep(max, (k) => $"<i class=\"{(k < from ? "on" : k < c.level ? "up" : "")}\"></i>")}</span>" : "";
            bool man = c.kind == "weapon" && c.slot?.startsWith("arm") == true && WEAPONS[c.id].prefer == "arm";
            b.setAttribute("aria-label", $"{i + 1}번: {c.name}. {c.desc}"); b.title = c.desc;
            b.innerHTML = $"<div class=\"art\"><img class=\"px-img\" alt=\"\" src=\"{c.img}\">{(coarse ? "" : $"<kbd class=\"ckey\">{i + 1}</kbd>")}{(man ? $"<span class=\"tag\" title=\"직접 조작\">{icon("i_mouseL", 2)}</span>" : "")}{badge}</div>"
              + $"<div class=\"cbody\"><b class=\"cname\">{c.name}</b>{(!string.IsNullOrEmpty(c.line) ? $"<span class=\"line\">{c.line}</span>" : "")}{chipRow(c.chips, 3)}<div class=\"lvrow\">{pipsHtml}{setLine(c)}</div></div>";
            b.addEventListener("click", () => game.pick(i));
            box.appendChild(b);
        });
        S("levelup").hidden = false; S("pad").hidden = true; S("banner").hidden = true; S("toast").hidden = true;
        setTimeout(() => focus(box.firstChild), 50);
    }
    public void closeLevelUp() { S("levelup").hidden = true; S("pad").hidden = !coarse; S("view").focus(); }
    public void pause(bool v)
    {
        S("paused").hidden = !v;
        if (!v) S("credits").hidden = S("setbox").hidden = true; // 일시정지에서 연 크레딧은 같이 닫는다
        document.body.classList.toggle("paused", v);
        S("pausenote").hidden = game.resume.load() == null || !string.IsNullOrEmpty(game.prologue.state);
        if (v) S("pausebuild").dataset["chips"] = game.chips.ToString();
        if (!v) S("view").focus();
        if (v) renderSets(S("pausesets"));
        if (v)
        {
            // 지금 기체: 무기와 부품을 그림 + 레벨 칸으로, 경로는 구역 이름만
            var R = game.rooms; int cur = Math.floori(Math.max(0, R.depth) / 3.0); var A = ARCHETYPES[game.arch]; var mods = game.player.loadout.modules ?? new();
            string cell(string kind, string id, int lv, int max, string name, bool evo = false) => $"<span class=\"pcell\" title=\"{name}\"><img class=\"px-img\" alt=\"{name}\" src=\"{cardImage(game, new Choice { kind = kind, id = id })}\">{(evo ? icon("i_star", 2) : $"<span class=\"lvpips\">{rep(max, (k) => $"<i class=\"{(k < lv ? "on" : "")}\"></i>")}</span>")}</span>";
            S("pausebuild").innerHTML = $"<span class=\"proute\">{(A != null ? $"<b>{A.name}</b>" : "")}{R.zones.map((z, i) => $"<em class=\"{(i == cur ? "now" : i < cur ? "done" : "")}\">{(i <= cur ? ZONES[z]?.name : "?")}</em>").join("▸")}▸<em class=\"boss\">{Enemies.FINAL_BOSSES[R.bossKind]?.@short ?? "타이탄"}</em><span class=\"ch2\">{icon("i_gear", 2)}{game.chips}</span></span>"
              + $"<span class=\"pcells\">{game.weapons.list.map((w) => cell(w.evo ? "evolve" : "weapon", w.id, w.level, MAX_LEVEL, weaponName(w), w.evo)).join("")}{mods.entries.filter((q) => q.Value != 0).map((q) => cell("module", q.Key, q.Value, MODULES[q.Key].max, MODULES[q.Key].name)).join("")}</span>";
        }
    }
    public void result(ResultData s)
    {
        // 설명서 마지막 장: 이번에 조립한 기체 그림 + 완성/대파 도장. 숫자는 셋만
        S("restitle").textContent = s.win ? $"{(!string.IsNullOrEmpty(s.bossName) ? s.bossName : "타이탄")} 격파!" : $"{s.zone}에서 멈췄다";
        S("resstamp").textContent = s.win ? "완성" : "대파"; S("resstamp").className = s.win ? "win" : "";
        static string big(double n) => n >= 1e6 ? $"{toFixed(n / 1e6, 1)}M" : n >= 1e4 ? $"{str(Math.round(n / 1e3))}K" : $"{str(Math.round(n))}";
        try { S("respic").src = game.thumbs.render(buildMech(game.player.loadout).root, 168, 84, 0.6); S("respic").hidden = false; } catch { S("respic").hidden = true; }
        S("resscrap").innerHTML = $"{icon("i_gear", 3)}고철 +{str(s.scrap + s.bonus)}<small>모은 고철 {str(s.total)}</small>";
        List<(string ic, string k, string v)> rows = [("i_door", "방", $"{(s.win ? s.last + 1 : s.depth)}/{s.last + 1}"), ("i_skull", "처치", big(s.kills)), ("i_clock", "시간", fmt(s.time))];
        if (s.threat != 0) rows.push(("i_warn", s.newBest ? "위협 신기록" : "위협", str(s.threat)));
        S("resstats").innerHTML = rows.map((q) => $"<div class=\"stat\"><img class=\"px-img\" alt=\"\" src=\"{pixURL(q.ic, 2)}\"><b>{q.v}</b><span>{q.k}</span></div>").join("");
        // 무기별 초당 피해 (상위 6개): 무기 그림 + 막대
        var top = s.dps.filter((q) => q.dps >= 1).slice(0, 4); double max = top.length > 0 && top[0].dps != 0 ? top[0].dps : 1;
        string pic(string id) { var w = game.weapons.get(id); return w != null || WEAPONS[id] != null ? $"<img class=\"px-img\" alt=\"\" src=\"{cardImage(game, new Choice { kind = w?.evo == true ? "evolve" : "weapon", id = id })}\">" : $"<span class=\"ph\">{icon(id == "dash" ? "i_dash" : id == "escort" ? "i_beacon" : "i_burst", 2)}</span>"; }
        S("resdps").innerHTML = top.map((q) => $"<div class=\"dpsrow\">{pic(q.id)}<span>{q.name}</span><b>{str(Math.round(q.share * 100))}%</b><i><em style=\"width:{str(q.dps / max * 100)}%\"></em></i></div>").join("");
        S("resach").innerHTML = s.achieved.map((a) => $"<div class=\"achnew\"><img class=\"px-img\" alt=\"\" src=\"{pixURL("trophy", 3)}\"><div><b>{a.name}</b><small>{a.reward}</small></div></div>").join("");
        // 새로 열린 기체 계열 알림
        List<object> seen = []; try { seen = JSON.arr(JSON.parse(localStorage.getItem("mechaforge.archSeen") is { Length: > 0 } t ? t : "[]")); } catch { /* 무시 */ }
        var fresh = ARCH_IDS.filter((id) => archUnlocked(game, id) && ARCHETYPES[id].unlock != null && !seen.includes(id));
        if (fresh.length > 0) { try { localStorage.setItem("mechaforge.archSeen", JSON.stringify(new List<object>([.. seen, .. fresh]))); } catch { /* 무시 */ } S("resach").innerHTML += fresh.map((id) => $"<div class=\"achnew\"><img class=\"px-img\" alt=\"\" src=\"{pixURL(ARCHETYPES[id].icon, 3)}\"><div><b>새 계열: {ARCHETYPES[id].name}</b><small>{ARCHETYPES[id].rule}</small></div></div>").join(""); }
        S("result").hidden = false;
        S("pad").hidden = true; S("skills").hidden = true; S("banner").hidden = true;
        setTimeout(() => focus(S("retry")), 50);
    }
    // 정비 드론 기지
    public void station(bool open)
    {
        S("station").hidden = !open;
        S("pad").hidden = open || !coarse;
        if (open) renderStation();
    }

    // ---- 세트 표시 ----
    string setLine(Choice c)
    {
        var s = setOf(c.kind == "module" ? "module" : c.kind is "weapon" or "evolve" ? "weapon" : "", c.id);
        if (string.IsNullOrEmpty(s)) return "";
        var prog = setProgress(game.player.loadout, game.weapons.list)[s];
        return $"<span class=\"setline\" title=\"세트 {SETS[s].name}\">{icon("i_star", 2)}{prog.map((v) => $"<i class=\"{(v ? "on" : "")}\"></i>").join("")}</span>";
    }
    // 세트: 부품 그림 3개. 가진 것은 밝게, 없는 것은 어둡게
    void renderSets(Element box)
    {
        var g = game; var prog = setProgress(g.player.loadout, g.weapons.list); var on = g.player.loadout.sets ?? [];
        static string nameOf(string kind, string id) => kind == "weapon" ? WEAPONS[id].name : MODULES[id].name;
        box.className = "sets";
        box.innerHTML = SETS.entries.map((e) =>
        {
            var k = e.Key; var S = e.Value;
            return $"<div class=\"set{(on.includes(k) ? " on" : "")}\" title=\"{S.desc}\"><b>{(on.includes(k) ? icon("i_star", 2) : "")}{S.name}</b><span class=\"sp\">{S.parts.map((p, i) => $"<img class=\"px-img{(prog[k][i] ? " got" : "")}\" alt=\"{nameOf(p.kind, p.id)}\" title=\"{nameOf(p.kind, p.id)}\" src=\"{cardImage(g, new Choice { kind = p.kind, id = p.id })}\">").join("")}</span></div>";
        }).join("");
    }
    // ---- 정비 기지 화면 ----
    void renderStation()
    {
        var g = game;
        S("stchips").innerHTML = $"{icon("i_gear", 2)}{g.chips}"; S("stchips").title = "정비 포인트";
        var box = S("stparts"); double scroll = box.scrollTop; box.innerHTML = "";
        var paint = g.player.loadout.paint;
        foreach (var q in g.stationParts())
        {
            var row = document.createElement("div"); row.className = "strow";
            var pk = q.evo ? "evolve" : q.kind;
            var img = g.thumbs.get($"st-{pk}-{q.id}-{paint}", () => partPreview(pk, q.id, paint), size: 44, dots: 22, yaw: q.kind == "weapon" ? Math.PI / 2 + 0.4 : null);
            // 이름 + 레벨 칸, 다음 단계 효과. 버튼은 아이콘 + 값
            var next = q.evo ? null : q.canEvolve ? weaponChips(q.id, q.level, "evo", 3) : q.level < q.max ? (q.kind == "weapon" ? weaponChips(q.id, q.level, q.level + 1) : MODULES[q.id].fx(1, q.level + 1)) : null;
            bool want = q.kind == "weapon" && !q.evo && !string.IsNullOrEmpty(q.need) && q.level >= q.max && !q.canEvolve;
            row.innerHTML = $"<img class=\"px-img\" alt=\"\" src=\"{img}\"><div><b>{q.name}{(q.evo ? icon("i_star", 2) : $"<span class=\"lvpips\">{rep(q.max, (k) => $"<i class=\"{(k < q.level ? "on" : k == q.level ? "up" : "")}\"></i>")}</span>")}</b>{(want ? $"<span class=\"chips\"><span class=\"ch2\">{icon("i_star", 2)}진화 =</span><img class=\"px-img mini\" alt=\"\" src=\"{cardImage(g, new Choice { kind = "module", id = q.need })}\"><span class=\"ch2\">{MODULES[q.need].name}</span></span>" : chipRow(next))}</div><div class=\"acts\"></div>";
            var acts = row.querySelector(".acts");
            void btn(string label, string ic, string val, string cls, Action fn) { var b = document.createElement("button"); b.type = "button"; b.className = "btn " + cls; b.innerHTML = $"{label}<span class=\"ch2\">{icon("i_gear", 2)}{val}</span>"; b.addEventListener("click", fn); acts.appendChild(b); }
            if (q.canEvolve) btn("진화", "i_star", "-2", "evo", () => { if (g.stationAct("evo", q.kind, q.id)) cutin("EVOLUTION", q.name, img, "evo"); renderStation(); });
            else if (!q.evo && q.level < q.max) btn("강화", "i_ok", "-1", "", () => { g.stationAct("up", q.kind, q.id); renderStation(); });
            btn(confirmScrap == q.kind + q.id ? "확인" : "분해", "i_break", $"+{q.level + (q.evo ? 2 : 0)}", confirmScrap == q.kind + q.id ? "scrap sure" : "scrap", () =>
            {
                if (confirmScrap != q.kind + q.id) { confirmScrap = q.kind + q.id; renderStation(); return; }
                confirmScrap = null; g.stationAct("scrap", q.kind, q.id); renderStation();
            });
            box.appendChild(row);
        }
        if (box.children.length == 0) box.innerHTML = "<p class=\"note\">장착된 부품이 없어요.</p>";
        box.scrollTop = scroll; // 누른 줄이 그 자리에 남게
        renderSets(S("stsets"));
    }
    string confirmScrap;
}
