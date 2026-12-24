// 아이콘: (1) 엔진으로 부품을 오프스크린 렌더한 3D 픽셀 썸네일, (2) 격자에 찍는 도트 아이콘. game/icons.js 이식
//
//  thumbs.get(key, () => node) → 그림 주소(ImageUrl). 원본은 메인 캔버스 구석에 그려 복사했지만, 여기서는 따로 둔 렌더러로 바로 한 장 그린다.
using Godot;

namespace MechaScrap;

public class Thumbs
{
    public Engine engine;
    public Dictionary<string, string> cache = [];
    public Scene scene;
    public PixelCamera cam;
    public bool off;                                       // 시험용: 그림을 그리지 않는다
    public void dispose() => r.dispose();
    readonly Renderer r;                                   // 부품 그림 전용 (전투 화면과 섞이지 않게)

    public Thumbs(Engine engine)
    {
        this.engine = engine;
        scene = new Scene();
        var s = scene;
        s.sun.direction = [0.4, 0.8, 0.6]; s.sun.intensity = 0.92; s.sun.color = [1, 0.96, 0.9];
        s.ambientSky = [0.6, 0.62, 0.77]; s.ambientGround = [0.4, 0.37, 0.41];
        s.fog = new Fog { color = [0.13, 0.12, 0.18], near = 500, far = 600 };
        cam = new PixelCamera { yaw = Math.PI / 4 + 0.5, pitch = 0.42, distance = 30 };
        r = new Renderer(engine.rootViewport, thumb: true); r.setActive(false);
    }

    // 배경(맨 모서리 색)을 투명하게: 종이 위에 부품만 오려 붙인 것처럼 보인다
    static Image cutout(Image c)
    {
        var a = c.GetData(); int r = a[0], g = a[1], b = a[2];
        for (int i = 0; i < a.Length; i += 4) if (Math.abs(a[i] - r) + Math.abs(a[i + 1] - g) + Math.abs(a[i + 2] - b) < 10) a[i] = a[i + 1] = a[i + 2] = a[i + 3] = 0;
        return Image.CreateFromData(c.GetWidth(), c.GetHeight(), false, Image.Format.Rgba8, a);
    }

    // size: CSS 픽셀 크기, dots: 저해상도 도트 개수(세로)
    public string get(string key, Func<Node> build, double size = 64, double dots = 34, double? yaw = null)
    {
        if (cache.TryGetValue(key, out var u)) return u;
        if (off) return "";
        var url = render(build(), size, dots, yaw);
        cache[key] = url;
        return url;
    }

    public string render(Node node, double size, double dots, double? yaw) => ImageUrl.register(renderImage(node, size, dots, yaw));
    public Image renderImage(Node node, double size, double dots, double? yaw)
    {
        double dpr = Math.min(2, engine.dpr);
        int px = Math.roundi(size * dpr), scale = System.Math.Max(1, Math.roundi(px / dots));
        int W = System.Math.Min(px, engine.canvas.width), H = System.Math.Min(px, engine.canvas.height);
        // 노드 경계 상자로 화면 맞추기
        node.updateWorld();
        // 화면에 보이는 모양 기준으로 꽉 차게 맞춘다 (길쭉한 총도 작게 남지 않게)
        cam.yaw = yaw ?? node.previewYaw ?? Math.PI / 4 + 0.5;
        double cp = Math.cos(cam.pitch), sp = Math.sin(cam.pitch);
        V3 fwd = [-Math.sin(cam.yaw) * cp, -sp, -Math.cos(cam.yaw) * cp];
        double rl = Math.hypot(fwd[2], fwd[0]); if (rl == 0) rl = 1; V3 right = [-fwd[2] / rl, 0, fwd[0] / rl];
        V3 up = [right[1] * fwd[2] - right[2] * fwd[1], right[2] * fwd[0] - right[0] * fwd[2], right[0] * fwd[1] - right[1] * fwd[0]];
        V3 lo = [1e9, 1e9, 1e9], hi = [-1e9, -1e9, -1e9]; double r0 = 1e9, r1 = -1e9, u0 = 1e9, u1 = -1e9;
        node.traverse((n) =>
        {
            if (!n.visible) return false;
            if (n is not Mesh q) return true;
            var p = q.geometry.pos; var m = n.world;
            for (int i = 0; i < p.Count; i += 3)
            {
                double x = m.m0 * p[i] + m.m4 * p[i + 1] + m.m8 * p[i + 2] + m.m12, y = m.m1 * p[i] + m.m5 * p[i + 1] + m.m9 * p[i + 2] + m.m13, z = m.m2 * p[i] + m.m6 * p[i + 1] + m.m10 * p[i + 2] + m.m14;
                lo = [Math.min(lo.x, x), Math.min(lo.y, y), Math.min(lo.z, z)]; hi = [Math.max(hi.x, x), Math.max(hi.y, y), Math.max(hi.z, z)];
                double pr = x * right.x + y * right.y + z * right.z, pu = x * up.x + y * up.y + z * up.z;
                r0 = Math.min(r0, pr); r1 = Math.max(r1, pr); u0 = Math.min(u0, pu); u1 = Math.max(u1, pu);
            }
            return true;
        });
        if (lo[0] > hi[0]) { lo = [-0.5, 0, -0.5]; hi = [0.5, 1, 0.5]; r0 = u0 = -0.5; r1 = u1 = 0.5; }
        double ext = Math.max(hi[0] - lo[0], hi[1] - lo[1], hi[2] - lo[2]);
        V3 c3 = [(lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, (lo[2] + hi[2]) / 2];
        double dr = (r0 + r1) / 2 - (c3[0] * right[0] + c3[1] * right[1] + c3[2] * right[2]), du = (u0 + u1) / 2 - (c3[0] * up[0] + c3[1] * up[1] + c3[2] * up[2]);
        cam.target = [c3[0] + right[0] * dr + up[0] * du, c3[1] + right[1] * dr + up[1] * du, c3[2] + right[2] * dr + up[2] * du];
        cam.viewHeight = Math.max(r1 - r0, u1 - u0) * 1.12 + 0.05;
        cam.snap = false;
        scene.children.Clear();
        scene.add(node);
        r.settings = engine.renderer.settings.copy();
        r.settings.vignette = 0; r.settings.bloomStrength = 0; r.settings.shadowSize = Math.max(2, ext * 1.5);
        var c = r.grab(scene, cam, W, H, scale, engine.renderer);
        scene.remove(node);
        return cutout(c);
    }
}

public static class Icons
{
    // ---- 도트 아이콘 (10x10). 문자 → 색 ----
    static readonly Dictionary<char, string> PAL = new() { ['#'] = "#f3ead8", ['y'] = "#ffcf4a", ['c'] = "#6fe3ff", ['r'] = "#ff5d5d", ['g'] = "#6dff8f", ['p'] = "#ff6fc4", ['o'] = "#ff9a3c", ['d'] = "#3a3550", ['b'] = "#5a8dff", ['w'] = "#a9a2b8" };
    public static readonly Obj<string[]> PIX = new()
    {
        ["power"] = ["....yy....", "...yy.....", "..yy......", ".yyyyyy...", "....yy....", "...yy.....", "..yy......", ".yy.......", "..........", ".........."],
        ["cooling"] = ["....c.....", ".c..c..c..", "..c.c.c...", "...ccc....", "ccccccccc.", "...ccc....", "..c.c.c...", ".c..c..c..", "....c.....", ".........."],
        ["servo"] = ["...ww.....", ".w.ww.w...", "..wwwww...", "www..www..", "ww....ww..", "www..www..", "..wwwww...", ".w.ww.w...", "...ww.....", ".........."],
        ["frame"] = [".#######..", ".#bbbbb#..", ".#bbbbb#..", ".#bb#bb#..", ".#b###b#..", "..#b#b#...", "..#bbb#...", "...#b#....", "....#.....", ".........."],
        ["focus"] = ["....r.....", "..rrrrr...", ".r..r..r..", ".r.....r..", "rrr.r.rrr.", ".r.....r..", ".r..r..r..", "..rrrrr...", "....r.....", ".........."],
        ["field"] = ["..pppp....", ".p....p...", "p..pp..p..", "p.p..p.p..", "p.p..p.p..", "p..pp..p..", ".p....p...", "..pppp....", "..........", ".........."],
        ["repair"] = [".....##...", "....#..#..", ".....#.#..", "....###...", "...###....", "..###.....", ".###......", ".##.......", "..........", ".........."],
        ["part"] = ["...yy.....", ".y.yy.y...", "..yyyyy...", "yyy..yyy..", "yy....yy..", "yyy..yyy..", "..yyyyy...", ".y.yy.y...", "...yy.....", ".........."],
        ["supply"] = [".oooooooo.", ".o#oooo#o.", ".oo#oo#oo.", ".ooo##ooo.", ".ooo##ooo.", ".oo#oo#oo.", ".o#oooo#o.", ".oooooooo.", "..........", ".........."],
        ["workshop"] = ["..cccccc..", "..c....c..", "..c.cc.c..", "..c....c..", "..cccccc..", "....cc....", "..cccccc..", ".cccccccc.", "..........", ".........."],
        ["system"] = [".gggggggg.", ".g......g.", ".g.g.gg.g.", ".g......g.", ".g.gg.g.g.", ".g......g.", ".gggggggg.", "...gggg...", "..........", ".........."],
        ["elite"] = ["..rrrrr...", ".rrrrrrr..", ".r..r..r..", ".r..r..r..", ".rrrrrrr..", "..rr.rr...", "..r.r.r...", "..........", "..........", ".........."],
        ["boss"] = ["p.p.p.p.p.", "ppppppppp.", "p#ppppp#p.", "ppppppppp.", ".ppp.ppp..", ".p.p.p.p..", "..........", "..........", "..........", ".........."],
        ["cargo"] = ["..........", ".y.yyyy.y.", "yyyyyyyyyy", ".y.yyyy.y.", "..oooooo..", "..o#oo#o..", "..oooooo..", "...o..o...", "..........", ".........."],
        ["magnet"] = ["..........", ".rr...rr..", ".rr...rr..", ".rr...rr..", ".rr...rr..", ".rrr.rrr..", "..rrrrr...", "...rrr....", ".##...##..", ".........."],
        ["heal"] = ["....gg....", "....gg....", "..gggggg..", "..gggggg..", "....gg....", "....gg....", "..........", "..........", "..........", ".........."],
        ["xp"] = ["....g.....", "...ggg....", "..ggggg...", ".ggg#ggg..", "..ggggg...", "...ggg....", "....g.....", "..........", "..........", ".........."],
        ["heart"] = [".rr...rr..", "r#rr.rrrr.", "r#rrrrrrr.", "rrrrrrrrr.", ".rrrrrrr..", "..rrrrr...", "...rrr....", "....r.....", "..........", ".........."],
        // ---- UI 기호 (알림, 작전, 능력치, 공략 힌트): 글보다 그림으로 알려 준다 ----
        // 설정/메뉴 버튼
        ["i_snd"] = ["....#.....", "...##..c..", "####.c..c.", "####..c.c.", "####..c.c.", "####..c.c.", "####.c..c.", "...##..c..", "....#.....", ".........."],
        ["i_set"] = ["..........", "..##......", "#b##bbbbb.", "..##......", "......##..", "#bbbbb##b.", "......##..", "...##.....", "#bb##bbbb.", "...##....."],
        ["i_music"] = ["....#####.", "....#####.", "....#...#.", "....#...#.", "....#...#.", "....#...#.", "..###.###.", ".####.###.", "..##......", ".........."],
        ["i_vib"] = ["..######..", "..#bbbb#..", "y.#bbbb#.y", "y.#bbbb#.y", "y.#bbbb#.y", "y.#bbbb#.y", "..#bbbb#..", "..##yy##..", "..######..", ".........."],
        ["i_mute"] = ["....#.....", "...##.....", "####.r...r", "####..r.r.", "####...r..", "####..r.r.", "####.r...r", "...##.....", "....#.....", ".........."],
        ["i_out"] = ["....yy....", "...yyyy...", "..yyyyyy..", "....yy....", "....yy....", "....yy....", "b........b", "b........b", "bbbbbbbbbb", ".........."],
        ["i_in"] = ["....gg....", "....gg....", "....gg....", "..gggggg..", "...gggg...", "....gg....", "b........b", "b........b", "bbbbbbbbbb", ".........."],
        ["i_turn"] = ["..........", "..........", "..y....y..", ".yy....yy.", "yyyyyyyyyy", "yyyyyyyyyy", ".yy....yy.", "..y....y..", "..........", ".........."],
        ["i_shake0"] = ["..........", "...####...", "...#bb#...", "...#bb#...", "...#bb#...", "...#bb#...", "...#bb#...", "...####...", "..........", ".........."],
        ["i_shake1"] = ["..........", "...####...", ".y.#bb#.y.", "y..#bb#..y", "y..#bb#..y", "y..#bb#..y", ".y.#bb#.y.", "...####...", "..........", ".........."],
        ["i_shake2"] = ["r........r", "r..####..r", ".r.#bb#.r.", "r..#bb#..r", ".r.#bb#.r.", "r..#bb#..r", ".r.#bb#.r.", "r..####..r", "r........r", ".........."],
        ["i_save"] = ["bbbbbbbb..", "bb####bbb.", "bb##b#bbb.", "bb####bbb.", "bbbbbbbbb.", "b#######b.", "b#wwwww#b.", "b#######b.", "bbbbbbbbb.", ".........."],
        ["i_info"] = ["..cccccc..", ".cc....cc.", "cc..##..cc", "c........c", "c..###...c", "c...##...c", "cc.####.cc", ".cc....cc.", "..cccccc..", ".........."],
        ["i_help"] = ["..yyyyyy..", ".yy....yy.", ".yy....yy.", ".......yy.", ".....yyy..", "....yy....", "....yy....", "..........", "....yy....", "....yy...."],
        ["i_dots"] = ["yyyy.yyyy.", "yyyy.yyyy.", "yyyy.yyyy.", "yyyy.yyyy.", "..........", "yyyy.yy.yy", "yyyy.yy.yy", "yyyy......", "yyyy.yy.yy", ".....yy.yy"],
        ["i_home"] = ["....yy....", "...yyyy...", "..yyyyyy..", ".yyyyyyyy.", "yyyyyyyyyy", ".#dddddd#.", ".#d####d#.", ".#d####d#.", ".#d####d#.", ".........."],
        ["i_dash"] = ["..........", "c...c.....", "cc..cc....", "ccc.ccc...", "cccccccc..", "ccc.ccc...", "cc..cc....", "c...c.....", "..........", ".........."],
        ["i_side"] = ["..........", "..y....y..", ".yy....yy.", "yyyyyyyyyy", "yyyyyyyyyy", ".yy....yy.", "..y....y..", "..........", "..........", ".........."],
        ["i_flank"] = ["..yyyyy...", ".yy...yy..", ".y.....y..", ".y.....y..", "...www.y..", "...www.yyy", "...www.yy.", ".......y..", "..........", ".........."],
        ["i_warn"] = ["....rr....", "...rrrr...", "...r##r...", "..rr##rr..", "..rr##rr..", ".rrr##rrr.", ".rrrrrrrr.", "rrrr##rrrr", "rrrrrrrrrr", ".........."],
        ["i_bomb"] = ["......yo..", ".....w..y.", "....w.....", "..dddd....", ".dd##dd...", "dd#ddddd..", "dddddddd..", "dddddddd..", ".dddddd...", "..dddd...."],
        ["i_shield"] = [".bbbbbbbb.", ".b######b.", ".b#bbbb#b.", ".b#bbbb#b.", ".b#bbbb#b.", ".bb#bb#bb.", "..bb##bb..", "...bbbb...", "....bb....", ".........."],
        ["i_clock"] = ["..######..", ".#......#.", "#...y....#", "#...y....#", "#...yyy..#", "#........#", "#........#", ".#......#.", "..######..", ".........."],
        ["i_skull"] = ["..######..", ".########.", ".#dd##dd#.", ".#dd##dd#.", ".###dd###.", "..######..", "..#d##d#..", "..#d##d#..", "..........", ".........."],
        ["i_flag"] = [".#gggg....", ".#gggggg..", ".#gggggggg", ".#gggggg..", ".#gggg....", ".#........", ".#........", ".#........", "ggg.......", ".........."],
        ["i_beacon"] = ["p...pp...p", ".p..pp..p.", "...pppp...", "...p##p...", "...p##p...", "...pppp...", "....pp....", "..dddddd..", ".dddddddd.", ".........."],
        ["i_duel"] = ["r........c", "rr......cc", ".rr....cc.", "..rr..cc..", "...r##c...", "...c##r...", ".occ..rro.", "..o....o..", ".o.o..o.o.", ".........."],
        ["i_horde"] = [".rr....rr.", "rrrr..rrrr", ".rr....rr.", "....rr....", ".rr.rr.rr.", "rrrrrrrrrr", ".rr.rr.rr.", "...rrrr...", "....rr....", ".........."],
        ["i_star"] = ["....yy....", "....yy....", "...yyyy...", "yyyyyyyyyy", ".yyyyyyyy.", "..yyyyyy..", "..yyyyyy..", ".yyy..yyy.", ".yy....yy.", ".........."],
        ["i_door"] = [".cccccccc.", ".c......c.", ".c...y..c.", ".c..yyy.c.", ".c.yyyyyc.", ".c...y..c.", ".c...y..c.", ".c...y..c.", ".c......c.", ".........."],
        ["i_walk"] = ["...ggg....", "...ggg....", ".ggggggg..", ".g.ggg.g..", "...ggg....", "..gg.gg...", "..g...g...", "..g...gg..", ".gg.......", ".........."],
        ["i_fly"] = ["..........", "c........c", "cc..##..cc", "ccc.##.ccc", "cccc##cccc", ".ccc##ccc.", "...c##c...", "....oo....", "....y.....", ".........."],
        ["i_snipe"] = ["....rr....", "....rr....", "..rr..rr..", ".r......r.", "rr..rr..rr", "rr..rr..rr", ".r......r.", "..rr..rr..", "....rr....", "....rr...."],
        ["i_storm"] = ["o...oo...o", ".o..oo..o.", "..o.oo.o..", "....yy....", "ooo.yy.ooo", "ooo.yy.ooo", "....yy....", "..o.oo.o..", ".o..oo..o.", "o...oo...o"],
        ["i_od"] = [".....ooo..", "....ooo...", "...ooo....", "..oyo.....", ".oyyyyoo..", "...yyoo...", "...oyo....", "..ooo.....", "..oo......", ".oo......."],
        ["i_burst"] = ["....p.....", ".p..p..p..", "..p.p.p...", "...###....", "ppp###ppp.", "...###....", "..p.p.p...", ".p..p..p..", "....p.....", ".........."],
        ["i_dmg"] = [".......##.", "......###.", ".....###..", "....###...", "o..###....", "oo###.....", ".ooo......", ".ooo......", "oo.oo.....", "o........."],
        ["i_hurt"] = [".rr....rr.", "r#r.r.rrrr", "r#rr.rrrrr", "rrr.r.rrrr", "rrrr.rrrr.", ".rr.r.rrr.", "..rr.rrr..", "...r.rr...", "....r.....", ".........."], // 금 간 심장: 받은 피해
        ["i_hp"] = ["....gg....", "....gg....", "....gg....", ".gggggggg.", ".gggggggg.", "....gg....", "....gg....", "....gg....", "..........", ".........."],
        ["i_speed"] = ["..........", "...cccccc.", ".cc.......", "....cccccc", "ccc.......", "....cccccc", ".cc.......", "...cccccc.", "..........", ".........."],
        ["i_range"] = ["r........r", ".r......r.", "..........", "....##....", "...#..#...", "...#..#...", "....##....", "..........", ".r......r.", "r........r"],
        ["i_rate"] = ["yy..yy..yy", "yyy.yyy.yy", ".yyy.yyy.y", "..yyy.yyyy", ".yyy.yyy.y", "yyy.yyy.yy", "yy..yy..yy", "..........", "..........", ".........."],
        ["i_area"] = ["..oooooo..", ".o......o.", "o..oooo..o", "o.o....o.o", "o.o.##.o.o", "o.o.##.o.o", "o.o....o.o", "o..oooo..o", ".o......o.", "..oooooo.."],
        ["i_count"] = ["##........", "##.##.....", "...##.##..", "......##..", "yy........", "yy.yy.....", "...yy.yy..", "......yy..", "..........", ".........."],
        ["i_pierce"] = ["....w.....", "....w..c..", "....w..cc.", "cccccccccc", "cccccccccc", "....w..cc.", "....w..c..", "....w.....", "....w.....", ".........."],
        ["i_wind"] = ["..www.....", ".w...w....", ".....w.ww.", "wwwww.w..w", ".........w", "wwwwwwwww.", "..........", "wwwwww....", "......w...", "....ww...."],
        ["i_snow"] = ["....c.....", ".c..c..c..", "..c.c.c...", "...ccc....", "ccccccccc.", "...ccc....", "..c.c.c...", ".c..c..c..", "....c.....", ".........."],
        ["i_dark"] = ["...wwww...", "..www.....", ".www......", ".www......", ".www......", ".www......", "..www...w.", "...wwwww..", "....www...", ".........."],
        ["i_gear"] = ["...yy.....", ".y.yy.y...", "..yyyyy...", "yyy..yyy..", "yy....yy..", "yyy..yyy..", "..yyyyy...", ".y.yy.y...", "...yy.....", ".........."],
        ["i_mouseL"] = ["..#####...", ".#ooo#.#..", ".#ooo#.#..", ".#ooo#.#..", ".#######..", ".#.....#..", ".#.....#..", ".#.....#..", "..#####...", ".........."],
        ["i_mouseR"] = ["..#####...", ".#.#ooo#..", ".#.#ooo#..", ".#.#ooo#..", ".#######..", ".#.....#..", ".#.....#..", ".#.....#..", "..#####...", ".........."],
        ["i_pick"] = ["....g.....", "....g.....", "....g.....", "..ggggg...", "...ggg....", "....g.....", ".#......#.", ".#......#.", ".########.", ".........."],
        ["i_ok"] = ["..........", "........gg", ".......gg.", "......gg..", "gg...gg...", ".gg.gg....", "..ggg.....", "...g......", "..........", ".........."],
        ["i_break"] = ["...rr.....", "..rrrr..r.", ".rr##rr...", "rr#..#rr..", "r#....#...", "...r....r.", "rr..r.rr..", ".rrr.rr...", "..r..r....", ".........."],
        ["i_magnet"] = ["..........", ".rr...rr..", ".rr...rr..", ".rr...rr..", ".rr...rr..", ".rrr.rrr..", "..rrrrr...", "...rrr....", ".##...##..", ".........."],
        ["i_first"] = ["....r.....", "..rrrrr...", ".r..r..r..", ".r.###.r..", "rrr###rrr.", ".r.###.r..", ".r..r..r..", "..rrrrr...", "....r.....", ".........."],

    };
    static readonly Dictionary<string, Image> pixCache = [];
    // 모든 아이콘에 잉크색 테두리를 한 칸 둘러서 밝은 종이 위에서도, 전투 화면 위에서도 또렷하다 (크기 = 12u)
    public const string ICON_INK = "#1b1d2a";
    public static Image pixImage(string name, int u = 4)
    {
        var k = name + u;
        if (pixCache.TryGetValue(k, out var c0)) return c0;
        var rows = PIX[name] ?? PIX["part"];
        var c = Image.CreateEmpty(12 * u, 12 * u, false, Image.Format.Rgba8);
        // 도안이 한쪽에 치우쳐 있어도 가운데로 (위쪽 여섯 줄만 쓴 그림이 많다)
        var on = new List<(int x, int y, string col)>();
        for (int y = 0; y < rows.Length; y++) for (int x = 0; x < rows[y].Length; x++) if (PAL.TryGetValue(rows[y][x], out var q)) on.Add((x, y, q));
        static int mid(List<int> v) => v.Count > 0 ? Math.floori((9 - v.Min() - v.Max()) / 2.0 + 0.5) + 1 : 1;
        int ox = mid(on.map((q) => q.x)), oy = mid(on.map((q) => q.y));
        void rect(int x, int y, int w, int h, Color col) => c.FillRect(new Rect2I(x, y, w, h), col);
        var ink = new Color(ICON_INK);
        foreach (var (x, y, _) in on) { rect((x + ox - 1) * u, (y + oy) * u, 3 * u, u, ink); rect((x + ox) * u, (y + oy - 1) * u, u, 3 * u, ink); }
        foreach (var (x, y, col) in on) rect((x + ox) * u, (y + oy) * u, u, u, new Color(col));
        pixCache[k] = c;
        return c;
    }
    static readonly Dictionary<string, string> urlCache = [];
    public static string pixURL(string name, int u = 4) { var k = name + u; if (!urlCache.TryGetValue(k, out var s)) urlCache[k] = s = ImageUrl.register((Image)pixImage(name, u).Duplicate(), "pix:" + k); return s; }
    /// 캔버스에 찍을 때 (ctx.drawImage)
    public static string pixIcon(string name, int u = 4) => pixURL(name, u);
}
