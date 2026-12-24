// 진화 무기 외형: 검은 강철 + 금장으로 다시 칠하고, 무기마다 고유한 장치를 덧붙인다. game/evomodels.js 이식
//  add(g, gl, ex, C): g = 쇠 부분, gl = 빛나는 부분, ex(geo, glow, 옵션) = 따로 도는 부분, C = 무기 대표 색
using static MechaScrap.Shapes;
using static MechaScrap.Weaponmodels;
namespace MechaScrap;

public static class Evomodels
{
    static readonly double[] S2 = [-1, 1]; const double TAU = Math.PI * 2; static readonly V3 GOLD = [1, 0.8, 0.32], INK = [0.31, 0.31, 0.42], HOT = [1, 0.95, 0.7];
    static Geometry zring(Geometry g, double r, double t, double h, int n, V3 c, V3 p) => add(g, ring(r, t, h, n, c), p, [Math.PI / 2, 0, 0]);
    static Geometry claw(Geometry g, double len, double w, V3 c, V3 p, V3 r) => put(g, [[0, w, w, 0.3], [len * 0.55, w * 0.7, w * 0.7, 0.3, w * 0.5], [len, w * 0.1, w * 0.1, 0.3, w * 0.1]], c, p, r);

    public static readonly Obj<Action<Geometry, Geometry, Action<Geometry, Geometry, WeaponPart>, V3>> EVO_ADD = new()
    {
        // 위아래로 총열 뭉치 둘을 더 달고 큰 탄통을 문다
        ["mg"] = (g, gl, ex, C) => {
            foreach (var s in S2) {
                Geometry b = new(); Geometry f = new();
                for (int i = 0; i < 5; i++) { var a = (i / 5.0) * TAU; zcyl(b, 0.026, 0.6, GREY, [Math.cos(a) * 0.06, Math.sin(a) * 0.06, 0], 5); }
                zcyl(b, 0.1, 0.06, GOLD, [0, 0, 0.44], 8); zcyl(f, 0.07, 0.02, C, [0, 0, 0.6], 6);
                ex(b, f, new() { pos = [s * 0.24, 0.12, 0.2], spin = "z", idle = -1.2, fire = -40 });
                zloft(g, [[-0.2, 0.12, 0.14], [0.02, 0.2, 0.2], [0.22, 0.18, 0.18]], INK, [s * 0.24, 0.12, 0]);
            }
            zcyl(g, 0.17, 0.22, INK, [0, 0.24, -0.34], 10); zcyl(gl, 0.1, 0.24, C, [0, 0.24, -0.35], 8);
        },
        // 용머리: 벌린 턱, 뿔, 목구멍의 불빛
        ["shotgun"] = (g, gl, ex, C) => {
            zloft(g, [[0.34, 0.42, 0.08], [0.6, 0.46, 0.14], [0.92, 0.2, 0.06, 0.3, 0.04]], INK, [0, 0.2, 0]); zloft(g, [[0.34, 0.34, 0.06], [0.62, 0.36, 0.08], [0.84, 0.16, 0.04, 0.3, -0.06]], GOLD, [0, -0.1, 0]);
            foreach (var s in S2) {
                for (int i = 0; i < 3; i++) add(g, Geometry.cone(0.03, 0.12, 4, BONE), [s * (0.17 - i * 0.03), 0.16, 0.64 + i * 0.1], [Math.PI, 0, 0]);
                fin(g, 0.42, 0.13, 0.08, GOLD, [s * 0.16, 0.26, 0.42], [-1.15, 0, -s * 0.4], 0.1); cbox(gl, 0.05, 0.05, 0.1, [1, 0.25, 0.1], [s * 0.2, 0.25, 0.66]);
            }
            zcyl(gl, 0.12, 0.03, C, [0, 0.05, 0.78], 8);
        },
        // 양옆에 접히는 날개 포드를 달아 발사관이 두 배
        ["missile"] = (g, gl, ex, C) => {
            foreach (var s in S2) {
                zloft(g, [[-0.26, 0.2, 0.3], [-0.18, 0.28, 0.42], [0.18, 0.28, 0.44], [0.24, 0.22, 0.38]], INK, [s * 0.47, 0.3, 0], [0, s * 0.12, 0]);
                for (int i = 0; i < 4; i++) { var x = s * 0.5 + (i % 2 != 0 ? 0.065 : -0.065); var y = 0.21 + (i > 1 ? 0.17 : 0); zcyl(g, 0.062, 0.05, GOLD, [x, y, 0.22], 7); add(gl, Geometry.cone(0.045, 0.14, 6, C), [x, y, 0.26], [Math.PI / 2, 0, 0]); }
                fin(g, 0.4, 0.26, 0.05, GOLD, [s * 0.52, 0.5, -0.14], [-0.5, 0, -s * 0.35], 0.3);
            }
            put(g, [[0, 0.3, 0.2, 0.3], [0.1, 0.2, 0.12, 0.3]], GOLD, [0, 0.5, -0.16]); add(gl, Geometry.icosphere(0.06, 0, C), [0, 0.64, -0.16]);
        },
        // 세 갈래 집속기와 큰 집광 고리
        ["laser"] = (g, gl, ex, C) => {
            for (int i = 0; i < 3; i++) { var a = (i / 3.0) * TAU + Math.PI / 2; var x = Math.cos(a) * 0.27; var y = Math.sin(a) * 0.27; zloft(g, [[0, 0.06, 0.06], [0.3, 0.12, 0.12], [0.86, 0.03, 0.03, 0.3, -y * 0.5, -x * 0.5]], INK, [x, y, 0.2]); zcyl(gl, 0.03, 0.34, C, [x * 1.12, y * 1.12, 0.34], 5); }
            Geometry r = new(); Geometry f = new(); zring(r, 0.36, 0.06, 0.06, 12, GOLD, [0, 0, 0]); for (int i = 0; i < 4; i++) { var a = (i / 4.0) * TAU; cbox(f, 0.08, 0.08, 0.09, C, [Math.cos(a) * 0.35, Math.sin(a) * 0.35, -0.03]); }
            ex(r, f, new() { pos = [0, 0, 0.34], spin = "z", idle = -1, fire = -14 });
        },
        // 광자 대검: 두꺼운 이중 날과 날개꼴 코등이
        ["saber"] = (g, gl, ex, C) => {
            foreach (var s in S2) {
                zloft(gl, [[0.6, 0.05, 0.05, 0.1], [0.72, 0.2, 0.05, 0.1], [1.72, 0.16, 0.045, 0.1, 0, -s * 0.03], [2.2, 0.01, 0.02, 0.1, 0, -s * 0.12]], [0.55, 0.78, 1], [s * 0.2, 0.04, 0]);
                fin(g, 0.5, 0.18, 0.07, GOLD, [s * 0.1, 0.04, 0.42], [Math.PI / 2 - 0.55, 0, -s * 0.95], 0.1);
                zloft(g, [[0.44, 0.05, 0.09], [0.7, 0.09, 0.1], [1.05, 0.02, 0.05]], INK, [s * 0.15, 0.04, 0]);
            }
            zloft(gl, [[1.6, 0.16, 0.07], [2.1, 0.1, 0.06], [2.5, 0.01, 0.03]], HOT, [0, 0.04, 0]);
            add(gl, Geometry.icosphere(0.08, 0, [0.8, 0.95, 1]), [0, 0.12, 0.4]);
        },
        // 부채꼴로 펼친 비행 포대 네 장 추가
        ["funnel"] = (g, gl, ex, C) => {
            foreach (var s in S2) for (int i = 0; i < 2; i++) { V3 r = [-0.25, 0, -s * (1.15 + i * 0.4)]; V3 p = [s * 0.3, 0.12 - i * 0.05, -0.08]; fin(g, 0.82 - i * 0.16, 0.2, 0.08, i != 0 ? GOLD : INK, p, r, 0.12); fin(gl, 0.56 - i * 0.1, 0.05, 0.1, C, [p[0], p[1] + 0.03, p[2] + 0.02], r, 0.3); }
            add(g, ring(0.24, 0.05, 0.06, 10, GOLD), [0, 0.2, 0.1], [Math.PI / 2, 0, 0]); add(gl, Geometry.icosphere(0.1, 1, HOT), [0, 0.2, 0.14]);
        },
        // 푸른 지옥불: 악마 뿔 화구와 푸른 불꽃
        ["flamer"] = (g, gl, ex, C) => {
            V3 B = [0.35, 0.6, 1];
            for (int i = 0; i < 5; i++) { var a = (i / 5.0) * TAU + Math.PI / 2; claw(g, 0.34, 0.09, i != 0 ? INK : GOLD, [Math.cos(a) * 0.15, Math.sin(a) * 0.15, 0.7], [Math.PI / 2, 0, 0]); }
            add(gl, Geometry.cone(0.1, 0.42, 7, B), [0, 0, 0.8], [Math.PI / 2, 0, 0]); add(gl, Geometry.cone(0.05, 0.3, 6, [0.85, 0.95, 1]), [0, 0.01, 0.8], [Math.PI / 2, 0, 0]);
            foreach (var s in S2) { fin(g, 0.44, 0.13, 0.08, GOLD, [s * 0.2, 0.32, 0.0], [-0.7, 0, -s * 0.5], 0.1); zcyl(gl, 0.05, 0.36, B, [s * 0.25, 0.26, -0.28], 6); }
            zcyl(g, 0.12, 0.46, INK, [0, 0.42, -0.34], 10); zcyl(gl, 0.125, 0.08, B, [0, 0.42, -0.14], 10);
        },
        // 뇌룡: 끝이 용 발톱이 되고 등줄기를 따라 번개 가시
        ["rod"] = (g, gl, ex, C) => {
            V3 E = [0.6, 0.85, 1];
            for (int i = 0; i < 6; i++) { var z = 0.36 + i * 0.165; fin(gl, 0.2 - i * 0.014, 0.1, 0.04, E, [0, 0.06, z], [-0.6, 0, 0], 0.05); foreach (var s in S2) fin(g, 0.12, 0.07, 0.04, GOLD, [s * 0.05, 0.02, z], [-0.5, 0, -s * 1.3], 0.05); }
            for (int i = 0; i < 3; i++) { var a = (i / 3.0) * TAU + Math.PI / 2; claw(g, 0.3, 0.07, GOLD, [Math.cos(a) * 0.05, Math.sin(a) * 0.05, 1.26], [Math.PI / 2 + Math.sin(a) * -0.4, 0, -Math.cos(a) * 0.5]); }
            add(gl, Geometry.icosphere(0.09, 0, E), [0, 0.02, 1.36]);
        },
        // 두 겹 대형 톱날이 반대로 돈다
        ["saw"] = (g, gl, ex, C) => {
            ex(sawBlade(0.43, 10, INK, GOLD, 0.06), null, new() { pos = [0, 0.04, 0.34], spin = "y", idle = -4, fire = -24 });
            Geometry f = new(); add(f, ring(0.3, 0.05, 0.02, 14, C), [0, 0.02, 0]); ex(null, f, new() { pos = [0, 0.06, 0.34], spin = "y", idle = -4, fire = -24 });
            foreach (var s in S2) fin(g, 0.36, 0.14, 0.06, GOLD, [s * 0.14, 0.12, -0.06], [-0.9, 0, -s * 0.5], 0.1);
        },
        // 쌍둥이 탑과 번개 왕관
        ["tesla"] = (g, gl, ex, C) => {
            foreach (var s in S2) {
                add(g, Geometry.cylinder(0.04, 0.08, 0.46, 7, INK), [s * 0.28, 0.08, 0]); for (int i = 0; i < 4; i++) add(g, ring(0.12 - i * 0.012, 0.05, 0.04, 8, GOLD), [s * 0.28, 0.14 + i * 0.09, 0]);
                add(gl, Geometry.icosphere(0.08, 1, C), [s * 0.28, 0.6, 0]); pipe(gl, [[s * 0.28, 0.6, 0], [s * 0.2, 0.72, 0.04], [s * 0.15, 0.66, 0], [s * 0.06, 0.76, 0]], 0.014, HOT);
            }
            for (int i = 0; i < 5; i++) { var a = (i / 5.0) * TAU; fin(g, 0.24, 0.09, 0.04, GOLD, [Math.sin(a) * 0.12, 0.8, Math.cos(a) * 0.12], [Math.cos(a) * 0.5, a, -Math.sin(a) * 0.5], 0.1); }
        },
        // 드럼 양옆에 살포 날개, 붉은 경고등 줄
        ["mine"] = (g, gl, ex, C) => {
            foreach (var s in S2) { xcyl(g, 0.24, 0.07, INK, [s * 0.27, 0.18, 0], 12); xcyl(gl, 0.13, 0.09, [1, 0.35, 0.2], [s * 0.27, 0.18, 0], 8); for (int i = 0; i < 6; i++) { var a = (i / 6.0) * TAU; cbox(g, 0.06, 0.08, 0.08, GOLD, [s * 0.28, 0.18 + Math.sin(a) * 0.25, Math.cos(a) * 0.25], [a, 0, 0]); } }
            zloft(g, [[0, 0.5, 0.05], [0.3, 0.62, 0.07, 0.3, -0.12]], INK, [0, -0.12, 0.12]); for (int i = 0; i < 4; i++) cbox(gl, 0.07, 0.05, 0.05, C, [-0.2 + i * 0.133, -0.2, 0.42]);
        },
        // 광륜: 두 배로 큰 금빛 원반이 하나 더, 햇살 돌기
        ["disc"] = (g, gl, ex, C) => {
            Geometry b = new(); Geometry f = new(); add(b, ring(0.52, 0.06, 0.05, 18, GOLD), [0.025, 0, 0], [0, 0, Math.PI / 2]); add(f, ring(0.45, 0.03, 0.07, 18, C), [0.035, 0, 0], [0, 0, Math.PI / 2]);
            for (int i = 0; i < 8; i++) { var a = (i / 8.0) * TAU; put(f, [[0, 0.03, 0.1, 0], [i % 2 != 0 ? 0.14 : 0.24, 0.02, 0.01, 0]], HOT, [0, Math.cos(a) * 0.5, Math.sin(a) * 0.5], [a, 0, 0]); }
            ex(b, f, new() { pos = [0.12, 0.1, 0], spin = "x", idle = -2, fire = -18 });
        },
        // 지진 발생기: 넓은 톱니 머리와 옆 배기통
        ["stomp"] = (g, gl, ex, C) => {
            Geometry b = new(); Geometry f = new(); put(b, [[-0.1, 0.4, 0.4, 0.6], [0, 0.6, 0.6, 0.6], [0.08, 0.5, 0.5, 0.6]], INK);
            for (int i = 0; i < 8; i++) { var a = (i / 8.0) * TAU; add(b, Geometry.cone(0.06, 0.18, 4, GOLD), [Math.sin(a) * 0.25, -0.02, Math.cos(a) * 0.25], [Math.PI, 0, 0]); } add(f, ring(0.32, 0.05, 0.04, 10, C), [0, 0.0, 0]);
            ex(b, f, new() { pos = [0, -0.52, 0.04], bob = 0.03, drop = 0.16 });
            foreach (var s in S2) { add(g, Geometry.cylinder(0.05, 0.06, 0.4, 7, GREY), [s * 0.24, 0.08, -0.1], [-0.3, 0, -s * 0.25]); cbox(gl, 0.06, 0.22, 0.05, [1, 0.45, 0.15], [s * 0.2, 0.04, 0.13]); }
            put(g, [[0, 0.3, 0.3, 0.4], [0.12, 0.14, 0.14, 0.4]], GOLD, [0, 0.24, 0]);
        },
        // 블랙홀: 검은 구가 커지고 넓은 강착 원반이 돈다
        ["gravity"] = (g, gl, ex, C) => {
            Geometry b = new(); Geometry f = new(); add(b, Geometry.icosphere(0.21, 1, [0.02, 0.01, 0.05]));
            add(f, ring(0.5, 0.1, 0.015, 20, [1, 0.6, 0.35]), [0, 0, 0]); add(f, ring(0.39, 0.09, 0.02, 18, [1, 0.85, 0.6]), [0, 0, 0]); add(f, ring(0.56, 0.03, 0.02, 20, C), [0, 0, 0], [0.12, 0, 0]);
            ex(b, f, new() { pos = [0, 0.64, 0], rot = [0.35, 0, 0.2], spin = "y", idle = 1.4, fire = 9, bob = 0.03 });
            foreach (var s in S2) claw(g, 0.5, 0.12, GOLD, [s * 0.26, 0.2, 0], [0, -s * Math.PI / 2, -s * 0.3]);
        },
        // 초전자포: 레일 길이 연장, 감은 코일 넷, 뒤 방열 날개
        ["gauss"] = (g, gl, ex, C) => {
            for (int i = 0; i < 4; i++) zring(g, 0.24 - i * 0.02, 0.06, 0.07, 10, i % 2 != 0 ? INK : GOLD, [0, 0.13, 0.42 + i * 0.22]);
            foreach (var s in S2) { zloft(g, [[1.0, 0.09, 0.18], [1.4, 0.06, 0.12], [1.62, 0.02, 0.02]], INK, [s * 0.13, 0.13, 0]); fin(g, 0.44, 0.2, 0.05, GOLD, [s * 0.14, 0.24, -0.3], [-0.9, 0, -s * 0.45], 0.15); }
            cbox(gl, 0.09, 0.07, 1.2, C, [0, 0.13, 0.9]); zcyl(gl, 0.09, 0.05, HOT, [0, 0.12, -0.46], 8);
        },
        // 등대: 돔 위에 도는 렌즈 네 개
        ["turret"] = (g, gl, ex, C) => {
            Geometry b = new(); Geometry f = new(); put(b, [[0, 0.3, 0.3, 0.5], [0.08, 0.38, 0.38, 0.5], [0.16, 0.2, 0.2, 0.5]], GOLD); for (int i = 0; i < 4; i++) { var a = (i / 4.0) * TAU; cbox(b, 0.1, 0.12, 0.1, INK, [Math.sin(a) * 0.2, 0.06, Math.cos(a) * 0.2], [0, a, 0]); cbox(f, 0.07, 0.08, 0.04, C, [Math.sin(a) * 0.26, 0.06, Math.cos(a) * 0.26], [0, a, 0]); }
            add(f, Geometry.icosphere(0.09, 1, HOT), [0, 0.22, 0]); ex(b, f, new() { pos = [0, 0.64, 0], spin = "y", idle = 2.2, fire = 5 });
            add(g, ring(0.38, 0.06, 0.07, 12, GOLD), [0, 0.18, 0]);
        },
        // 융단 폭격: 옆으로 포신 네 문 추가
        ["cluster"] = (g, gl, ex, C) => {
            Geometry b = new(); Geometry f = new();
            foreach (var s in S2) foreach (var k in new[] { 0, 1 }) { var x = s * (0.3 + k * 0.06); var z = 0.06 - k * 0.24; var h = 0.44 + k * 0.1; add(b, Geometry.cylinder(0.08, 0.075, h, 7, INK), [x, 0, z]); add(b, Geometry.cylinder(0.1, 0.1, 0.06, 7, GOLD), [x, h - 0.06, z]); add(f, Geometry.cylinder(0.06, 0.06, 0.02, 7, C), [x, h, z]); }
            ex(b, f, new() { pos = [0, 0.12, -0.02], rot = [0.35, 0, 0], recoilY = 0.14 });
            put(g, [[-0.06, 0.62, 0.3], [0.04, 0.74, 0.4], [0.14, 0.66, 0.32]], INK); cbox(gl, 0.7, 0.04, 0.04, C, [0, 0.04, 0.2]);
        },
        // 양옆 작살 두 발 장전, 뱃머리 장식
        ["harpoon"] = (g, gl, ex, C) => {
            foreach (var s in S2) { Geometry b = new(); zcyl(b, 0.025, 0.8, GREY, [0, 0, 0], 5); zloft(b, [[0.7, 0.05, 0.05], [0.78, 0.18, 0.05], [1.02, 0.01, 0.02]], GOLD); ex(b, null, new() { pos = [s * 0.22, 0.24, 0.1], slide = 0.6 }); zloft(g, [[-0.2, 0.1, 0.12], [0, 0.16, 0.16], [0.26, 0.12, 0.12]], INK, [s * 0.22, 0.24, 0]); zcyl(gl, 0.055, 0.03, C, [s * 0.22, 0.24, 0.26], 6); }
            fin(g, 0.4, 0.2, 0.07, GOLD, [0, 0.36, -0.2], [-0.8, 0, 0], 0.1);
        },
        // 얼음 결정 왕관과 서리 고리
        ["frost"] = (g, gl, ex, C) => {
            for (int i = 0; i < 6; i++) { var a = (i / 6.0) * TAU; Geometry q = new(); put(q, [[0, 0.07, 0.07, 0.6], [0.16, 0.09, 0.09, 0.6], [0.28 + (i % 2) * 0.08, 0.01, 0.01, 0.6]], [0.75, 0.92, 1]); add(i % 2 != 0 ? gl : g, q, [Math.cos(a) * 0.17, 0.18 + Math.sin(a) * 0.17, 0.4], [Math.PI / 2 - Math.sin(a) * 0.55, 0, -Math.cos(a) * 0.55]); }
            foreach (var s in S2) fin(g, 0.42, 0.18, 0.06, GOLD, [s * 0.16, 0.3, -0.12], [-0.7, 0, -s * 0.5], 0.1);
            Geometry f = new(); zring(f, 0.34, 0.03, 0.03, 14, C, [0, 0, 0]); ex(null, f, new() { pos = [0, 0.18, 0.3], spin = "z", idle = 1, fire = 8 });
        },
        // 지각 분쇄기: 옆 드릴 둘
        ["drill"] = (g, gl, ex, C) => {
            foreach (var s in S2) { Geometry b = new(); for (int i = 0; i < 4; i++) zloft(b, [[0, 0.17 - i * 0.04, 0.17 - i * 0.04, 0.4], [0.1, 0.13 - i * 0.035, 0.13 - i * 0.035, 0.4]], i % 2 != 0 ? GREY : GOLD, [0, 0, i * 0.1], [0, 0, i * 0.5]); ex(b, null, new() { pos = [s * 0.27, 0.18, 0.2], spin = "z", idle = -1.4, fire = -26, slide = -0.2 }); zloft(g, [[-0.2, 0.14, 0.16], [-0.05, 0.22, 0.24], [0.2, 0.2, 0.2]], INK, [s * 0.27, 0.18, 0]); cbox(gl, 0.05, 0.05, 0.2, C, [s * 0.37, 0.2, 0.04]); }
        },
        // 공성포: 위아래 쌍열 장포신 + 포방패 + 뒤로 뻗은 고정 발톱
        ["cannon"] = (g, gl, ex, C) => {
            Geometry b = new(); Geometry f = new();
            zcyl(b, 0.105, 0.95, INK, [0, 0, 0], 8); foreach (var z in new[] { 0.2, 0.42, 0.64 }) zcyl(b, 0.14, 0.07, GOLD, [0, 0, z], 8);
            zloft(b, [[0, 0.22, 0.2], [0.07, 0.36, 0.28], [0.2, 0.36, 0.28], [0.28, 0.24, 0.22]], INK, [0, 0, 0.88]);
            foreach (var s in S2) cbox(f, 0.03, 0.12, 0.12, C, [s * 0.18, 0, 1.02]);
            zcyl(f, 0.085, 0.04, HOT, [0, 0, 1.15], 8);
            ex(b, f, new() { pos = [0, 0.52, 0.2], slide = 0.4 });
            foreach (var s in S2) {
                zloft(g, [[0, 0.34, 0.5, 0.25], [0.07, 0.3, 0.44, 0.25]], GOLD, [s * 0.36, 0.38, 0.3], [0, s * 0.35, 0]);
                zloft(g, [[0.07, 0.24, 0.36, 0.25], [0.11, 0.18, 0.28, 0.25]], INK, [s * 0.36, 0.38, 0.3], [0, s * 0.35, 0]);
                cbox(gl, 0.04, 0.2, 0.03, C, [s * 0.4, 0.38, 0.43]);
                claw(g, 0.5, 0.13, GOLD, [s * 0.24, 0.16, -0.3], [0.5, Math.PI - s * 0.5, 0]);
            }
            zcyl(g, 0.15, 0.3, INK, [0, 0.52, -0.3], 8); zcyl(gl, 0.1, 0.32, C, [0, 0.52, -0.31], 8);
        },
        // 네온 핀볼: 총열 위 탄창 고리와 별 장식
        ["ricochet"] = (g, gl, ex, C) => {
            Geometry b = new(); Geometry f = new(); zring(b, 0.27, 0.05, 0.08, 12, GOLD, [0, 0, 0]); for (int i = 0; i < 6; i++) { var a = (i / 6.0) * TAU; add(f, Geometry.icosphere(0.055, 0, i % 2 != 0 ? C : [1, 0.5, 0.9]), [Math.cos(a) * 0.25, Math.sin(a) * 0.25, -0.04]); }
            ex(b, f, new() { pos = [0, 0.04, 0.14], spin = "z", idle = 1.6, fire = -14 });
            zloft(g, [[0.34, 0.2, 0.2], [0.44, 0.22, 0.24], [0.94, 0.17, 0.19], [1.02, 0.2, 0.22]], INK, [0, 0.06, 0]); foreach (var s in S2) cbox(gl, 0.03, 0.05, 0.5, C, [s * 0.11, 0.08, 0.68]);
        },
    };

    /** 진화한 무기 모델: 형식은 WEAPON_MODELS 와 같다 */
    public static WeaponModel evoModel(string id, Paint P)
    {
        var m = WEAPON_MODELS[id](new Paint { name = P.name, main = INK, sub = lit(P.sub, 0.85), trim = GOLD, acc = GOLD, eye = P.eye, fx = P.fx }); var extra = EVO_ADD[id];
        if (extra == null) return m;
        Geometry gl = new(); List<WeaponPart> parts = [.. m.parts];
        extra(m.geo, gl, (geo, glow, o) => { o.geo = geo; o.glow = glow; parts.push(o); }, SIG[id]);
        if (gl.vertexCount != 0) { if (m.glow != null) add(m.glow, gl); else parts.push(new WeaponPart { geo = null, glow = gl, pos = [0, 0, 0] }); }
        return new WeaponModel { geo = m.geo, glow = m.glow, muzzle = m.muzzle, blade = m.blade, parts = parts };
    }
}
