// 캔버스 2D 문맥 흉내: 원본의 오버레이 그리기 코드 (main.js drawOverlay, fx.js drawNumbers, pickups.js drawLabels) 를 그대로 옮기기 위한 것
//  좌표는 디바이스 픽셀. 매 프레임 clearRect 로 시작해서 그리고 나면 UiRoot 가 flush 한다 (직접 불러도 된다)
//  사각형, 글자, 작은 그림을 순서대로 삼각형 한 묶음에 쌓아서 그리기 호출이 몇 번으로 끝난다
using Godot;

namespace MechaScrap;

public class Ctx2D(Rid item)
{
    public Rid item = item;
    struct State { public Color fill, stroke; public string fillS, strokeS, font, align, baseline; public double alpha, lw; public double[] dash; public Transform2D m; public double px; public FontSet fs; }
    State s = new() { fill = Colors.Black, stroke = Colors.Black, fillS = "#000", strokeS = "#000", font = "10px sans-serif", align = "left", baseline = "alphabetic", alpha = 1, lw = 1, dash = [], m = Transform2D.Identity, px = 10, fs = FontSet.Galmuri };
    readonly Stack<State> stack = new();
    public bool imageSmoothingEnabled = true;
    public string fillStyle { get => s.fillS; set { if (s.fillS == value) return; s.fillS = value; s.fill = Css.Color(value); } }
    public string strokeStyle { get => s.strokeS; set { if (s.strokeS == value) return; s.strokeS = value; s.stroke = Css.Color(value); } }
    /// 색을 글자로 만들지 않고 바로 (매 프레임 많은 색을 쓸 때)
    public void setFill(V3 c, double a = 1) { s.fillS = null; s.fill = c.Col(a); }
    public double globalAlpha { get => s.alpha; set => s.alpha = value; }
    public double lineWidth { get => s.lw; set => s.lw = value; }
    public string textAlign { get => s.align; set => s.align = value; }
    public string textBaseline { get => s.baseline; set => s.baseline = value; }
    /// "24px Galmuri, sans-serif" (앞에 굵기가 와도 된다)
    public string font
    {
        get => s.font;
        set { if (s.font == value) return; s.font = value; int i = value.IndexOf("px"), j = i; while (j > 0 && (char.IsDigit(value[j - 1]) || value[j - 1] == '.')) j--; if (i > j) s.px = double.Parse(value[j..i]); s.fs = FontSet.For(value); }
    }
    public void setLineDash(params double[] d) => s.dash = d;
    public void save() => stack.Push(s);
    public void restore() { if (stack.Count > 0) s = stack.Pop(); }
    public void translate(double x, double y) => s.m = s.m.TranslatedLocal(new Vector2((float)x, (float)y));
    public void scale(double x, double y) => s.m *= new Transform2D(new Vector2((float)x, 0), new Vector2(0, (float)y), Vector2.Zero);
    public void rotate(double a) => s.m = s.m.RotatedLocal((float)a);
    public void setTransform(double a, double b, double c, double d, double e, double f) => s.m = new Transform2D((float)a, (float)b, (float)c, (float)d, (float)e, (float)f);

    // ---- 쌓기 ----
    Vector2[] v = new Vector2[1024], uv = new Vector2[1024]; Color[] col = new Color[1024]; int[] ix = new int[1536]; int nv, ni; Rid tex; bool cleared = true, dirty;
    void Need(int a, int b) { if (nv + a > v.Length) { int n = System.Math.Max(v.Length * 2, nv + a); Array.Resize(ref v, n); Array.Resize(ref uv, n); Array.Resize(ref col, n); } if (ni + b > ix.Length) Array.Resize(ref ix, System.Math.Max(ix.Length * 2, ni + b)); }
    void Tex(Rid t) { if (tex != t) { Batch(); tex = t; } dirty = true; }
    // 단색은 지금 쪽의 흰 칸으로 (모든 쪽에 같은 자리에 있다)
    static readonly Vector2 W = new(1.5f / Atlas.SIZE, 1.5f / Atlas.SIZE); bool solidOk;
    void Solid() { if (!solidOk || !tex.IsValid) { Tex(Atlas.First.rid); solidOk = true; } dirty = true; }
    Color A(Color c) { c.A *= (float)s.alpha; return c; }
    void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color k, Vector2 u0, Vector2 u1)
    {
        Need(4, 6); int n = nv;
        v[n] = a; v[n + 1] = b; v[n + 2] = c; v[n + 3] = d; uv[n] = u0; uv[n + 1] = new Vector2(u1.X, u0.Y); uv[n + 2] = u1; uv[n + 3] = new Vector2(u0.X, u1.Y); col[n] = col[n + 1] = col[n + 2] = col[n + 3] = k;
        ix[ni++] = n; ix[ni++] = n + 1; ix[ni++] = n + 2; ix[ni++] = n; ix[ni++] = n + 2; ix[ni++] = n + 3; nv += 4;
    }
    void RectQ(double x, double y, double w, double h, Color k, Vector2 u0, Vector2 u1) { float a = (float)x, b = (float)y, c = (float)(x + w), d = (float)(y + h); Quad(s.m * new Vector2(a, b), s.m * new Vector2(c, b), s.m * new Vector2(c, d), s.m * new Vector2(a, d), k, u0, u1); }
    void Batch()
    {
        if (ni > 0) RenderingServer.CanvasItemAddTriangleArray(item, new ReadOnlySpan<int>(ix, 0, ni), new ReadOnlySpan<Vector2>(v, 0, nv), new ReadOnlySpan<Color>(col, 0, nv), new ReadOnlySpan<Vector2>(uv, 0, nv), default, default, tex, -1);
        nv = ni = 0;
    }
    /// 쌓인 것을 화면으로. 한 프레임 그리기가 끝난 뒤
    public void flush() { if (!dirty) return; Batch(); dirty = false; Atlas.Upload(); }

    // ---- 그리기 ----
    /// 전체 지우기로만 쓴다 (원본도 그렇다)
    public void clearRect(double x, double y, double w, double h) { nv = ni = 0; RenderingServer.CanvasItemClear(item); RenderingServer.CanvasItemSetDefaultTextureFilter(item, RenderingServer.CanvasItemTextureFilter.Nearest); }
    public void fillRect(double x, double y, double w, double h) { if (w == 0 || h == 0) return; Solid(); RectQ(x, y, w, h, A(s.fill), W, W); }
    public void strokeRect(double x, double y, double w, double h) { double l = s.lw / 2; Solid(); var c = A(s.stroke); RectQ(x - l, y - l, w + 2 * l, 2 * l, c, W, W); RectQ(x - l, y + h - l, w + 2 * l, 2 * l, c, W, W); RectQ(x - l, y + l, 2 * l, h - 2 * l, c, W, W); RectQ(x + w - l, y + l, 2 * l, h - 2 * l, c, W, W); }
    public readonly struct TextMetrics(double w) { public readonly double width = w; }
    public TextMetrics measureText(string t) => new(s.fs.Measure(t ?? "", s.px));
    public void fillText(string t, double x, double y)
    {
        if (string.IsNullOrEmpty(t)) return;
        double w = s.align is "center" or "right" or "end" ? s.fs.Measure(t, s.px) : 0; if (s.align == "center") x -= w / 2; else if (s.align is "right" or "end") x -= w;
        // 글자 상자(1em)를 글꼴의 위/아래 비율대로 나눈 자리 (Chrome 과 같음)
        double em = s.fs.ascent + s.fs.descent, asc = s.fs.ascent / em * s.px, desc = s.fs.descent / em * s.px;
        y += s.baseline switch { "bottom" or "ideographic" => -desc, "middle" => (asc - desc) / 2, "top" => asc, _ => 0 };
        x = System.Math.Round(x); y = System.Math.Round(y);
        var c = A(s.fill); double pen = 0; int prev = 0;
        foreach (var r in t.EnumerateRunes())
        {
            pen += s.fs.Kern(prev, r.Value) * s.px; prev = r.Value; var g = s.fs.Get(r.Value); double gx = x + pen; pen += g.adv * s.px; int ig = (int)System.Math.Floor(gx + 1e-3), ph = FontSet.Crisp(s.px) ? 0 : (int)((gx - ig) * 4) & 3;
            var q = FontSet.Raster(g, s.px, ph); if (q == null) continue;
            Tex(q.tex); solidOk = true; RectQ(ig + q.ox, y + q.oy, q.w, q.h, c, q.uv.Position / Atlas.SIZE, q.uv.End / Atlas.SIZE);
        }
    }
    /// url: ImageUrl 이름
    public void drawImage(string url, double x, double y, double w = double.NaN, double h = double.NaN)
    {
        var q = ImageUrl.get(url); if (q == null) return; bool at = q.keep != null && q.keep.GetWidth() == Atlas.SIZE;
        Tex(q.tex); solidOk = at; var z = at ? new Vector2(Atlas.SIZE, Atlas.SIZE) : q.uv.Size; RectQ(x, y, double.IsNaN(w) ? q.w : w, double.IsNaN(h) ? q.h : h, A(Colors.White), q.uv.Position / z, q.uv.End / z);
    }

    // ---- 길 ----
    readonly List<(List<Vector2> p, bool closed)> path = [];
    List<Vector2> Cur() { if (path.Count == 0) path.Add(([], false)); return path[^1].p; }
    public void beginPath() => path.Clear();
    public void moveTo(double x, double y) => path.Add(([s.m * new Vector2((float)x, (float)y)], false));
    public void lineTo(double x, double y) => Cur().Add(s.m * new Vector2((float)x, (float)y));
    public void closePath() { if (path.Count == 0) return; var q = path[^1]; path[^1] = (q.p, true); if (q.p.Count > 0) path.Add(([q.p[0]], false)); }
    public void rect(double x, double y, double w, double h) { moveTo(x, y); lineTo(x + w, y); lineTo(x + w, y + h); lineTo(x, y + h); closePath(); }
    public void arc(double x, double y, double r, double a0, double a1, bool ccw = false)
    {
        double d = a1 - a0; if (!ccw) { if (d >= Math.PI * 2 - 1e-2) d = Math.PI * 2; else if (d < 0) d = d % (Math.PI * 2) + Math.PI * 2; } else { if (d <= -Math.PI * 2 + 1e-2) d = -Math.PI * 2; else if (d > 0) d = d % (Math.PI * 2) - Math.PI * 2; }
        int n = System.Math.Clamp((int)(System.Math.Abs(d) * System.Math.Sqrt(System.Math.Max(1, r)) * 2.2), 8, 96); var p = Cur();
        for (int i = 0; i <= n; i++) { double a = a0 + d * i / n; p.Add(s.m * new Vector2((float)(x + System.Math.Cos(a) * r), (float)(y + System.Math.Sin(a) * r))); }
    }
    /// 볼록한 모양만 (원본은 원뿐)
    public void fill()
    {
        Solid(); var c = A(s.fill);
        var o = c; o.A = 0;
        foreach (var (q, _) in path)
        {
            var p = q; if (p.Count > 3 && p[0].DistanceSquaredTo(p[^1]) < 1e-4f) p = p[..^1]; int m = p.Count; if (m < 3) continue; Vector2 g = default; foreach (var z in p) g += z; g /= m; Need(m * 2, m * 9); int n = nv;
            // 가장자리 반 픽셀씩 부드럽게
            foreach (var z in p) { var u = (z - g).Normalized() * 0.5f; v[nv] = z - u; uv[nv] = W; col[nv++] = c; v[nv] = z + u; uv[nv] = W; col[nv++] = o; }
            for (int i = 0; i < m; i++) { int k = (i + 1) % m; ix[ni++] = n + i * 2; ix[ni++] = n + i * 2 + 1; ix[ni++] = n + k * 2 + 1; ix[ni++] = n + i * 2; ix[ni++] = n + k * 2 + 1; ix[ni++] = n + k * 2; if (i > 1) { ix[ni++] = n; ix[ni++] = n + i * 2 - 2; ix[ni++] = n + i * 2; } }
        }
    }
    public void stroke()
    {
        Solid(); var c = A(s.stroke); float hw = (float)(s.lw / 2 * s.m.X.Length()); double total = 0; foreach (var d in s.dash) total += d;
        foreach (var (p0, closed) in path)
        {
            var p = p0; if (p.Count < 2) continue; if (closed) p = [.. p0, p0[0]];
            double at = 0;
            for (int i = 0; i + 1 < p.Count; i++)
            {
                Vector2 a = p[i], b = p[i + 1]; float len = a.DistanceTo(b); if (len < 1e-4f) continue; var t = (b - a) / len; var n = new Vector2(-t.Y, t.X) * hw;
                if (total <= 0) { Quad(a + n, b + n, b - n, a - n, c, W, W); continue; }
                double u = 0; while (u < len - 1e-6)
                {
                    double k = at % total; int j = 0, m = s.dash.Length; while (k >= s.dash[j % m] - 1e-9) k -= s.dash[j++ % m];
                    double step = System.Math.Min(len - u, s.dash[j % m] - k); if (step < 1e-6) step = 1e-6;
                    if (j % 2 == 0) { var q0 = a + t * (float)u; var q1 = a + t * (float)(u + step); Quad(q0 + n, q1 + n, q1 - n, q0 - n, c, W, W); }
                    u += step; at += step;
                }
            }
        }
    }
}
