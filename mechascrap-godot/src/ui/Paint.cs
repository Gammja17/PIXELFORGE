// 그리기: 요소마다 캔버스 아이템(Rid) 하나에 그릴 것을 남겨 두고, 바뀐 요소만 다시 그린다
//  쌓는 순서(z-index, positioned)는 Document.Order 가 CSS 규칙대로 정해서 draw index 로 넣는다
//  무리(group): transform / opacity / clip-path / 스크롤이 있는 요소는 자식 아이템들을 그 아래에 단다 → 움직여도 다시 그리지 않는다
//  사각형과 글자는 모두 Atlas 한 장에서 나오므로 Godot 이 한 번에 묶어 그린다. 상자는 디바이스 픽셀에 맞춘다
using Godot;
using RS = Godot.RenderingServer;

namespace MechaScrap;

/// 한 아이템에 그리는 붓. 좌표는 요소 왼쪽 위에서부터 (배치 단위), 여기서 ks 를 곱하고 픽셀에 맞춘다
internal static class Pen
{
    static Rid ci, sheet; static double fx, fy, ks; static bool aa; public static int prims;
    public static void Begin(Rid item, double x, double y, double scale, bool smooth) { ci = item; fx = x; fy = y; ks = scale; aa = smooth; sheet = Atlas.First.rid; prims = 0; }
    static float R(double v) => (float)System.Math.Floor(v + 0.5);
    /// 둥근 부모의 넘침 자르기: 이 볼록 다각형 안쪽만 칠한다 (단색만)
    public static Vector2[] round;
    public static float X(double v) => R(fx + v * ks); public static float Y(double v) => R(fy + v * ks);
    static float XF(double v) => (float)(fx + v * ks); static float YF(double v) => (float)(fy + v * ks);
    public static void Dev(float x0, float y0, float x1, float y1, Color c)
    {
        if (x1 <= x0 || y1 <= y0 || c.A <= 0) return; prims++;
        if (round != null) { Vector2 ex = new(1, 0), ey = new(0, 1); Poly(Cut(Cut(Cut(Cut(round, ex, x0), -ex, -x1), ey, y0), -ey, -y1), c, true); return; }
        if (!aa) { RS.CanvasItemAddTextureRectRegion(ci, new Rect2(x0, y0, x1 - x0, y1 - y0), sheet, Atlas.WHITE, c, false, false); return; }
        Poly([new(x0, y0), new(x1, y0), new(x1, y1), new(x0, y1)], c, true);
    }
    public static void Rect(double x0, double y0, double x1, double y1, Color c) => Dev(X(x0), Y(y0), X(x1), Y(y1), c);
    /// 볼록 다각형. smooth: 가장자리 반 픽셀씩 부드럽게
    public static void Poly(Vector2[] p, Color c, bool smooth)
    {
        int n = p.Length; if (n < 3 || c.A <= 0) return; prims++;
        if (!smooth) { var ix = new int[(n - 2) * 3]; for (int i = 0; i < n - 2; i++) { ix[i * 3 + 1] = i + 1; ix[i * 3 + 2] = i + 2; } RS.CanvasItemAddTriangleArray(ci, ix, p, [c]); return; }
        var (a, b) = Feather(p, 0.5f); var v = new Vector2[n * 2]; var k = new Color[n * 2]; var o = c; o.A = 0; var id = new List<int>(n * 9);
        for (int i = 0; i < n; i++) { v[i] = a[i]; v[n + i] = b[i]; k[i] = c; k[n + i] = o; int j = (i + 1) % n; id.AddRange([i, n + i, n + j, i, n + j, j]); if (i > 1) id.AddRange([0, i - 1, i]); }
        RS.CanvasItemAddTriangleArray(ci, id.ToArray(), v, k);
    }
    static (Vector2[], Vector2[]) Feather(Vector2[] p, float d)
    {
        int n = p.Length; var a = new Vector2[n]; var b = new Vector2[n]; float area = 0; for (int i = 0; i < n; i++) { var u = p[i]; var w = p[(i + 1) % n]; area += u.X * w.Y - w.X * u.Y; } float s = area > 0 ? 1 : -1;
        for (int i = 0; i < n; i++) { var e0 = (p[i] - p[(i + n - 1) % n]).Normalized(); var e1 = (p[(i + 1) % n] - p[i]).Normalized(); var m = new Vector2(e0.Y + e1.Y, -e0.X - e1.X) * s; float l = m.LengthSquared(); m = l < 1e-4f ? Vector2.Zero : m * (2 / l); if (m.Length() > 3) m = m.Normalized() * 3; a[i] = p[i] - m * d; b[i] = p[i] + m * d; }
        return (a, b);
    }
    public static void Mesh(int[] ix, Vector2[] v, Color[] c) { prims++; RS.CanvasItemAddTriangleArray(ci, ix, v, c); }
    public static void Tex(float x0, float y0, float x1, float y1, Rid t, Rect2 uv, Color c) { if (x1 <= x0 || y1 <= y0) return; prims++; RS.CanvasItemAddTextureRectRegion(ci, new Rect2(x0, y0, x1 - x0, y1 - y0), t, uv, c, false, true); }

    // ---- 타원 ----
    const int SEG = 72;
    public static Vector2[] Ellipse(double x0, double y0, double x1, double y1, int n = SEG) { float cx = (X(x0) + X(x1)) / 2, cy = (Y(y0) + Y(y1)) / 2, rx = (X(x1) - X(x0)) / 2, ry = (Y(y1) - Y(y0)) / 2; var p = new Vector2[n]; for (int i = 0; i < n; i++) { double a = i * 2 * Math.PI / n; p[i] = new Vector2(cx + rx * (float)Math.cos(a), cy + ry * (float)Math.sin(a)); } return p; }
    /// 타원 안쪽 그늘: (0, dy) 만큼 민 타원과의 사이
    public static void Crescent(Vector2[] e, float dy, Color c)
    {
        int n = e.Length, h = n / 2, s = dy > 0 ? h : 0; prims++; var v = new Vector2[(h + 1) * 2]; var ix = new List<int>(h * 6); float cy = (e[n / 4].Y + e[n * 3 / 4].Y) / 2;
        for (int i = 0; i <= h; i++) { var p = e[(s + i) % n]; float q = p.Y + dy, lim = 2 * cy - p.Y; if (dy > 0 ? q > lim : q < lim) q = lim; v[i * 2] = p; v[i * 2 + 1] = new Vector2(p.X, q); if (i < h) ix.AddRange([i * 2, i * 2 + 1, i * 2 + 3, i * 2, i * 2 + 3, i * 2 + 2]); }
        RS.CanvasItemAddTriangleArray(ci, ix.ToArray(), v, [c]);
    }
    public static void Ring(Vector2[] outer, float w, Color c)
    {
        int n = outer.Length; prims++; var ctr = (outer[0] + outer[n / 2]) / 2; var (a, b) = Feather(outer, 0.5f); var inn = new Vector2[n]; for (int i = 0; i < n; i++) inn[i] = outer[i] - (outer[i] - ctr).Normalized() * w; var (d, e) = Feather(inn, 0.5f);
        var v = new Vector2[n * 4]; var k = new Color[n * 4]; var o = c; o.A = 0; var ix = new List<int>(n * 18);
        for (int i = 0; i < n; i++) { v[i] = b[i]; k[i] = o; v[n + i] = a[i]; k[n + i] = c; v[n * 2 + i] = e[i]; k[n * 2 + i] = c; v[n * 3 + i] = d[i]; k[n * 3 + i] = o; int j = (i + 1) % n; for (int q = 0; q < 3; q++) ix.AddRange([n * q + i, n * q + j, n * q + n + j, n * q + i, n * q + n + j, n * q + n + i]); }
        RS.CanvasItemAddTriangleArray(ci, ix.ToArray(), v, k);
    }
    /// 볼록 다각형을 반평면 (n·p >= d) 으로 자르기
    public static Vector2[] Cut(Vector2[] p, Vector2 n, float d)
    {
        var r = new List<Vector2>(); for (int i = 0; i < p.Length; i++) { var a = p[i]; var b = p[(i + 1) % p.Length]; float x = n.Dot(a) - d, y = n.Dot(b) - d; if (x >= 0) r.Add(a); if (x > 0 && y < 0 || x < 0 && y > 0) r.Add(a + (b - a) * (x / (x - y))); }
        return [.. r];
    }

    // ---- 글자 ----
    public static double Scale => ks;
    /// 글자 한 줄. x: 시작, y: 기준선 (배치 단위). limit: 이 폭을 넘으면 … 로 줄인다
    public static void Text(string s, double x, double y, Cs c, double limit = double.PositiveInfinity)
    {
        var f = c.font; double px = c.px * ks; if (px < 1) return; bool crisp = FontSet.Crisp(px) && !aa; double sx = fx + x * ks; if (crisp) sx = R(sx); int by = (int)Y(y);
        var g = new List<(FontSet.Cell c, float x)>(); double pen = sx; int prev = 0; double lim = sx + limit * ks, dots = f.Advance('…') * px;
        bool cut = !double.IsInfinity(limit) && f.Measure(s, px) > limit * ks + 0.05;
        foreach (var r in s.EnumerateRunes())
        {
            var q = f.Get(r.Value); pen += f.Kern(prev, r.Value) * px; prev = r.Value; if (cut && pen + q.adv * px + dots > lim + 0.05) { Put(f.Get('…')); break; }
            Put(q); pen += q.adv * px;
        }
        void Put(FontSet.Glyph q) { double p = pen; int ph = 0; if (crisp) p = R(p); else { p += 0.125; double fl = System.Math.Floor(p); ph = System.Math.Min(3, (int)((p - fl) * 4)); p = fl; } var cell = FontSet.Raster(q, px, ph); if (cell != null) g.Add((cell, (float)p)); }
        if (g.Count == 0) return; double z = c.zoom * ks;
        for (int i = c.textShadow.Length - 1; i >= 0; i--) { ref var h = ref c.textShadow[i]; if (h.c.A > 0) Run(g, R(h.x * z), by + R(h.y * z), h.c); }
        Run(g, 0, by, c.color);
    }
    static void Run(List<(FontSet.Cell c, float x)> g, float dx, float y, Color c) { foreach (var (q, x) in g) { prims++; RS.CanvasItemAddTextureRectRegion(ci, new Rect2(x + dx + q.ox, y + q.oy, q.w, q.h), q.tex, q.uv, c, false, false); } }
}

public partial class Element
{
    // ci: 자기 그림, gi: 무리 (transform, opacity, clip-path), cg: 넘침 자르기, sg: 스크롤로 밀리는 자식들
    Rid ci, gi, cg, sg; internal Element grp; int gidx = -1; Rid ciPar, giPar, cgPar; int ciIx = -1, giIx = -1, cgIx = -1;
    internal bool fx, clipOn; bool comp, baked, rot; double fracX, fracY, gfx, gfy, ks = 1, dw = -1, dh = -1; float ipx = float.NaN, ipy = float.NaN; int dhash; Transform2D gx; bool needDraw = true; internal bool inPaint;
    Ctx2D ctx; internal int prims;

    static readonly Rid NORID = default;
    Rid New(bool nearest = true) { var r = RS.CanvasItemCreate(); RS.CanvasItemSetDefaultTextureFilter(r, nearest ? RS.CanvasItemTextureFilter.Nearest : RS.CanvasItemTextureFilter.Linear); return r; }
    static void Free(ref Rid r) { if (r.IsValid) { RS.FreeRid(r); r = default; } }
    internal void DropPaint()
    {
        Free(ref ci); Free(ref sg); Free(ref cg); Free(ref gi); ciPar = giPar = cgPar = default; ciIx = giIx = cgIx = -1; dw = dh = -1; ipx = ipy = float.NaN; gidx = -1; grp = null; needDraw = true; inPaint = false; fx = clipOn = false; if (ctx != null) ctx.item = default;
        Dom.document.drawDirty.Remove(this); Dom.document.paintTree = true;
    }
    Element Painter { get { var q = this; while (q != null && (q.nodeType == 3 || q.cs != null && q.cs.display is Disp.Inline or Disp.Contents)) q = q.lp ?? q.parent; return q; } }
    internal void PaintDirty() { var q = Painter; if (q == null) return; q.needDraw = true; Dom.document?.drawDirty.Add(q); }
    void PaintSize() => Dom.document.moved = true;
    void Moved() => Dom.document.moved = true;
    void ScrollDirty() { Dom.document.moved = true; Dom.root?.Scrolled(this); }
    void XfDirty() { Dom.document.moved = true; }

    internal bool WantFx => cs.hasXf || cs.opacity != 1 || cs.clipPath != null;
    internal bool WantClip => cs.overflowSet && parent != null && this != Dom.document.body && cs.radius.pct == 0 && cs.radius.px == 0 && kids.Count > 0 && (!cs.scrollY || MaxScroll > 0.5);
    /// 자식들이 달릴 아이템
    Rid KidItem => sg.IsValid ? sg : gi.IsValid ? gi : ciRoot; internal Rid ciRoot;
    /// 자리와 순서를 아이템에 넣는다. ix: 쌓는 순서
    internal void Attach(int ix)
    {
        gidx = ix; inPaint = true; fx = WantFx; clipOn = WantClip; grp = lp; while (grp != null && !(grp.fx || grp.clipOn || grp.ciRoot.IsValid)) grp = grp.lp;
        if (grp == null) return;
        var par = grp.KidItem; if (fx) { if (!gi.IsValid) { gi = New(); gx = new Transform2D(0, new Vector2(float.NaN, 0)); } Par(gi, ref giPar, ref giIx, par, ix * 2); par = gi; } else if (gi.IsValid) { Free(ref gi); giPar = default; giIx = -1; if (ci.IsValid) ciPar = default; if (cg.IsValid) cgPar = default; ipx = float.NaN; }
        if (ci.IsValid) Par(ci, ref ciPar, ref ciIx, par, fx ? 0 : ix * 2);
        if (clipOn) { if (!cg.IsValid) { cg = New(); sg = New(); RS.CanvasItemSetParent(sg, cg); RS.CanvasItemSetClip(cg, true); ipx = float.NaN; } Par(cg, ref cgPar, ref cgIx, par, fx ? 1 : ix * 2 + 1); } else if (cg.IsValid) { Free(ref sg); Free(ref cg); cgPar = default; cgIx = -1; }
    }
    static void Par(Rid r, ref Rid was, ref int wasIx, Rid par, int ix) { if (was != par) { RS.CanvasItemSetParent(r, par); was = par; wasIx = -1; } if (wasIx != ix) { RS.CanvasItemSetDrawIndex(r, ix); wasIx = ix; } }

    static bool Rotated(Transform2D m) => System.Math.Abs(m.X.Y) > 1e-5f || System.Math.Abs(m.Y.X) > 1e-5f;
    /// 배치가 끝난 뒤: 아이템 위치 맞추기. 소수 자리나 크기가 바뀌었으면 다시 그린다
    internal void Place()
    {
        if (grp == null) return; double x = lx, y = ly; for (var q = lp; q != grp; q = q.lp) { x += q.lx; y += q.ly - q.scrollY; }
        double pk = grp.ks; x = grp.gfx + x * pk; y = grp.gfy + y * pk; bool r0 = grp.rot; double k0 = ks; ks = pk; rot = r0; bool redraw = false;
        if (fx)
        {
            var m = OwnXf(); double s = m.X.X; bool turn = Rotated(m), pure = !turn && System.Math.Abs(m.X.X - 1) < 1e-4 && System.Math.Abs(m.Y.Y - 1) < 1e-4; baked = !turn && !pure && System.Math.Abs(m.X.X - m.Y.Y) < 1e-4 && (anims == null || anims.TrueForAll((a) => a.done));
            Transform2D t; if (pure || baked) { x += m.Origin.X * pk; y += m.Origin.Y * pk; if (baked) ks = pk * s; double ix = System.Math.Floor(x + 1e-3), iy = System.Math.Floor(y + 1e-3); gfx = Math.max(0, x - ix); gfy = Math.max(0, y - iy); t = new Transform2D(0, new Vector2((float)ix, (float)iy)); }
            else { gfx = gfy = 0; t = new Transform2D(m.X, m.Y, new Vector2((float)(System.Math.Floor(x + 0.5) + m.Origin.X * pk), (float)(System.Math.Floor(y + 0.5) + m.Origin.Y * pk))); rot |= turn; }
            if (t != gx) { gx = t; RS.CanvasItemSetTransform(gi, t); }
            x = gfx; y = gfy; float a = (float)cs.opacity; RS.CanvasItemSetVisible(gi, a > 0.001f); Fade(a);
            if (cs.clipPath is { } cp) { float l = (float)System.Math.Floor(x + cp[3].Of(lw) * ks + 0.5), t0 = (float)System.Math.Floor(y + cp[0].Of(lh) * ks + 0.5), r = (float)System.Math.Floor(x + (lw - cp[1].Of(lw)) * ks + 0.5), b = (float)System.Math.Floor(y + (lh - cp[2].Of(lh)) * ks + 0.5); RS.CanvasItemSetClip(gi, true); RS.CanvasItemSetCustomRect(gi, true, new Rect2(l, t0, MathF.Max(0, r - l), MathF.Max(0, b - t0))); if (r <= l || b <= t0) RS.CanvasItemSetVisible(gi, false); clipSet = true; }
            else if (clipSet) { clipSet = false; RS.CanvasItemSetClip(gi, false); RS.CanvasItemSetCustomRect(gi, false); }
        }
        float px = (float)System.Math.Floor(x + 1e-3), py = (float)System.Math.Floor(y + 1e-3); double fX = Math.max(0, x - px), fY = Math.max(0, y - py);
        if (System.Math.Abs(fX - fracX) > 0.004 || System.Math.Abs(fY - fracY) > 0.004 || k0 != ks) redraw = true;
        fracX = fX; fracY = fY; if (px != ipx || py != ipy) { ipx = px; ipy = py; if (ci.IsValid) RS.CanvasItemSetTransform(ci, new Transform2D(0, new Vector2(px, py))); if (cg.IsValid) RS.CanvasItemSetTransform(cg, new Transform2D(0, new Vector2(px, py))); }
        if (!fx) { gfx = fX; gfy = fY; }
        if (clipOn)
        {
            if (fx) { gfx = fX; gfy = fY; }
            float R(double v) => (float)System.Math.Floor(v + 0.5); float l = R(fX + bl * ks), t = R(fY + bt * ks), r = R(fX + (lw - br) * ks), b = R(fY + (lh - bb) * ks); RS.CanvasItemSetCustomRect(cg, true, new Rect2(l, t, r - l, b - t));
            RS.CanvasItemSetTransform(sg, new Transform2D(0, new Vector2(0, -R(scrollY * ks)))); if (cs.scrollY) { int hs = HashCode.Combine(scrollY, scrollH, lh); if (hs != barHash) { barHash = hs; redraw = true; } }
        }
        if (lw != dw || lh != dh) redraw = true; if (RoundClip() != null) { int h = HashCode.Combine(lx, ly); if (h != rhash) { rhash = h; redraw = true; } }
        if (lines != null || boxes.Length > 0) { int h = LineHash(); if (h != dhash) { dhash = h; redraw = true; } }
        if (redraw) { needDraw = true; Dom.document.drawDirty.Add(this); }
    }
    bool clipSet; int barHash, rhash; float faded = 1;
    void Fade(float a)
    {
        bool c = a < 1 && Many(this) > 1; if (c != comp) { comp = c; RS.CanvasItemSetCanvasGroupMode(gi, c ? RS.CanvasGroupMode.Transparent : RS.CanvasGroupMode.Disabled, 4, true, 4, false); faded = -1; }
        if (a == faded) return; faded = a; RS.CanvasItemSetModulate(gi, comp ? Colors.White : new Color(1, 1, 1, a)); RS.CanvasItemSetSelfModulate(gi, comp ? new Color(1, 1, 1, a) : Colors.White);
    }
    // 겹쳐 그리는 것이 둘 이상인가 (반투명을 한 장으로 합쳐야 하는지)
    static int Many(Element e)
    {
        int n = 0; if (e.nodeType == 3) return string.IsNullOrWhiteSpace(e.data) ? 0 : 2; var c = e.cs; if (c == null || c.display == Disp.None) return 0;
        if (c.bg.A > 0) n++; if (c.bgImg != null) n++; if (e.Replaced) n++; foreach (var s in c.boxShadow) if (!s.inset || s.spread == 0) n++; if (c.bt + c.bl + c.br + c.bb > 0) n++;
        foreach (var q in e.boxes) { n += Many(q); if (n > 1) break; } return n;
    }
    int LineHash()
    {
        var h = new HashCode(); if (lines != null) foreach (var l in lines) foreach (var f in l.f) { if (f.s != null) { h.Add(f.s); h.Add(f.x); h.Add(l.baseY); } }
        foreach (var q in boxes) if (q.nodeType == 3 && q.lines != null && q.lp == this && (cs.isFlex || cs.isGrid)) { h.Add(q.lx); h.Add(q.ly); h.Add(q.LineHash()); }
        return h.ToHashCode();
    }

    // ---- 그리기 ----
    bool Vis => !cs.hiddenVis;
    internal void Draw()
    {
        needDraw = false; if (grp == null || !inPaint) return; dw = lw; dh = lh;
        bool any = Vis && this != Dom.document.body && (cs.bg.A > 0 || cs.bgImg != null || cs.boxShadow.Length > 0 || cs.bt + cs.br + cs.bb + cs.bl > 0 || cs.outline > 0 || Replaced || lines != null || clipOn && cs.scrollY || cs.display == Disp.ListItem || HasText());
        if (!any && !ci.IsValid) return;
        if (!ci.IsValid) { ci = New(); Par(ci, ref ciPar, ref ciIx, gi.IsValid ? gi : grp.KidItem, fx ? 0 : gidx * 2); RS.CanvasItemSetTransform(ci, new Transform2D(0, new Vector2(ipx, ipy))); } else RS.CanvasItemClear(ci);
        if (tag == "canvas") { if (ctx != null) ctx.item = ci; return; }
        if (!any) return; Pen.Begin(ci, fracX, fracY, ks, rot); if (rot) RS.CanvasItemSetDefaultTextureFilter(ci, tag == "img" ? RS.CanvasItemTextureFilter.Nearest : RS.CanvasItemTextureFilter.Linear);
        if (RoundClip() is { } rc) { double x = 0, y = 0; for (var q = this; q != rc; q = q.lp) { x += q.lx; y += q.ly; } Pen.round = Pen.Ellipse(rc.bl - x, rc.bt - y, rc.lw - rc.br - x, rc.lh - rc.bb - y); }
        if (Radius) Round(); else BoxDraw(); Pen.round = null;
        if (tag == "img") Img(); else if (tag == "svg") Svg(); else if (tag == "textarea") Area();
        if (cs.display == Disp.ListItem && lines is { Count: > 0 }) { double a = cs.Asc, r = (int)(a * 2 / 3 + 1) / 2, o = (int)(a * 2) / 3, y = lines[0].baseY - cs.Asc + 3 * ((int)a - o) / 2 + (o - r) / 2, x = bl + pl - 7 * cs.zoom - r; Pen.Poly(Pen.Ellipse(x, y, x + r, y + r, 20), cs.color, true); }
        Lines(this, 0, 0); if (cs.isFlex || cs.isGrid) foreach (var q in boxes) if (q.nodeType == 3 && q.lines != null) Lines(q, q.lx, q.ly);
        if (clipOn && cs.scrollY) Bar();
        prims = Pen.prims;
    }
    Element RoundClip() { for (var q = lp; q != null; q = q.lp) if (q.Radius && q.cs.overflowSet) return q; return null; }
    bool HasText() { if (cs.isFlex || cs.isGrid) foreach (var q in boxes) if (q.nodeType == 3) return true; return false; }
    void Lines(Element q, double x, double y)
    {
        if (q.lines == null) return; double iw = lw - pl - pr - bl - br; bool cut = cs.ellipsis && cs.overflowSet;
        foreach (var l in q.lines) foreach (var f in l.f)
        {
            if (f.s == null) continue; var c = f.e.cs; if (c.hiddenVis) continue;
            for (var z = f.e.parent; z != null && z != this && z.nodeType == 1 && z.cs.display == Disp.Inline; z = z.parent) if (z.cs.underline) { double t = Math.max(1, Math.round(c.px * Pen.Scale / 12)) / Pen.Scale, u = l.baseY + (float.IsNaN(z.cs.ulOffset) ? 1.0 * c.zoom : z.cs.ulOffset * c.zoom); Pen.Rect(x + f.x, y + u, x + f.x + f.w, y + u + t, z.cs.color); break; }
            if (cs.underline) { double t = Math.max(1, Math.round(c.px * Pen.Scale / 12)) / Pen.Scale, u = l.baseY + 1.0 * c.zoom; Pen.Rect(x + f.x, y + u, x + f.x + f.w, y + u + t, cs.color); }
            Pen.Text(f.s, x + f.x, y + l.baseY, c, cut ? bl + pl + iw - f.x : double.PositiveInfinity);
        }
    }
    // 네모 상자: 바깥 그림자 → 바탕 → 안쪽 그늘 → 테두리 → 외곽선
    void BoxDraw()
    {
        var c = cs; float x0 = Pen.X(0), y0 = Pen.Y(0), x1 = Pen.X(lw), y1 = Pen.Y(lh), k = (float)Pen.Scale; static float R(float v) => (float)System.Math.Floor(v + 0.5f);
        for (int i = c.boxShadow.Length - 1; i >= 0; i--)
        {
            ref var s = ref c.boxShadow[i]; if (s.inset) continue; float a = x0 + R((s.x - s.spread) * k), b = y0 + R((s.y - s.spread) * k), d = x1 + R((s.x + s.spread) * k), e = y1 + R((s.y + s.spread) * k);
            // 상자 바깥 부분만
            Pen.Dev(a, b, d, MathF.Min(e, y0), s.c); Pen.Dev(a, MathF.Max(b, y1), d, e, s.c); float t = MathF.Max(b, y0), u = MathF.Min(e, y1); Pen.Dev(a, t, MathF.Min(d, x0), u, s.c); Pen.Dev(MathF.Max(a, x1), t, d, u, s.c);
        }
        Pen.Dev(x0, y0, x1, y1, c.bg);
        float bT = R(c.bt * k), bR = R(c.br * k), bB = R(c.bb * k), bL = R(c.bl * k), px0 = x0 + bL, py0 = y0 + bT, px1 = x1 - bR, py1 = y1 - bB;
        if (c.bgImg != null) for (int i = c.bgImg.Length - 1; i >= 0; i--) Background(c.bgImg[i], px0, py0, px1, py1);
        for (int i = c.boxShadow.Length - 1; i >= 0; i--)
        {
            ref var s = ref c.boxShadow[i]; if (!s.inset) continue; float a = MathF.Max(px0, px0 + R((s.x + s.spread) * k)), b = MathF.Max(py0, py0 + R((s.y + s.spread) * k)), d = MathF.Min(px1, px1 + R((s.x - s.spread) * k)), e = MathF.Min(py1, py1 + R((s.y - s.spread) * k));
            if (b >= e || a >= d) { Pen.Dev(px0, py0, px1, py1, s.c); continue; }
            Pen.Dev(px0, py0, px1, b, s.c); Pen.Dev(px0, e, px1, py1, s.c); Pen.Dev(px0, b, a, e, s.c); Pen.Dev(d, b, px1, e, s.c);
        }
        if (bT + bR + bB + bL > 0)
        {
            bool same = (bT == 0 || bB == 0 || c.bct == c.bcb) && (bL == 0 || bR == 0 || c.bcl == c.bcr) && (bT + bB == 0 || bL + bR == 0 || (bT > 0 ? c.bct : c.bcb) == (bL > 0 ? c.bcl : c.bcr));
            if (same) { Pen.Dev(x0, y0, x1, py0, c.bct); Pen.Dev(x0, py1, x1, y1, c.bcb); Pen.Dev(x0, py0, px0, py1, c.bcl); Pen.Dev(px1, py0, x1, py1, c.bcr); }
            else
            {
                Vector2 A(float x, float y) => new(x, y); void Side(Color q, params Vector2[] p) { if (q.A > 0) Pen.Poly(p, q, false); }
                if (bT > 0) Side(c.bct, A(x0, y0), A(x1, y0), A(px1, py0), A(px0, py0)); if (bR > 0) Side(c.bcr, A(x1, y0), A(x1, y1), A(px1, py1), A(px1, py0)); if (bB > 0) Side(c.bcb, A(x1, y1), A(x0, y1), A(px0, py1), A(px1, py1)); if (bL > 0) Side(c.bcl, A(x0, y1), A(x0, y0), A(px0, py0), A(px0, py1));
            }
        }
        if (c.outline > 0) { float w = MathF.Max(1, R(c.outline * k)), o = R(c.outOff * k), a = x0 - o, b = y0 - o, d = x1 + o, e = y1 + o; Pen.Dev(a - w, b - w, d + w, b, c.outColor); Pen.Dev(a - w, e, d + w, e + w, c.outColor); Pen.Dev(a - w, b, a, e, c.outColor); Pen.Dev(d, b, d + w, e, c.outColor); }
    }
    // border-radius: 50% (원). 다른 둥근 모서리는 쓰이지 않는다
    void Round()
    {
        var c = cs; if (c.radius.pct != 50) { Dom.Warn("border-radius 는 0 과 50% 만"); BoxDraw(); return; }
        float w = (float)Math.round(c.bt * Pen.Scale); var o = Pen.Ellipse(0, 0, lw, lh);
        if (c.outline > 0) Pen.Ring(Pen.Ellipse(-c.outOff - c.outline, -c.outOff - c.outline, lw + c.outOff + c.outline, lh + c.outOff + c.outline), (float)(c.outline * Pen.Scale), c.outColor);
        foreach (var s in c.boxShadow) if (!s.inset) Pen.Poly(Pen.Ellipse(s.x - s.spread, s.y - s.spread, lw + s.x + s.spread, lh + s.y + s.spread), s.c, true);
        Pen.Poly(o, c.bg, true); if (c.bgImg != null) Dom.Warn("둥근 상자의 그림 바탕");
        var i = Pen.Ellipse(bl, bt, lw - br, lh - bb); for (int k = c.boxShadow.Length - 1; k >= 0; k--) { var s = c.boxShadow[k]; if (s.inset && s.y != 0) Pen.Crescent(i, (float)Math.round(s.y * Pen.Scale), s.c); }
        if (w > 0) Pen.Ring(o, w, c.bct);
    }
    void Background(BgLayer b, float x0, float y0, float x1, float y1)
    {
        float W = x1 - x0, H = y1 - y0; if (W <= 0 || H <= 0) return;
        if (b.url != null)
        {
            var s = ImageUrl.get(b.url); if (s == null) return; double k = Pen.Scale, tw = b.sizeX.isAuto ? s.w * cs.zoom * k : b.sizeX.Of(W / k) * k, th = b.sizeY.isAuto ? s.h * cs.zoom * k : b.sizeY.Of(H / k) * k, ox = b.posX.pct * (W - tw) / 100 + b.posX.px * k, oy = b.posY.pct * (H - th) / 100 + b.posY.px * k;
            if (tw < 1 || th < 1) return; if (!b.norepeat) { ox -= System.Math.Ceiling(ox / tw) * tw; oy -= System.Math.Ceiling(oy / th) * th; }
            static float R(double v) => (float)System.Math.Floor(v + 0.5);
            for (int j = 0; ; j++)
            {
                float a = R(y0 + oy + j * th), d = R(y0 + oy + (j + 1) * th); if (a >= y1 || b.norepeat && j > 0) break;
                for (int i = 0; ; i++) { float l = R(x0 + ox + i * tw), r = R(x0 + ox + (i + 1) * tw); if (l >= x1 || b.norepeat && i > 0) break; Clipped(l, a, r, d, x0, y0, x1, y1, s, Colors.White); }
            }
            return;
        }
        if (b.radial) { Radial(b, x0, y0, W, H); return; }
        double an = b.angle * Math.PI / 180, dx = Math.sin(an), dy = -Math.cos(an), len = System.Math.Abs(W * dx) + System.Math.Abs(H * dy); var st = Stops(b, len); if (b.repeat) { var one = st; double per = one[^1].p - one[0].p; if (per <= 0) return; st = []; for (double o = 0; o < len; o += per) foreach (var q in one) st.Add((q.c, q.p + o)); }
        var n = new Vector2((float)dx, (float)dy); var ctr = new Vector2(x0 + W / 2, y0 + H / 2); float b0 = n.Dot(ctr) - (float)len / 2; bool ax = System.Math.Abs(dx) < 1e-6 || System.Math.Abs(dy) < 1e-6; Vector2[] box = [new(x0, y0), new(x1, y0), new(x1, y1), new(x0, y1)];
        void Band(double p, double q, Color c0, Color c1)
        {
            if (q <= p || c0.A <= 0 && c1.A <= 0) return; if (c0.A == 0) c0 = new Color(c1, 0); if (c1.A == 0) c1 = new Color(c0, 0);
            if (ax && c0 == c1) { float u = (float)System.Math.Floor(b0 + p + 0.5), v = (float)System.Math.Floor(b0 + q + 0.5); if (System.Math.Abs(dy) < 1e-6) { if (dx < 0) (u, v) = (-v, -u); Pen.Dev(MathF.Max(u, x0), y0, MathF.Min(v, x1), y1, c0); } else { if (dy < 0) (u, v) = (-v, -u); Pen.Dev(x0, MathF.Max(u, y0), x1, MathF.Min(v, y1), c0); } return; }
            var g = Pen.Cut(Pen.Cut(box, n, b0 + (float)p), -n, -(b0 + (float)q)); if (g.Length < 3) return; var k = new Color[g.Length]; for (int i = 0; i < k.Length; i++) k[i] = c0.Lerp(c1, System.Math.Clamp((float)((n.Dot(g[i]) - b0 - p) / (q - p)), 0, 1)); var ix = new int[(g.Length - 2) * 3]; for (int i = 0; i < g.Length - 2; i++) { ix[i * 3 + 1] = i + 1; ix[i * 3 + 2] = i + 2; } Pen.Mesh(ix, g, k);
        }
        Band(-1, st[0].p, st[0].c, st[0].c); for (int i = 0; i + 1 < st.Count; i++) Band(st[i].p, st[i + 1].p, st[i].c, st[i + 1].c); Band(st[^1].p, len + 1, st[^1].c, st[^1].c);
    }
    static void Clipped(float l, float t, float r, float b, float x0, float y0, float x1, float y1, Sprite s, Color c)
    {
        float a = MathF.Max(l, x0), d = MathF.Max(t, y0), e = MathF.Min(r, x1), f = MathF.Min(b, y1); if (e <= a || f <= d) return; float kx = s.uv.Size.X / (r - l), ky = s.uv.Size.Y / (b - t);
        Pen.Tex(a, d, e, f, s.tex, new Rect2(s.uv.Position.X + (a - l) * kx, s.uv.Position.Y + (d - t) * ky, (e - a) * kx, (f - d) * ky), c);
    }
    static List<(Color c, double p)> Stops(BgLayer b, double len)
    {
        var r = new List<(Color c, double p)>(); int n = b.stops.Length; double last = 0; for (int i = 0; i < n; i++) { ref var s = ref b.stops[i]; double p = s.has ? s.at.Of(len) : i == 0 ? 0 : i == n - 1 ? len : double.NaN; if (!double.IsNaN(p)) last = p = Math.max(p, last); r.Add((s.c, p)); }
        for (int i = 1; i < n; i++) if (double.IsNaN(r[i].p)) { int j = i; while (double.IsNaN(r[j].p)) j++; for (int k = i; k < j; k++) r[k] = (r[k].c, r[i - 1].p + (r[j].p - r[i - 1].p) * (k - i + 1) / (j - i + 1)); }
        return r;
    }
    void Radial(BgLayer b, float x0, float y0, float W, float H)
    {
        float cx = x0 + W / 2, cy = y0 + H / 2, rx = W / 2 * MathF.Sqrt(2), ry = H / 2 * MathF.Sqrt(2); var st = Stops(b, 1); const int N = 96; if (st.TrueForAll((s) => s.c.A <= 0)) return;
        for (int i = 0; i + 1 < st.Count; i++)
        {
            var (c0, p) = st[i]; var (c1, q) = st[i + 1]; if (q <= p || c0.A <= 0 && c1.A <= 0) continue; if (c0.A == 0) c0 = new Color(c1, 0); if (c1.A == 0) c1 = new Color(c0, 0);
            var v = new Vector2[N * 2]; var k = new Color[N * 2]; var ix = new int[N * 6]; for (int j = 0; j < N; j++) { float a = j * MathF.Tau / N, x = MathF.Cos(a) * rx, y = MathF.Sin(a) * ry; v[j * 2] = new Vector2(cx + x * (float)p, cy + y * (float)p); v[j * 2 + 1] = new Vector2(cx + x * (float)q * 1.0006f, cy + y * (float)q * 1.0006f); k[j * 2] = c0; k[j * 2 + 1] = c1; int n = (j + 1) % N, o = j * 6; ix[o] = j * 2; ix[o + 1] = j * 2 + 1; ix[o + 2] = n * 2 + 1; ix[o + 3] = j * 2; ix[o + 4] = n * 2 + 1; ix[o + 5] = n * 2; }
            Pen.Mesh(ix, v, k);
        }
    }
    void Img()
    {
        if (src == "" || ImageUrl.get(src) is not { } s) return; double x0 = bl + pl, y0 = bt + pt, x1 = lw - br - pr, y1 = lh - bb - pb;
        if (cs.contain && s.w > 0 && s.h > 0) { double k = Math.min((x1 - x0) / s.w, (y1 - y0) / s.h), w = s.w * k, h = s.h * k; x0 += (x1 - x0 - w) / 2; y0 += (y1 - y0 - h) / 2; x1 = x0 + w; y1 = y0 + h; }
        var c = Colors.White; if (cs.flat is { } q) { s = ImageUrl.Flat(s); c = q; } if (!rot) RS.CanvasItemSetDefaultTextureFilter(ci, cs.pixelated ? RS.CanvasItemTextureFilter.Nearest : RS.CanvasItemTextureFilter.Linear);
        Pen.Tex(Pen.X(x0), Pen.Y(y0), Pen.X(x1), Pen.Y(y1), s.tex, s.uv, c);
    }
    // 작은 단색 SVG: viewBox 칸 크기로 칠해 두고 늘려 그린다 (crispEdges)
    static readonly Dictionary<string, Sprite> svgs = [];
    void Svg()
    {
        var vb = getAttribute("viewBox") ?? getAttribute("viewbox"); var p = querySelector("path"); if (vb == null || p == null) return; var d = p.getAttribute("d");
        if (!svgs.TryGetValue(d, out var s)) { var b = vb.Split(' '); svgs[d] = s = FontSet.Path(d, int.Parse(b[2]), int.Parse(b[3])); }
        var c = p.getAttribute("fill") is { } f && f != "currentColor" ? Css.Color(f) : cs.color; Pen.Tex(Pen.X(bl + pl), Pen.Y(bt + pt), Pen.X(lw - br - pr), Pen.Y(lh - bb - pb), s.tex, s.uv, c);
    }
    internal static void ResetSvg() => svgs.Clear();
    internal bool nativeText; // 진짜 입력칸이 위에 떠 있으면 글을 그리지 않는다
    void Area()
    {
        var c = cs; double iw = lw - bl - br - pl - pr, lh1 = c.lineHeight; if (cs.resize && !Dom.document.coarse) for (int i = 0; i < 2; i++) { double z = c.zoom, x = lw - br - z, y = this.lh - bb - z; int n = i == 0 ? 8 : 4; for (int k = 0; k < n; k++) Pen.Rect(x - (n - k) * z, y - (k + 1) * z, x - (n - k - 1) * z, y - k * z, new Color(1, 1, 1, .45f)); }
        if (nativeText) return; bool ph = value == ""; var col = ph ? new Color("#757575") : c.color; var t = new Cs { font = c.font, fontSize = c.fontSize, zoom = c.zoom, color = col }; double y0 = bt + pt + System.Math.Floor((lh1 - (c.Asc + c.Desc)) / 2) + c.Asc; int row = 0;
        foreach (var para in (ph ? placeholder : value).Split('\n')) { int a = 0; double w = 0; for (int i = 0; i <= para.Length; i++) { double q = i < para.Length ? c.font.Advance(para[i]) * c.px : 0; if (i == para.Length || w + q > iw) { if (bt + pt + (row + 1) * lh1 <= this.lh) Pen.Text(para[a..i], bl + pl, y0 + row * lh1, t); row++; a = i; w = 0; if (i == para.Length) break; } w += q; } }
    }
    // 얇은 스크롤 막대
    internal double barA = 0;
    // 고전 막대는 위아래에 화살표 칸이 있다
    internal double BarEnd => sbw > 0 ? 14 * Dom.document.dpr : 0; internal double BarTop => bt + BarEnd; internal double BarSpan => lh - bt - bb - BarEnd * 2;
    internal (double y0, double y1, double x0, double x1) BarRect() { double d = Dom.document.dpr, view = BarSpan, h = Math.max(view * (lh - bt - bb) / Math.max(1, scrollH), 17 * d), y = BarTop + (view - h) * (MaxScroll > 0 ? scrollY / MaxScroll : 0), w = sbw > 0 ? 6 * d : 3 * d, x = lw - br - 2 * d - w; return (y, y + h, x, x + w); }
    void Bar()
    {
        if (sbw == 0 && barA <= 0) return; var (a, b, l, r) = BarRect(); var c = cs.thumb; if (sbw == 0) c.A *= (float)barA; double d = Dom.document.dpr; Pen.Rect(l + d, a, r - d, a + d, c); Pen.Rect(l, a + d, r, b - d, c); Pen.Rect(l + d, b - d, r - d, b, c); if (sbw == 0) return;
        double m = (l + r) / 2, t = bt + 5 * d, u = lh - bb - 5 * d; for (int i = 0; i < 3; i++) { Pen.Rect(m - (i + 1) * d, t + i * d, m + (i + 1) * d, t + (i + 1) * d, c); Pen.Rect(m - (i + 1) * d, u - (i + 1) * d, m + (i + 1) * d, u - i * d, c); }
    }

    /// <canvas>.getContext("2d")
    public Ctx2D getContext(string kind) { if (kind != "2d") throw new NotSupportedException(kind); Dom.document.Flush(); return ctx ??= new Ctx2D(ci); }
    internal void CtxFlush() { if (ctx == null || !Rendered) return; if (!ctx.item.IsValid) { if (!ci.IsValid) Draw(); ctx.item = ci; } if (ctx.item.IsValid) ctx.flush(); }
    internal void ForceRedraw() { needDraw = true; Dom.document.drawDirty.Add(this); }
}

public partial class Document
{
    internal bool moved = true; internal readonly HashSet<Element> drawDirty = []; internal readonly List<Element> order = []; readonly List<Element> clips = [];
    // ---- 쌓는 순서 ----
    struct Lay { public int z, seq; public Element e; public List<Element> flow; public bool sc; }
    void Stack(Element e)
    {
        order.Add(e); var l = new List<Lay>(); var flow = new List<Element>(); int seq = 0; Gather(e, flow, l, ref seq);
        l.Sort(static (a, b) => a.z != b.z ? a.z.CompareTo(b.z) : a.seq.CompareTo(b.seq)); int i = 0; for (; i < l.Count && l[i].z < 0; i++) Emit(l[i]); foreach (var q in flow) if (q.stackRoot) Stack(q); else order.Add(q); for (; i < l.Count; i++) Emit(l[i]);
    }
    void Emit(in Lay q) { if (q.sc) { Stack(q.e); return; } order.Add(q.e); foreach (var c in q.flow) if (c.stackRoot) Stack(c); else order.Add(c); }
    void Gather(Element p, List<Element> flow, List<Lay> l, ref int seq)
    {
        foreach (var c in p.boxes)
        {
            if (c.nodeType == 3) continue; var s = c.cs; if (s.display == Disp.Inline) { Gather(c, flow, l, ref seq); continue; }
            bool pos = s.position != Pos.Static, z = s.zIndex != null && (pos || p.cs.isFlex || p.cs.isGrid), sc = z || c.WantFx || s.position == Pos.Fixed; c.stackRoot = false;
            if (sc) l.Add(new Lay { z = z ? s.zIndex.Value : 0, seq = seq++, e = c, sc = true });
            else if (pos && !c.WantClip) { var f = new List<Element>(); l.Add(new Lay { seq = seq++, e = c, flow = f }); Gather(c, f, l, ref seq); }
            else if (c.WantClip) { if (pos) l.Add(new Lay { seq = seq++, e = c, sc = true }); else { c.stackRoot = true; flow.Add(c); } }
            else { flow.Add(c); Gather(c, flow, l, ref seq); }
        }
    }
    /// 바뀐 것을 화면에 반영. 프레임마다 한 번
    internal void Paint(Rid rootItem)
    {
        Flush(); Reorder(rootItem);
        if (moved) { moved = false; foreach (var e in placing) e.Place(); }
        if (drawDirty.Count > 0) { foreach (var e in drawDirty) if (e.Rendered && e.nodeType == 1) e.Draw(); drawDirty.Clear(); }
        Atlas.Upload();
    }
    internal void Reorder(Rid rootItem)
    {
        if (moved && !paintTree) foreach (var e in clips) if (e.Rendered && e.WantClip != e.clipOn) { paintTree = true; break; }
        if (paintTree)
        {
            paintTree = false; moved = true; foreach (var e in order) e.inPaint = false; order.Clear(); clips.Clear(); documentElement.ciRoot = rootItem; Stack(documentElement); int i = 1;
            // 무리가 먼저 있어야 자식을 단다: lp 가 앞서지 않는 경우가 있어 무리부터
            foreach (var e in order) { e.fx = e.WantFx; e.clipOn = e.WantClip; if (e.cs.overflowSet) clips.Add(e); } foreach (var e in order.OrderBy((q) => q.depth)) e.Prepare(); foreach (var e in order) e.Attach(i++);
            placing.Clear(); placing.AddRange(order.OrderBy((q) => q.depth));
        }
    }
    readonly List<Element> placing = [];
}
public partial class Element
{
    internal bool stackRoot;
    /// 자식을 받을 아이템을 미리 만든다
    internal void Prepare() { if (parent == null) return; if (fx && !gi.IsValid) { gi = New(); gx = new Transform2D(0, new Vector2(float.NaN, 0)); comp = false; faded = 1; clipSet = false; } if (clipOn && !cg.IsValid) { cg = New(); sg = New(); RS.CanvasItemSetParent(sg, cg); RS.CanvasItemSetClip(cg, true); ipx = float.NaN; } }
}
