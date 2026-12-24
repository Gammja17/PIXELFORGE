// 글자와 작은 그림을 한 장(1024x1024)에 모아 그린다: 화면 전체 UI 가 그리기 호출 몇 번으로 끝나게
//  Atlas    : 칸 나누기. 쪽마다 흰 칸이 하나 있어서 색칠한 사각형도 같은 그림으로 그린다
//  FontSet  : 글꼴 묶음 (Galmuri → 시스템 글꼴 → 기본 글꼴). 윤곽선을 직접 칠해서 (정확한 넓이 계산) 어느 기기에서나 같은 모양
//  ImageUrl : "tex:12" 같은 글자 이름 ↔ 그림. 원본의 data URL 자리 (img src, background-image, HTML 문자열)
using Godot;

namespace MechaScrap;

/// 그림 한 조각. tex 의 uv 칸 (픽셀)
public class Sprite { public Rid tex; public Rect2 uv; public int w, h; internal ImageTexture keep; internal Sprite flat; }

public static class Atlas
{
    public const int SIZE = 1024;
    public class Page { public Image img; public ImageTexture tex; public Rid rid; public bool dirty; internal int x, y, rowH; internal bool full; }
    public static readonly List<Page> glyphs = [], images = [];
    /// 쪽마다 있는 흰 칸의 가운데
    public static readonly Rect2 WHITE = new(1, 1, 1, 1);
    static Page NewPage(List<Page> l)
    {
        var p = new Page { img = Image.CreateEmpty(SIZE, SIZE, false, Image.Format.Rgba8), x = 5 };
        p.img.Fill(new Color(1, 1, 1, 0)); p.img.FillRect(new Rect2I(0, 0, 3, 3), Colors.White);
        p.tex = ImageTexture.CreateFromImage(p.img); p.rid = p.tex.GetRid(); p.rowH = 4; l.Add(p); return p;
    }
    static (Page p, int x, int y) Place(List<Page> l, int w, int h)
    {
        foreach (var p in l) if (!p.full && Fit(p, w, h, out int x, out int y)) return (p, x, y);
        if (l.Count > 0) l[^1].full = true;
        var n = NewPage(l); Fit(n, w, h, out int nx, out int ny); return (n, nx, ny);
    }
    static bool Fit(Page p, int w, int h, out int x, out int y)
    {
        if (p.x + w + 1 > SIZE) { p.x = 0; p.y += p.rowH + 1; p.rowH = 0; }
        x = p.x; y = p.y; if (y + h + 1 > SIZE) return false;
        p.x += w + 1; p.rowH = System.Math.Max(p.rowH, h); return true;
    }
    internal static (Page p, Rect2 uv) Add(List<Page> l, Image im) { int w = im.GetWidth(), h = im.GetHeight(); var (p, x, y) = Place(l, w, h); p.img.BlitRect(im, new Rect2I(0, 0, w, h), new Vector2I(x, y)); p.dirty = true; return (p, new Rect2(x, y, w, h)); }
    public static Page First => glyphs.Count > 0 ? glyphs[0] : NewPage(glyphs);
    /// 새로 들어온 칸을 GPU 로 (프레임마다 한 번, 바뀐 쪽만)
    public static void Upload() { foreach (var p in glyphs) if (p.dirty) { p.dirty = false; p.tex.Update(p.img); } foreach (var p in images) if (p.dirty) { p.dirty = false; p.tex.Update(p.img); } }
    /// 화면 배율이 바뀌면 글자 칸을 비운다 (쓰던 그림은 그린 쪽이 다시 그린다)
    internal static void ResetGlyphs() { FontSet.ClearCells(); glyphs.Clear(); }
}

public static class ImageUrl
{
    sealed class Img { public Image image; public Texture2D tex; public Sprite sp; }
    static readonly Dictionary<string, Img> map = []; static int n;
    /// 그림을 올리고 "tex:번호" 를 받는다. <img src="tex:3"> 나 url(tex:3) 로 쓴다. 이름을 정해 줄 수도 있다
    public static string register(Image im, string name = null) { name ??= $"tex:{++n}"; map[name] = new Img { image = im }; return name; }
    public static string register(Texture2D t, string name = null) { name ??= $"tex:{++n}"; map[name] = new Img { tex = t }; return name; }
    public static void remove(string name) => map.Remove(name);
    /// 원래 크기와 그릴 조각. 모르는 이름이면 null
    public static Sprite get(string url)
    {
        if (string.IsNullOrEmpty(url)) return null;
        if (!map.TryGetValue(url, out var q))
        {
            if (url.StartsWith("res://")) q = new Img { tex = GD.Load<Texture2D>(url) };
            else if (url.StartsWith("data:image/") && Decode(url) is { } im) q = new Img { image = im };
            else { Dom.Warn("그림 " + url[..System.Math.Min(60, url.Length)]); q = new Img(); }
            map[url] = q;
        }
        if (q.sp != null) return q.sp;
        if (q.image != null)
        {
            int w = q.image.GetWidth(), h = q.image.GetHeight();
            if (q.image.IsCompressed()) q.image.Decompress(); if (q.image.GetFormat() != Image.Format.Rgba8) q.image.Convert(Image.Format.Rgba8);
            if (w <= 260 && h <= 260) { var (p, uv) = Atlas.Add(Atlas.images, q.image); q.image = null; return q.sp = new Sprite { tex = p.rid, uv = uv, w = w, h = h, keep = p.tex }; }
            var t = ImageTexture.CreateFromImage(q.image); q.image = null; return q.sp = new Sprite { tex = t.GetRid(), uv = new Rect2(0, 0, w, h), w = w, h = h, keep = t };
        }
        if (q.tex != null) return q.sp = new Sprite { tex = q.tex.GetRid(), uv = new Rect2(Vector2.Zero, q.tex.GetSize()), w = q.tex.GetWidth(), h = q.tex.GetHeight() };
        return null;
    }
    /// 같은 모양의 흰 그림 (filter 로 한 색이 되는 그림): 색은 그릴 때 곱한다
    internal static Sprite Flat(Sprite s)
    {
        if (s.flat != null) return s.flat; Image im = null; foreach (var p in Atlas.images) if (p.rid == s.tex) im = p.img.GetRegion(new Rect2I((Vector2I)s.uv.Position, (Vector2I)s.uv.Size));
        if (im == null) foreach (var q in map.Values) if (q.sp == s) { im = q.tex?.GetImage() ?? s.keep?.GetImage(); break; }
        if (im == null) return s; if (im.IsCompressed()) im.Decompress(); im.Convert(Image.Format.Rgba8); var d = im.GetData(); for (int i = 0; i < d.Length; i += 4) d[i] = d[i + 1] = d[i + 2] = 255;
        int w = im.GetWidth(), h = im.GetHeight(); im = Image.CreateFromData(w, h, false, Image.Format.Rgba8, d); if (w <= 260 && h <= 260) { var (p, uv) = Atlas.Add(Atlas.images, im); return s.flat = new Sprite { tex = p.rid, uv = uv, w = w, h = h, keep = p.tex }; }
        var t = ImageTexture.CreateFromImage(im); return s.flat = new Sprite { tex = t.GetRid(), uv = new Rect2(0, 0, w, h), w = w, h = h, keep = t };
    }
    public static Image Decode(string url)
    {
        int c = url.IndexOf(','); if (c < 0) return null; var head = url[..c]; var im = new Image();
        if (head.Contains("svg")) { var s = head.Contains("base64") ? System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(url[(c + 1)..])) : Uri.UnescapeDataString(url[(c + 1)..]); return MiniSvg.Draw(s); }
        var b = Convert.FromBase64String(url[(c + 1)..]);
        return (head.Contains("png") ? im.LoadPngFromBuffer(b) : head.Contains("webp") ? im.LoadWebpFromBuffer(b) : im.LoadJpgFromBuffer(b)) == Error.Ok ? im : null;
    }
}

/// 원본에 나오는 작은 SVG (rect, circle, 곧은 path, fill / stroke) 를 계단 있게 (crispEdges) 칠한다. 웹용 엔진에는 SVG 모듈이 없다
static class MiniSvg
{
    public static Image Draw(string svg)
    {
        var root = HtmlParser.Parse(svg).Find((q) => q.tag == "svg"); if (root == null) return null; double N(Element e, string k, double d = 0) => double.TryParse(e.getAttribute(k), out double v) ? v : d;
        var vb = (root.getAttribute("viewbox") ?? "").Split([' ', ','], StringSplitOptions.RemoveEmptyEntries); double vx = 0, vy = 0, vw, vh; if (vb.Length == 4) { vx = double.Parse(vb[0]); vy = double.Parse(vb[1]); vw = double.Parse(vb[2]); vh = double.Parse(vb[3]); } else { vw = N(root, "width", 1); vh = N(root, "height", 1); }
        int w = (int)N(root, "width", vw), h = (int)N(root, "height", vh); if (w < 1 || h < 1 || w > 512 || h > 512) return null; var px = new byte[w * h * 4];
        foreach (var e in root.querySelectorAll("*"))
        {
            if (e.tag == "g") continue; string fs = e.getAttribute("fill") ?? e.parent.getAttribute("fill") ?? "#000", ss = e.getAttribute("stroke") ?? "none"; double lw = N(e, "stroke-width", 1) / 2; List<List<Vector2>> ps = null; double cx = 0, cy = 0, r = 0; bool circle = e.tag == "circle";
            if (circle) { cx = N(e, "cx"); cy = N(e, "cy"); r = N(e, "r"); } else if (e.tag == "rect") { float x = (float)N(e, "x"), y = (float)N(e, "y"), b = x + (float)N(e, "width"), d = y + (float)N(e, "height"); ps = [[new(x, y), new(b, y), new(b, d), new(x, d), new(x, y)]]; } else if (e.tag == "path") ps = FontSet.Lines(e.getAttribute("d") ?? ""); else { Dom.Warn("svg <" + e.tag + ">"); continue; }
            void Fill(string col, Func<Vector2, bool> on) { if (col == "none") return; var c = Css.Color(col); for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) if (on(new Vector2((float)(vx + (i + 0.5) * vw / w), (float)(vy + (j + 0.5) * vh / h)))) { int o = (j * w + i) * 4; px[o] = (byte)c.R8; px[o + 1] = (byte)c.G8; px[o + 2] = (byte)c.B8; px[o + 3] = (byte)c.A8; } }
            Fill(fs, (p) =>
            {
                if (circle) return Math.hypot(p.X - cx, p.Y - cy) <= r; int n = 0; foreach (var l in ps) for (int i = 0; i < l.Count; i++) { var a = l[i]; var b = l[(i + 1) % l.Count]; if (a.Y <= p.Y == b.Y <= p.Y) continue; if (a.X + (p.Y - a.Y) / (b.Y - a.Y) * (b.X - a.X) > p.X) n += b.Y > a.Y ? 1 : -1; } return n != 0;
            });
            Fill(ss, (p) =>
            {
                if (circle) return Math.abs(Math.hypot(p.X - cx, p.Y - cy) - r) <= lw; foreach (var l in ps) for (int i = 0; i + 1 < l.Count; i++) { var d = l[i + 1] - l[i]; float len = d.Length(); if (len == 0) continue; d /= len; var q = p - l[i]; float t = q.Dot(d), k = e.tag == "rect" ? (float)lw : 0; if (t >= -k && t <= len + k && Math.abs(q.Cross(d)) <= lw) return true; } return false;
            });
        }
        return Image.CreateFromData(w, h, false, Image.Format.Rgba8, px);
    }
}

/// 글꼴 묶음. 단위는 1em = 1
public class FontSet
{
    sealed class Face { public Rid rid; public Font keep; public Ttf ttf; }
    internal class Glyph { public double adv; public Vector3[] pts; public int[] ends; public readonly Dictionary<int, Cell> cells = []; }
    /// 칠한 글자 한 칸: 기준점(펜 위치, 밑줄)에서의 자리
    internal class Cell { public Rid tex; public Rect2 uv; public int ox, oy, w, h; }
    const int UNIT = 1200;
    static TextServer ts; static readonly List<FontSet> all = [];
    readonly List<Face> faces = []; readonly Dictionary<int, Glyph> map = [];
    public double ascent, descent;          // 1em 기준. 배치에는 글자 크기를 곱한 뒤 반올림해서 쓴다 (Chrome 과 같음)

    static FontSet _ui, _mono;
    public static FontSet Galmuri => _ui ??= new(GD.Load<FontFile>("res://assets/fonts/Galmuri11-Bold.ttf"), "Apple SD Gothic Neo", "Malgun Gothic", "Noto Sans CJK KR", "sans-serif");
    public static FontSet Mono => _mono ??= new(null, "Consolas", "Menlo", "DejaVu Sans Mono", "Droid Sans Mono", "monospace");
    /// font-family 목록에서 고르기: 이 게임은 Galmuri 와 고정폭 둘뿐
    public static FontSet For(string family) => family != null && family.Contains("monospace") && !family.Contains("Galmuri") ? Mono : Galmuri;

    readonly string[] sys; bool sysTried;
    FontSet(FontFile first, params string[] system)
    {
        all.Add(this); sys = system; if (first != null) faces.Add(new Face { keep = first, ttf = new Ttf(first.Data, UNIT) }); else { AddSystem(); if (faces.Count == 0) faces.AddRange(Galmuri.faces); }
        var f = faces[0]; ascent = f.ttf?.ascent ?? ts.FontGetAscent(f.rid, UNIT) / UNIT; descent = f.ttf?.descent ?? ts.FontGetDescent(f.rid, UNIT) / UNIT;
    }
    // 기기 글꼴 (Galmuri 에 없는 글자, 고정폭). 웹에는 없다
    void AddSystem()
    {
        sysTried = true; if (OS.HasFeature("web")) return; ts ??= TextServerManager.GetPrimaryInterface();
        Add(new SystemFont { FontNames = sys, FontWeight = 700, AllowSystemFallback = false }); if (this == _ui && ThemeDB.FallbackFont is { } fb) Add(fb);
        void Add(Font f) { foreach (var r in f.GetRids()) { ts.FontSetHinting(r, TextServer.Hinting.None); ts.FontSetSubpixelPositioning(r, TextServer.SubpixelPositioning.Disabled); faces.Add(new Face { rid = r, keep = f }); } }
    }
    internal Glyph Get(int ch)
    {
        if (map.TryGetValue(ch, out var g)) return g;
        for (int i = 0; ; i++)
        {
            if (i == faces.Count && ch switch { 0x2212 => 0x2013, 0x25B8 => 0x25B6, 0x25C2 => 0x25C0, _ => 0 } is int alt && alt != 0 && this == _ui)
            {
                var a = Get(alt); if (alt == 0x2013) return map[ch] = a; // 빼기표 = 짧은 줄표
                g = new Glyph { adv = 0.5, ends = a.ends, pts = (Vector3[])a.pts.Clone() }; for (int k = 0; k < g.pts.Length; k++) g.pts[k] = new Vector3(g.pts[k].X * 0.5f, (g.pts[k].Y + 500) * 0.5f - 500, g.pts[k].Z); return map[ch] = g; // 작은 세모
            }
            if (i == faces.Count && this == _mono) return map[ch] = Galmuri.Get(ch); // 고정폭 글꼴에 없는 한글
            if (i == faces.Count) { if (!sysTried) { AddSystem(); if (i < faces.Count) { i--; continue; } } break; }
            var f = faces[i]; if (f.ttf is { } tt) { int gi = tt.Index(ch); if (gi == 0) continue; var (p, e) = tt.Outline(gi); return map[ch] = new Glyph { adv = tt.Advance(gi) / UNIT, pts = p, ends = e }; }
            long idx = ts.FontGetGlyphIndex(f.rid, UNIT, ch, 0); if (idx == 0) continue;
            g = new Glyph { adv = ts.FontGetGlyphAdvance(f.rid, UNIT, idx).X / UNIT };
            var d = ts.FontGetGlyphContours(f.rid, UNIT, idx);
            if (d.Count > 0) { g.pts = d["points"].AsVector3Array(); g.ends = d["contours"].AsInt32Array(); }
            return map[ch] = g;
        }
        Dom.Warn($"글꼴에 없는 글자 {char.ConvertFromUtf32(ch)} U+{ch:X}");
        return map[ch] = new Glyph { adv = 0.5 };
    }
    public double Advance(int ch) => Get(ch).adv;
    // 글꼴에 든 자간 (GPOS kern): (앞 글자들, 뒤 글자들, 줄이는 양 1/12em)
    static readonly (string a, string b, int n)[] KERN = [("\"'7^`‘’“”", ",./AJ_j", 1), ("*+-=r~–—…", ",.JTY_j", 1), (",.A\\_", "\"'TVWY\\^`tvwy‘’“”", 1), ("/", ",./A_", 1), ("BCDGJOSU", "j", 1), ("FP", ",.J_j", 1), ("L", "VWY\\tvwy", 1), ("L", "\"'T^`‘’“”", 2), ("T", "*+,-./=AJ_acdegjmnopqrsuvwxyz~–—…", 1), ("VW", ",./A_j", 1), ("Y", "*+,-./=AJ_cdegjoqs~–—…", 1), ("aceghkmnquxz", "TY", 1), ("bops", "TYj", 1), ("f", ",.J_fjt", 1), ("t", "ft", 1), ("vw", ",.TY_j", 1), ("y", ",.TY_", 1)];
    static Dictionary<int, double> kern;
    /// 두 글자 사이를 얼마나 당기나 (1em 기준, 0 이하)
    public double Kern(int a, int b)
    {
        if (this != _ui || a > 0x2030 || b > 0x2030) return 0;
        if (kern == null) { kern = []; foreach (var (x, y, n) in KERN) foreach (char p in x) foreach (char q in y) kern[p << 16 | q] = -n / 12.0; }
        return kern.GetValueOrDefault(a << 16 | b);
    }
    /// 글자 폭 (px)
    public double Measure(string s, double px) { double w = 0; int p = 0; foreach (var r in s.EnumerateRunes()) { w += Get(r.Value).adv + Kern(p, r.Value); p = r.Value; } return w * px; }
    /// 도트 글꼴이 또렷한 크기 (12px 의 배수)
    public static bool Crisp(double px) => System.Math.Abs(px / 12 - System.Math.Round(px / 12)) < 1e-4;

    internal static void ClearCells() { foreach (var f in all) foreach (var g in f.map.Values) g.cells.Clear(); }
    /// phase: 가로로 1/4 픽셀씩 민 모양 (0~3)
    internal static Cell Raster(Glyph g, double px, int phase)
    {
        if (g.pts == null || g.pts.Length == 0) return null;
        int key = (int)System.Math.Round(px * 64) * 4 + phase;
        if (g.cells.TryGetValue(key, out var c)) return c;
        double k = px / UNIT, dx = phase / 4.0, x0 = 1e9, y0 = 1e9, x1 = -1e9, y1 = -1e9;
        foreach (var p in g.pts) { x0 = Math.min(x0, p.X); x1 = Math.max(x1, p.X); y0 = Math.min(y0, p.Y); y1 = Math.max(y1, p.Y); }
        int ox = (int)System.Math.Floor(x0 * k + dx + 1e-3), oy = (int)System.Math.Floor(y0 * k + 1e-3), w = (int)System.Math.Ceiling(x1 * k + dx - 1e-3) - ox, h = (int)System.Math.Ceiling(y1 * k - 1e-3) - oy;
        if (w <= 0 || h <= 0) return g.cells[key] = null;
        var acc = new float[(w + 2) * (h + 1)]; int stride = w + 2;
        Vector2 P(Vector3 p) => new((float)(p.X * k + dx - ox), (float)(p.Y * k - oy));
        int s = 0;
        foreach (int e in g.ends)
        {
            int n = e - s + 1; if (n >= 2) Contour(g.pts, s, n, P, (a, b) => Line(acc, stride, h, a, b)); s = e + 1;
        }
        var im = Filled(acc, w, h);
        var (pg, uv) = Atlas.Add(Atlas.glyphs, im);
        return g.cells[key] = new Cell { tex = pg.rid, uv = uv, ox = ox, oy = oy, w = w, h = h };
    }
    /// SVG path 의 곧은 선들 (M m L l H h V v Z z 만)
    internal static List<List<Vector2>> Lines(string d)
    {
        var r = new List<List<Vector2>>(); float x = 0, y = 0, sx = 0, sy = 0; int i = 0; char op = ' ';
        float N() { while (i < d.Length && d[i] is ' ' or ',' or '\n') i++; int a = i; if (d[i] is '-' or '+') i++; while (i < d.Length && (char.IsDigit(d[i]) || d[i] == '.')) i++; return float.Parse(d[a..i]); }
        void To(float nx, float ny) { x = nx; y = ny; if (r.Count == 0) r.Add([]); r[^1].Add(new Vector2(x, y)); }
        while (i < d.Length)
        {
            if (d[i] is ' ' or ',' or '\n') { i++; continue; } if (char.IsLetter(d[i])) { op = d[i++]; if (op is 'z' or 'Z') { To(sx, sy); r.Add([new Vector2(sx, sy)]); continue; } }
            switch (op) { case 'M': { float a = N(); sx = a; sy = N(); r.Add([]); To(sx, sy); op = 'L'; break; } case 'm': { float a = x + N(); sx = a; sy = y + N(); r.Add([]); To(sx, sy); op = 'l'; break; } case 'L': { float a = N(); To(a, N()); break; } case 'l': { float a = x + N(); To(a, y + N()); break; } case 'H': To(N(), y); break; case 'h': To(x + N(), y); break; case 'V': To(x, N()); break; case 'v': To(x, y + N()); break; default: Dom.Warn("svg path " + op); return r; }
        }
        return r;
    }
    /// path 를 w x h 칸으로 칠한 흰 그림
    internal static Sprite Path(string d, int w, int h)
    {
        var acc = new float[(w + 2) * (h + 1)]; foreach (var l in Lines(d)) for (int i = 0; i < l.Count; i++) Line(acc, w + 2, h, l[i], l[(i + 1) % l.Count]);
        var im = Filled(acc, w, h); var (p, uv) = Atlas.Add(Atlas.images, im); return new Sprite { tex = p.rid, uv = uv, w = w, h = h, keep = p.tex };
    }
    static Image Filled(float[] acc, int w, int h)
    {
        var px8 = new byte[w * h * 4]; int stride = w + 2;
        for (int y = 0; y < h; y++) { float a = 0; for (int x = 0; x < w; x++) { a += acc[y * stride + x]; int o = (y * w + x) * 4; px8[o] = px8[o + 1] = px8[o + 2] = 255; px8[o + 3] = (byte)(System.Math.Min(1, System.Math.Abs(a)) * 255 + 0.5f); } }
        return Image.CreateFromData(w, h, false, Image.Format.Rgba8, px8);
    }
    // 곡선이 섞인 윤곽선 → 선분들. 점 종류(Z): 1 = 선 위, 0 = 2차, 2 = 3차
    static void Contour(Vector3[] a, int s, int n, Func<Vector3, Vector2> P, Action<Vector2, Vector2> line)
    {
        Vector3 At(int i) => a[s + (i % n + n) % n];
        int st = 0; while (st < n && (int)At(st).Z != 1) st++;
        Vector2 cur; if (st == n) { st = 0; cur = (P(At(0)) + P(At(-1))) / 2; st = -1; } else cur = P(At(st));
        var first = cur;
        for (int i = 1; i <= n; i++)
        {
            var q = At(st + i); int t = (int)q.Z;
            if (t == 1) { var p = P(q); line(cur, p); cur = p; }
            else if (t == 0)
            {
                var c = P(q); var nx = At(st + i + 1); Vector2 e;
                if (i == n) e = first; else if ((int)nx.Z == 1) { e = P(nx); i++; } else e = (c + P(nx)) / 2;
                var p0 = cur; for (int j = 1; j <= 8; j++) { float u = j / 8f, v = 1 - u; var p = p0 * (v * v) + c * (2 * u * v) + e * (u * u); line(cur, p); cur = p; }
            }
            else
            {
                var c1 = P(q); var c2 = P(At(st + i + 1)); var e = i + 2 > n ? first : P(At(st + i + 2)); i += 2;
                var p0 = cur; for (int j = 1; j <= 10; j++) { float u = j / 10f, v = 1 - u; var p = p0 * (v * v * v) + c1 * (3 * u * v * v) + c2 * (3 * u * u * v) + e * (u * u * u); line(cur, p); cur = p; }
            }
        }
        if (cur != first) line(cur, first);
    }
    // 부호 있는 넓이 쌓기: 줄마다 덮인 넓이의 변화량을 적어 두고 왼쪽부터 더하면 정확한 덮임 비율이 된다
    static void Line(float[] acc, int stride, int h, Vector2 a, Vector2 b)
    {
        if (a.Y == b.Y) return;
        float dir = 1; if (a.Y > b.Y) { (a, b) = (b, a); dir = -1; }
        float dxdy = (b.X - a.X) / (b.Y - a.Y), x = a.X; if (a.Y < 0) x -= a.Y * dxdy;
        for (int y = System.Math.Max(0, (int)a.Y); y < System.Math.Min(h, (int)System.Math.Ceiling(b.Y)); y++)
        {
            int l = y * stride; float dy = System.Math.Min(y + 1, b.Y) - System.Math.Max(y, a.Y), xn = x + dxdy * dy, d = dy * dir;
            float x0 = System.Math.Max(0, System.Math.Min(x, xn)), x1 = System.Math.Max(0, System.Math.Max(x, xn)), x0f = MathF.Floor(x0); int x0i = (int)x0f; float x1c = MathF.Ceiling(x1); int x1i = (int)x1c;
            if (x0i >= stride - 1) { x = xn; continue; }
            if (x1i <= x0i + 1) { float xm = 0.5f * (x0 + x1) - x0f; acc[l + x0i] += d - d * xm; if (x0i + 1 < stride) acc[l + x0i + 1] += d * xm; }
            else
            {
                float s = 1 / (x1 - x0), x0r = x0 - x0f, a0 = 0.5f * s * (1 - x0r) * (1 - x0r), x1r = x1 - x1c + 1, am = 0.5f * s * x1r * x1r;
                acc[l + x0i] += d * a0;
                if (x1i == x0i + 2) acc[l + x0i + 1] += d * (1 - a0 - am);
                else
                {
                    float a1 = s * (1.5f - x0r); acc[l + x0i + 1] += d * (a1 - a0);
                    for (int xi = x0i + 2; xi < x1i - 1; xi++) acc[l + xi] += d * s;
                    float a2 = a1 + (x1i - x0i - 3) * s; acc[l + x1i - 1] += d * (1 - a2 - am);
                }
                if (x1i < stride) acc[l + x1i] += d * am;
            }
            x = xn;
        }
    }
}
