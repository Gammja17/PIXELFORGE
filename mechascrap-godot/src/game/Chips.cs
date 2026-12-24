// 효과를 글 대신 [아이콘 + 짧은 값] 으로: 카드, 격납고, 정비 기지, 일시정지가 같이 쓴다. game/chips.js 이식
//  chipify("체력 +40, 방어 +1, 속도 -10%")  → [["i_hp", "+40", ""], ["i_shield", "+1", ""], ["i_speed", "-10%", "bad"]]
//  weaponChips("mg", 1, 3)                 → 단계 사이에 바뀐 수치만 골라 보여준다
//  칩 하나 = string[]: [아이콘, 짧은 값, 꾸밈("" | bad | text), (weaponChips 만) 정렬에 쓴 크기]
using System.Text.RegularExpressions;
using static MechaScrap.Weapons;
namespace MechaScrap;

public static class Chips
{
    // 낱말 → 아이콘 (위에서부터 먼저 맞는 것). inv: 줄어드는 게 좋은 값
    static readonly (Regex re, string icon, bool inv)[] WORDS =
    [
        (new(@"대시 (재충전|충전 시간)|대시충전"), "i_dash", true), (new(@"특수기 재충전"), "i_burst", true), (new(@"경험치"), "xp", false), (new(@"고철"), "i_gear", false), (new(@"정비 포인트"), "i_gear", false), (new(@"회수( 범위)?"), "i_magnet", false),
        (new(@"받는 피해"), "i_shield", true), (new(@"(최대 )?체력|즉시 회복|회복량|수리( 키트)?"), "i_hp", false), (new(@"방어"), "i_shield", false), (new(@"넉백"), "i_shield", false), (new(@"대시"), "i_dash", false), (new(@"(이동 )?속도|기동"), "i_speed", false),
        (new(@"치명타?( 확률)?"), "i_range", false), (new(@"(모든 무기 )?(발사|휘두르기)[^+\-]*속도|연사|재장전|쿨"), "i_rate", false), (new(@"사거리"), "i_range", false), (new(@"관통"), "i_pierce", false), (new(@"범위|굵기"), "i_area", false),
        (new(@"물량|비트"), "i_count", false), (new(@"오버드라이브"), "i_od", false), (new(@"피해|화력"), "i_dmg", false), (new(@"시간"), "i_clock", false), (new(@"중간 보스|타이탄|수호자"), "i_skull", false), (new(@"폭발"), "i_bomb", false),
    ];
    static readonly Regex SPLIT = new(@"[,.] ?(?=[^0-9]|\z)"), NUM = new(@"[+\-×]\s?[0-9]+(\.[0-9]+)?%?p?");
    public static List<string[]> chipify(string text)
    {
        var @out = new List<string[]>();
        foreach (var part in SPLIT.Split(text ?? ""))
        {
            var s = part.Trim(); if (s == "") continue;
            var num = NUM.Match(s); var w = WORDS.find((q) => q.re.IsMatch(s)); bool has = w.re != null;
            if (num.Success && has) @out.push([w.icon, num.Value, (num.Value[0] == '-') != w.inv ? "bad" : ""]);
            else @out.push([has ? w.icon : "", s, has ? "" : "text"]);
        }
        return @out;
    }

    // 무기: 레벨 표의 항목 → 아이콘. pct(mode): 1 비율로, 2 줄어든 만큼 비율로, 0 개수로
    static readonly (string k, string ic, int mode)[] KEYS =
    [
        ("dmg", "i_dmg", 1), ("cd", "i_rate", 2), ("pellets", "i_count", 0), ("count", "i_count", 0), ("bits", "i_count", 0), ("blades", "i_count", 0), ("march", "i_count", 0), ("beams", "i_count", 0), ("shells", "i_count", 0), ("bomblets", "i_bomb", 0), ("waves", "i_count", 0),
        ("chains", "i_pierce", 0), ("bounce", "i_pierce", 0), ("pierce", "i_pierce", 0), ("burn", "i_bomb", 1), ("aoe", "i_area", 1), ("radius", "i_area", 1), ("width", "i_area", 1), ("size", "i_area", 1), ("cone", "i_area", 1),
        ("reach", "i_range", 1), ("len", "i_range", 1), ("arc", "i_area", 1), ("dur", "i_clock", 1), ("spin", "i_rate", 1),
    ];
    public static List<string[]> weaponChips(string id, int from, int to, int max = 3) => weaponChips(id, from, WEAPONS[id].levels[to - 1], max);
    /// to = "evo" : 진화했을 때와 비교
    public static List<string[]> weaponChips(string id, int from, string to, int max = 3) => weaponChips(id, from, to == "evo" ? EVOLUTIONS[id].stats : WEAPONS[id].levels[int.Parse(to) - 1], max);
    static List<string[]> weaponChips(string id, int from, WeaponStats b, int max)
    {
        var a = WEAPONS[id].levels[from - 1]; var @out = new List<(string ic, string text, double k)>(); var seen = new HashSet<string>();
        foreach (var (k, ic, mode) in KEYS)
        {
            double x = a[k], y = b[k];
            if (y == 0 || x == y || seen.Contains(ic)) continue;   // 0 = 원본의 undefined (0 이라고 적힌 값도 늘어난 게 아니라서 어차피 빠진다)
            double v;
            if (mode == 2) v = Math.round((x / y - 1) * 100); else if (mode != 0) v = Math.round((y / (x != 0 ? x : 1) - 1) * 100); else v = y - x;
            if (v <= 0 || (mode != 0 && v < 5)) continue;
            seen.Add(ic); @out.push((ic, mode != 0 ? $"+{str(v)}%" : $"+{str(v)}", v / (mode != 0 ? 100 : 2)));
        }
        return @out.sort((p, q) => { int d = (q.ic == "i_count" ? 1 : 0) - (p.ic == "i_count" ? 1 : 0); return d != 0 ? d : q.k - p.k; }).slice(0, max).map((q) => new string[] { q.ic, q.text, "", str(q.k) });
    }

    // 처음 얻는 부품: 무엇을 하는지 아주 짧게 (열두 글자 안팎)
    public static readonly Obj<string> SHORT = new()
    {
        ["mg"] = "빠른 연사", ["shotgun"] = "가까이서 산탄", ["missile"] = "유도 미사일", ["laser"] = "전부 꿰뚫는 빔", ["saber"] = "3단 베기", ["flamer"] = "불길, 화상", ["rod"] = "끌어당기는 채찍",
        ["saw"] = "몸 주위를 도는 톱날", ["tesla"] = "번개가 옮겨 감", ["mine"] = "지뢰 뿌리기", ["disc"] = "돌아오는 원반", ["stomp"] = "땅을 찍어 날리기", ["gravity"] = "빨아들이는 우물", ["gauss"] = "제일 센 적 저격", ["turret"] = "빙빙 도는 레이저",
        ["cluster"] = "흩어지는 포탄", ["ricochet"] = "튕기는 탄", ["cannon"] = "폭발하는 포탄", ["funnel"] = "알아서 쏘는 비트", ["harpoon"] = "작살로 꿰어 묶기", ["frost"] = "얼려서 부수기", ["drill"] = "파고드는 드릴",
        ["shield"] = "한 대 막아 주기", ["spike"] = "들이받아 피해", ["chain"] = "처치하면 폭발",
    };
    public static readonly Obj<string> EVO_SHORT = new()
    {
        ["mg"] = "총열 4개, 관통", ["shotgun"] = "산탄마다 폭발", ["missile"] = "10발 일제 사격", ["laser"] = "빔 3줄", ["saber"] = "참격파가 날아감", ["funnel"] = "비트 8기", ["flamer"] = "푸른 불길", ["rod"] = "감전 채찍", ["saw"] = "톱날 8개", ["tesla"] = "번개 두 줄기",
        ["mine"] = "연쇄 폭발", ["disc"] = "원반 4개", ["stomp"] = "충격파 3겹", ["gravity"] = "블랙홀", ["gauss"] = "굵은 탄 3발", ["turret"] = "빔 4줄", ["cluster"] = "방을 뒤덮는 포격", ["ricochet"] = "끝없이 튕김", ["harpoon"] = "작살 5발", ["frost"] = "눈보라", ["drill"] = "드릴 4기", ["cannon"] = "폭발이 앞으로 행진",
    };
}
