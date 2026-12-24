// 세트 각성 + 초월 기체. game/sets.js 이식
//  부품 3개를 모두 달면 세트 각성 (효과 + 외형 추가).
//  세트 2개 각성 + 진화 무기 2개 → 초월 기체: 완전히 다른 모습(백금 도장, 날개, 광륜)으로 변신.
using static MechaScrap.Shapes;
namespace MechaScrap;

/// SETS 항목. parts: (종류 weapon | module, id)
public class SetDef { public string name, tag, desc; public V3 color; public List<(string kind, string id)> parts; }
/// TRANSCEND { name, desc }
public class TranscendDef { public string name, desc; }

public static class Sets
{
    public static readonly Obj<SetDef> SETS = new()
    {
        ["artillery"] = new() {
            name = "요새 포격", tag = "ARTILLERY", color = [1, 0.6, 0.2],
            parts = [("weapon", "cannon"), ("weapon", "missile"), ("module", "spike")],
            desc = "포신과 미사일 재장전 40% 단축, 폭발 범위 +40%. 4초마다 주변에 포격이 쏟아진다.",
        },
        ["blade"] = new() {
            name = "검귀", tag = "BLADE", color = [1, 0.35, 0.8],
            parts = [("weapon", "saber"), ("module", "shield"), ("module", "booster")],
            desc = "베기 범위 +30%. 대시로 지나간 적을 베고, 3타째에 참격파 3줄이 날아간다.",
        },
        ["railgun"] = new() {
            name = "레일건", tag = "RAILGUN", color = [1, 0.25, 0.25],
            parts = [("weapon", "laser"), ("module", "antenna"), ("module", "armor")],
            desc = "빔 굵기 +50%, 치명타 +30%. 빔을 두 번 연속으로 쏜다.",
        },
        ["hive"] = new() {
            name = "벌집", tag = "HIVE", color = [0.4, 1, 0.8],
            parts = [("weapon", "funnel"), ("weapon", "mg"), ("module", "reactor")],
            desc = "호위 비트 +4기, 비트 연사 +50%, 머신건 관통 +2.",
        },
    };

    public static readonly TranscendDef TRANSCEND = new() { name = "초월 기체", desc = "세트 2개 각성 + 진화 무기 2개. 모든 능력 +30%, 몸집 커짐, 공격마다 번개가 친다." };

    static bool has(Loadout loadout, List<WeaponInst> weapons, (string kind, string id) p) => p.kind == "weapon" ? weapons.some((w) => w.id == p.id) : loadout.modules != null && loadout.modules[p.id] != 0;

    // 지금 각성한 세트 목록
    public static List<string> activeSets(Loadout loadout, List<WeaponInst> weapons) => SETS.keys.filter((k) => SETS[k].parts.every((p) => has(loadout, weapons, p)));
    // 세트별 진행도 (UI 용)
    public static Obj<List<bool>> setProgress(Loadout loadout, List<WeaponInst> weapons)
    {
        var o = new Obj<List<bool>>();
        foreach (var (k, S) in SETS) o[k] = S.parts.map((p) => has(loadout, weapons, p));
        return o;
    }
    // 부품이 속한 세트
    public static string setOf(string kind, string id)
    {
        foreach (var (k, S) in SETS) if (S.parts.some((p) => p.kind == kind && p.id == id)) return k;
        return null;
    }
    public static bool canTranscend(Loadout loadout, List<WeaponInst> weapons) => activeSets(loadout, weapons).length >= 2 && weapons.filter((w) => w.evo).length >= 2;

    // ---- 외형 추가 ----
    //  세트마다 기체에 붙는 장식 (몸통 노드 기준 좌표)
    static readonly double[] S2 = [-1, 1]; static readonly V3 GOLD = [1, 0.82, 0.35], IRON = [0.28, 0.3, 0.36];
    // 칼깃: 어깨 뒤에서 바깥으로 뻗는 납작한 날 (안쪽은 쇠, 바깥 날은 빛)
    static void blade(Geometry g, Geometry glow, double s, double y, double ang, double len, double w, V3 c, V3 metal, double z)
    {
        V3 p = [s * 0.24, y, z]; V3 r = [0.22, 0, -s * ang];
        put(g, [[0.05, w * 0.7, 0.07, 0.2], [len * 0.3, w, 0.07, 0.2], [len * 0.78, w * 0.55, 0.04, 0.2, 0, s * w * 0.12]], metal, p, r);
        put(glow, [[len * 0.12, w * 0.24, 0.05, 0, 0, s * w * 0.52], [len * 0.7, w * 0.3, 0.05, 0, 0, s * w * 0.42], [len, 0.02, 0.03, 0, 0, s * w * 0.5]], c, p, r);
    }
    public static GeoPair setGeo(string id, Paint P, double top = 0.9)
    {
        Geometry g = new(); Geometry glow = new();
        if (id == "artillery") {
            // 등에 진 쌍열 거포: 약실, 반동 통, 포구 제동기, 탄약 드럼
            put(g, [[0, 0.62, 0.3, 0.3], [0.1, 0.72, 0.42, 0.3], [0.42, 0.6, 0.36, 0.3]], P.sub, [0, top - 0.12, -0.52]);
            foreach (var s in S2) {
                Geometry q = new(); Geometry w = new();
                zloft(q, [[-0.4, 0.2, 0.22], [-0.3, 0.27, 0.3], [0.16, 0.25, 0.28], [0.26, 0.16, 0.18]], P.main);
                zcyl(q, 0.085, 0.86, IRON, [0, 0, 0.2], 8); zcyl(q, 0.05, 0.5, GREY, [0, 0.13, 0.05], 6);
                zloft(q, [[0.98, 0.17, 0.17], [1.03, 0.26, 0.22], [1.22, 0.26, 0.22], [1.27, 0.18, 0.18]], [0.2, 0.2, 0.24]);
                zcyl(w, 0.07, 0.02, [1, 0.6, 0.2], [0, 0, 1.265], 8); foreach (var k in new[] { 0, 1 }) cbox(w, 0.28, 0.05, 0.05, [1, 0.6, 0.2], [0, 0, 1.08 + k * 0.09]);
                add(g, q, [s * 0.32, top + 0.5, -0.38], [-0.24, s * 0.05, 0]); add(glow, w, [s * 0.32, top + 0.5, -0.38], [-0.24, s * 0.05, 0]);
                cbox(g, 0.12, 0.3, 0.16, IRON, [s * 0.3, top + 0.32, -0.46]);
                xcyl(g, 0.17, 0.2, [0.46, 0.48, 0.3], [s * 0.5, top + 0.08, -0.55], 10); pipe(g, [[s * 0.52, top + 0.22, -0.55], [s * 0.5, top + 0.36, -0.6], [s * 0.36, top + 0.42, -0.62]], 0.04, BRASS);
            }
        } else if (id == "blade") {
            // 등 뒤로 펼친 칼날 날개
            put(g, [[0, 0.34, 0.16, 0.4], [0.3, 0.46, 0.2, 0.4], [0.46, 0.2, 0.12, 0.4]], IRON, [0, top - 0.2, -0.42]);
            cbox(glow, 0.1, 0.24, 0.05, [1, 0.5, 0.9], [0, top + 0.02, -0.53]);
            foreach (var s in S2) for (int i = 0; i < 4; i++) blade(g, glow, s, top + 0.02 - i * 0.05, 0.42 + i * 0.42, 1.32 - i * 0.2, 0.24 - i * 0.02, [1, 0.42, 0.86], i % 2 != 0 ? P.sub : [0.86, 0.86, 0.93], -0.44 - i * 0.03);
        } else if (id == "railgun") {
            // 등의 가속 레일 두 줄 + 머리 옆 조준경과 뒤로 뻗은 안테나 날
            foreach (var s in S2) {
                Geometry q = new(); Geometry w = new();
                foreach (var k in S2) cbox(q, 0.07, 0.08, 1.3, k > 0 ? P.main : IRON, [k * 0.08, 0, 0.12]);
                for (int i = 0; i < 4; i++) { cbox(q, 0.28, 0.2, 0.1, P.sub, [0, 0, -0.38 + i * 0.3]); cbox(w, 0.08, 0.05, 0.12, [1, 0.3, 0.28], [0, 0.09, -0.24 + i * 0.3]); }
                add(g, q, [s * 0.46, top + 0.34, -0.3], [-0.5, 0, 0]); add(glow, w, [s * 0.46, top + 0.34, -0.3], [-0.5, 0, 0]);
                fin(g, 0.62, 0.2, 0.05, P.acc, [s * 0.2, top + 0.24, -0.16], [-0.7, 0, -s * 0.4], 0.12, -0.1);
            }
            zloft(g, [[-0.16, 0.12, 0.13], [-0.08, 0.17, 0.17], [0.16, 0.15, 0.15], [0.22, 0.19, 0.19]], IRON, [0.27, top + 0.3, 0.12]);
            zcyl(glow, 0.065, 0.03, [1, 0.2, 0.2], [0.27, top + 0.3, 0.33], 8);
        } else if (id == "hive") {
            // 등의 벌집: 육각 방 일곱 개, 가운데서 빛이 샌다. 양옆엔 수납된 비트
            V3 C = [0.4, 1, 0.8]; void cell(double x, double y, bool on) { add(g, Geometry.cylinder(0.17, 0.15, 0.28, 6, on ? P.main : P.sub), [x, top + 0.26 + y, -0.42], [-Math.PI / 2, Math.PI / 6, 0]); add(glow, Geometry.cylinder(0.09, 0.09, 0.03, 6, on ? C : lit(C, 0.7)), [x, top + 0.26 + y, -0.69], [-Math.PI / 2, Math.PI / 6, 0]); }
            cell(0, 0, true); for (int i = 0; i < 6; i++) { var a = (i / 6.0) * Math.PI * 2 + Math.PI / 6; cell(Math.cos(a) * 0.3, Math.sin(a) * 0.3, i % 2 != 0); }
            foreach (var s in S2) for (int i = 0; i < 2; i++) { fin(g, 0.5, 0.16, 0.08, [0.88, 0.9, 0.95], [s * (0.44 + i * 0.12), top + 0.24 - i * 0.2, -0.5], [-0.15, 0, -s * (0.7 + i * 0.4)], 0.2); fin(glow, 0.4, 0.05, 0.1, C, [s * (0.45 + i * 0.12), top + 0.27 - i * 0.2, -0.5], [-0.15, 0, -s * (0.7 + i * 0.4)], 0.3); }
        }
        return new() { geo = g, glow = glow };
    }
    // 초월: 머리 뒤 광륜 + 세 겹 빛의 날개 + 왕관, 금빛 견갑
    public static GeoPair transcendGeo(double top = 0.9)
    {
        Geometry g = new(); Geometry glow = new(); Geometry halo = new(); Geometry haloM = new();
        add(halo, ring(0.62, 0.07, 0.04, 20, [1, 0.95, 0.65])); add(haloM, ring(0.5, 0.04, 0.05, 20, GOLD));
        for (int i = 0; i < 12; i++) { var a = (i / 12.0) * Math.PI * 2; var L = i % 3 == 0 ? 0.3 : 0.15; put(i % 3 == 0 ? haloM : halo, [[0, 0.09, 0.05, 0], [L, 0.015, 0.03, 0]], i % 3 == 0 ? GOLD : [1, 0.9, 0.55], [Math.sin(a) * 0.63, 0.02, Math.cos(a) * 0.63], [Math.PI / 2, a, 0]); }
        add(glow, halo, [0, top + 0.42, -0.34], [Math.PI / 2 - 0.12, 0, 0]); add(g, haloM, [0, top + 0.42, -0.34], [Math.PI / 2 - 0.12, 0, 0]);
        foreach (var s in S2) {
            for (int i = 0; i < 6; i++) {
                var len = 1.95 - Math.abs(i - 1) * 0.24; var ang = 0.42 + i * 0.3; var z = -0.5 - i * 0.035; V3 p = [s * 0.26, top + 0.12 - i * 0.03, z]; V3 r = [0.2, 0, -s * ang];
                put(glow, [[0.25, 0.1, 0.04, 0], [len * 0.6, 0.24 - i * 0.012, 0.05, 0], [len, 0.02, 0.03, 0, 0, s * 0.08]], [1, 0.97 - i * 0.05, 0.78 - i * 0.07], p, r);
                put(g, [[0, 0.13, 0.09, 0.2], [0.32, 0.16, 0.09, 0.2], [0.46, 0.04, 0.06, 0.2]], i % 2 != 0 ? GOLD : [0.96, 0.96, 1], p, r);
            }
            put(g, [[0, 0.34, 0.36, 0.4], [0.1, 0.4, 0.42, 0.4], [0.2, 0.2, 0.24, 0.4]], GOLD, [s * 0.5, top + 0.0, 0], [0, 0, -s * 0.25]);
            fin(g, 0.5, 0.16, 0.1, GOLD, [s * 0.56, top + 0.14, -0.02], [-0.25, 0, -s * 0.6], 0.1);
        }
        put(glow, [[-0.14, 0.03, 0.03, 0.6], [0, 0.2, 0.12, 0.6], [0.14, 0.03, 0.03, 0.6]], [0.6, 1, 1], [0, top - 0.25, 0.36]);
        for (int i = -2; i <= 2; i++) fin(g, 0.32 - Math.abs(i) * 0.07, 0.08, 0.07, GOLD, [i * 0.1, top + 0.42, 0.08 - Math.abs(i) * 0.04], [0.1, 0, -i * 0.16], 0.1);
        return new() { geo = g, glow = glow };
    }
}
