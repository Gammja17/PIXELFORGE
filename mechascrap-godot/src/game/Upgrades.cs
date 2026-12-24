// 업그레이드 카드: 무기 / 몸통 모듈 / 시스템(스탯) 중에서 뽑기 + 적용
//  kind 필터: 'part'(무기·모듈) / 'system'(스탯) / 'any'
//  각 카드에는 그림이 붙는다: 무기·모듈 = 엔진으로 렌더한 3D 픽셀 썸네일, 스탯 = 도트 아이콘
//  game/upgrades.js 이식
using static MechaScrap.Weapons;

namespace MechaScrap;

// 카드 한 장. 정비소/노획(salvageChoice, applyChoice)도 같은 모양을 쓴다
public class Choice
{
    public string kind, id;                                       // kind: weapon | module | stat | evolve | heal
    public int level, from;
    public double w;                                              // 뽑기 가중치
    public string name, tag, desc, line, slot, where, img;        // img: 그림 주소 (cardImage, Dom <img src>)
    public List<string[]> chips;
    public bool isNew, isEvo;
}
public class InstallMode { public string mode, key; }               // mode: part | weld | tune. key 의 null 과 "" 는 Install.cs start 참고

public static class Upgrades
{
    // 카드 한 장이 이미 가진 부품을 올리는 단계 수. 카드가 드물게 나오는 대신 한 장이 크게 느껴지게 (GameMain.cs 의 xpNeedFor 와 짝)
    public const int CARD_STEP = 2;
    // 레벨 업이 밀려 있으면 카드 한 번에 묶는다 (game.cardMul = 2): 올리는 단계도 두 배, 새 부품은 그만큼 높은 레벨로
    static int mul = 1;
    static int up(int lv, int max) => Math.min(max, lv + CARD_STEP * mul);
    static int first(int max) => Math.min(max, 1 + CARD_STEP * (mul - 1));
    // 시작 무기 1 + 런 무기 5 (호위 비트 포함)
    public const int MAX_WEAPONS = 6;
    // 무기를 놓을 빈 슬롯 (선호 슬롯 우선). 팔 무기 외에는 왼팔(armL)도 마지막 자리로 쓴다
    static readonly Obj<string[]> SLOT_ORDER = new()
    {
        ["arm"] = ["armR", "armL", "shR", "shL"],
        ["shoulder"] = ["shR", "shL", "hpR", "hpL", "back", "armL"],
        ["hip"] = ["hpR", "hpL", "shR", "shL", "back", "armL"],
        ["back"] = ["back", "hpL", "hpR", "shL", "shR", "armL"],
    };
    static readonly Obj<string> SLOT_NAMES = new() { ["armR"] = "오른팔", ["armL"] = "왼팔", ["shR"] = "오른 어깨", ["shL"] = "왼 어깨", ["back"] = "등", ["hpR"] = "오른 허리", ["hpL"] = "왼 허리" };
    public static string freeSlot(IEnumerable<WeaponInst> weapons, string prefer)   // 없으면 null
    {
        HashSet<string> used = [.. weapons.Select((w) => w.slot)];
        return Array.Find(SLOT_ORDER[prefer] ?? SLOT_ORDER["arm"], (s) => !used.Contains(s) && Parts.SLOT_IDS.Contains(s));
    }
    public static List<Choice> rollChoices(Game game, string kind = "any", int n = 3)
    {
        mul = game.cardMul != 0 ? game.cardMul : 1;
        var p = game.player; var ws = game.weapons.list; var mods = p.loadout.modules; var ups = p.ups;
        List<Choice> pool = [];
        if (kind != "system")
        {
            // 새 무기 후보: 시작 무기(격납고 전용)와 노획 무기(적에게서만)는 빼고, 후보가 많아도 카드가 무기로 도배되지 않게 가중치를 나눈다
            List<string> fresh = ws.length < MAX_WEAPONS ? WEAPONS.keys.filter((id) => !WEAPONS[id].starter && !WEAPONS[id].salvage && !ws.some((w) => w.id == id)) : [];
            double freshW = Math.min(3.2, 18.0 / (fresh.length != 0 ? fresh.length : 1));
            foreach (var (id, W) in WEAPONS)
            {
                var own = ws.find((w) => w.id == id);
                if (own != null) { if (own.level < MAX_LEVEL) { int to = up(own.level, MAX_LEVEL); pool.push(new Choice { kind = "weapon", id = id, level = to, from = own.level, w = 5, name = W.name, tag = W.tag, desc = W.levels.slice(own.level, to).map((q) => q.up).join(", "), chips = Chips.weaponChips(id, own.level, to), slot = own.slot }); } }
                else if (fresh.includes(id))
                {
                    var slot = freeSlot(ws, W.prefer);
                    if (slot != null) pool.push(new Choice { kind = "weapon", id = id, level = first(MAX_LEVEL), w = freshW, name = W.name, tag = W.tag, desc = W.desc, line = Chips.SHORT[id], isNew = true, slot = slot });
                }
            }
            foreach (var (id, M) in Parts.MODULES)
            {
                int lv = mods[id];
                if (M.salvage && lv == 0) continue;
                int to = lv != 0 ? up(lv, M.max) : first(M.max);
                if (lv < M.max) pool.push(new Choice { kind = "module", id = id, level = to, from = lv, w = lv != 0 ? 2.5 : 3, name = M.name, tag = M.tag, desc = M.desc(to), chips = M.fx(to - lv, to), line = lv != 0 ? "" : Chips.SHORT[id], isNew = lv == 0 });
            }
        }
        if (kind != "part")
        {
            foreach (var (id, U) in Player.STAT_UPS)
            {
                int lv = (int)ups[id];
                int to = up(lv, U.max);
                if (lv < U.max) pool.push(new Choice { kind = "stat", id = id, level = to, from = lv, w = kind == "system" ? 3 : 1.6, name = U.name, tag = U.tag, desc = U.desc, chips = U.fx(to - lv), line = Chips.SHORT[id] });
            }
        }
        // 진화: 최대 레벨 + 필요한 몸통 부품 → 거의 확정으로 등장
        List<Choice> evo = [];
        if (kind != "system") foreach (var w in ws)
        {
            var E = EVOLUTIONS[w.id];
            if (E != null && !w.evo && w.level >= MAX_LEVEL && mods[E.need] != 0) evo.push(new Choice { kind = "evolve", id = w.id, level = 0, name = E.name, tag = E.tag, desc = $"{WEAPONS[w.id].name} 진화. {E.desc}", line = Chips.EVO_SHORT[w.id], chips = Chips.weaponChips(w.id, w.level, "evo", 2), slot = w.slot, isEvo = true });
        }
        var @out = evo.slice(0, 1);
        while (@out.length < n && pool.length > 0)
        {
            double sum = pool.reduce((s, c) => s + c.w, 0.0);
            double r = Math.random() * sum; int i = 0;
            while ((r -= pool[i].w) > 0) i++;
            @out.push(pool.splice(i, 1)[0]);
        }
        while (@out.length < n) @out.push(new Choice { kind = "heal", id = "repair", level = 0, name = "긴급 수리", tag = "REPAIR", desc = "체력 50% 회복", chips = [["i_hp", "+50%"]] });
        foreach (var c in @out)
        {
            if (c.kind == "evolve") { c.where = "무기 진화"; continue; }
            var arc = ARC_FREE.Contains(c.id) ? "any" : slotArc(c.slot ?? "");
            c.where = c.kind == "weapon" ? $"{SLOT_NAMES[c.slot ?? ""] ?? ""}{(c.slot != null && c.slot.startsWith("arm") && WEAPONS[c.id].prefer == "arm" ? ", 직접 조작" : arc == "any" ? ", 자동 사격" : $", {ARCS[arc].name}만 자동 사격 (피해 +{str(Math.round((ARCS[arc].dmg - 1) * 100))}%)")}" : c.kind == "module" ? "몸통 부품" : c.kind == "stat" ? "시스템 튜닝" : "정비";
        }
        return @out;
    }

    // 카드 그림 (그림 주소). 썸네일은 엔진으로 한 번 렌더한 뒤 캐시
    public static string cardImage(Game game, Choice c)
    {
        var paint = game.player.loadout.paint;
        // 무기는 옆모습 (총 모양이 한눈에)
        double side = Math.PI / 2 + 0.4;
        if (c.kind == "evolve") return game.thumbs.get($"e2-{c.id}-{paint}", () => Parts.partPreview("evolve", c.id, paint), size: 104, dots: 34, yaw: side);
        if (c.kind == "weapon") return game.thumbs.get($"w2-{c.id}-{paint}", () => Parts.partPreview("weapon", c.id, paint), size: 104, dots: 34, yaw: side);
        if (c.kind == "module") return game.thumbs.get($"m2-{c.id}-{paint}", () => Parts.partPreview("module", c.id, paint), size: 104, dots: 34);
        if (c.kind == "stat") return Icons.pixURL(c.id, 6);
        return Icons.pixURL("repair", 6);
    }

    // { id: q.id, slot: q.slot, evo: q.evo } 목록 (loadout.weapons)
    public static List<WeaponInst> loadoutWeapons(List<WeaponInst> list) => list.map((q) => new WeaponInst { id = q.id, slot = q.slot, evo = q.evo });

    // 적용 → 장착 연출 정보 반환 { mode: 'part'|'weld'|'tune', key }
    public static InstallMode applyChoice(Game game, Choice c)
    {
        var p = game.player; var lo = p.loadout;
        if (c.kind == "evolve")
        {
            var w = game.weapons.get(c.id);
            w.evo = true; w.cd = 0.2;
            lo.weapons = loadoutWeapons(game.weapons.list);
            p.rebuild(false, "w:" + w.slot);
            game.weapons.syncBits();
            return new InstallMode { mode = "part", key = "w:" + w.slot };
        }
        if (c.kind == "weapon")
        {
            var w = game.weapons.get(c.id);
            if (w != null) { w.level = c.level; game.weapons.syncBits(); return new InstallMode { mode = "weld", key = "w:" + w.slot }; }
            var slot = freeSlot(game.weapons.list, WEAPONS[c.id].prefer);
            w = new WeaponInst { id = c.id, level = c.level != 0 ? c.level : 1, slot = slot, cd = 0.3 };
            game.weapons.list.push(w);
            lo.weapons = loadoutWeapons(game.weapons.list);
            p.rebuild(false, "w:" + slot);
            return new InstallMode { mode = "part", key = "w:" + slot };
        }
        if (c.kind == "module")
        {
            lo.modules[c.id] = c.level;
            p.rebuild(false, "m:" + c.id);
            return new InstallMode { mode = "part", key = "m:" + c.id };
        }
        if (c.kind == "stat")
        {
            p.ups[c.id] = c.level;
            p.refreshStats();
            if (c.id == "frame") p.heal(20 * (c.level - c.from));
            return new InstallMode { mode = "tune", key = "" };   // "" = 원본의 undefined (Install.cs start 참고)
        }
        p.heal(p.stats.maxHp * 0.5);
        return new InstallMode { mode = "weld", key = null };
    }
}
