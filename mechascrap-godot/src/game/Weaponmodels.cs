// 무기 외형 (원점 = 손/어깨 장착점, 앞 = +Z). game/weaponmodels.js 이식
//  { geo, glow, muzzle, parts } — parts 는 따로 움직이는 부분:
//    spin: 축('x'|'y'|'z') 회전, idle/fire = 평소/쏠 때 속도(rad/s)   slide: 쏠 때 뒤로 밀리는 거리(+Z 기준)   bob: 떠서 흔들림
using static MechaScrap.Shapes;
namespace MechaScrap;

public static class Weaponmodels
{
    static readonly double[] S2 = [-1, 1]; static readonly V3 WHITE = [0.86, 0.87, 0.9];
    // 무기 대표 색: 카드, 탄, 기체에 달린 무기의 발광 부분이 같은 색 (weapons.js 의 color 와 같게 유지)
    public static readonly Obj<V3> SIG = new()
    {
        ["mg"] = [1, 0.85, 0.3], ["shotgun"] = [1, 0.55, 0.2], ["missile"] = [1, 0.42, 0.25], ["laser"] = [0.45, 1, 1], ["saber"] = [0.5, 0.72, 1], ["flamer"] = [1, 0.5, 0.12], ["rod"] = [1, 0.65, 0.2],
        ["saw"] = [0.85, 0.9, 1], ["tesla"] = [0.55, 0.85, 1], ["mine"] = [1, 0.72, 0.25], ["disc"] = [0.4, 1, 0.9], ["stomp"] = [1, 0.8, 0.45], ["gravity"] = [0.75, 0.45, 1], ["gauss"] = [1, 0.88, 0.35],
        ["turret"] = [0.4, 1, 0.55], ["cluster"] = [1, 0.5, 0.3], ["ricochet"] = [0.75, 1, 0.45], ["cannon"] = [1, 0.62, 0.25], ["funnel"] = [0.45, 1, 0.95],
        ["harpoon"] = [1, 0.45, 0.6], ["frost"] = [0.6, 0.9, 1], ["drill"] = [1, 0.7, 0.3],
    };
    static (Geometry, Geometry) G2() => (new Geometry(), new Geometry());
    // 뾰족한 육각 톱니 원판 (XZ 평면)
    public static Geometry sawBlade(double r, int n, V3 c, V3 edge, double t = 0.05)
    {
        var g = new Geometry();
        add(g, Geometry.cylinder(r * 0.8, r * 0.8, t, n, c), [0, -t / 2, 0]);
        add(g, Geometry.cylinder(r * 0.45, r * 0.45, t * 1.5, 8, lit(c, 0.7)), [0, -t * 0.75, 0]);
        for (int i = 0; i < n; i++)
        {
                double a = ((double)i / n) * Math.PI * 2, b = a + (Math.PI * 2 / n) * 0.9, y = t * 0.4;
                V3 P(double q, double k, double y) => [Math.sin(q) * r * k, y, Math.cos(q) * r * k];
                g.tri(P(a, 0.76, y), P(b, 0.76, y), P(b, 1.12, 0), edge); g.tri(P(b, 0.76, -y), P(a, 0.76, -y), P(b, 1.12, 0), edge);
                g.quad(P(b, 0.76, -y), P(b, 1.12, 0), P(b, 1.12, 0), P(b, 0.76, y), edge);
        }
        return g;
    }

    public static readonly Obj<Func<Paint, WeaponModel>> WEAPON_MODELS = new()
    {
        // 작살포: 활처럼 벌어진 팔 + 뒤에 감긴 사슬 통, 쏘면 작살이 튀어 나간다
        ["harpoon"] = (P) => {
            var (g, glow) = G2(); Geometry b = new(); Geometry d = new(); var C = SIG["harpoon"];
            zloft(g, [[-0.42, 0.18, 0.2], [-0.28, 0.32, 0.3], [0.2, 0.3, 0.26], [0.42, 0.2, 0.18]], P.sub, [0, 0.16, 0]);
            foreach (var s in S2) { pipe(g, [[s * 0.1, 0.18, 0.3], [s * 0.36, 0.2, 0.2], [s * 0.5, 0.22, -0.08]], 0.045, STEEL); pipe(g, [[s * 0.5, 0.22, -0.08], [s * 0.2, 0.2, -0.2], [0, 0.2, -0.16]], 0.016, WHITE); cbox(glow, 0.07, 0.07, 0.07, C, [s * 0.5, 0.23, -0.08]); }
            cbox(g, 0.12, 0.05, 0.5, P.acc, [0, 0.33, -0.02]);
            xcyl(d, 0.19, 0.2, GREY, [0, 0, 0], 10); foreach (var s in S2) xcyl(d, 0.23, 0.03, DARK, [s * 0.12, 0, 0], 10); for (int i = 0; i < 3; i++) cbox(d, 0.3, 0.05, 0.36, P.acc, [0, 0, 0], [(i * Math.PI) / 3, 0, 0]);
            zcyl(b, 0.035, 0.8, GREY, [0, 0, -0.3], 6); add(b, Geometry.cone(0.11, 0.32, 4, WHITE), [0, 0, 0.48], [Math.PI / 2, 0, 0]); foreach (var s in S2) fin(b, 0.22, 0.1, 0.03, WHITE, [s * 0.05, 0, 0.56], [-Math.PI / 2, 0, s * 0.5], 0.1);
            return new() { geo = g, glow = glow, muzzle = [0, 0.24, 0.9], parts = [new() { geo = b, pos = [0, 0.27, 0.3], slide = 0.7 }, new() { geo = d, pos = [0, 0.12, -0.5], spin = "x", idle = 0.3, fire = 16 }] };
        },
        // 빙결포: 서리 낀 냉각 탱크 + 얼음 결정이 자란 포구
        ["frost"] = (P) => {
            var (g, glow) = G2(); Geometry b = new(); var C = SIG["frost"]; V3 ICE = [0.75, 0.93, 1];
            zloft(g, [[-0.3, 0.24, 0.22], [-0.18, 0.38, 0.34], [0.16, 0.36, 0.32], [0.3, 0.24, 0.22]], P.main, [0, 0.18, 0]);
            foreach (var s in S2) { zloft(g, [[-0.34, 0.1, 0.1, 0.5], [-0.26, 0.2, 0.2, 0.5], [0.08, 0.2, 0.2, 0.5], [0.16, 0.1, 0.1, 0.5]], P.sub, [s * 0.28, 0.2, -0.08]); cbox(glow, 0.05, 0.05, 0.28, C, [s * 0.385, 0.2, -0.1]); pipe(g, [[s * 0.28, 0.24, 0.08], [s * 0.2, 0.28, 0.24], [s * 0.08, 0.2, 0.34]], 0.03, GREY); }
            zcyl(g, 0.12, 0.34, GREY, [0, 0.18, 0.26], 8); zcyl(g, 0.17, 0.08, P.acc, [0, 0.18, 0.34], 8);
            for (int i = 0; i < 6; i++) { var a = (i / 6.0) * Math.PI * 2; var r = 0.13; add(b, Geometry.cone(0.055, 0.34 - (i % 2) * 0.1, 4, ICE), [Math.cos(a) * r, Math.sin(a) * r, 0], [Math.PI / 2 - Math.sin(a) * 0.35, 0, -Math.cos(a) * 0.35]); }
            foreach (var (x, z, h) in new[] { (0, -0.05, 0.3), (0.1, 0.06, 0.2), (-0.1, 0, 0.22) }) add(glow, Geometry.cone(0.06, h, 4, ICE), [x, 0.34, z], [0, 0, -x * 2]);
            return new() { geo = g, glow = glow, muzzle = [0, 0.18, 0.9], parts = [new() { geo = b, pos = [0, 0.18, 0.58], spin = "z", idle = 0.6, fire = 10 }] };
        },
        // 드릴 토피도: 발사 레일에 얹힌 큰 드릴
        ["drill"] = (P) => {
            var (g, glow) = G2(); Geometry b = new(); var C = SIG["drill"];
            zloft(g, [[-0.34, 0.2, 0.14], [-0.2, 0.32, 0.2], [0.26, 0.3, 0.18], [0.44, 0.2, 0.06]], P.sub, [0, 0.02, 0]); foreach (var s in S2) { zloft(g, [[-0.26, 0.05, 0.2], [0.4, 0.05, 0.12]], P.acc, [s * 0.19, 0.08, 0]); xcyl(g, 0.07, 0.06, STEEL, [s * 0.22, 0.02, -0.16], 8); }
            for (int i = 0; i < 4; i++) add(b, Geometry.cone(0.2 - i * 0.045, 0.18, 8, i % 2 != 0 ? C : [0.88, 0.88, 0.92]), [0, 0, 0.02 + i * 0.12], [Math.PI / 2, 0, 0]);
            zcyl(b, 0.17, 0.26, P.acc, [0, 0, -0.24], 8); zcyl(b, 0.19, 0.06, DARK, [0, 0, -0.04], 8); for (int i = 0; i < 3; i++) cbox(b, 0.04, 0.42, 0.12, STEEL, [0, 0, -0.18], [0, 0, (i * Math.PI) / 3]);
            cbox(glow, 0.22, 0.04, 0.05, C, [0, 0.03, 0.4]);
            return new() { geo = g, glow = glow, muzzle = [0, 0.1, 0.8], parts = [new() { geo = b, pos = [0, 0.26, 0.08], spin = "z", idle = 1.4, fire = 26, slide = -0.3 }] };
        },
        // 경전차 포탑을 뜯어 붙인 장포신: 쏘면 포신이 뒤로 밀린다
        ["cannon"] = (P) => {
            var (g, glow) = G2(); Geometry b = new(); V3 OL = [0.5, 0.42, 0.3];
            zloft(g, [[-0.4, 0.3, 0.2], [-0.24, 0.52, 0.36], [0.16, 0.5, 0.34], [0.36, 0.3, 0.22]], OL, [0, 0.24, 0]);
            zloft(g, [[-0.3, 0.2, 0.05], [-0.2, 0.34, 0.1], [0.06, 0.3, 0.08]], lit(OL, 0.7), [0, 0.43, 0]);
            add(g, Geometry.cylinder(0.08, 0.1, 0.1, 8, DARK), [0.1, 0.46, -0.12]);
            foreach (var s in S2) cbox(g, 0.06, 0.22, 0.36, P.acc, [s * 0.27, 0.22, -0.04]);
            zcyl(b, 0.075, 0.82, GREY, [0, 0, 0], 8); zcyl(b, 0.1, 0.24, DARK, [0, 0, 0.18], 8);
            zloft(b, [[0, 0.16, 0.14], [0.05, 0.26, 0.2], [0.16, 0.26, 0.2], [0.21, 0.18, 0.16]], DARK, [0, 0, 0.74]);
            zcyl(glow, 0.06, 0.03, SIG["cannon"], [0, 0, 0.94], 8); cbox(glow, 0.3, 0.05, 0.05, SIG["cannon"], [0, 0, 0.4]);
            return new() { geo = g, glow = null, muzzle = [0, 0.26, 1.24], parts = [new() { geo = b, glow = glow, pos = [0, 0.26, 0.28], slide = 0.3 }] };
        },
        // 개틀링: 여섯 총열 묶음이 돈다 + 옆 드럼 탄창 + 탄띠
        ["mg"] = (P) => {
            var (g, glow) = G2(); Geometry b = new();
            zloft(g, [[-0.26, 0.2, 0.22], [-0.16, 0.3, 0.32], [0.14, 0.3, 0.32], [0.22, 0.24, 0.24]], DARK);
            cbox(g, 0.16, 0.08, 0.3, P.main, [0, 0.19, -0.02]); cbox(g, 0.05, 0.12, 0.05, P.acc, [0, 0.25, 0.1]);
            xcyl(g, 0.19, 0.17, P.sub, [-0.25, -0.06, -0.02], 12); xcyl(g, 0.08, 0.2, GREY, [-0.26, -0.06, -0.02], 8);
            pipe(g, [[-0.22, 0.12, -0.02], [-0.12, 0.2, 0.04], [0, 0.16, 0.08]], 0.05, BRASS);
            for (int i = 0; i < 6; i++) { var a = (i / 6.0) * Math.PI * 2; zcyl(b, 0.034, 0.66, GREY, [Math.cos(a) * 0.088, Math.sin(a) * 0.088, 0], 6); }
            zcyl(b, 0.05, 0.56, DARK, [0, 0, 0], 6);
            foreach (var z in new[] { 0.1, 0.52 }) zcyl(b, 0.142, 0.055, STEEL, [0, 0, z], 10);
            cbox(b, 0.05, 0.06, 0.07, P.acc, [0, 0.14, 0.13]);                                             // 회전이 보이게 하는 표시
            zcyl(glow, 0.1, 0.02, SIG["mg"], [0, 0, 0.655], 6);
            return new() { geo = g, glow = null, muzzle = [0, 0, 0.95], parts = [new() { geo = b, glow = glow, pos = [0, 0, 0.22], spin = "z", idle = 0.8, fire = 34 }] };
        },
        // 산탄총: 넓적한 쌍열 + 방열판 + 뒤로 당겨지는 펌프
        ["shotgun"] = (P) => {
            var (g, glow) = G2(); Geometry b = new();
            zloft(g, [[-0.3, 0.2, 0.18], [-0.2, 0.36, 0.3], [0.1, 0.38, 0.3], [0.22, 0.34, 0.22]], STEEL, [0, 0.02, 0]);
            foreach (var s in S2) { zcyl(g, 0.095, 0.6, DARK, [s * 0.105, 0.05, 0.18], 8); zcyl(g, 0.115, 0.07, GREY, [s * 0.105, 0.05, 0.72], 8); }
            for (int i = 0; i < 4; i++) cbox(g, 0.32, 0.05, 0.05, GREY, [0, 0.15, 0.3 + i * 0.1]);
            zloft(g, [[-0.14, 0.22, 0.05], [0.08, 0.26, 0.09]], P.sub, [0, 0.19, -0.04]);
            zloft(b, [[0, 0.24, 0.1], [0.04, 0.32, 0.15], [0.2, 0.32, 0.15], [0.24, 0.24, 0.1]], P.trim); for (int i = 0; i < 3; i++) cbox(b, 0.34, 0.05, 0.05, lit(P.trim, 0.6), [0, -0.06, 0.06 + i * 0.06]);
            for (int i = 0; i < 4; i++) { zcyl(g, 0.034, 0.05, BRASS, [0.215, 0.02, -0.16 + i * 0.085], 6); cbox(glow, 0.05, 0.1, 0.05, SIG["shotgun"], [0.21, 0.04, -0.13 + i * 0.085]); }
            foreach (var s in S2) zcyl(glow, 0.07, 0.02, SIG["shotgun"], [s * 0.105, 0.05, 0.785], 8);
            return new() { geo = g, glow = glow, muzzle = [0, 0.05, 0.86], parts = [new() { geo = b, pos = [0, -0.1, 0.38], slide = 0.26 }] };
        },
        // 미사일 포드: 2×3 발사관 상자, 뚜껑이 열려 붉은 탄두가 보인다
        ["missile"] = (P) => {
            var (g, glow) = G2();
            zloft(g, [[-0.34, 0.44, 0.26], [-0.26, 0.58, 0.4], [0.14, 0.6, 0.42], [0.2, 0.56, 0.38]], P.sub, [0, 0.24, 0]);
            cbox(g, 0.52, 0.34, 0.05, DARK, [0, 0.24, 0.2]);
            for (int i = 0; i < 6; i++) {
                var x = -0.17 + (i % 3) * 0.17; var y = 0.16 + (i > 2 ? 0.16 : 0);
                zcyl(g, 0.075, 0.05, GREY, [x, y, 0.19], 8); zcyl(g, 0.055, 0.08, WHITE, [x, y, 0.19], 8);
                add(glow, Geometry.cone(0.052, 0.13, 8, SIG["missile"]), [x, y, 0.26], [Math.PI / 2, 0, 0]);
            }
            cbox(g, 0.56, 0.05, 0.24, P.main, [0, 0.49, 0.18], [-0.75, 0, 0]);                              // 위로 들린 뚜껑
            cbox(g, 0.62, 0.06, 0.07, P.acc, [0, 0.36, -0.08]); foreach (var s in S2) cbox(g, 0.05, 0.2, 0.2, P.trim, [s * 0.31, 0.22, -0.08]);
            put(g, [[0, 0.22, 0.22], [0.08, 0.3, 0.28]], STEEL, [0, -0.03, 0]);
            return new() { geo = g, glow = glow, muzzle = [0, 0.24, 0.36] };
        },
        // 레이저: 두 갈래 집속침 사이에 떠 있는 수정 심지와 고리
        ["laser"] = (P) => {
            var (g, glow) = G2(); Geometry r = new(); Geometry rg = new(); var C = SIG["laser"];
            zloft(g, [[-0.34, 0.12, 0.14], [-0.2, 0.26, 0.28], [0.1, 0.28, 0.28], [0.26, 0.16, 0.18]], P.main);
            foreach (var s in S2) { zloft(g, [[0, 0.05, 0.14], [0.3, 0.07, 0.16], [0.86, 0.04, 0.05]], P.main, [s * 0.12, 0, 0.14], [0, -s * 0.04, 0]); zloft(g, [[0, 0.05, 0.05], [0.5, 0.05, 0.05]], P.sub, [s * 0.16, 0, 0.22]); }
            cbox(g, 0.12, 0.18, 0.2, STEEL, [0, -0.18, -0.02]); cbox(g, 0.1, 0.08, 0.2, P.acc, [0, 0.17, -0.06]);
            zloft(glow, [[0.1, 0.05, 0.05, 0.6], [0.3, 0.11, 0.11, 0.6], [0.78, 0.07, 0.07, 0.6], [0.94, 0.01, 0.01, 0.6]], C);
            foreach (var s in S2) cbox(glow, 0.03, 0.04, 0.2, C, [s * 0.145, 0.06, 0.0]);
            foreach (var z in new[] { 0, 0.2 }) { add(r, ring(0.19 - z * 0.2, 0.045, 0.05, 6, GREY), [0, 0, z], [Math.PI / 2, 0, 0]); for (int i = 0; i < 3; i++) { var a = (i / 3.0) * Math.PI * 2; cbox(rg, 0.05, 0.05, 0.06, C, [Math.sin(a) * (0.17 - z * 0.2), Math.cos(a) * (0.17 - z * 0.2), z]); } }
            return new() { geo = g, glow = glow, muzzle = [0, 0, 1.05], parts = [new() { geo = r, glow = rg, pos = [0, 0, 0.42], spin = "z", idle = 1.4, fire = 18 }] };
        },
        // 빔 세이버: 손을 감싼 코등이 + 끝이 뾰족한 넓은 광인 (가운데는 흰색)
        ["saber"] = (P) => {
            var (g, glow) = G2();
            zloft(g, [[-0.12, 0.2, 0.22], [0.0, 0.28, 0.32], [0.18, 0.24, 0.28], [0.22, 0.16, 0.2]], P.main, [0, 0.05, 0]);
            zcyl(g, 0.055, 0.4, DARK, [0, 0.04, 0.04], 8); zcyl(g, 0.075, 0.05, P.acc, [0, 0.04, 0.24], 8);
            zloft(g, [[0, 0.1, 0.08], [0.05, 0.4, 0.09], [0.1, 0.3, 0.06]], P.sub, [0, 0.04, 0.36]);        // 코등이
            foreach (var s in S2) fin(g, 0.16, 0.05, 0.06, P.acc, [s * 0.17, 0.04, 0.42], [Math.PI / 2 - 0.1, 0, -s * 0.35], 0.2);
            V3 E = [0.34, 0.58, 1]; V3 C = [0.86, 0.95, 1];
            zloft(glow, [[0.46, 0.12, 0.04, 0.1], [0.56, 0.24, 0.05, 0.1], [1.66, 0.2, 0.045, 0.1], [2.02, 0.01, 0.02, 0.1, 0, 0.05]], E, [0, 0.04, 0]);
            zloft(glow, [[0.46, 0.05, 0.085], [0.6, 0.1, 0.085], [1.6, 0.08, 0.07], [1.86, 0.01, 0.05, 0.3, 0, 0.02]], C, [0, 0.04, 0]);
            return new() { geo = g, glow = glow, muzzle = [0, 0, 0.6], blade = true };
        },
        // 등에 진 비행 포대 거치대
        ["funnel"] = (P) => {
            var (g, glow) = G2();
            put(g, [[0, 0.3, 0.16], [0.1, 0.5, 0.22], [0.3, 0.54, 0.22], [0.42, 0.36, 0.14]], STEEL);
            foreach (var s in S2) foreach (var k in new[] { 0, 1 }) {
                fin(g, 0.78 - k * 0.18, 0.2, 0.08, k != 0 ? P.sub : P.main, [s * (0.2 + k * 0.16), 0.14, -0.04], [-0.35, 0, -s * (0.3 + k * 0.45)], 0.15, -0.06);
                fin(glow, 0.5 - k * 0.12, 0.05, 0.1, SIG["funnel"], [s * (0.22 + k * 0.18), 0.24, -0.02], [-0.35, 0, -s * (0.3 + k * 0.45)], 0.3, -0.05);
            }
            cbox(glow, 0.3, 0.05, 0.05, SIG["funnel"], [0, 0.2, 0.115]);
            return new() { geo = g, glow = glow, muzzle = [0, 0.5, 0] };
        },
        // 화염방사기: 연료통 두 개 + 호스 + 벌어진 노즐 + 점화 불씨
        ["flamer"] = (P) => {
            var (g, glow) = G2(); V3 T = [0.86, 0.36, 0.14];
            zloft(g, [[-0.22, 0.2, 0.2], [-0.1, 0.3, 0.3], [0.2, 0.28, 0.28], [0.32, 0.18, 0.18]], STEEL);
            foreach (var s in S2) { zcyl(g, 0.115, 0.42, T, [s * 0.125, 0.26, -0.3], 10); add(g, Geometry.icosphere(0.112, 1, lit(T, 1.15)), [s * 0.125, 0.26, 0.12]); add(g, Geometry.icosphere(0.112, 1, lit(T, 0.7)), [s * 0.125, 0.26, -0.3]); zcyl(g, 0.122, 0.05, DARK, [s * 0.125, 0.26, -0.12], 10); }
            pipe(g, [[0.12, 0.26, 0.2], [0.24, 0.14, 0.3], [0.2, 0, 0.42], [0.06, 0, 0.46]], 0.032, DARK);
            zcyl(g, 0.075, 0.44, DARK, [0, 0, 0.28], 10); for (int i = 0; i < 3; i++) zcyl(g, 0.095, 0.035, GREY, [0, 0, 0.36 + i * 0.09], 10);
            add(g, Geometry.cylinder(0.17, 0.08, 0.2, 10, GREY, caps: false), [0, 0, 0.7], [Math.PI / 2, 0, 0]); add(g, Geometry.cylinder(0.12, 0.12, 0.02, 10, DARK), [0, 0, 0.8], [Math.PI / 2, 0, 0]);
            cbox(g, 0.05, 0.05, 0.3, STEEL, [0, -0.15, 0.68]);
            add(glow, Geometry.cone(0.05, 0.18, 6, SIG["flamer"]), [0, -0.13, 0.84], [Math.PI / 2, 0, 0]); add(glow, Geometry.cone(0.025, 0.12, 5, [1, 0.95, 0.6]), [0, -0.12, 0.84], [Math.PI / 2, 0, 0]);
            foreach (var s in S2) cbox(glow, 0.04, 0.04, 0.16, SIG["flamer"], [s * 0.125, 0.375, -0.02]);
            return new() { geo = g, glow = glow, muzzle = [0, 0, 0.95] };
        },
        // 전열 채찍: 마디마디 달아오른 채찍
        ["rod"] = (P) => {
            var (g, glow) = G2();
            zloft(g, [[-0.14, 0.18, 0.2], [0, 0.28, 0.3], [0.16, 0.22, 0.24], [0.24, 0.12, 0.12]], P.main, [0, 0.03, 0]);
            zcyl(g, 0.1, 0.06, P.acc, [0, 0.02, 0.2], 8);
            for (int i = 0; i < 6; i++) {
                var z = 0.36 + i * 0.165; var y = 0.02 - Math.sin(i * 0.75) * 0.07; var w = 0.13 - i * 0.012;
                zloft(g, [[-0.055, w * 0.6, w * 0.6], [0, w, w], [0.05, w * 0.7, w * 0.7]], DARK, [0, y, z]); zcyl(glow, w * 0.36, 0.1, [1, 0.5, 0.14], [0, y - 0.01, z + 0.04], 6);
            }
            fin(glow, 0.22, 0.1, 0.06, [1, 0.72, 0.3], [0, 0.03, 1.34], [Math.PI / 2, 0, 0], 0.05);
            return new() { geo = g, glow = glow, muzzle = [0, 0, 0.5] };
        },
        // 톱날 발사기: 돌아가는 큰 톱날을 두 갈래 팔이 물고 있다
        ["saw"] = (P) => {
            var (g, glow) = G2(); var b = sawBlade(0.34, 12, GREY, WHITE); Geometry bg = new();
            zloft(g, [[-0.2, 0.18, 0.18], [-0.08, 0.28, 0.26], [0.08, 0.24, 0.24]], STEEL);
            foreach (var s in S2) zloft(g, [[0, 0.07, 0.1], [0.36, 0.05, 0.06]], P.sub, [0, 0.13 + s * 0.09, 0.0]);
            add(g, Geometry.cylinder(0.05, 0.05, 0.26, 8, P.acc), [0, 0, 0.3]); add(g, Geometry.cylinder(0.09, 0.11, 0.08, 8, P.acc), [0, 0.22, 0.3]);
            add(bg, ring(0.2, 0.035, 0.07, 10, SIG["saw"]), [0, -0.035, 0]);
            return new() { geo = g, glow = null, muzzle = [0, 0.15, 0.3], parts = [new() { geo = b, glow = bg, pos = [0, 0.13, 0.3], spin = "y", idle = 5, fire = 30 }] };
        },
        // 테슬라 코일: 구리 감은 탑 + 번쩍이는 구 + 도는 전극
        ["tesla"] = (P) => {
            var (g, glow) = G2(); Geometry b = new(); Geometry bg = new(); var C = SIG["tesla"];
            put(g, [[0, 0.36, 0.36, 0.5], [0.08, 0.4, 0.4, 0.5], [0.16, 0.26, 0.26, 0.5]], DARK);
            add(g, Geometry.cylinder(0.06, 0.11, 0.5, 8, STEEL), [0, 0.14, 0]);
            for (int i = 0; i < 5; i++) add(g, ring(0.17 - i * 0.016, 0.07, 0.045, 10, BRASS), [0, 0.18 + i * 0.085, 0]);
            foreach (var s in S2) cbox(g, 0.05, 0.05, 0.05, P.acc, [s * 0.17, 0.1, 0.12]);
            add(glow, Geometry.icosphere(0.11, 1, [0.72, 0.94, 1]), [0, 0.74, 0]); for (int i = 0; i < 3; i++) add(glow, ring(0.13, 0.03, 0.02, 8, C), [0, 0.24 + i * 0.17, 0]);
            for (int i = 0; i < 3; i++) { var a = (i / 3.0) * Math.PI * 2; add(b, loft([[-0.09, 0.03, 0.03], [0, 0.07, 0.07], [0.09, 0.03, 0.03]], GREY), [Math.sin(a) * 0.22, 0, Math.cos(a) * 0.22]); cbox(bg, 0.05, 0.05, 0.05, C, [Math.sin(a) * 0.22, 0, Math.cos(a) * 0.22]); }
            return new() { geo = g, glow = glow, muzzle = [0, 0.74, 0], parts = [new() { geo = b, glow = bg, pos = [0, 0.74, 0], spin = "y", idle = 2.4, fire = 16 }] };
        },
        // 지뢰 살포기: 회전 드럼에 지뢰가 박혀 있다
        ["mine"] = (P) => {
            var (g, glow) = G2(); Geometry b = new(); Geometry bg = new(); V3 M = [0.34, 0.37, 0.3];
            put(g, [[-0.16, 0.3, 0.2], [-0.06, 0.36, 0.3], [0.02, 0.26, 0.22]], P.sub);
            foreach (var s in S2) cbox(g, 0.05, 0.3, 0.12, STEEL, [s * 0.22, 0.12, 0]);
            xcyl(g, 0.05, 0.5, GREY, [0, 0.18, 0], 8); zloft(g, [[0, 0.2, 0.05], [0.24, 0.26, 0.08, 0.3, -0.12]], DARK, [0, -0.1, 0.1]);
            xcyl(b, 0.12, 0.34, STEEL, [0, 0, 0], 8);
            for (int i = 0; i < 6; i++) { var a = (i / 6.0) * Math.PI * 2; Geometry q = new(); Geometry e = new(); add(q, Geometry.cylinder(0.08, 0.1, 0.07, 8, M), [0, 0.11, 0]); add(e, Geometry.cylinder(0.03, 0.03, 0.03, 6, SIG["mine"]), [0, 0.175, 0]); foreach (var s in S2) { add(b, q, [s * 0.09, 0, 0], [a, 0, 0]); add(bg, e, [s * 0.09, 0, 0], [a, 0, 0]); } }
            cbox(glow, 0.3, 0.04, 0.04, SIG["mine"], [0, -0.05, 0.16]);
            return new() { geo = g, glow = glow, muzzle = [0, -0.2, 0.25], parts = [new() { geo = b, glow = bg, pos = [0, 0.18, 0], spin = "x", idle = 0.5, fire = 7 }] };
        },
        // 원반 투척기: 옆구리에 물린 빛나는 원반이 돈다
        ["disc"] = (P) => {
            var (g, glow) = G2(); Geometry b = new(); Geometry bg = new(); var C = SIG["disc"];
            put(g, [[-0.14, 0.14, 0.24], [0, 0.2, 0.36], [0.24, 0.2, 0.36], [0.36, 0.12, 0.2]], STEEL, [-0.04, 0, -0.04]);
            foreach (var s in S2) zloft(g, [[0, 0.06, 0.07], [0.3, 0.05, 0.05, 0.3, -s * 0.05]], P.trim, [0.12, 0.1 + s * 0.24, 0.02]);
            cbox(g, 0.22, 0.06, 0.2, P.acc, [-0.04, 0.35, -0.04]);
            xcyl(b, 0.14, 0.09, DARK, [0, 0, 0], 8); for (int i = 0; i < 4; i++) cbox(b, 0.07, 0.62, 0.05, P.main, [0, 0, 0], [(i * Math.PI) / 4, 0, 0]);
            add(bg, ring(0.35, 0.08, 0.06, 14, C), [0.03, 0, 0], [0, 0, Math.PI / 2]); xcyl(bg, 0.06, 0.12, C, [0, 0, 0], 6);
            return new() { geo = g, glow = null, muzzle = [0.1, 0.1, 0.3], parts = [new() { geo = b, glow = bg, pos = [0.12, 0.1, 0], spin = "x", idle = 3, fire = 22 }] };
        },
        // 충격 말뚝: 땅을 내리찍는 유압 해머
        ["stomp"] = (P) => {
            var (g, glow) = G2(); Geometry b = new(); Geometry bg = new();
            put(g, [[-0.16, 0.26, 0.28], [-0.06, 0.34, 0.36], [0.16, 0.34, 0.36], [0.26, 0.22, 0.24]], P.main);
            foreach (var s in S2) { add(g, Geometry.cylinder(0.045, 0.045, 0.36, 6, GREY), [s * 0.13, -0.42, 0.04]); cbox(g, 0.05, 0.16, 0.2, P.sub, [s * 0.18, 0.06, 0]); }
            cbox(g, 0.36, 0.06, 0.16, P.acc, [0, 0.18, 0]);
            add(b, Geometry.cylinder(0.07, 0.07, 0.4, 8, GREY), [0, 0.06, 0]); put(b, [[-0.12, 0.3, 0.3, 0.5], [-0.04, 0.42, 0.42, 0.5], [0.06, 0.4, 0.4, 0.5], [0.12, 0.2, 0.2, 0.5]], DARK);
            for (int i = 0; i < 4; i++) { var a = (i / 4.0) * Math.PI * 2 + 0.78; add(b, Geometry.cone(0.05, 0.12, 4, GREY), [Math.sin(a) * 0.13, -0.1, Math.cos(a) * 0.13], [Math.PI, 0, 0]); }
            add(bg, Geometry.cylinder(0.215, 0.215, 0.03, 8, SIG["stomp"]), [0, -0.01, 0]); foreach (var s in S2) cbox(glow, 0.04, 0.12, 0.05, SIG["stomp"], [s * 0.18, 0.06, 0.12]);
            return new() { geo = g, glow = glow, muzzle = [0, -0.6, 0.04], parts = [new() { geo = b, glow = bg, pos = [0, -0.5, 0.04], bob = 0.03, drop = 0.16 }] };
        },
        // 중력장: 집게가 검은 구를 붙잡고, 고리 두 개가 엇갈려 돈다
        ["gravity"] = (P) => {
            var (g, glow) = G2(); Geometry b = new(); Geometry r = new(); var C = SIG["gravity"];
            put(g, [[0, 0.34, 0.2], [0.12, 0.46, 0.28], [0.26, 0.3, 0.2]], STEEL);
            for (int i = 0; i < 3; i++) { var a = (i / 3.0) * Math.PI * 2 + Math.PI; Geometry q = new(); add(q, loft([[0, 0.1, 0.07], [0.3, 0.08, 0.06, 0.3, 0.15], [0.56, 0.03, 0.03, 0.3, 0.02]], P.sub), [0, 0.22, 0.12]); add(g, q, [0, 0, 0], [0, a, 0]); }
            cbox(glow, 0.26, 0.05, 0.05, C, [0, 0.14, 0.14]);
            add(b, Geometry.icosphere(0.12, 1, [0.05, 0.03, 0.1])); add(r, ring(0.25, 0.035, 0.03, 14, C), [0, -0.015, 0], [0.5, 0, 0.3]); add(r, ring(0.2, 0.03, 0.03, 12, lit(C, 1.4)), [0, -0.015, 0], [-0.7, 0, -0.5]);
            return new() { geo = g, glow = glow, muzzle = [0, 0.7, 0], parts = [new() { geo = b, glow = r, pos = [0, 0.62, 0], spin = "y", idle = 2.6, fire = 14, bob = 0.03 }] };
        },
        // 가우스: 길게 뻗은 두 줄 레일 + 전자석 마디, 탄심이 레일을 따라 밀린다
        ["gauss"] = (P) => {
            var (g, glow) = G2(); Geometry b = new(); Geometry bg = new(); var C = SIG["gauss"];
            zloft(g, [[-0.44, 0.18, 0.16], [-0.32, 0.32, 0.3], [0.06, 0.32, 0.3], [0.2, 0.24, 0.22]], P.sub, [0, 0.12, 0]);
            foreach (var s in S2) zloft(g, [[0, 0.07, 0.14], [0.9, 0.06, 0.12], [1.14, 0.05, 0.03]], GREY, [s * 0.1, 0.13, 0.14]);
            for (int i = 0; i < 4; i++) { cbox(g, 0.32, 0.05, 0.1, P.acc, [0, 0.22, 0.24 + i * 0.22]); cbox(g, 0.32, 0.05, 0.1, DARK, [0, 0.04, 0.24 + i * 0.22]); }
            zcyl(g, 0.07, 0.26, BRASS, [0, 0.3, -0.34], 8); pipe(g, [[0, 0.3, -0.1], [0.12, 0.28, 0.02], [0.14, 0.2, 0.12]], 0.025, DARK);
            cbox(glow, 0.05, 0.04, 0.98, C, [0, 0.13, 0.68]);
            zloft(b, [[0, 0.1, 0.1], [0.16, 0.1, 0.1], [0.26, 0.02, 0.02]], GREY); cbox(bg, 0.12, 0.05, 0.05, C, [0, 0, 0.06]);
            return new() { geo = g, glow = glow, muzzle = [0, 0.14, 1.3], parts = [new() { geo = b, glow = bg, pos = [0, 0.13, 0.86], slide = 0.66 }] };
        },
        // 자동 포탑: 받침 위에서 고개를 돌리는 쌍총 감시 포탑
        ["turret"] = (P) => {
            var (g, glow) = G2(); Geometry b = new(); Geometry bg = new(); var C = SIG["turret"];
            add(g, Geometry.cylinder(0.24, 0.32, 0.14, 10, STEEL), [0, 0.16, 0]); add(g, Geometry.cylinder(0.12, 0.16, 0.08, 8, GREY), [0, 0.3, 0]); add(glow, Geometry.cylinder(0.265, 0.265, 0.03, 10, C), [0, 0.22, 0]);
            put(b, [[-0.12, 0.24, 0.3], [0, 0.36, 0.42], [0.12, 0.32, 0.36], [0.18, 0.16, 0.2]], P.main);
            foreach (var s in S2) { zcyl(b, 0.04, 0.34, GREY, [s * 0.12, 0, 0.18], 6); zcyl(b, 0.058, 0.08, DARK, [s * 0.12, 0, 0.46], 6); cbox(b, 0.06, 0.16, 0.2, P.sub, [s * 0.2, 0, -0.02]); }
            add(b, Geometry.cylinder(0.015, 0.02, 0.24, 4, GREY), [0.1, 0.16, -0.12]);
            cbox(bg, 0.14, 0.06, 0.04, C, [0, 0.05, 0.2]); cbox(bg, 0.04, 0.04, 0.04, [1, 0.3, 0.3], [0.1, 0.41, -0.12]);
            return new() { geo = g, glow = glow, muzzle = [0, 0.48, 0.55], parts = [new() { geo = b, glow = bg, pos = [0, 0.46, 0], scan = 0.5 }] };
        },
        // 확산탄: 하늘을 보고 선 굵은 박격포 세 문
        ["cluster"] = (P) => {
            var (g, glow) = G2(); Geometry b = new(); Geometry bg = new();
            put(g, [[-0.04, 0.38, 0.36], [0.06, 0.46, 0.44], [0.18, 0.4, 0.36]], P.sub); cbox(g, 0.48, 0.05, 0.14, P.acc, [0, 0.12, 0.12]);
            foreach (var (x, z, h) in new[] { (-0.13, 0.05, 0.5), (0.13, 0.05, 0.5), (0, -0.12, 0.6) }) {
                add(b, Geometry.cylinder(0.105, 0.09, h, 8, DARK), [x, 0, z]); add(b, Geometry.cylinder(0.125, 0.125, 0.07, 8, GREY), [x, h - 0.07, z]); add(b, Geometry.cylinder(0.115, 0.115, 0.05, 8, P.trim), [x, h * 0.4, z]);
                add(bg, Geometry.cylinder(0.08, 0.08, 0.02, 8, SIG["cluster"]), [x, h, z]);
            }
            cbox(glow, 0.34, 0.04, 0.04, SIG["cluster"], [0, 0.02, 0.215]);
            return new() { geo = g, glow = glow, muzzle = [0, 0.76, 0.2], parts = [new() { geo = b, glow = bg, pos = [0, 0.12, -0.02], rot = [0.35, 0, 0], recoilY = 0.14 }] };
        },
        // 도탄 리볼버: 큰 실린더가 한 칸씩 돈다
        ["ricochet"] = (P) => {
            var (g, glow) = G2(); Geometry b = new(); Geometry bg = new(); var C = SIG["ricochet"];
            zloft(g, [[-0.22, 0.14, 0.2], [-0.12, 0.18, 0.28], [-0.04, 0.16, 0.12]], STEEL, [0, 0.04, 0]); cbox(g, 0.14, 0.06, 0.62, STEEL, [0, 0.19, 0.24]);
            zloft(g, [[0.28, 0.14, 0.16], [0.36, 0.16, 0.2], [0.78, 0.13, 0.16], [0.84, 0.1, 0.12]], GREY, [0, 0.06, 0]); cbox(g, 0.05, 0.08, 0.05, P.acc, [0, 0.24, 0.5]);
            put(g, [[-0.26, 0.1, 0.14, 0.3, -0.06], [0, 0.12, 0.14]], [0.5, 0.33, 0.22], [0, -0.04, -0.1]); fin(g, 0.14, 0.05, 0.05, P.trim, [0, 0.16, -0.16], [-0.7, 0, 0]);
            zcyl(b, 0.14, 0.26, P.sub, [0, 0, -0.13], 12);
            for (int i = 0; i < 6; i++) { var a = (i / 6.0) * Math.PI * 2; zcyl(b, 0.045, 0.28, DARK, [Math.cos(a) * 0.1, Math.sin(a) * 0.1, -0.14], 6); zcyl(bg, 0.03, 0.3, C, [Math.cos(a) * 0.1, Math.sin(a) * 0.1, -0.15], 6); }
            zcyl(glow, 0.045, 0.02, C, [0, 0.06, 0.84], 6);
            return new() { geo = g, glow = glow, muzzle = [0, 0.06, 0.88], parts = [new() { geo = b, glow = bg, pos = [0, 0.04, 0.12], spin = "z", idle = 0, fire = 12 }] };
        },
    };
}
