// 적 모델: { g 몸통, glow 발광, limbs 따로 움직이는 부분, bob [걸음 배율, 들썩임] }. game/enemymodels.js 이식
//  limb = { geo, kind, at: [{ p 위치, yaw, s 좌우(-1|1), ph 위상 }], rate, amp, lift, wind }
//    leg   앞뒤로 흔드는 다리 (이동 거리에 맞춰 움직여서 발이 미끄러지지 않는다)
//    crawl 옆으로 뻗은 벌레 다리      roll 바퀴      rotor 프로펠러(Y축)      drill Z축 회전
//    flap  날개                      arm  팔 (예비 동작 때 wind 각도로 치켜든다)      gun 조준 중 뒤로 당겨지는 포신
//  앞 = +Z. 종류마다 실루엣과 대표 색이 다르게: 벌레 = 회청, 자폭 = 주황, 사격 = 남색/올리브, 돌격 = 붉은색, 지원 = 흰색/초록
using static MechaScrap.Shapes;
using static MechaScrap.Weaponmodels;

namespace MechaScrap;

public static class Enemymodels
{
    static readonly double[] S2 = [-1, 1]; const double TAU = Math.PI * 2;
    static readonly V3 PURPLE = [0.44, 0.34, 0.58], DPURP = [0.25, 0.22, 0.34], RUST = [0.66, 0.34, 0.24], GUN = [0.2, 0.21, 0.26], OLIVE = [0.42, 0.47, 0.34], IRON = [0.42, 0.45, 0.56];
    static readonly V3 MOSS = [0.34, 0.5, 0.3], OCHRE = [0.74, 0.52, 0.2], WINE = [0.55, 0.18, 0.26], NAVY = [0.22, 0.29, 0.5], CREAM = [0.84, 0.82, 0.76], RED = [0.7, 0.2, 0.2], TEAL = [0.18, 0.5, 0.52], AMBER = [0.88, 0.58, 0.16], VIO = [0.46, 0.28, 0.62], SAND = [0.74, 0.62, 0.42], YEL = [0.94, 0.7, 0.16];
    static readonly V3 EYE = [1, 0.25, 0.3];
    static (Geometry, Geometry) G2() => (new Geometry(), new Geometry());
    static Geometry ico(Geometry g, double r, V3 c, V3 p, Scl? s = null, int d = 1, V3? rot = null) => add(g, Geometry.icosphere(r, d, c), p, rot, s);
    static Geometry cyl(Geometry g, double a, double b, double h, int n, V3 c, V3? p = null, V3? r = null) => add(g, Geometry.cylinder(a, b, h, n, c), p, r);
    // fn(sin, cos, 각도, 번호)
    static void around(int n, Action<double, double, double, int> fn, double o = 0) { for (int i = 0; i < n; i++) { double a = ((double)i / n) * TAU + o; fn(Math.sin(a), Math.cos(a), a, i); } }
    static void around(int n, Action<double, double, double> fn, double o = 0) => around(n, (x, z, a, _) => fn(x, z, a), o);
    static void around(int n, Action<double, double> fn, double o = 0) => around(n, (x, z, _, _) => fn(x, z), o);
    static Geometry make(Action<Geometry> fn) { var g = new Geometry(); fn(g); return g; }
    // 옆으로 뻗은 벌레 다리 (+X 로 자란다): 허벅지 위로, 정강이 아래로
    static Geometry bugLeg(double len, double up, double down, double w, V3 c, V3 c2) => make((g) => { seg(g, [0, 0, 0], [len * 0.42, up, 0], w, w * 1.2, c); seg(g, [len * 0.42, up, 0], [len, -down, 0], w * 0.75, w * 0.9, c2); });
    static List<LimbAt> six(double x, double y, double dz, double yaws = 0.5) => new V3[] { [1, dz, 0], [1, 0, Math.PI], [1, -dz, 0], [-1, dz, Math.PI], [-1, 0, 0], [-1, -dz, Math.PI] }.map((v) => { double s = v[0], z = v[1], ph = v[2]; return new LimbAt { p = [s * x, y, z], yaw = (s > 0 ? 0 : Math.PI) - s * Math.sign(z) * yaws, s = s, ph = ph }; });
    static void track(Geometry g, double x, double w, double h, double len, V3? c_ = null)
    {
        var c = c_ ?? GUN;
        zloft(g, [[-len / 2, w, h * 0.36, 0.3, h * 0.2], [-len / 2 + h * 0.42, w, h, 0.15], [len / 2 - h * 0.42, w, h, 0.15], [len / 2, w, h * 0.36, 0.3, h * 0.2]], c, [x, h / 2, 0]);
        int n = Math.max(2, Math.roundi(len / 0.36)); for (int i = 0; i < n; i++) xcyl(g, h * 0.3, w + 0.05, GREY, [x, h * 0.42, (i - (n - 1) / 2.0) * (len / (n + 0.4))], 6);
    }
    static Geometry rotorGeo(double r, int n, V3 c, double w = 0.09) => make((g) => { cyl(g, 0.05, 0.05, 0.05, 5, DARK, [0, -0.02, 0]); for (int i = 0; i < n; i++) add(g, box(r, 0.02, w, c), [Math.cos(((double)i / n) * TAU) * r * 0.5, 0, -Math.sin(((double)i / n) * TAU) * r * 0.5], [0.12, ((double)i / n) * TAU, 0]); });

    public static readonly Obj<Func<EnemyModel>> ENEMY_MODELS = new()
    {
        // ---------- 기본 ----------
        // 고철 벌레: 등껍질이 갈라진 딱정벌레 + 집게턱
        ["mite"] = () => {
            var (g, glow) = G2();
            zloft(g, [[-0.3, 0.16, 0.1, 0.4, -0.02], [-0.12, 0.42, 0.26, 0.4], [0.1, 0.4, 0.24, 0.4], [0.2, 0.24, 0.14, 0.4, -0.02]], IRON, [0, 0.24, 0]);
            cbox(g, 0.05, 0.05, 0.4, GUN, [0, 0.37, -0.05]);
            zloft(g, [[0, 0.24, 0.15], [0.12, 0.18, 0.1]], GUN, [0, 0.21, 0.18]);
            foreach (var s in S2) add(g, box(0.05, 0.05, 0.2, RUST), [s * 0.09, 0.14, 0.34], [0, -s * 0.45, 0]);
            foreach (var s in S2) cbox(glow, 0.08, 0.07, 0.05, EYE, [s * 0.07, 0.25, 0.31]);
            // 세 발 묶음 둘이 번갈아 움직인다
            Geometry tri(double k) => make((q) => { foreach (var (s, z) in new (double, double)[] { (k, 0.16), (-k, 0), (k, -0.16) }) { seg(q, [s * 0.14, 0, z], [s * 0.3, 0.1, z * 1.4], 0.05, 0.05, GUN); seg(q, [s * 0.3, 0.1, z * 1.4], [s * 0.42, -0.2, z * 1.7], 0.04, 0.04, GREY); } });
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = tri(1), kind = "leg", at = [new LimbAt { p = [0, 0.2, 0], ph = 0 }], rate = 7, amp = 0.3, lift = 0.07 }, new Limb { geo = tri(-1), kind = "leg", at = [new LimbAt { p = [0, 0.2, 0], ph = Math.PI }], rate = 7, amp = 0.3, lift = 0.07 }], bob = [7, 0.03, 0.09] };
        },
        // 자폭 드론: 가시 박힌 기뢰 + 위에 프로펠러 + 깜빡이는 뇌관
        ["bomber"] = () => {
            var (g, glow) = G2();
            ico(g, 0.31, [0.3, 0.26, 0.28], [0, 0, 0]);
            cyl(g, 0.325, 0.325, 0.09, 10, OCHRE, [0, -0.045, 0]);
            around(6, (x, z, a) => add(g, Geometry.cone(0.065, 0.2, 5, RUST), [x * 0.29, 0, z * 0.29], [Math.PI / 2, a, 0]), 0.3);
            foreach (var s in S2) add(g, Geometry.cone(0.06, 0.16, 5, RUST), [s * 0.16, -0.22, 0], [Math.PI, 0, s * 0.6]);
            cyl(g, 0.04, 0.06, 0.16, 6, GUN, [0, 0.27, 0]);
            ico(glow, 0.13, [1, 0.42, 0.12], [0, 0.06, 0.24]); cyl(glow, 0.09, 0.09, 0.04, 8, [1, 0.6, 0.2], [0, -0.32, 0]);
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = rotorGeo(0.4, 2, GREY), kind = "rotor", at = [new LimbAt { p = [0, 0.44, 0] }], rate = 26 }] };
        },
        // 정찰 드론: 외눈 몸통 + 양옆 덕트 팬
        ["drone"] = () => {
            var (g, glow) = G2();
            zloft(g, [[-0.34, 0.12, 0.1, 0.4, 0.04], [-0.12, 0.42, 0.34, 0.4], [0.16, 0.4, 0.34, 0.4], [0.3, 0.22, 0.2, 0.4]], PURPLE);
            put(g, [[0, 0.2, 0.3], [0.08, 0.08, 0.14]], DPURP, [0, 0.15, -0.04]); fin(g, 0.26, 0.2, 0.04, DPURP, [0, 0.12, -0.2], [-0.6, 0, 0], 0.4, -0.06);
            foreach (var s in S2) { cbox(g, 0.18, 0.05, 0.1, GUN, [s * 0.28, 0, 0]); add(g, ring(0.2, 0.05, 0.12, 8, DPURP), [s * 0.48, -0.06, 0]); }
            cyl(g, 0.02, 0.05, 0.16, 5, GUN, [0, -0.3, 0.06]);
            cyl(glow, 0.1, 0.1, 0.05, 8, EYE, [0, 0.01, 0.29], [Math.PI / 2, 0, 0]);
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = rotorGeo(0.15, 3, GREY, 0.07), kind = "rotor", at = S2.map((s) => new LimbAt { p = [s * 0.48, 0, 0] }), rate = 30 }] };
        },
        // 경전차: 경사 차체 + 옆으로 치우친 둥근 포탑
        ["tank"] = () => {
            var (g, glow) = G2(); var b = new Geometry();
            foreach (var s in S2) { track(g, s * 0.46, 0.3, 0.42, 1.4); zloft(g, [[-0.66, 0.34, 0.05], [0.5, 0.34, 0.06], [0.72, 0.28, 0.04, 0.3, -0.08]], OLIVE, [s * 0.46, 0.46, 0]); }
            zloft(g, [[-0.62, 0.6, 0.2], [-0.4, 0.72, 0.3], [0.3, 0.72, 0.3], [0.66, 0.56, 0.08, 0.3, -0.1]], lit(OLIVE, 0.85), [0, 0.52, 0]);
            zloft(g, [[-0.4, 0.3, 0.16], [-0.24, 0.56, 0.28], [0.14, 0.52, 0.28], [0.3, 0.32, 0.18]], OLIVE, [0, 0.8, -0.04]);
            cyl(g, 0.12, 0.14, 0.08, 8, GUN, [-0.12, 0.93, -0.1]); cbox(g, 0.5, 0.05, 0.12, RUST, [0, 0.66, 0.42], [0.4, 0, 0]);
            foreach (var s in S2) cbox(g, 0.12, 0.14, 0.24, RUST, [s * 0.3, 0.78, -0.2]);
            zcyl(b, 0.06, 0.6, GUN, [0, 0, 0], 8); zloft(b, [[0, 0.12, 0.1], [0.04, 0.17, 0.14], [0.14, 0.17, 0.14]], STEEL, [0, 0, 0.56]);
            cbox(glow, 0.14, 0.07, 0.05, [1, 0.4, 0.2], [0.14, 0.86, 0.24]);
            foreach (var s in S2) cbox(glow, 0.06, 0.05, 0.05, [1, 0.7, 0.3], [s * 0.27, 0.52, 0.61]);
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = b, kind = "gun", at = [new LimbAt { p = [0, 0.78, 0.24] }], amp = 0.2 }] };
        },
        // 회전 포대: 팽이 몸통, 네 포신이 달린 고리가 돈다
        ["spinner"] = () => {
            var (g, glow) = G2(); var r = new Geometry();
            put(g, [[-0.42, 0.08, 0.08, 0.5], [-0.14, 0.62, 0.62, 0.5], [-0.04, 0.7, 0.7, 0.5], [0.06, 0.56, 0.56, 0.5]], DPURP);
            ico(g, 0.28, PURPLE, [0, 0.16, 0], [1, 0.8, 1]); cyl(g, 0.05, 0.08, 0.12, 6, GUN, [0, 0.34, 0]);
            add(r, ring(0.56, 0.09, 0.12, 12, [0.6, 0.24, 0.5]), [0, -0.06, 0]);
            around(4, (x, z, a) => { cyl(r, 0.065, 0.065, 0.34, 6, GUN, [x * 0.5, 0, z * 0.5], [Math.PI / 2, a, 0]); cyl(r, 0.09, 0.09, 0.07, 6, GREY, [x * 0.76, 0, z * 0.76], [Math.PI / 2, a, 0]); });
            ico(glow, 0.12, [1, 0.3, 0.75], [0, 0.48, 0]); around(4, (x, z, a) => cbox(glow, 0.1, 0.06, 0.04, [1, 0.3, 0.75], [x * 0.26, 0.2, z * 0.26], [0, a, 0]), 0.78);
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = r, kind = "rotor", at = [new LimbAt { p = [0, 0, 0] }], rate = 2.4 }] };
        },
        // 중장 메카: 고릴라 체형. 긴 팔 + 가시 견갑 + 외눈
        ["brute"] = () => {
            var (g, glow) = G2();
            put(g, [[0, 0.5, 0.42], [0.22, 0.72, 0.58], [0.34, 0.6, 0.5]], GUN, [0, 0.98, 0]);
            put(g, [[0, 0.76, 0.64], [0.36, 1.34, 0.98, 0.3, 0.08], [0.74, 1.4, 0.98, 0.3, 0.08], [0.98, 0.86, 0.66, 0.3, -0.04]], PURPLE, [0, 1.26, 0]);
            put(g, [[0, 0.5, 0.08], [0.24, 0.84, 0.16], [0.4, 0.7, 0.1]], RUST, [0, 1.38, 0.5]); vent(g, 0.4, 0.2, [0, 1.92, 0.58], [0.1, 0, 0], 3);
            foreach (var s in S2) { put(g, [[-0.26, 0.4, 0.5], [0, 0.64, 0.8], [0.22, 0.58, 0.72], [0.34, 0.3, 0.4]], PURPLE, [s * 0.94, 2.08, 0.02], [0, 0, -s * 0.18]); foreach (var z in new double[] { -0.2, 0.14 }) add(g, loft([[0, 0.2, 0.2, 0.5], [0.22, 0.12, 0.12, 0.5], [0.5, 0.01, 0.01]], BONE), [s * 1.04, 2.3, z], [z * 0.6, 0, -s * 0.5]); cyl(g, 0.1, 0.12, 0.44, 8, GUN, [s * 0.3, 1.98, -0.48], [-0.3, 0, 0]); }
            ico(g, 0.29, DPURP, [0, 2.32, 0.22], [1, 0.9, 1.05]); put(g, [[0, 0.3, 0.14], [0.1, 0.42, 0.18]], GUN, [0, 2.12, 0.38]);
            cyl(glow, 0.09, 0.09, 0.05, 8, [1, 0.3, 0.6], [0, 2.36, 0.49], [Math.PI / 2, 0, 0]); foreach (var s in S2) cyl(glow, 0.08, 0.08, 0.04, 8, [1, 0.45, 0.2], [s * 0.3, 2.38, -0.62], [-0.3, 0, 0]);
            var leg = make((q) => { cyl(q, 0.15, 0.15, 0.3, 8, GUN, [-0.15, 0, 0], [0, 0, -Math.PI / 2]); put(q, [[-0.44, 0.34, 0.36], [-0.1, 0.44, 0.5], [0.08, 0.32, 0.38]], DPURP); put(q, [[-0.92, 0.4, 0.48], [-0.6, 0.5, 0.56], [-0.42, 0.36, 0.4]], PURPLE, [0, 0, 0.03]); put(q, [[-1.02, 0.58, 0.86, 0.3, 0.12], [-0.92, 0.56, 0.84, 0.3, 0.12], [-0.82, 0.36, 0.44, 0.3, 0.02]], GUN); cbox(q, 0.36, 0.12, 0.12, RUST, [0, -0.5, 0.28]); });
            var arm = make((q) => { put(q, [[-0.5, 0.26, 0.28], [0, 0.3, 0.32]], GUN); put(q, [[-1.1, 0.42, 0.46, 0.3, 0.1], [-0.72, 0.5, 0.54, 0.3, 0.08], [-0.46, 0.36, 0.38]], PURPLE); put(q, [[-1.36, 0.36, 0.4, 0.3, 0.12], [-1.12, 0.44, 0.48, 0.3, 0.12]], GUN); for (int i = 0; i < 3; i++) cbox(q, 0.1, 0.16, 0.1, BONE, [-0.14 + i * 0.14, -1.3, 0.38]); cbox(q, 0.52, 0.07, 0.56, RUST, [0, -0.8, 0.08]); });
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = leg, kind = "leg", at = S2.map((s) => new LimbAt { p = [s * 0.4, 1.02, 0], ph = s > 0 ? 0 : Math.PI }), rate = 2.4, amp = 0.45, lift = 0.14 }, new Limb { geo = arm, kind = "arm", at = S2.map((s) => new LimbAt { p = [s * 1.0, 1.98, 0.04], s = s, ph = s > 0 ? Math.PI : 0 }), rate = 2.4, amp = 0.35, wind = -2.3 }], bob = [2.4, 0.06, 0.05] };
        },
        // ---------- 병과 ----------
        // 저격수: 황새처럼 긴 세 다리 위의 장총
        ["sniper"] = () => {
            var (g, glow) = G2(); var b = new Geometry();
            zloft(g, [[-0.42, 0.14, 0.12], [-0.24, 0.34, 0.28], [0.12, 0.36, 0.3], [0.26, 0.2, 0.18]], NAVY, [0, 0.86, 0]);
            put(g, [[0, 0.24, 0.24], [0.1, 0.3, 0.3]], GUN, [0, 0.66, -0.04]); cbox(g, 0.4, 0.05, 0.3, lit(NAVY, 1.5), [0, 1.0, -0.12], [-0.12, 0, 0]);
            zcyl(g, 0.075, 0.36, GUN, [0.12, 1.08, -0.08], 8); zcyl(g, 0.095, 0.05, GREY, [0.12, 1.08, 0.26], 8);
            zcyl(b, 0.05, 1.1, GUN, [0, 0, 0], 6); zcyl(b, 0.065, 0.4, NAVY, [0, 0, 0.1], 6); zloft(b, [[0, 0.1, 0.1], [0.04, 0.17, 0.17], [0.16, 0.17, 0.17], [0.2, 0.1, 0.1]], GREY, [0, 0, 1.06]);
            zcyl(glow, 0.065, 0.03, [0.4, 1, 1], [0.12, 1.08, 0.3], 8); cbox(glow, 0.2, 0.05, 0.05, EYE, [-0.04, 0.9, 0.27]);
            var leg = make((q) => { seg(q, [0, 0, 0], [0, 0.12, 0.3], 0.08, 0.1, NAVY); seg(q, [0, 0.12, 0.3], [0, -0.7, 0.5], 0.06, 0.07, GUN); cbox(q, 0.14, 0.05, 0.18, GREY, [0, -0.7, 0.52]); });
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = leg, kind = "leg", at = new double[] { 0, 1, 2 }.map((i) => new LimbAt { p = [Math.sin(((double)i / 3) * TAU + Math.PI) * 0.12, 0.72, Math.cos(((double)i / 3) * TAU + Math.PI) * 0.12 - 0.04], yaw = ((double)i / 3) * TAU + Math.PI, ph = ((double)i / 3) * TAU }), rate = 4, amp = 0.2, lift = 0.12 }, new Limb { geo = b, kind = "gun", at = [new LimbAt { p = [0, 0.86, 0.2] }], amp = 0.16 }], bob = [4, 0.03, 0.03] };
        },
        // 방패병: 육각 대형 방패 뒤에 웅크린 보병
        ["shield"] = () => {
            var (g, glow) = G2();
            put(g, [[0, 0.36, 0.3], [0.3, 0.6, 0.44], [0.52, 0.56, 0.4], [0.66, 0.3, 0.26]], [0.3, 0.36, 0.46], [0, 0.6, -0.12]);
            put(g, [[0, 0.26, 0.28], [0.12, 0.34, 0.34], [0.24, 0.22, 0.22]], GUN, [0, 1.2, -0.1]); cbox(g, 0.3, 0.34, 0.16, GUN, [0, 0.98, -0.4]);
            foreach (var s in S2) put(g, [[-0.14, 0.2, 0.26], [0.08, 0.26, 0.32]], [0.3, 0.36, 0.46], [s * 0.38, 1.12, -0.1], [0, 0, -s * 0.2]);
            var q = new Geometry();                                                               // 방패: 가운데가 튀어나온 세 폭 판
            foreach (var (s, w) in new (double, double)[] { (-1, 0.46), (0, 0.6), (1, 0.46) }) put(q, [[0, w * 0.8, 0.08], [0.18, w, 0.14], [1.1, w, 0.14], [1.32, w * 0.76, 0.08]], s != 0 ? [0.5, 0.55, 0.64] : [0.62, 0.66, 0.74], [s * 0.5, 0, -Math.abs(s) * 0.09], [0, -s * 0.38, 0]);
            put(q, [[0, 0.16, 0.05], [0.3, 0.3, 0.08], [0.6, 0.16, 0.05]], AMBER, [0, 0.36, 0.09]); foreach (var s in S2) cbox(q, 0.3, 0.07, 0.05, AMBER, [s * 0.52, 0.22, 0.0], [0, -s * 0.38, 0]);
            add(g, q, [0, 0.1, 0.42]);
            cbox(glow, 0.44, 0.06, 0.05, [0.4, 0.9, 1], [0, 1.26, 0.52]); foreach (var s in S2) cbox(glow, 0.34, 0.05, 0.05, [0.4, 0.9, 1], [s * 0.52, 1.24, 0.43], [0, -s * 0.38, 0]);
            cbox(glow, 0.2, 0.05, 0.05, EYE, [0, 1.33, 0.08]);
            var leg = make((k) => { put(k, [[-0.34, 0.18, 0.2], [0.02, 0.22, 0.26]], GUN); put(k, [[-0.62, 0.24, 0.4, 0.3, 0.06], [-0.5, 0.22, 0.3, 0.3, 0.03], [-0.3, 0.2, 0.22]], [0.3, 0.36, 0.46]); });
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = leg, kind = "leg", at = S2.map((s) => new LimbAt { p = [s * 0.18, 0.64, -0.12], ph = s > 0 ? 0 : Math.PI }), rate = 4.6, amp = 0.5, lift = 0.08 }], bob = [4.6, 0.04, 0.04] };
        },
        // 암살자: 사마귀. 접힌 낫 팔 + 등 지느러미 + 길게 째진 눈
        ["assassin"] = () => {
            var (g, glow) = G2();
            put(g, [[0, 0.14, 0.14], [0.2, 0.3, 0.24, 0.4, 0.02], [0.36, 0.34, 0.24, 0.4, 0.04], [0.48, 0.12, 0.12, 0.4, 0.04]], WINE, [0, 0.52, 0]);
            zloft(g, [[-0.5, 0.04, 0.04, 0.4, 0.12], [-0.26, 0.2, 0.18, 0.4, 0.04], [0, 0.18, 0.16, 0.4]], DARK, [0, 0.56, -0.02]);
            zloft(g, [[-0.24, 0.05, 0.05, 0.4, 0.14], [-0.06, 0.24, 0.18, 0.4, 0.04], [0.1, 0.24, 0.14, 0.4], [0.22, 0.06, 0.05, 0.4, -0.05]], DARK, [0, 1.08, 0.04]);
            foreach (var s in S2) { fin(g, 0.5, 0.2, 0.04, WINE, [s * 0.1, 0.86, -0.1], [-0.8, 0, -s * 0.5], 0.1, -0.08); fin(g, 0.34, 0.12, 0.04, lit(WINE, 0.7), [s * 0.1, 0.74, -0.12], [-1.15, 0, -s * 0.6], 0.1, -0.06); }
            foreach (var s in S2) cbox(glow, 0.15, 0.04, 0.05, [1, 0.2, 0.7], [s * 0.08, 1.1, 0.18], [0, s * 0.35, s * 0.3]);
            var leg = make((q) => { seg(q, [0, 0, 0], [0, -0.22, 0.16], 0.09, 0.1, WINE); seg(q, [0, -0.22, 0.16], [0, -0.42, -0.08], 0.07, 0.08, DARK); seg(q, [0, -0.42, -0.08], [0, -0.58, 0.08], 0.05, 0.06, GREY); });
            var arm = make((q) => { seg(q, [0, 0, 0], [0, -0.16, 0.22], 0.08, 0.09, WINE); add(q, loft([[0, 0.05, 0.12], [0.5, 0.04, 0.16, 0.1, 0.03], [0.84, 0.01, 0.02, 0.1, 0.12]], BONE), [0, -0.14, 0.2], [1.25, 0, 0]); cbox(q, 0.05, 0.05, 0.4, [1, 0.35, 0.6], [0, -0.09, 0.5], [0.32, 0, 0]); });
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = leg, kind = "leg", at = S2.map((s) => new LimbAt { p = [s * 0.13, 0.58, 0], ph = s > 0 ? 0 : Math.PI }), rate = 4.5, amp = 0.6, lift = 0.08 }, new Limb { geo = arm, kind = "arm", at = S2.map((s) => new LimbAt { p = [s * 0.24, 0.9, 0.06], s = s, ph = s > 0 ? Math.PI : 0 }), rate = 4.5, amp = 0.25, wind = -1.5 }], bob = [4.5, 0.03, 0.04] };
        },
        // 분열체: 세 덩어리가 맞물린 알집, 이음매가 빛난다
        ["splitter"] = () => {
            var (g, glow) = G2();
            around(3, (x, z, a, i) => { ico(g, 0.42, i != 0 ? MOSS : lit(MOSS, 1.2), [x * 0.3, 0.46, z * 0.3], [1, 0.88, 1]); fin(g, 0.24, 0.16, 0.08, BONE, [x * 0.58, 0.66, z * 0.58], [0.5, a, 0], 0.1); fin(g, 0.18, 0.12, 0.07, BONE, [x * 0.68, 0.4, z * 0.68], [1.2, a, 0], 0.1); });
            ico(g, 0.27, OCHRE, [0, 0.88, 0], [1, 0.85, 1]);
            around(3, (x, z, a) => put(glow, [[0, 0.05, 0.1], [0.34, 0.09, 0.14], [0.6, 0.03, 0.06]], [0.8, 1, 0.3], [x * 0.33, 0.2, z * 0.33], [0, a, 0]), Math.PI / 3);
            foreach (var s in S2) cbox(glow, 0.09, 0.08, 0.05, EYE, [s * 0.09, 0.9, 0.24]);
            var leg = bugLeg(0.42, 0.1, 0.34, 0.09, MOSS, GUN);
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = leg, kind = "crawl", at = six(0.42, 0.34, 0.3), rate = 5, amp = 0.4, lift = 0.4 }], bob = [5, 0.04, 0.05] };
        },
        ["splitling"] = () => {
            var (g, glow) = G2();
            ico(g, 0.29, MOSS, [0, 0.25, 0], [1, 0.8, 1.1]); fin(g, 0.2, 0.14, 0.07, BONE, [0, 0.4, -0.1], [-0.7, 0, 0], 0.1);
            foreach (var s in S2) { fin(g, 0.16, 0.08, 0.05, BONE, [s * 0.1, 0.18, 0.26], [1.4, 0, s * 0.3], 0.1); cbox(glow, 0.08, 0.07, 0.05, [0.8, 1, 0.3], [s * 0.09, 0.3, 0.27]); }
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = bugLeg(0.24, 0.07, 0.2, 0.06, MOSS, GUN), kind = "crawl", at = S2.map((s) => new LimbAt { p = [s * 0.2, 0.2, 0], yaw = s > 0 ? 0 : Math.PI, s = s, ph = s > 0 ? 0 : Math.PI }), rate = 9, amp = 0.7, lift = 0.5 }], bob = [9, 0.05, 0.1] };
        },
        // 수리 드론: 흰 해파리. 십자 표식 + 매달린 수리 팔
        ["medic"] = () => {
            var (g, glow) = G2(); V3 C = [0.3, 1, 0.45];
            put(g, [[-0.16, 0.36, 0.36, 0.5], [-0.06, 0.62, 0.62, 0.5], [0.06, 0.58, 0.58, 0.5], [0.2, 0.26, 0.26, 0.5]], CREAM);
            add(g, ring(0.34, 0.06, 0.05, 10, [0.3, 0.42, 0.48]), [0, -0.07, 0]);
            foreach (var s in S2) { seg(g, [s * 0.14, -0.12, 0.08], [s * 0.3, -0.34, 0.16], 0.05, 0.05, STEEL); seg(g, [s * 0.3, -0.34, 0.16], [s * 0.18, -0.5, 0.26], 0.04, 0.04, GREY); }
            cbox(glow, 0.32, 0.05, 0.1, C, [0, 0.22, 0]); cbox(glow, 0.1, 0.05, 0.32, C, [0, 0.22, 0]); cyl(glow, 0.06, 0.12, 0.08, 8, C, [0, -0.24, 0]); cbox(glow, 0.2, 0.05, 0.05, C, [0, 0, 0.31]);
            var boom = make((q) => { seg(q, [0, 0, 0], [0.32, 0.08, 0], 0.06, 0.07, [0.3, 0.42, 0.48]); add(q, ring(0.17, 0.035, 0.05, 8, CREAM), [0.42, 0.06, 0]); });
            around(4, (x, z, a) => add(g, boom, [x * 0.2, 0, z * 0.2], [0, a - Math.PI / 2, 0]), Math.PI / 4);
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = rotorGeo(0.15, 2, [0.6, 1, 0.75], 0.06), kind = "rotor", at = new double[] { 0, 1, 2, 3 }.map((i) => new LimbAt { p = [Math.sin(i * Math.PI / 2 + Math.PI / 4) * 0.62, 0.09, Math.cos(i * Math.PI / 2 + Math.PI / 4) * 0.62] }), rate = 28 }] };
        },
        // 지뢰병: 불도저. 앞 삽날 + 등에 쌓은 지뢰 탑
        ["miner"] = () => {
            var (g, glow) = G2();
            foreach (var s in S2) track(g, s * 0.36, 0.26, 0.36, 1.05);
            zloft(g, [[-0.46, 0.44, 0.24], [-0.3, 0.6, 0.36], [0.24, 0.58, 0.34], [0.42, 0.4, 0.2]], OCHRE, [0, 0.5, 0]);
            put(g, [[0, 0.36, 0.34], [0.22, 0.32, 0.28], [0.3, 0.2, 0.18]], GUN, [0, 0.66, 0.12]);
            zloft(g, [[0, 0.94, 0.4, 0.15], [0.07, 0.98, 0.46, 0.15], [0.16, 1.0, 0.1, 0.15, -0.2]], STEEL, [0, 0.3, 0.58]); foreach (var s in S2) seg(g, [s * 0.26, 0.4, 0.3], [s * 0.34, 0.3, 0.62], 0.07, 0.08, GUN);
            for (int i = -2; i <= 2; i++) cbox(g, 0.1, 0.05, 0.05, i % 2 != 0 ? GUN : AMBER, [i * 0.19, 0.47, 0.655]);
            for (int i = 0; i < 3; i++) { cyl(g, 0.2, 0.22, 0.09, 8, i % 2 != 0 ? [0.44, 0.42, 0.34] : [0.34, 0.36, 0.3], [0, 0.7 + i * 0.13, -0.24]); cyl(glow, 0.21, 0.21, 0.025, 8, [1, 0.5, 0.15], [0, 0.79 + i * 0.13, -0.24]); }
            foreach (var s in S2) cbox(g, 0.05, 0.44, 0.07, GUN, [s * 0.24, 0.86, -0.24]);
            cbox(glow, 0.26, 0.07, 0.05, [1, 0.6, 0.15], [0, 0.82, 0.29]); cyl(glow, 0.06, 0.06, 0.06, 6, EYE, [0, 1.1, -0.24]);
            return new EnemyModel { g = g, glow = glow };
        },
        ["mine"] = () => {
            var (g, glow) = G2();
            cyl(g, 0.3, 0.38, 0.1, 10, GUN, [0, 0, 0]); cyl(g, 0.2, 0.28, 0.09, 10, OCHRE, [0, 0.1, 0]); around(5, (x, z, a) => cbox(g, 0.09, 0.07, 0.12, GREY, [x * 0.33, 0.07, z * 0.33], [0, a, 0]));
            cyl(glow, 0.08, 0.1, 0.07, 8, [1, 0.2, 0.15], [0, 0.18, 0]); around(5, (x, z, a) => cbox(glow, 0.05, 0.04, 0.05, [1, 0.45, 0.15], [x * 0.25, 0.16, z * 0.25], [0, a, 0]), 0.6);
            return new EnemyModel { g = g, glow = glow };
        },
        // 돌격수: 강철 코뿔소. 세 갈래 뿔 + 등 갑옷 + 네 다리
        ["charger"] = () => {
            var (g, glow) = G2(); V3 C = [0.62, 0.26, 0.28];
            zloft(g, [[-0.62, 0.4, 0.36, 0.4, 0.04], [-0.36, 0.72, 0.58, 0.35, 0.06], [0.1, 0.82, 0.64, 0.35, 0.08], [0.4, 0.6, 0.48, 0.35]], C, [0, 0.7, 0]);
            for (int i = 0; i < 3; i++) put(g, [[0, 0.76 - i * 0.1, 0.26], [0.1, 0.5 - i * 0.08, 0.12]], lit(C, 0.7), [0, 1.0 - i * 0.03, 0.12 - i * 0.26], [-0.25, 0, 0]);
            zloft(g, [[-0.1, 0.44, 0.4], [0.12, 0.46, 0.38], [0.36, 0.26, 0.2, 0.3, -0.08]], GUN, [0, 0.64, 0.46]);
            add(g, loft([[0, 0.2, 0.2, 0.5], [0.3, 0.12, 0.12, 0.5, -0.03], [0.66, 0.01, 0.01, 0.5, -0.2]], BONE), [0, 0.6, 0.72], [Math.PI / 2 - 0.1, 0, 0]);
            foreach (var s in S2) add(g, loft([[0, 0.13, 0.13, 0.5], [0.2, 0.08, 0.08, 0.5, 0, s * 0.05], [0.4, 0.01, 0.01, 0.5, -0.05]], BONE), [s * 0.22, 0.78, 0.62], [Math.PI / 2 - 0.5, 0, -s * 0.35]);
            foreach (var s in S2) { cbox(glow, 0.09, 0.06, 0.05, [1, 0.6, 0.15], [s * 0.16, 0.74, 0.76], [0, 0, s * 0.4]); cyl(g, 0.09, 0.1, 0.18, 8, GUN, [s * 0.2, 0.76, -0.62], [-Math.PI / 2, 0, 0]); cyl(glow, 0.07, 0.07, 0.03, 8, [1, 0.45, 0.15], [s * 0.2, 0.76, -0.79], [-Math.PI / 2, 0, 0]); }
            var leg = make((q) => { put(q, [[-0.28, 0.17, 0.2], [0.06, 0.26, 0.34]], C); put(q, [[-0.52, 0.24, 0.28], [-0.42, 0.18, 0.2], [-0.24, 0.17, 0.18]], GUN); });
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = leg, kind = "leg", at = new V3[] { [1, 0.28, 0], [-1, 0.28, Math.PI], [1, -0.34, Math.PI], [-1, -0.34, 0] }.map((v) => { double s = v[0], z = v[1], ph = v[2]; return new LimbAt { p = [s * 0.32, 0.52, z], ph = ph }; }), rate = 3.6, amp = 0.6, lift = 0.08 }], bob = [3.6, 0.05, 0.03] };
        },
        // 포획수: 두 다리 크레인. 가슴의 윈치와 세 발 갈고리
        ["grappler"] = () => {
            var (g, glow) = G2();
            zloft(g, [[-0.4, 0.4, 0.36], [-0.2, 0.66, 0.54], [0.14, 0.68, 0.54], [0.3, 0.48, 0.38]], MOSS, [0, 0.86, 0]);
            put(g, [[0, 0.44, 0.4], [0.1, 0.3, 0.26]], [0.34, 0.4, 0.48], [0, 1.12, 0]); foreach (var s in S2) { xcyl(g, 0.16, 0.12, STEEL, [s * 0.38, 0.86, 0], 8); cbox(g, 0.05, 0.3, 0.1, AMBER, [s * 0.35, 0.86, 0.2]); }
            zcyl(g, 0.15, 0.24, GUN, [0, 0.76, 0.26], 8); zcyl(g, 0.18, 0.05, AMBER, [0, 0.76, 0.42], 8); pipe(g, [[0, 1.14, -0.3], [0, 1.0, -0.46], [0, 0.7, -0.42]], 0.045, GUN);
            foreach (var s in S2) cbox(glow, 0.1, 0.07, 0.05, [1, 0.8, 0.2], [s * 0.14, 1.0, 0.29]);
            var hook = make((q) => { zcyl(q, 0.07, 0.1, STEEL, [0, 0, 0], 6); around(3, (x, y, a) => { var k = new Geometry(); add(k, loft([[0, 0.08, 0.08], [0.2, 0.08, 0.06, 0.3, 0.1], [0.36, 0.02, 0.02, 0.3, 0.02]], BONE)); add(q, k, [x * 0.05, y * 0.05, 0.06], [Math.PI / 2, 0, 0]); var n = q.pos.length - k.pos.length; for (int i = n; i < q.pos.length; i += 3) { var px = q.pos[i] - x * 0.05; var py = q.pos[i + 1] - y * 0.05; q.pos[i] = x * 0.05 + (-py) * x - px * y * -1; q.pos[i + 1] = y * 0.05 + (-py) * y - px * x; } }); });
            var leg = make((q) => { put(q, [[-0.28, 0.2, 0.22], [0.06, 0.24, 0.28]], [0.34, 0.4, 0.48]); put(q, [[-0.66, 0.3, 0.44, 0.3, 0.06], [-0.56, 0.28, 0.36, 0.3, 0.04], [-0.26, 0.22, 0.24]], GUN); });
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = leg, kind = "leg", at = S2.map((s) => new LimbAt { p = [s * 0.24, 0.66, -0.02], ph = s > 0 ? 0 : Math.PI }), rate = 3.8, amp = 0.5, lift = 0.1 }, new Limb { geo = hook, kind = "gun", at = [new LimbAt { p = [0, 0.76, 0.48] }], amp = 0.12 }], bob = [3.8, 0.05, 0.05] };
        },
        // 흡착 드론: 진드기. 빨판 입과 갈고리 다리 여섯
        ["leech"] = () => {
            var (g, glow) = G2(); V3 C = [0.66, 0.2, 0.4];
            zloft(g, [[-0.34, 0.12, 0.12, 0.4], [-0.14, 0.36, 0.28, 0.45, 0.03], [0.08, 0.3, 0.22, 0.45], [0.2, 0.18, 0.14, 0.4]], C); foreach (var z in new double[] { -0.2, -0.06 }) cbox(g, 0.3, 0.05, 0.05, lit(C, 0.6), [0, 0.15, z]);
            cyl(g, 0.06, 0.11, 0.08, 8, GUN, [0, -0.02, 0.26], [-Math.PI / 2, 0, 0]);
            foreach (var s in S2) cbox(glow, 0.08, 0.06, 0.05, [1, 0.3, 0.7], [s * 0.08, 0.1, 0.15]); cyl(glow, 0.09, 0.05, 0.05, 8, [1, 0.3, 0.7], [0, -0.14, -0.1]);
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = bugLeg(0.32, 0.08, 0.2, 0.05, GUN, GREY), kind = "flapleg", at = six(0.12, -0.02, 0.12), rate = 14, amp = 0.35 }] };
        },
        // 증폭 탑: 말뚝 박힌 기단 + 도는 고리 + 보라 수정
        ["amp"] = () => {
            var (g, glow) = G2(); V3 C = [0.85, 0.45, 1];
            put(g, [[0, 1.3, 1.3, 0.5], [0.14, 1.2, 1.2, 0.5], [0.3, 0.8, 0.8, 0.5]], GUN); around(4, (x, z, a) => { put(g, [[0, 0.2, 0.34], [0.34, 0.14, 0.16]], VIO, [x * 0.56, 0, z * 0.56], [0, a, 0]); }, Math.PI / 4);
            put(g, [[0.3, 0.5, 0.5, 0.5], [0.8, 0.34, 0.34, 0.5], [1.2, 0.42, 0.42, 0.5]], STEEL); around(3, (x, z, a) => fin(g, 0.6, 0.12, 0.08, DPURP, [x * 0.2, 1.1, z * 0.2], [0.35, a, 0], 0.2, -0.1));
            add(glow, Geometry.cone(0.17, 0.34, 5, C), [0, 1.62, 0]); add(glow, Geometry.cone(0.17, 0.3, 5, [1, 0.7, 1]), [0, 1.62, 0], [Math.PI, 0, 0]);
            around(4, (x, z, a) => cbox(glow, 0.05, 0.3, 0.05, C, [x * 0.24, 0.62, z * 0.24], [0, a, 0]));
            var r = make((q) => { add(q, ring(0.44, 0.07, 0.07, 10, STEEL)); around(3, (x, z, a) => cbox(q, 0.12, 0.16, 0.1, VIO, [x * 0.42, 0.03, z * 0.42], [0, a, 0])); });
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = r, kind = "rotor", at = [new LimbAt { p = [0, 1.0, 0] }, new LimbAt { p = [0, 1.62, 0], s = -1 }], rate = 1.8 }] };
        },
        // ---------- 새 적 ----------
        // 톱날 바퀴: 외바퀴 톱. 굴러서 벽에 튕긴다
        ["buzzer"] = () => {
            var (g, glow) = G2();
            foreach (var s in S2) { put(g, [[-0.1, 0.1, 0.3], [0.06, 0.13, 0.4], [0.24, 0.08, 0.2]], OCHRE, [s * 0.2, 0.56, -0.04]); seg(g, [s * 0.2, 0.6, 0.05], [s * 0.16, 0.42, 0], 0.07, 0.12, GUN); }
            zloft(g, [[-0.3, 0.3, 0.1], [0, 0.46, 0.16], [0.22, 0.3, 0.12]], OCHRE, [0, 0.86, -0.02]); foreach (var s in S2) cbox(g, 0.05, 0.05, 0.34, GUN, [s * 0.14, 0.95, -0.04]);
            foreach (var s in S2) cbox(glow, 0.1, 0.07, 0.05, EYE, [s * 0.1, 0.86, 0.21], [0, 0, s * 0.3]); xcyl(glow, 0.07, 0.42, [1, 0.6, 0.2], [0, 0.42, 0], 6);
            var saw = new Geometry(); add(saw, sawBlade(0.42, 10, GREY, CREAM, 0.12), [0, 0, 0], [0, 0, Math.PI / 2]);
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = saw, kind = "roll", at = [new LimbAt { p = [0, 0.42, 0] }], rate = 2.6, idle = 5 }] };
        },
        // 방사포차: 여섯 바퀴 트럭 + 비스듬히 세운 로켓 상자
        ["rocketeer"] = () => {
            var (g, glow) = G2(); V3 C = [0.36, 0.46, 0.56];
            zloft(g, [[-0.8, 0.56, 0.18], [0.3, 0.6, 0.2], [0.42, 0.56, 0.18]], GUN, [0, 0.42, 0]);
            zloft(g, [[-0.02, 0.62, 0.42], [0.26, 0.62, 0.42], [0.48, 0.54, 0.16, 0.3, -0.14]], C, [0, 0.7, 0.32]); cbox(g, 0.5, 0.05, 0.3, lit(C, 1.3), [0, 0.93, 0.42]);
            var q = new Geometry(); zloft(q, [[-0.5, 0.62, 0.36], [-0.42, 0.72, 0.46], [0.34, 0.72, 0.46], [0.42, 0.66, 0.4]], lit(C, 0.8)); foreach (var z in new double[] { -0.26, 0.16 }) cbox(q, 0.76, 0.5, 0.07, RUST, [0, 0, z]);
            var qg = new Geometry(); for (int i = 0; i < 6; i++) { var x = -0.22 + (i % 3) * 0.22; var y = i > 2 ? 0.1 : -0.1; zcyl(q, 0.085, 0.05, GUN, [x, y, 0.39], 8); add(qg, Geometry.cone(0.06, 0.1, 6, [1, 0.45, 0.2]), [x, y, 0.42], [Math.PI / 2, 0, 0]); }
            add(g, q, [0, 0.98, -0.42], [-0.55, 0, 0]); add(glow, qg, [0, 0.98, -0.42], [-0.55, 0, 0]);
            cbox(glow, 0.44, 0.08, 0.05, EYE, [0, 0.76, 0.75], [-0.7, 0, 0]);
            var wheel = make((k) => { xcyl(k, 0.22, 0.2, GUN, [0, 0, 0], 10); xcyl(k, 0.12, 0.24, GREY, [0, 0, 0], 6); cbox(k, 0.25, 0.05, 0.2, C, [0, 0, 0]); });
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = wheel, kind = "roll", at = S2.flatMap((s) => new[] { 0.4, -0.12, -0.6 }.map((z) => new LimbAt { p = [s * 0.38, 0.22, z] })), rate = 4.5 }] };
        },
        // 갑주충: 공처럼 말리는 쥐며느리. 등판이 층층이 겹친다
        ["roller"] = () => {
            var (g, glow) = G2(); V3 C = [0.3, 0.5, 0.56];
            for (int i = 0; i < 5; i++) { var z = -0.44 + i * 0.22; var k = 1 - Math.abs(i - 2) * 0.16; put(g, [[0, 0.84 * k, 0.24, 0.3], [0.2 * k, 0.86 * k, 0.27, 0.4], [0.42 * k, 0.5 * k, 0.2, 0.4]], i % 2 != 0 ? C : lit(C, 1.25), [0, 0.18, z], [(i - 2) * -0.12, 0, 0]); cbox(g, 0.1, 0.1, 0.12, BRASS, [0, 0.2 + 0.42 * k, z]); }
            zloft(g, [[0, 0.44, 0.26], [0.16, 0.3, 0.16]], GUN, [0, 0.32, 0.5]);
            foreach (var s in S2) { cbox(glow, 0.09, 0.07, 0.05, [0.4, 1, 0.9], [s * 0.1, 0.36, 0.67]); seg(g, [s * 0.1, 0.42, 0.6], [s * 0.26, 0.6, 0.86], 0.04, 0.04, GREY); }
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = bugLeg(0.24, 0.04, 0.2, 0.07, GUN, GREY), kind = "crawl", at = six(0.34, 0.22, 0.26, 0.3), rate = 6, amp = 0.45, lift = 0.4 }], bob = [6, 0.03, 0.05] };
        },
        // ---------- 작전 표적 ----------
        ["beacon"] = () => {
            var (g, glow) = G2(); V3 C = [1, 0.3, 0.85];
            put(g, [[0, 2.2, 2.2, 0.5], [0.16, 2.1, 2.1, 0.5], [0.36, 1.4, 1.4, 0.5]], [0.24, 0.22, 0.32]); put(g, [[0.36, 1.1, 1.1, 0.5], [0.8, 0.8, 0.8, 0.5]], PURPLE);
            around(3, (x, z, a) => { var q = new Geometry(); add(q, loft([[0, 0.24, 0.34], [1.1, 0.2, 0.26, 0.3, 0.3], [2.3, 0.05, 0.06, 0.3, 0.02]], [0.34, 0.3, 0.44])); cbox(q, 0.26, 0.1, 0.3, OCHRE, [0, 0.9, 0.24]); add(g, q, [x * 0.55, 0.28, z * 0.55], [0, a, 0]); put(g, [[0, 0.3, 0.5], [0.22, 0.2, 0.3]], DPURP, [x * 0.95, 0.1, z * 0.95], [0, a, 0]); });
            add(glow, Geometry.cone(0.36, 0.8, 6, C), [0, 1.65, 0]); add(glow, Geometry.cone(0.36, 0.66, 6, [1, 0.6, 1]), [0, 1.65, 0], [Math.PI, 0, 0]); around(3, (x, z, a) => cbox(glow, 0.09, 0.5, 0.06, C, [x * 0.42, 0.62, z * 0.42], [0, a, 0]), 1);
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = make((q) => { add(q, ring(0.68, 0.08, 0.07, 14, [0.62, 0.4, 0.7])); around(4, (x, z, a) => cbox(q, 0.16, 0.14, 0.12, OCHRE, [x * 0.64, 0.03, z * 0.64], [0, a, 0])); }), kind = "rotor", at = [new LimbAt { p = [0, 1.3, 0] }, new LimbAt { p = [0, 1.9, 0], s = -1 }], rate = 1.5 }] };
        },
        // 황금 수송선: 조종석이 달린 뼈대에 금빛 화물통 넷을 매달고 난다
        ["cargo"] = () => {
            var (g, glow) = G2(); V3 GOLD = [1, 0.76, 0.2];
            zloft(g, [[-0.72, 0.16, 0.14, 0.3], [-0.5, 0.3, 0.24, 0.4], [0.4, 0.34, 0.28, 0.4], [0.66, 0.44, 0.36, 0.5]], STEEL, [0, 0.4, 0]);                       // 등뼈
            zloft(g, [[0.6, 0.5, 0.42, 0.5], [0.86, 0.46, 0.38, 0.6], [1.02, 0.24, 0.2, 0.6, -0.06]], CREAM, [0, 0.36, 0]); zloft(g, [[0.78, 0.4, 0.2, 0.5], [0.99, 0.2, 0.12, 0.5]], [0.2, 0.34, 0.5], [0, 0.48, 0]); // 조종석
            foreach (var s in S2) foreach (var z in new double[] { -0.36, 0.26 }) {
              zcyl(g, 0.27, 0.5, GOLD, [s * 0.33, 0.06, z - 0.25], 8); foreach (var e in new double[] { -0.24, 0.16 }) zcyl(g, 0.3, 0.08, OCHRE, [s * 0.33, 0.06, z + e], 8);      // 화물통 + 테
              cbox(glow, 0.14, 0.05, 0.14, [1, 0.95, 0.55], [s * 0.36, 0.33, z], [0, 0.785, 0]);
            }
            fin(g, 0.36, 0.3, 0.06, GOLD, [0, 0.48, -0.6], [-0.3, 0, 0], 0.4); foreach (var s in S2) fin(g, 0.3, 0.22, 0.05, CREAM, [s * 0.06, 0.42, -0.62], [0, 0, -s * 1.3], 0.5);
            foreach (var s in S2) foreach (var z in new double[] { -0.62, 0.62 }) { seg(g, [s * 0.12, 0.44, z * 0.6], [s * 0.76, 0.52, z], 0.08, 0.1, STEEL); add(g, ring(0.3, 0.045, 0.1, 12, OCHRE), [s * 0.78, 0.48, z]); }
            foreach (var s in S2) cbox(glow, 0.09, 0.06, 0.06, [1, 0.95, 0.6], [s * 0.12, 0.28, 1.0]);
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = rotorGeo(0.25, 3, CREAM, 0.08), kind = "rotor", at = S2.flatMap((s) => new[] { -0.62, 0.62 }.map((z) => new LimbAt { p = [s * 0.78, 0.54, z] })), rate = 32 }] };
        },
        // ---------- 중간 보스 ----------
        // 워든: 겹겹이 쌓은 포대 탑, 네 포신 고리가 돈다
        ["warden"] = () => {
            var (g, glow) = G2(); var r = new Geometry(); V3 P = [1, 0.3, 0.6];
            put(g, [[0, 3.1, 3.1, 0.5], [0.2, 3.3, 3.3, 0.5], [0.5, 3.0, 3.0, 0.5], [0.66, 2.4, 2.4, 0.5]], GUN); around(8, (x, z, a) => put(g, [[0, 0.4, 0.5], [0.5, 0.3, 0.24]], RED, [x * 1.5, 0.05, z * 1.5], [0, a, 0]));
            put(g, [[0.66, 2.1, 2.1, 0.5], [1.4, 1.7, 1.7, 0.5]], STEEL); around(8, (x, z, a) => vent(g, 0.44, 0.3, [x * 0.98, 1.0, z * 0.98], [0, a, 0], 3), 0.39);
            put(g, [[1.9, 1.7, 1.7, 0.5], [2.1, 1.5, 1.5, 0.5], [2.35, 0.8, 0.8, 0.5]], RED);
            put(r, [[-0.24, 1.9, 1.9, 0.5], [-0.1, 2.1, 2.1, 0.5], [0.16, 2.1, 2.1, 0.5], [0.26, 1.8, 1.8, 0.5]], [0.34, 0.2, 0.26]);
            around(4, (x, z, a) => { cyl(r, 0.17, 0.2, 0.72, 8, GUN, [x * 0.95, 0, z * 0.95], [Math.PI / 2, a, 0]); cyl(r, 0.24, 0.24, 0.2, 8, GREY, [x * 1.56, 0, z * 1.56], [Math.PI / 2, a, 0]); cbox(r, 0.5, 0.36, 0.3, RED, [x * 1.02, 0.04, z * 1.02], [0, a, 0]); });
            ico(glow, 0.4, P, [0, 2.45, 0]); around(8, (x, z, a) => cbox(glow, 0.26, 0.08, 0.05, P, [x * 1.32, 0.56, z * 1.32], [0, a, 0]), 0.39); cbox(glow, 0.7, 0.12, 0.05, EYE, [0, 2.05, 0.8]);
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = r, kind = "rotor", at = [new LimbAt { p = [0, 1.66, 0] }], rate = 0.9 }] };
        },
        // 랜서: 가오리형 비행 포함. 긴 집속포 + 옆 날개
        ["lancer"] = () => {
            var (g, glow) = G2(); V3 C = [0.5, 1, 1];
            zloft(g, [[-1.3, 0.3, 0.2, 0.4, 0.1], [-0.7, 1.2, 0.8, 0.4, 0.05], [0.2, 1.4, 0.9, 0.4], [0.9, 0.7, 0.5, 0.4]], TEAL, [0, 0.95, 0]); zloft(g, [[-0.9, 0.3, 0.1], [-0.3, 0.7, 0.24], [0.4, 0.4, 0.14]], lit(TEAL, 1.5), [0, 1.42, 0]);
            zloft(g, [[0.7, 0.5, 0.5], [1.0, 0.56, 0.56], [1.6, 0.4, 0.4], [1.7, 0.5, 0.5], [1.84, 0.44, 0.44]], STEEL, [0, 0.95, 0]); foreach (var z in new double[] { 1.1, 1.35 }) cyl(g, 0.33, 0.33, 0.08, 10, GUN, [0, 0.95, z], [Math.PI / 2, 0, 0]);
            foreach (var s in S2) { zloft(g, [[-0.3, 0.2, 0.2], [0, 0.34, 0.34], [1.1, 0.26, 0.26], [1.3, 0.12, 0.12]], STEEL, [s * 0.78, 0.7, 0.3]); cbox(glow, 0.14, 0.14, 0.06, C, [s * 0.78, 0.7, 1.62]); cyl(g, 0.2, 0.26, 0.24, 8, GUN, [s * 0.42, 0.95, -1.1], [-Math.PI / 2, 0, 0]); cyl(glow, 0.17, 0.17, 0.05, 8, C, [s * 0.42, 0.95, -1.32], [-Math.PI / 2, 0, 0]); cbox(glow, 0.36, 0.1, 0.06, C, [s * 0.3, 1.3, 0.82], [0, s * 0.35, s * 0.3]); }
            ico(glow, 0.24, C, [0, 0.95, 1.86]);
            var wing = make((q) => { put(q, [[0, 0.9, 1.3, 0.3], [0.12, 0.8, 1.2, 0.3]], TEAL, [0.4, -0.06, -0.1]); var w = new Geometry(); zloft(w, [[-0.7, 0.05, 0.05], [-0.4, 0.8, 0.1], [0.3, 0.5, 0.1], [0.6, 0.05, 0.05]], lit(TEAL, 0.7)); add(q, w, [1.05, 0, -0.25], [0, -0.3, 0]); cbox(q, 0.1, 0.16, 0.9, GREY, [1.44, 0.02, -0.3], [0, -0.35, 0]); });
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = wing, kind = "flap", at = S2.map((s) => new LimbAt { p = [s * 0.55, 0.95, -0.1], yaw = 0, s = s }), rate = 2.2, amp = 0.2, mirror = true }] };
        },
        // 하이브: 벌집 모양 드론 모함
        ["hive"] = () => {
            var (g, glow) = G2(); V3 O = [1, 0.5, 0.25];
            put(g, [[0.36, 2.2, 2.4], [0.56, 2.8, 3.0], [1.1, 2.8, 3.0], [1.34, 2.2, 2.4]], VIO); put(g, [[1.34, 2.0, 2.1], [2.0, 1.8, 1.9], [2.16, 1.4, 1.5]], GUN);
            foreach (var s in S2) { put(g, [[0, 0.3, 1.8], [0.5, 0.5, 2.1], [0.7, 0.3, 1.7]], lit(VIO, 1.3), [s * 1.3, 0.74, 0], [0, 0, s * 0.1]); for (int i = -1; i <= 1; i++) { cyl(g, 0.24, 0.24, 0.1, 6, GUN, [s * 1.52, 1.05, i * 0.6], [0, 0, -s * Math.PI / 2]); cyl(glow, 0.15, 0.15, 0.13, 6, O, [s * 1.52, 1.05, i * 0.6], [0, 0, -s * Math.PI / 2]); } }
            for (int i = 0; i < 7; i++) { var a = ((double)i / 6) * TAU; var k = i < 6 ? 0.52 : 0; var x = Math.sin(a) * k; var z = Math.cos(a) * k; cyl(g, 0.25, 0.28, 0.24, 6, STEEL, [x, 2.14, z]); cyl(glow, 0.17, 0.17, 0.04, 6, O, [x, 2.38, z]); }
            put(g, [[0, 1.2, 0.12], [0.24, 1.6, 0.26], [0.42, 1.2, 0.12]], GUN, [0, 0.76, 1.44]); foreach (var x in new double[] { -0.45, 0, 0.45 }) cbox(glow, 0.3, 0.14, 0.05, EYE, [x, 1.0, 1.58]);
            var leg = make((q) => { seg(q, [0, 0, 0], [0.5, 0.3, 0], 0.3, 0.4, STEEL); seg(q, [0.5, 0.3, 0], [0.9, -0.62, 0], 0.22, 0.3, GUN); put(q, [[0, 0.44, 0.5], [0.12, 0.3, 0.36]], VIO, [0.9, -0.74, 0]); });
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = leg, kind = "crawl", at = six(1.15, 0.74, 1.0, 0.45), rate = 1.9, amp = 0.3, lift = 0.25 }], bob = [1.9, 0.06, 0.02] };
        },
        // 모르타르: 쌍포신 자주포. 발톱 지지대
        ["mortar"] = () => {
            var (g, glow) = G2();
            foreach (var s in S2) { track(g, s * 1.0, 0.6, 0.76, 2.8); zloft(g, [[-1.3, 0.66, 0.1], [1.0, 0.7, 0.12], [1.4, 0.5, 0.06, 0.3, -0.16]], AMBER, [s * 1.0, 0.84, 0]); }
            zloft(g, [[-1.1, 1.3, 0.5], [-0.8, 1.5, 0.76], [0.7, 1.5, 0.76], [1.3, 1.1, 0.2, 0.3, -0.2]], lit(AMBER, 0.85), [0, 1.0, 0]); vent(g, 0.9, 0.5, [0, 1.38, -0.8], [-Math.PI / 2, 0, 0], 4);
            for (int i = -2; i <= 2; i++) cbox(g, 0.18, 0.05, 0.36, i % 2 != 0 ? GUN : CREAM, [i * 0.22, 1.1, 1.06], [0.8, 0, 0]);
            put(g, [[1.36, 1.5, 1.5, 0.5], [1.6, 1.6, 1.6, 0.5], [1.9, 1.2, 1.2, 0.5]], STEEL);
            cbox(glow, 0.7, 0.12, 0.06, [1, 0.5, 0.2], [0, 1.68, 0.8]); foreach (var s in S2) cbox(glow, 0.2, 0.12, 0.06, [1, 0.8, 0.4], [s * 0.42, 0.96, 1.22]);
            var tube = make((q) => { cyl(q, 0.32, 0.36, 1.5, 10, GUN, [0, 0, 0]); foreach (var y in new double[] { 0.3, 0.8 }) cyl(q, 0.4, 0.4, 0.14, 10, AMBER, [0, y, 0]); cyl(q, 0.42, 0.4, 0.22, 10, GREY, [0, 1.36, 0]); cyl(q, 0.27, 0.27, 0.02, 10, [1, 0.6, 0.2], [0, 1.57, 0]); });
            var T = new Geometry(); foreach (var s in S2) add(T, tube, [s * 0.42, 0, 0], [0.5, 0, 0]);
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = T, kind = "gun", at = [new LimbAt { p = [0, 1.7, -0.3] }], amp = 0.24 }] };
        },
        // 프리즘: 떠 있는 큰 수정과 세 위성 렌즈
        ["prism"] = () => {
            var (g, glow) = G2(); V3 A = [0.7, 0.5, 1]; V3 B = [0.45, 0.8, 1];
            put(g, [[-1.1, 0.5, 0.5, 0.5], [-0.85, 1.8, 1.8, 0.5], [-0.6, 2.0, 2.0, 0.5], [-0.4, 1.2, 1.2, 0.5]], STEEL); around(6, (x, z, a) => fin(g, 0.8, 0.3, 0.12, VIO, [x * 0.8, -0.6, z * 0.8], [0.7, a, 0], 0.15, -0.1));
            add(glow, Geometry.cone(0.62, 1.5, 6, A), [0, 0.2, 0]); add(glow, Geometry.cone(0.62, 0.9, 6, B), [0, 0.2, 0], [Math.PI, 0, 0]); around(6, (x, z, a) => cbox(glow, 0.2, 0.06, 0.05, B, [x * 0.99, -0.68, z * 0.99], [0, a, 0]), 0.52);
            var sat = make((q) => { around(3, (x, z, a) => { var k = new Geometry(); add(k, ring(0.34, 0.09, 0.12, 8, STEEL), [0, 0, -0.06], [Math.PI / 2, 0, 0]); add(k, Geometry.cone(0.2, 0.32, 4, [1, 0.55, 0.95]), [0, 0, 0]); add(k, Geometry.cone(0.2, 0.32, 4, [1, 0.45, 0.9]), [0, 0, 0], [Math.PI, 0, 0]); cbox(k, 0.12, 0.12, 0.4, GUN, [0, -0.34, -0.2]); add(q, k, [x * 1.5, 0, z * 1.5], [0, a, 0]); }); });
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = sat, kind = "rotor", at = [new LimbAt { p = [0, 0.2, 0] }], rate = 0.8 }] };
        },
        // 리퍼: 네 다리 사냥개 몸에 거대한 두 낫
        ["reaper"] = () => {
            var (g, glow) = G2();
            zloft(g, [[-1.2, 0.6, 0.4, 0.4, 0.1], [-0.6, 1.4, 0.8, 0.35, 0.05], [0.4, 1.6, 0.86, 0.35], [0.9, 0.9, 0.6, 0.35]], RED, [0, 0.96, 0]);
            for (int i = 0; i < 4; i++) fin(g, 0.62 - i * 0.08, 0.4, 0.1, i % 2 != 0 ? GUN : lit(RED, 0.7), [0, 1.26, 0.35 - i * 0.42], [-0.7, 0, 0], 0.1, -0.12);
            zloft(g, [[-0.2, 0.7, 0.5], [0.2, 0.76, 0.5], [0.6, 0.36, 0.2, 0.3, -0.12]], GUN, [0, 0.98, 1.0]); foreach (var s in S2) { fin(g, 0.5, 0.16, 0.12, BONE, [s * 0.3, 1.14, 0.9], [-0.9, 0, -s * 0.4], 0.1); cbox(glow, 0.24, 0.07, 0.06, EYE, [s * 0.17, 1.06, 1.5], [0.2, s * 0.35, s * 0.35]); cyl(g, 0.2, 0.24, 0.26, 8, GUN, [s * 0.42, 1.0, -1.0], [-Math.PI / 2, 0, 0]); cyl(glow, 0.17, 0.17, 0.05, 8, [1, 0.5, 0.2], [s * 0.42, 1.0, -1.24], [-Math.PI / 2, 0, 0]); }
            var leg = make((q) => { seg(q, [0, 0, 0], [0.16, -0.1, 0.24], 0.26, 0.32, RED); seg(q, [0.16, -0.1, 0.24], [0.3, -0.72, -0.02], 0.18, 0.2, GUN); add(q, loft([[0, 0.16, 0.12], [0.34, 0.04, 0.04]], BONE), [0.3, -0.74, 0], [Math.PI / 2, 0, 0]); });
            var arm = make((q) => { ico(q, 0.24, STEEL, [0, 0, 0]); seg(q, [0, 0, 0], [0.34, 0.24, 0.5], 0.2, 0.24, RED); var b = new Geometry(); zloft(b, [[0, 0.1, 0.24, 0.1], [0.9, 0.08, 0.36, 0.1, -0.02, 0.06], [1.7, 0.06, 0.24, 0.1, -0.12, -0.1], [2.2, 0.02, 0.03, 0.1, -0.3, -0.42]], [0.86, 0.87, 0.92]); zloft(b, [[0.1, 0.13, 0.05], [1.7, 0.09, 0.05, 0.3, -0.06, -0.08], [2.1, 0.04, 0.03, 0.3, -0.24, -0.34]], [1, 0.3, 0.32], [0, -0.12, 0]); add(q, b, [0.34, 0.2, 0.46], [0.1, -0.25, 0]); });
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = leg, kind = "leg", at = new V3[] { [1, 0.55, 0], [-1, 0.55, Math.PI], [1, -0.7, Math.PI], [-1, -0.7, 0] }.map((v) => { double s = v[0], z = v[1], ph = v[2]; return new LimbAt { p = [s * 0.6, 0.76, z], ph = ph, s = s }; }), mirror = true, rate = 2.6, amp = 0.55, lift = 0.14 }, new Limb { geo = arm, kind = "arm", at = S2.map((s) => new LimbAt { p = [s * 0.78, 1.2, 0.4], s = s, ph = s > 0 ? 0 : Math.PI }), mirror = true, rate = 1.3, amp = 0.16, wind = -0.9 }], bob = [2.6, 0.06, 0.03] };
        },
        // ---------- 수호자 부위 ----------
        ["wormHead"] = () => {
            var (g, glow) = G2();
            zloft(g, [[-1.0, 1.7, 1.6, 0.5], [-0.4, 2.4, 2.2, 0.5], [0.4, 2.3, 2.1, 0.5], [0.8, 1.7, 1.6, 0.5]], STEEL, [0, 0.6, 0]);
            foreach (var (z, w) in new (double, double)[] { (-0.7, 2.24), (-0.1, 2.54) }) cyl(g, w / 2, w / 2, 0.2, 12, RUST, [0, 0.6, z - 0.1], [Math.PI / 2, 0, 0]);
            around(8, (x, y, a) => { var q = new Geometry(); add(q, loft([[0, 0.34, 0.34, 0.4], [0.5, 0.24, 0.24, 0.4, -0.06], [1.05, 0.01, 0.01, 0.4, -0.42]], SAND)); var k = new Geometry(); add(k, q, [0, 0.86, 0], [Math.PI / 2, 0, 0]); add(g, k, [0, 0.6, 0.62], [0, 0, a]); });
            foreach (var s in S2) { cbox(glow, 0.4, 0.14, 0.1, [1, 0.35, 0.2], [s * 0.7, 1.52, 0.6], [0.4, s * 0.3, s * 0.4]); fin(g, 0.9, 0.5, 0.2, RUST, [s * 0.8, 1.4, -0.3], [-0.8, 0, -s * 0.5], 0.1, -0.1); }
            ico(glow, 0.5, [1, 0.4, 0.2], [0, 0.6, 0.76]);
            var drill = make((q) => { cyl(q, 0.7, 0.62, 0.16, 12, GUN, [0, 0, 0], [Math.PI / 2, 0, 0]); around(6, (x, y, a) => { var k = new Geometry(); add(k, Geometry.cone(0.14, 0.44, 4, CREAM), [0, 0.52, 0.1], [2.4, 0, 0]); add(q, k, [0, 0, 0], [0, 0, a]); }); });
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = drill, kind = "drill", at = [new LimbAt { p = [0, 0.6, 0.82] }], rate = 6 }] };
        },
        ["wormSeg"] = () => {
            var (g, glow) = G2();
            zloft(g, [[-0.55, 1.4, 1.4, 0.5], [-0.3, 1.9, 1.9, 0.5], [0.3, 1.9, 1.9, 0.5], [0.55, 1.4, 1.4, 0.5]], STEEL, [0, 0.6, 0]); cyl(g, 1.03, 1.03, 0.24, 12, RUST, [0, 0.6, -0.12], [Math.PI / 2, 0, 0]);
            foreach (var s in S2) { fin(g, 0.6, 0.5, 0.18, SAND, [s * 0.8, 0.5, 0], [-0.3, 0, -s * 1.3], 0.1, -0.16); put(g, [[0, 0.4, 0.5], [0.24, 0.24, 0.3]], GUN, [s * 0.56, 1.34, 0], [0, 0, -s * 0.6]); }
            fin(g, 0.6, 0.56, 0.2, SAND, [0, 1.46, -0.1], [-0.4, 0, 0], 0.1, -0.16); foreach (var s in S2) cbox(glow, 0.12, 0.12, 0.6, [1, 0.5, 0.2], [s * 0.3, 1.5, 0]);
            return new EnemyModel { g = g, glow = glow };
        },
        ["craneCore"] = () => {
            var (g, glow) = G2();
            put(g, [[1.5, 2.6, 2.2], [1.8, 3.2, 2.8], [2.6, 3.2, 2.8], [3.0, 2.6, 2.2]], GUN); put(g, [[2.7, 2.9, 2.5], [2.95, 2.8, 2.4], [3.2, 2.2, 1.8]], YEL);
            for (int i = -3; i <= 3; i++) cbox(g, 0.24, 0.05, 0.3, i % 2 != 0 ? GUN : YEL, [i * 0.38, 2.2, 1.42], [Math.PI / 2, 0, 0]);
            put(g, [[3.15, 1.2, 1.1, 0.3, 0.2], [3.5, 1.4, 1.3, 0.3, 0.2], [4.0, 1.1, 0.9, 0.3, 0.1]], STEEL); vent(g, 1.4, 0.6, [0, 3.2, -0.7], [-1.2, 0, 0], 4);
            foreach (var s in S2) { cyl(g, 0.2, 0.24, 1.0, 8, GUN, [s * 1.0, 3.0, -0.9], [-0.2, 0, 0]); cyl(glow, 0.17, 0.17, 0.05, 8, [1, 0.5, 0.2], [s * 1.0, 3.98, -1.1], [-0.2, 0, 0]); }
            foreach (var (x, z) in new (double, double)[] { (-1.4, -1.2), (1.4, -1.2), (-1.4, 1.2), (1.4, 1.2) }) { ico(g, 0.36, YEL, [x, 2.0, z]); seg(g, [x, 2.0, z], [x * 1.4, 1.5, z * 1.35], 0.44, 0.5, STEEL); seg(g, [x * 1.4, 1.5, z * 1.35], [x * 1.45, 0.2, z * 1.42], 0.34, 0.4, YEL); put(g, [[0, 1.0, 1.0, 0.4], [0.18, 0.9, 0.9, 0.4], [0.34, 0.5, 0.5, 0.4]], GUN, [x * 1.45, 0, z * 1.42]); }
            cbox(glow, 0.9, 0.24, 0.08, EYE, [0, 3.62, 0.87]); foreach (var s in S2) cbox(glow, 0.4, 0.16, 0.06, [1, 0.8, 0.3], [s * 1.0, 2.5, 1.42]);
            return new EnemyModel { g = g, glow = glow };
        },
        ["craneGun"] = () => {
            var (g, glow) = G2(); var b = new Geometry();
            zloft(g, [[-1.0, 0.4, 0.4], [-0.1, 0.6, 0.6]], STEEL, [0, 2.65, 0]); zloft(g, [[0, 0.9, 0.8], [0.2, 1.24, 1.1], [0.9, 1.24, 1.1], [1.1, 1.0, 0.9]], YEL, [0, 2.8, 0]); cbox(g, 1.3, 0.14, 0.4, GUN, [0, 3.36, 0.5]); foreach (var s in S2) xcyl(g, 0.36, 0.2, GUN, [s * 0.68, 2.8, 0.5], 10);
            around(5, (x, y) => { zcyl(b, 0.12, 0.6, GUN, [x * 0.3, y * 0.3, 0], 8); }); foreach (var z in new double[] { 0.12, 0.46 }) zcyl(b, 0.46, 0.09, GREY, [0, 0, z], 12);
            cbox(glow, 0.9, 0.1, 0.06, [1, 0.4, 0.2], [0, 3.2, 1.1]); zcyl(glow, 0.14, 0.05, [1, 0.5, 0.2], [0, 2.75, 1.55], 8);
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = b, kind = "drill", at = [new LimbAt { p = [0, 2.75, 1.05] }], rate = 5 }] };
        },
        ["craneClaw"] = () => {
            var (g, glow) = G2();
            zloft(g, [[-0.8, 0.4, 0.4], [0.7, 0.56, 0.56]], STEEL, [0, 2.45, 0.2]); xcyl(g, 0.3, 0.8, GUN, [0, 2.4, 0.7], 10); zloft(g, [[-0.3, 0.6, 0.5], [0, 0.94, 0.8], [0.36, 0.8, 0.6]], YEL, [0, 2.2, 1.1]);
            foreach (var s in S2) add(g, loft([[0, 0.24, 0.3], [0.6, 0.24, 0.34, 0.3, 0.14, s * 0.24], [1.3, 0.06, 0.08, 0.3, 0.02, -s * 0.04]], GUN), [s * 0.34, 2.0, 1.4], [2.3, 0, 0]); add(g, loft([[0, 0.24, 0.24], [0.6, 0.2, 0.26, 0.3, -0.14], [1.1, 0.05, 0.05, 0.3, 0.05]], GUN), [0, 1.9, 1.1], [2.6, 0, 0]);
            cbox(glow, 0.3, 0.12, 0.06, EYE, [0, 2.4, 1.46]);
            return new EnemyModel { g = g, glow = glow };
        },
        ["spiderBody"] = () => {
            var (g, glow) = G2();
            put(g, [[1.4, 1.3, 1.3, 0.5, 0.1], [1.7, 2.0, 2.0, 0.5, 0.1], [2.3, 1.9, 1.9, 0.5, 0.15], [2.66, 1.2, 1.2, 0.5, 0.2]], STEEL); put(g, [[2.5, 1.3, 1.3], [2.7, 1.2, 1.2], [2.95, 0.7, 0.7]], RUST, [0, 0, 0.25]);
            zloft(g, [[-2.8, 0.3, 0.3, 0.5, -0.1], [-2.3, 1.7, 1.4, 0.5, 0.05], [-1.4, 2.5, 2.0, 0.5, 0.1], [-0.6, 1.6, 1.3, 0.5]], GUN, [0, 2.35, 0]); for (int i = 0; i < 3; i++) put(g, [[0, 1.7 - i * 0.3, 0.44], [0.14, 1.2 - i * 0.3, 0.2]], RUST, [0, 3.2 - i * 0.12, -1.0 - i * 0.55], [-0.12 - i * 0.22, 0, 0]);
            cbox(glow, 0.34, 0.14, 1.2, EYE, [0, 3.4, -1.45], [-0.12, 0, 0]);
            foreach (var s in S2) { zcyl(g, 0.15, 1.1, GUN, [s * 0.42, 2.2, 0.9], 8); zcyl(g, 0.22, 0.26, GREY, [s * 0.42, 2.2, 1.9], 8); zcyl(glow, 0.12, 0.04, [1, 0.5, 0.2], [s * 0.42, 2.2, 2.17], 8); add(g, loft([[0, 0.26, 0.26, 0.5], [0.4, 0.16, 0.16, 0.5, 0.05], [0.7, 0.02, 0.02, 0.5, -0.06]], CREAM), [s * 0.24, 1.7, 1.0], [2.5, 0, 0]); }
            foreach (var (x, y, r) in new (double, double, double)[] { (-0.5, 2.0, 0.09), (0.5, 2.0, 0.09), (-0.24, 2.42, 0.14), (0.24, 2.42, 0.14), (-0.6, 2.36, 0.08), (0.6, 2.36, 0.08) }) ico(glow, r, EYE, [x, y, 1.08]);
            return new EnemyModel { g = g, glow = glow };
        },
        ["spiderLeg"] = () => {
            var (g, glow) = G2();
            add(g, loft([[0, 0.02, 0.02], [0.5, 0.24, 0.24, 0.4, -0.06], [0.7, 0.3, 0.3, 0.4, -0.08]], GUN)); add(g, loft([[0, 0.26, 0.28], [0.9, 0.46, 0.5], [2.0, 0.36, 0.38], [2.4, 0.26, 0.26]], STEEL), [0, 0.6, -0.12], [-0.27, 0, 0]);
            cbox(g, 0.5, 0.18, 0.54, RUST, [0, 1.5, -0.36], [-0.27, 0, 0]); ico(g, 0.36, GUN, [0, 2.95, -0.8]); add(g, loft([[0, 0.36, 0.36], [0.8, 0.44, 0.48], [1.5, 0.28, 0.3]], RUST), [0, 2.95, -0.8], [-2.3, 0, 0]);
            fin(g, 0.6, 0.3, 0.14, SAND, [0, 3.1, -0.7], [0.4, 0, 0], 0.1); zcyl(g, 0.09, 0.5, GUN, [0, 2.95, -0.55], 6); ico(glow, 0.13, [1, 0.3, 0.2], [0, 3.2, -0.98]); cbox(glow, 0.1, 0.8, 0.1, [1, 0.4, 0.2], [0, 1.9, -0.26], [-0.27, 0, 0]);
            return new EnemyModel { g = g, glow = glow };
        },
        ["hydraCore"] = () => {
            var (g, glow) = G2(); V3 C = [0.4, 1, 0.9];
            put(g, [[0, 4.4, 4.4, 0.5], [0.3, 4.6, 4.6, 0.5], [0.8, 4.0, 4.0, 0.5], [1.0, 3.2, 3.2, 0.5]], GUN); around(8, (x, z, a) => { put(g, [[0, 0.5, 0.5], [0.7, 0.36, 0.3], [1.0, 0.2, 0.14]], YEL, [x * 2.05, 0.1, z * 2.05], [0, a, 0]); cbox(glow, 0.12, 0.4, 0.06, C, [x * 2.32, 0.46, z * 2.32], [0, a, 0]); });
            ico(g, 1.62, TEAL, [0, 1.1, 0], [1, 0.62, 1], 2); around(12, (x, z, a) => fin(g, 0.44, 0.4, 0.12, lit(TEAL, 1.5), [x * 1.4, 1.36, z * 1.4], [0.9, a, 0], 0.15), 0.2); put(g, [[1.8, 1.9, 1.9, 0.5], [2.1, 1.6, 1.6, 0.5]], STEEL);
            for (int i = 0; i < 3; i++) { var a = (i - 1) * 1.0; cyl(g, 0.46, 0.56, 0.5, 8, STEEL, [Math.sin(a), 1.75, Math.cos(a)]); cyl(g, 0.52, 0.52, 0.1, 8, YEL, [Math.sin(a), 2.16, Math.cos(a)]); }
            cyl(glow, 0.6, 0.6, 0.08, 10, C, [0, 2.12, 0]);
            return new EnemyModel { g = g, glow = glow };
        },
        ["hydraHead"] = () => {
            var (g, glow) = G2();
            zloft(g, [[-0.95, 0.5, 0.4], [-0.5, 1.1, 0.8], [0.1, 1.0, 0.66], [0.6, 0.62, 0.34, 0.3, -0.06], [0.74, 0.4, 0.16, 0.3, -0.08]], TEAL, [0, 0.1, 0]); foreach (var s in S2) { add(g, loft([[0, 0.22, 0.22, 0.5], [0.4, 0.14, 0.14, 0.5, 0, s * 0.08], [0.86, 0.01, 0.01, 0.5, 0.1]], YEL), [s * 0.34, 0.36, -0.5], [-1.1, 0, -s * 0.35]); fin(g, 0.5, 0.4, 0.07, lit(TEAL, 0.65), [s * 0.5, 0.1, -0.4], [-0.9, 0, -s * 1.2], 0.15); }
            for (int i = 0; i < 4; i++) foreach (var s in S2) add(g, Geometry.cone(0.05, 0.2, 4, CREAM), [s * (0.4 - i * 0.06), -0.06, 0.08 + i * 0.18], [Math.PI, 0, 0]);
            foreach (var s in S2) cbox(glow, 0.22, 0.1, 0.12, [1, 0.35, 0.2], [s * 0.38, 0.32, 0.22], [0, s * 0.3, s * 0.3]); ico(glow, 0.2, [1, 0.6, 0.25], [0, -0.14, 0.3]);
            var jaw = make((q) => { zloft(q, [[-0.1, 0.7, 0.24], [0.5, 0.66, 0.2], [1.1, 0.36, 0.1, 0.3, 0.04]], STEEL); for (int i = 0; i < 3; i++) foreach (var s in S2) add(q, Geometry.cone(0.045, 0.18, 4, CREAM), [s * (0.28 - i * 0.05), 0.08, 0.4 + i * 0.22]); });
            return new EnemyModel { g = g, glow = glow, limbs = [new Limb { geo = jaw, kind = "arm", at = [new LimbAt { p = [0, -0.32, -0.36], s = 1, ph = 0 }], rate = 0, amp = 0, idle = 0.12, wind = 0.5 }] };
        },
        ["hydraNeck"] = () => {
            var (g, glow) = G2();
            put(g, [[-0.36, 0.5, 0.5, 0.5], [-0.12, 0.88, 0.88, 0.5], [0.12, 0.88, 0.88, 0.5], [0.36, 0.5, 0.5, 0.5]], STEEL); cyl(g, 0.48, 0.48, 0.14, 10, TEAL, [0, -0.07, 0]); around(4, (x, z, a) => fin(g, 0.24, 0.2, 0.07, YEL, [x * 0.4, 0.06, z * 0.4], [0.9, a, 0], 0.1)); cbox(glow, 0.12, 0.12, 0.12, [0.4, 1, 0.9], [0, 0.36, 0]);
            return new EnemyModel { g = g, glow = glow };
        },
    };
}
