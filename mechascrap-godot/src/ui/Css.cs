// CSS: 읽기, 고르기(선택자), 순서 정하기(우선순위), 값 계산, 움직임(transition / animation)
//  page.html 의 <style> 을 그대로 읽는다. 쓰인 것만 구현하고, 모르는 속성과 값은 "UI 미지원" 으로 기록한다
//  길이는 계산할 때 zoom x dpr 을 곱해 디바이스 픽셀로 둔다 (Chrome 이 하는 방식). 배치도 디바이스 픽셀에서 한다
using System.Text;
using Godot;

namespace MechaScrap;

// ---- 값 ----
/// 값 조각: 숫자(단위), 이름, 문자열, 함수(인자), 쉼표/빗금/연산자
internal enum VK : byte { Num, Ident, Str, Func, Comma, Slash, Op, Hash, Url }
internal sealed class V
{
    public VK k; public string s = ""; public double n; public V[] a; Color? col;
    public bool Is(string q) => k == VK.Ident && s == q; public bool F(string q) => k == VK.Func && s == q;
    public Color Col(string where) { if (col is { } c) return c; col = c = Css.ColorOf(this, where); return c; }
    public override string ToString() => k switch { VK.Num => str(n) + s, VK.Str => $"\"{s}\"", VK.Func => $"{s}({string.Join(' ', (object[])a)})", VK.Hash => "#" + s, _ => s };
}
/// 길이: px + pct% (디바이스 픽셀). auto / none / content 는 k 로
internal struct Len : IEquatable<Len>
{
    public const byte LEN = 0, AUTO = 1, NONE = 2, MINC = 3, MAXC = 4, FR = 5;
    public float px, pct; public byte k;
    public Len(double px, double pct = 0, byte k = 0) { this.px = (float)px; this.pct = (float)pct; this.k = k; }
    public static readonly Len Auto = new(0, 0, AUTO), None = new(0, 0, NONE), Zero = default;
    public readonly bool isAuto => k == AUTO; public readonly bool isLen => k == LEN;
    /// 백분율 기준이 정해지지 않았으면 (NaN) NaN
    public readonly double Of(double b) => k != LEN ? double.NaN : pct == 0 ? px : px + pct * b / 100;
    public readonly bool Equals(Len o) => px == o.px && pct == o.pct && k == o.k;
    public static Len Lerp(Len a, Len b, double t) => a.k == LEN && b.k == LEN ? new(a.px + (b.px - a.px) * t, a.pct + (b.pct - a.pct) * t) : t < 0.5 ? a : b;
    public static bool operator ==(Len a, Len b) => a.Equals(b); public static bool operator !=(Len a, Len b) => !a.Equals(b);
    public override readonly bool Equals(object o) => o is Len l && Equals(l); public override readonly int GetHashCode() => HashCode.Combine(px, pct, k);
}
internal struct Shadow { public float x, y, blur, spread; public Color c; public bool inset; }
internal struct GTrack { public Len min, max; } // max.k == FR 이면 px 가 fr 수
internal sealed class TrackList { public GTrack[] t = []; public GTrack[] rep; public int at; }
internal struct GridPos { public int line, span; } // line 0 = auto
internal struct Stop { public Color c; public Len at; public bool has; }
internal sealed class BgLayer { public string url; public bool linear, radial, repeat; public double angle; public Stop[] stops; public Len posX, posY, sizeX = Len.Auto, sizeY = Len.Auto; public bool norepeat; public string key; }
internal struct Xf { public string f; public Len x, y; public double a, b; } // translate(x,y) | rotate(a) | scale(a,b)
internal enum Pos : byte { Static, Relative, Absolute, Fixed }
internal enum Disp : byte { None, Block, Inline, InlineBlock, Flex, InlineFlex, Grid, InlineGrid, Contents, ListItem }
internal enum Al : byte { Normal, Start, End, Center, Stretch, Between, Around, Evenly, Left, Right, Auto }
internal sealed class Timing { public int steps; public bool start; public double x1, y1, x2, y2; public bool linear;
    public double At(double t)
    {
        if (steps > 0) return Math.min(1, System.Math.Floor(t * steps + (start ? 1 : 0) + 1e-9) / steps);
        if (linear || t <= 0 || t >= 1) return t;
        double u = t; for (int i = 0; i < 8; i++) { double e = B(x1, x2, u) - t, d = 3 * (1 - u) * (1 - u) * x1 + 6 * (1 - u) * u * (x2 - x1) + 3 * u * u * (1 - x2); if (System.Math.Abs(e) < 1e-6 || System.Math.Abs(d) < 1e-6) break; u -= e / d; }
        return B(y1, y2, System.Math.Clamp(u, 0, 1));
    }
    static double B(double a, double b, double t) => 3 * (1 - t) * (1 - t) * t * a + 3 * (1 - t) * t * t * b + t * t * t;
    public static readonly Timing Linear = new() { linear = true }, Ease = new() { x1 = .25, y1 = .1, x2 = .25, y2 = 1 };
}
internal sealed class AnimDef { public string name; public double dur, delay, iter = 1; public Timing tf = Timing.Ease; public bool alternate, reverse, fillF, fillB, paused; public bool Same(AnimDef o) => name == o.name; }
internal sealed class TransDef { public string prop; public double dur, delay; public Timing tf = Timing.Ease; }

/// 물려받는 --변수. 자기 것이 없으면 부모 것을 그대로 가리킨다
internal sealed class Vars
{
    public Vars up; public Dictionary<string, string> own;
    public string Get(string k) { for (var q = this; q != null; q = q.up) if (q.own != null && q.own.TryGetValue(k, out var v)) return v; return null; }
}

/// 계산된 스타일 한 벌
internal sealed class Cs
{
    // 물려받는 것
    public Vars vars; public double zoom = 1;                       // zoom: 조상까지 곱한 배율 x dpr
    public Color color = Colors.Black; public double fontSize = 16; public FontSet font; public double lh = double.NaN, lhPx = double.NaN; // 글꼴 크기는 zoom 을 빼고
    public Al textAlign = Al.Start; public bool pre, preLine, nowrap, keepAll, breakAll, tnum; public Shadow[] textShadow = NOSH; public bool hiddenVis, noEvents, pixelated; public string cursor = "auto"; public float ulOffset = float.NaN;
    // 물려받지 않는 것
    public Disp display = Disp.Inline; public Pos position; public Len left = Len.Auto, top = Len.Auto, right = Len.Auto, bottom = Len.Auto, width = Len.Auto, height = Len.Auto, minW = Len.Auto, minH = Len.Auto, maxW = Len.None, maxH = Len.None;
    public Len mt, mr, mb, ml, pt, pr, pb, pl; public float bt, br, bb, bl; public Color bct, bcr, bcb, bcl; public byte bst, bsr, bsb, bsl; // 테두리 종류: 0 없음 1 실선
    public Len radius; public bool borderBox, scrollY, clip, noScrollbar; public bool overflowSet => scrollY || clip;
    public bool column, wrap; public double grow, shrink = 1; public Len basis = Len.Auto; public int order; public Al alignItems, alignSelf = Al.Auto, alignContent, justifyContent, justifyItems, justifySelf = Al.Auto; public Len gapR, gapC;
    public TrackList cols, rows; public GridPos c0, c1, r0, r1; public int? zIndex; public double opacity = 1; public Xf[] transform; public Len trX, trY; public bool hasTr; public Len orX = new(0, 50), orY = new(0, 50); public Len[] clipPath;
    public Color bg = new(0, 0, 0, 0); public BgLayer[] bgImg; public Shadow[] boxShadow = NOSH; public float outline, outOff; public Color outColor; public bool contain, underline, ellipsis, resize; public Color? flat; public string content; public Color thumb = new(0.5f, 0.5f, 0.5f);
    public AnimDef[] anims = NOAN; public TransDef[] trans = NOTR;
    static readonly Shadow[] NOSH = []; static readonly AnimDef[] NOAN = []; static readonly TransDef[] NOTR = [];
    public Cs Clone() => (Cs)MemberwiseClone();
    public string Var(string k) => vars?.Get(k) ?? "";
    /// 쓰는 글자 크기 (디바이스 픽셀)
    public double px => fontSize * zoom;
    public double lineHeight => !double.IsNaN(lhPx) ? lhPx * zoom : !double.IsNaN(lh) ? lh * px : Asc + Desc;
    public double Asc => Math.round(font.ascent * px); public double Desc => Math.round(font.descent * px);
    public bool isFlex => display is Disp.Flex or Disp.InlineFlex; public bool isGrid => display is Disp.Grid or Disp.InlineGrid;
    public bool inlineLevel => display is Disp.Inline or Disp.InlineBlock or Disp.InlineFlex or Disp.InlineGrid;
    public bool abs => position is Pos.Absolute or Pos.Fixed;
    public bool hasXf => transform != null || hasTr;

    /// 새로 만들기: 부모에게서 물려받은 상태
    public static Cs From(Cs p)
    {
        var c = new Cs { font = FontSet.Galmuri }; if (p == null) return c;
        c.vars = p.vars; c.zoom = p.zoom; c.color = p.color; c.fontSize = p.fontSize; c.font = p.font; c.lh = p.lh; c.lhPx = p.lhPx; c.textAlign = p.textAlign; c.pre = p.pre; c.preLine = p.preLine; c.nowrap = p.nowrap; c.keepAll = p.keepAll; c.breakAll = p.breakAll; c.tnum = p.tnum;
        c.textShadow = p.textShadow; c.hiddenVis = p.hiddenVis; c.noEvents = p.noEvents; c.pixelated = p.pixelated; c.cursor = p.cursor; c.ulOffset = p.ulOffset; c.thumb = p.thumb;
        return c;
    }
    static bool N(double a, double b) => a == b || double.IsNaN(a) && double.IsNaN(b);
    static bool Sh(Shadow[] a, Shadow[] b) { if (a == b) return true; if (a.Length != b.Length) return false; for (int i = 0; i < a.Length; i++) { ref var p = ref a[i]; ref var q = ref b[i]; if (p.x != q.x || p.y != q.y || p.blur != q.blur || p.spread != q.spread || p.c != q.c || p.inset != q.inset) return false; } return true; }
    static bool Tr(TrackList a, TrackList b)
    {
        if (a == b) return true; if (a == null || b == null || a.at != b.at || a.t.Length != b.t.Length || (a.rep?.Length ?? -1) != (b.rep?.Length ?? -1)) return false;
        for (int i = 0; i < a.t.Length; i++) if (a.t[i].min != b.t[i].min || a.t[i].max != b.t[i].max) return false;
        if (a.rep != null) for (int i = 0; i < a.rep.Length; i++) if (a.rep[i].min != b.rep[i].min || a.rep[i].max != b.rep[i].max) return false;
        return true;
    }
    static bool G(GridPos a, GridPos b) => a.line == b.line && a.span == b.span;
    static bool Bg(BgLayer[] a, BgLayer[] b) { if (a == b) return true; if (a == null || b == null || a.Length != b.Length) return false; for (int i = 0; i < a.Length; i++) if (a[i].key != b[i].key) return false; return true; }
    static bool Same(Xf[] a, Xf[] b) { if (a == b) return true; if (a == null || b == null || a.Length != b.Length) return false; for (int i = 0; i < a.Length; i++) if (a[i].f != b[i].f || a[i].x != b[i].x || a[i].y != b[i].y || a[i].a != b[i].a || a[i].b != b[i].b) return false; return true; }
    static bool Cp(Len[] a, Len[] b) => a == b || a != null && b != null && a.AsSpan().SequenceEqual(b);
    /// 자식까지 다시 계산해야 하는가
    public static bool SameInherited(Cs a, Cs b) => a.vars == b.vars && a.zoom == b.zoom && a.color == b.color && a.fontSize == b.fontSize && a.font == b.font && N(a.lh, b.lh) && N(a.lhPx, b.lhPx) && a.textAlign == b.textAlign && a.pre == b.pre && a.preLine == b.preLine && a.nowrap == b.nowrap && a.keepAll == b.keepAll && a.breakAll == b.breakAll && a.tnum == b.tnum
        && Sh(a.textShadow, b.textShadow) && a.hiddenVis == b.hiddenVis && a.noEvents == b.noEvents && a.pixelated == b.pixelated && a.cursor == b.cursor && a.ulOffset.Equals(b.ulOffset) && a.thumb == b.thumb;
    public const int LAYOUT = 1, PAINT = 2, TREE = 4, XF = 8;
    /// 바뀐 것에 따라 할 일
    public static int Diff(Cs a, Cs b)
    {
        int f = 0;
        if (!(a.display == b.display && a.position == b.position && a.left == b.left && a.top == b.top && a.right == b.right && a.bottom == b.bottom && a.width == b.width && a.height == b.height && a.minW == b.minW && a.minH == b.minH && a.maxW == b.maxW && a.maxH == b.maxH
            && a.mt == b.mt && a.mr == b.mr && a.mb == b.mb && a.ml == b.ml && a.pt == b.pt && a.pr == b.pr && a.pb == b.pb && a.pl == b.pl && a.bt == b.bt && a.br == b.br && a.bb == b.bb && a.bl == b.bl && a.borderBox == b.borderBox && a.scrollY == b.scrollY && a.clip == b.clip && a.noScrollbar == b.noScrollbar
            && a.column == b.column && a.wrap == b.wrap && a.grow == b.grow && a.shrink == b.shrink && a.basis == b.basis && a.order == b.order && a.alignItems == b.alignItems && a.alignSelf == b.alignSelf && a.alignContent == b.alignContent && a.justifyContent == b.justifyContent && a.justifyItems == b.justifyItems && a.justifySelf == b.justifySelf && a.gapR == b.gapR && a.gapC == b.gapC
            && Tr(a.cols, b.cols) && Tr(a.rows, b.rows) && G(a.c0, b.c0) && G(a.c1, b.c1) && G(a.r0, b.r0) && G(a.r1, b.r1) && a.zoom == b.zoom && a.fontSize == b.fontSize && a.font == b.font && N(a.lh, b.lh) && N(a.lhPx, b.lhPx) && a.textAlign == b.textAlign && a.pre == b.pre && a.preLine == b.preLine && a.nowrap == b.nowrap && a.keepAll == b.keepAll && a.breakAll == b.breakAll && a.tnum == b.tnum && a.ellipsis == b.ellipsis && a.content == b.content)) f |= LAYOUT | PAINT;
        if (a.display != b.display || a.position != b.position || a.zIndex != b.zIndex || a.scrollY != b.scrollY || a.clip != b.clip || a.hiddenVis != b.hiddenVis || a.hasXf != b.hasXf || (a.opacity == 1) != (b.opacity == 1) || (a.clipPath == null) != (b.clipPath == null) || a.order != b.order) f |= TREE | XF;
        if (a.opacity != b.opacity || a.hasTr != b.hasTr || a.trX != b.trX || a.trY != b.trY || !Same(a.transform, b.transform) || a.orX != b.orX || a.orY != b.orY || !Cp(a.clipPath, b.clipPath)) f |= XF;
        if (a.color != b.color || !Sh(a.textShadow, b.textShadow) || a.bg != b.bg || !Bg(a.bgImg, b.bgImg) || !Sh(a.boxShadow, b.boxShadow) || a.bct != b.bct || a.bcr != b.bcr || a.bcb != b.bcb || a.bcl != b.bcl || a.radius != b.radius || a.outline != b.outline || a.outOff != b.outOff || a.outColor != b.outColor || a.contain != b.contain || a.underline != b.underline || a.flat != b.flat || a.pixelated != b.pixelated || a.thumb != b.thumb || a.hiddenVis != b.hiddenVis) f |= PAINT;
        return f;
    }
}

// ---- 선택자 ----
internal enum PC : byte { Root, Hover, Active, Focus, FocusVisible, Empty, First, Last, Only, Nth, Not, Is, Has, Never }
internal sealed class Pseudo { public PC k; public int a, b; public Complex[] sub; public bool lastBody; }
internal sealed class Compound
{
    public string tag, id; public string[] cls = []; public (string n, string v, bool has)[] attrs = []; public Pseudo[] ps = [];
    /// 상태(:hover 등)와 속성을 뺀 뼈대만 맞는지
    public bool Core(Element e) { if (tag != null && e.tag != tag || id != null && e.id != id) return false; foreach (var c in cls) if (!e.HasCls(c)) return false; return true; }
    public bool Match(Element e)
    {
        if (!Core(e)) return false;
        foreach (var (n, v, has) in attrs) { var q = e.getAttribute(n); if (q == null || !has && q != v) return false; }
        foreach (var p in ps) if (!P(p, e)) return false;
        return true;
    }
    static bool P(Pseudo p, Element e)
    {
        switch (p.k)
        {
            case PC.Root: return e == Dom.document.documentElement;
            case PC.Hover: return e.hovered; case PC.Active: return e.pressed;
            case PC.Focus: return Dom.document.focused == e; case PC.FocusVisible: return Dom.document.focused == e && Dom.document.focusVisible;
            case PC.Empty: foreach (var q in e.kids) if (q.nodeType == 1 || q.data.Length > 0) return false; return true;
            case PC.First: return e.previousElementSibling == null; case PC.Last: return e.nextElementSibling == null; case PC.Only: return e.previousElementSibling == null && e.nextElementSibling == null;
            case PC.Nth: { int i = 1; for (var q = e.previousElementSibling; q != null; q = q.previousElementSibling) i++; return p.a == 0 ? i == p.b : (i - p.b) % p.a == 0 && (i - p.b) / p.a >= 0; }
            case PC.Not: foreach (var c in p.sub) if (c.Match(e)) return false; return true;
            case PC.Is: foreach (var c in p.sub) if (c.Match(e)) return true; return false;
            case PC.Has: foreach (var c in p.sub) if (Has(c, e)) return true; return false;
        }
        return false;
    }
    static bool Has(Complex c, Element e)
    {
        if (c.lead == '+') { var q = e.nextElementSibling; return q != null && c.Match(q); }
        if (c.lead == '~') { for (var q = e.nextElementSibling; q != null; q = q.nextElementSibling) if (c.Match(q)) return true; return false; }
        var last = c.parts[^1]; if (last.id != null) { var q = Dom.document.getElementById(last.id); return q != null && q != e && e.contains(q) && c.Match(q); }
        foreach (var q in e.kids) if (q.nodeType == 1 && (c.Match(q) || c.lead == ' ' && Has(c, q))) return true;
        return false;
    }
}
internal sealed class Complex
{
    public Compound[] parts; public char[] comb; public int spec, pseudo; public char lead = ' '; // comb[i]: parts[i] 와 parts[i+1] 사이
    public bool Match(Element e) => parts[^1].Match(e) && Up(parts.Length - 2, e);
    bool Up(int i, Element e)
    {
        if (i < 0) return true;
        switch (comb[i])
        {
            case '>': return e.parent != null && parts[i].Match(e.parent) && Up(i - 1, e.parent);
            case '+': { var q = e.previousElementSibling; return q != null && parts[i].Match(q) && Up(i - 1, q); }
            case '~': for (var q = e.previousElementSibling; q != null; q = q.previousElementSibling) if (parts[i].Match(q) && Up(i - 1, q)) return true; return false;
            default: for (var q = e.parent; q != null; q = q.parent) if (parts[i].Match(q) && Up(i - 1, q)) return true; return false;
        }
    }
}
public class SelectorList { internal Complex[] c; public bool Matches(Element e) { if (e.nodeType != 1) return false; foreach (var q in c) if (q.pseudo == 0 && q.Match(e)) return true; return false; } }

public class Decl { public string name, value; public bool important; internal bool hasVar; internal V[] v; }
internal sealed class Rule { public Complex sel; public Decl[] decls; public string media; public bool on = true; public ulong key; }
internal sealed class Keyframes { public string name; public List<(double at, Decl[] d)> f = []; }

/// 스타일 시트 하나로 합친 것 + 값 읽기
public static partial class Css
{
    // ---- 낱말로 나누기 ----
    static readonly Dictionary<string, V[]> vcache = [];
    internal static V[] Values(string s) { if (vcache.TryGetValue(s, out var r)) return r; if (vcache.Count > 6000) vcache.Clear(); int i = 0; return vcache[s] = Tok(s, ref i); }
    static V[] Tok(string s, ref int i)
    {
        var l = new List<V>(); int n = s.Length;
        while (i < n)
        {
            char c = s[i];
            if (char.IsWhiteSpace(c)) { i++; continue; }
            if (c == ')') { i++; break; }
            if (c == '(') { i++; l.Add(new V { k = VK.Func, s = "", a = Tok(s, ref i) }); continue; }
            if (c == ',') { l.Add(new V { k = VK.Comma, s = "," }); i++; continue; }
            if (c == '/') { l.Add(new V { k = VK.Slash, s = "/" }); i++; continue; }
            if (c is '"' or '\'') { int e = s.IndexOf(c, i + 1); if (e < 0) e = n; l.Add(new V { k = VK.Str, s = s[(i + 1)..e] }); i = e + 1; continue; }
            if (c == '#') { int e = i + 1; while (e < n && (char.IsLetterOrDigit(s[e]) || s[e] is '-' or '_')) e++; l.Add(new V { k = VK.Hash, s = s[(i + 1)..e] }); i = e; continue; }
            if (char.IsDigit(c) || c == '.' && i + 1 < n && char.IsDigit(s[i + 1]) || c is '-' or '+' && i + 1 < n && (char.IsDigit(s[i + 1]) || s[i + 1] == '.'))
            {
                int e = i + 1; while (e < n && (char.IsDigit(s[e]) || s[e] == '.')) e++;
                if (e + 1 < n && s[e] is 'e' or 'E' && (char.IsDigit(s[e + 1]) || s[e + 1] is '-' or '+' && e + 2 < n && char.IsDigit(s[e + 2]))) { e += 2; while (e < n && char.IsDigit(s[e])) e++; }
                double v = double.Parse(s[i..e]); int u = e; while (u < n && (char.IsLetter(s[u]) || s[u] == '%')) u++;
                l.Add(new V { k = VK.Num, n = v, s = s[e..u].ToLowerInvariant() }); i = u; continue;
            }
            if (char.IsLetter(c) || c is '-' or '_' && i + 1 < n && (char.IsLetter(s[i + 1]) || s[i + 1] == '-'))
            {
                int e = i + 1; while (e < n && (char.IsLetterOrDigit(s[e]) || s[e] is '-' or '_')) e++;
                var w = s[i..e];
                if (e < n && s[e] == '(')
                {
                    if (w == "url") { int a = e + 1; while (a < n && char.IsWhiteSpace(s[a])) a++; int z; string u; if (a < n && s[a] is '"' or '\'') { z = s.IndexOf(s[a], a + 1); if (z < 0) z = n - 1; u = s[(a + 1)..z]; i = System.Math.Min(n, s.IndexOf(')', z) + 1); } else { z = s.IndexOf(')', a); if (z < 0) z = n; u = s[a..z].Trim(); i = System.Math.Min(n, z + 1); } l.Add(new V { k = VK.Url, s = u }); continue; }
                    i = e + 1; l.Add(new V { k = VK.Func, s = w.ToLowerInvariant(), a = Tok(s, ref i) }); continue;
                }
                l.Add(new V { k = VK.Ident, s = w }); i = e; continue;
            }
            l.Add(new V { k = VK.Op, s = c.ToString() }); i++;
        }
        return [.. l];
    }
    internal static List<V[]> Split(V[] v) { var r = new List<V[]>(); int a = 0; for (int i = 0; i <= v.Length; i++) if (i == v.Length || v[i].k == VK.Comma) { r.Add(v[a..i]); a = i + 1; } return r; }

    // ---- 색 ----
    static readonly Dictionary<string, Color> named = new() { ["transparent"] = new(0, 0, 0, 0), ["white"] = Colors.White, ["black"] = Colors.Black, ["red"] = new(1, 0, 0), ["currentcolor"] = new(-1, 0, 0, 0) };
    static readonly Dictionary<string, Color> ccache = [];
    public static Color Color(string s) { if (ccache.TryGetValue(s, out var c)) return c; if (ccache.Count > 4000) ccache.Clear(); var v = Values(s); return ccache[s] = v.Length == 1 ? v[0].Col(s) : Colors.Black; }
    internal static bool IsColor(V v) => v.k == VK.Hash || v.k == VK.Ident && named.ContainsKey(v.s.ToLowerInvariant()) || v.k == VK.Func && v.s is "rgb" or "rgba" or "hsl" or "hsla" or "color-mix";
    internal static Color ColorOf(V v, string where)
    {
        if (v.k == VK.Hash)
        {
            var h = v.s; int X(int i, int n) => Convert.ToInt32(n == 1 ? new string(h[i], 2) : h.Substring(i, 2), 16);
            if (h.Length is 3 or 4) return new Color(X(0, 1) / 255f, X(1, 1) / 255f, X(2, 1) / 255f, h.Length == 4 ? X(3, 1) / 255f : 1);
            if (h.Length is 6 or 8) return new Color(X(0, 2) / 255f, X(2, 2) / 255f, X(4, 2) / 255f, h.Length == 8 ? X(6, 2) / 255f : 1);
        }
        if (v.k == VK.Ident && named.TryGetValue(v.s.ToLowerInvariant(), out var c)) return c;
        if (v.k == VK.Func && v.s is "rgb" or "rgba") { var a = v.a.filter((q) => q.k == VK.Num); if (a.Count >= 3) { static double P(V q) => q.s == "%" ? q.n / 100 : q.n / 255; return new Color((float)P(a[0]), (float)P(a[1]), (float)P(a[2]), a.Count > 3 ? (float)(a[3].s == "%" ? a[3].n / 100 : a[3].n) : 1); } }
        if (v.k == VK.Func && v.s is "hsl" or "hsla") { var a = v.a.filter((q) => q.k == VK.Num); double h = a[0].n / 360, s = a[1].n / 100, l = a[2].n / 100, q = l < .5 ? l * (1 + s) : l + s - l * s, p = 2 * l - q; float H(double t) { t -= System.Math.Floor(t); return (float)(t < 1 / 6.0 ? p + (q - p) * 6 * t : t < .5 ? q : t < 2 / 3.0 ? p + (q - p) * (2 / 3.0 - t) * 6 : p); } return new Color(H(h + 1 / 3.0), H(h), H(h - 1 / 3.0), a.Count > 3 ? (float)(a[3].s == "%" ? a[3].n / 100 : a[3].n) : 1); }
        if (v.F("color-mix"))
        {
            var a = Split(v.a); Color x = default, y = default; double p = double.NaN, q = double.NaN;
            for (int i = 1; i <= 2; i++) foreach (var t in a[i]) { if (IsColor(t)) { if (i == 1) x = t.Col(where); else y = t.Col(where); } else { double k = t.k == VK.Num ? t.n : new Ctx().Calc(t).pct; if (i == 1) p = k; else q = k; } }
            if (double.IsNaN(p)) p = double.IsNaN(q) ? 50 : 100 - q; if (double.IsNaN(q)) q = 100 - p; double sum = p + q, w = q / sum, al = x.A + (y.A - x.A) * w; if (al <= 0) return new Color(0, 0, 0, 0);
            float M(float s, float t) => (float)((s * x.A * (1 - w) + t * y.A * w) / al); return new Color(M(x.R, y.R), M(x.G, y.G), M(x.B, y.B), (float)(al * Math.min(1, sum / 100)));
        }
        Dom.Warn($"색 {v} ({where})"); return new Color(0, 0, 0, 0);
    }

    // ---- 길이 계산 ----
    internal struct Num { public double px, pct, n; public bool len; }
    /// 길이를 계산할 때의 바탕
    internal struct Ctx
    {
        public double zoom, em, rem, vw, vh; public Document doc;
        public readonly Num Unit(V v)
        {
            double d = v.n;
            return v.s switch
            {
                "" => new Num { n = d }, "%" => new Num { pct = d, len = true }, "px" => L(d), "vw" => L(d * vw / 100), "vh" or "dvh" => L(d * vh / 100), "vmin" => L(d * Math.min(vw, vh) / 100), "vmax" => L(d * Math.max(vw, vh) / 100),
                "em" => L(d * em), "rem" => L(d * rem), "pt" => L(d * 4 / 3), "ch" => L(d * em * .5), "deg" => new Num { n = d }, "turn" => new Num { n = d * 360 }, "rad" => new Num { n = d * 180 / Math.PI }, "s" => new Num { n = d }, "ms" => new Num { n = d / 1000 }, "fr" => new Num { n = d }, _ => Bad(v),
            };
        }
        static Num Bad(V v) { Dom.Warn("단위 " + v); return default; }
        readonly Num L(double d) => new() { px = d * zoom, len = true };
        public readonly Num Calc(V v)
        {
            if (v.k == VK.Num) return Unit(v);
            if (v.k == VK.Func)
            {
                switch (v.s)
                {
                    case "calc" or "": { int i = 0; return Sum(v.a, ref i); }
                    case "min" or "max" or "clamp":
                    {
                        var a = Split(v.a); Num E(int k, in Ctx c) { int i = 0; return c.Sum(a[k], ref i); }
                        if (v.s == "clamp") { var lo = E(0, this); var x = E(1, this); var hi = E(2, this); return Less(lo, Less(x, hi) ? x : hi) ? (Less(x, hi) ? x : hi) : lo; }
                        var r = E(0, this); for (int k = 1; k < a.Count; k++) { var q = E(k, this); if (v.s == "min" ? Less(q, r) : Less(r, q)) r = q; } return r;
                    }
                    case "env": { int k = Array.IndexOf(SAFE, v.a[0].s); return new Num { px = (k < 0 || doc == null ? 0 : doc.safe[k]) * zoom, len = true }; }
                }
            }
            Dom.Warn("값 " + v); return default;
        }
        static readonly string[] SAFE = ["safe-area-inset-top", "safe-area-inset-right", "safe-area-inset-bottom", "safe-area-inset-left"];
        static bool Less(Num a, Num b) { if (a.pct != b.pct && (a.pct != 0 || b.pct != 0)) Dom.Warn("min/max 안에 % 와 px 섞임"); return a.px + a.pct + a.n < b.px + b.pct + b.n; }
        readonly Num Sum(V[] a, ref int i)
        {
            var r = Mul(a, ref i);
            while (i < a.Length && a[i].k == VK.Op && a[i].s is "+" or "-") { double s = a[i++].s == "+" ? 1 : -1; var q = Mul(a, ref i); r.px += q.px * s; r.pct += q.pct * s; r.n += q.n * s; r.len |= q.len; }
            return r;
        }
        readonly Num Mul(V[] a, ref int i)
        {
            var r = Calc(a[i++]);
            while (i < a.Length && (a[i].k == VK.Op && a[i].s == "*" || a[i].k == VK.Slash))
            {
                bool div = a[i++].k == VK.Slash; var q = Calc(a[i++]);
                if (div) { r.px /= q.n; r.pct /= q.n; r.n /= q.n; } else if (r.len) { r.px *= q.n; r.pct *= q.n; } else { r = new Num { px = q.px * r.n, pct = q.pct * r.n, n = q.n * r.n, len = q.len }; }
            }
            return r;
        }
        public readonly Len Len(V v)
        {
            if (v.k == VK.Ident) return v.s switch { "auto" => MechaScrap.Len.Auto, "none" => MechaScrap.Len.None, "min-content" => new Len(0, 0, MechaScrap.Len.MINC), "max-content" => new Len(0, 0, MechaScrap.Len.MAXC), _ => BadL(v) };
            var n = Calc(v); return new Len(n.px, n.pct);
        }
        static Len BadL(V v) { Dom.Warn("길이 " + v); return default; }
        public readonly double Number(V v) => Calc(v).n;
        public static bool IsLen(V v) => v.k == VK.Num || v.k == VK.Func && v.s is "calc" or "min" or "max" or "clamp" or "env" or "";
    }

    // ---- 선언과 규칙 읽기 ----
    static string Strip(string s) { if (!s.Contains("/*")) return s; var b = new StringBuilder(); int i = 0; while (true) { int a = s.IndexOf("/*", i, StringComparison.Ordinal); if (a < 0) { b.Append(s, i, s.Length - i); return b.ToString(); } b.Append(s, i, a - i); int e = s.IndexOf("*/", a + 2, StringComparison.Ordinal); if (e < 0) return b.ToString(); i = e + 2; } }
    // 괄호와 따옴표 밖에 있는 글자 찾기
    static int Out(string s, int i, string any) { int d = 0; for (; i < s.Length; i++) { char c = s[i]; if (c is '"' or '\'') { int e = s.IndexOf(c, i + 1); if (e < 0) return -1; i = e; continue; } if (d == 0 && any.Contains(c)) return i; if (c is '(' or '[') d++; else if (c is ')' or ']') d--; } return -1; }
    public static List<Decl> ParseDecls(string s)
    {
        var r = new List<Decl>(); int i = 0;
        while (i < s.Length)
        {
            int e = Out(s, i, ";"); if (e < 0) e = s.Length; var q = s[i..e]; i = e + 1; int c = q.IndexOf(':'); if (c < 0) continue;
            var n = q[..c].Trim(); var v = q[(c + 1)..].Trim(); bool imp = false; int b = v.LastIndexOf('!'); if (b >= 0 && v[(b + 1)..].Trim() == "important") { imp = true; v = v[..b].TrimEnd(); }
            r.Add(MakeDecl(n.StartsWith("--") ? n : n.ToLowerInvariant(), v, imp));
        }
        return r;
    }
    internal static Decl MakeDecl(string n, string v, bool imp) { bool hv = v.Contains("var("); return new Decl { name = n, value = v, important = imp, hasVar = hv, v = hv || n.StartsWith("--") ? null : Values(v) }; }
    static readonly List<Rule> rules = []; internal static readonly Dictionary<string, Keyframes> frames = [];
    static readonly Dictionary<string, List<Rule>> byId = [], byCls = [], byTag = []; static readonly List<Rule> any = []; static readonly HashSet<string> medias = [];
    static int order;
    /// 시트 더하기. ua: 브라우저 기본값 (항상 진다)
    public static void AddSheet(string text, bool ua = false) => Block(Strip(text), null, ua);
    static void Block(string s, string media, bool ua)
    {
        int i = 0;
        while (true)
        {
            int o = s.IndexOf('{', i); if (o < 0) return; var head = s[i..o].Trim(); int d = 1, e = o + 1;
            for (; e < s.Length && d > 0; e++) { char c = s[e]; if (c is '"' or '\'') { int z = s.IndexOf(c, e + 1); if (z > 0) e = z; } else if (c == '{') d++; else if (c == '}') d--; }
            var body = s[(o + 1)..(e - 1)]; i = e;
            if (head.StartsWith("@media")) { var m = head[6..].Trim(); medias.Add(m); Block(body, m, ua); continue; }
            if (head.StartsWith("@keyframes")) { Frames(head[10..].Trim(), body); continue; }
            if (head.StartsWith('@')) { Dom.Warn(head); continue; }
            var decls = ParseDecls(body).ToArray(); foreach (var q in decls) Known(q.name);
            foreach (var c in Selector(head).c)
            {
                var r = new Rule { sel = c, decls = decls, media = media, key = ((ulong)(ua ? 0 : 1) << 60) | ((ulong)c.spec << 24) | (uint)order++ }; rules.Add(r); Features(c);
                var p = c.parts[^1]; var (map, key) = p.id != null ? (byId, p.id) : p.cls.Length > 0 ? (byCls, p.cls[0]) : p.tag != null ? (byTag, p.tag) : (null, null);
                if (map == null) any.Add(r); else { if (!map.TryGetValue(key, out var l)) map[key] = l = []; l.Add(r); }
            }
        }
    }
    static void Frames(string name, string body)
    {
        var k = new Keyframes { name = name }; int i = 0;
        while (true)
        {
            int o = body.IndexOf('{', i); if (o < 0) break; int e = body.IndexOf('}', o); var d = ParseDecls(body[(o + 1)..e]).ToArray(); foreach (var q in d) Known(q.name);
            foreach (var h in body[i..o].Split(',')) { var t = h.Trim(); k.f.Add((t == "from" ? 0 : t == "to" ? 1 : double.Parse(t.TrimEnd('%')) / 100, d)); }
            i = e + 1;
        }
        k.f = k.f.OrderBy((q) => q.at).ToList(); frames[name] = k;
    }
    static readonly Dictionary<string, SelectorList> scache = [];
    public static SelectorList Selector(string s) { if (scache.TryGetValue(s, out var r)) return r; return scache[s] = new SelectorList { c = SelList(s, false) }; }
    static Complex[] SelList(string s, bool rel) { var l = new List<Complex>(); int i = 0; while (true) { int e = Out(s, i, ","); l.Add(One(s[i..(e < 0 ? s.Length : e)].Trim(), rel)); if (e < 0) return [.. l]; i = e + 1; } }
    static Complex One(string s, bool rel)
    {
        var parts = new List<Compound>(); var comb = new List<char>(); var r = new Complex(); int i = 0, n = s.Length; int a = 0, b = 0, c = 0;
        if (rel && n > 0 && s[0] is '>' or '+' or '~') { r.lead = s[0]; i = 1; while (s[i] == ' ') i++; }
        while (i < n)
        {
            var q = new Compound(); var cls = new List<string>(); var at = new List<(string, string, bool)>(); var ps = new List<Pseudo>();
            string Name() { int e = i; while (e < n && (char.IsLetterOrDigit(s[e]) || s[e] is '-' or '_')) e++; var w = s[i..e]; i = e; return w; }
            while (i < n && !char.IsWhiteSpace(s[i]) && s[i] is not ('>' or '+' or '~'))
            {
                char h = s[i];
                if (h == '*') i++;
                else if (h == '#') { i++; q.id = Name(); a++; }
                else if (h == '.') { i++; cls.Add(Name()); b++; }
                else if (h == '[') { int e = s.IndexOf(']', i); var t = s[(i + 1)..e]; int k = t.IndexOf('='); at.Add(k < 0 ? (t.Trim(), null, true) : (t[..k].Trim(), t[(k + 1)..].Trim().Trim('"', '\''), false)); b++; i = e + 1; }
                else if (h == ':')
                {
                    i++; bool el = s[i] == ':'; if (el) i++; var w = Name(); string arg = null; if (i < n && s[i] == '(') { int e = Close(s, i); arg = s[(i + 1)..e]; i = e + 1; }
                    if (el) { r.pseudo = w switch { "before" => 1, "after" => 2, _ => 9 }; c++; if (r.pseudo == 9) Dom.Warn("::" + w); continue; }
                    var p = new Pseudo { k = w switch { "root" => PC.Root, "hover" => PC.Hover, "active" => PC.Active, "focus" => PC.Focus, "focus-visible" => PC.FocusVisible, "empty" => PC.Empty, "first-child" => PC.First, "last-child" => PC.Last, "only-child" => PC.Only, "nth-child" => PC.Nth, "not" => PC.Not, "is" or "where" => PC.Is, "has" => PC.Has, _ => PC.Never } };
                    if (p.k == PC.Never) Dom.Warn(":" + w);
                    if (p.k is PC.Not or PC.Is or PC.Has) { p.sub = SelList(arg, p.k == PC.Has); if (w != "where") { int m = p.sub.Max((z) => z.spec); a += m >> 16; b += m >> 8 & 255; c += m & 255; } } else b++;
                    if (p.k == PC.Nth) { arg = arg.Replace(" ", ""); if (arg == "odd") { p.a = 2; p.b = 1; } else if (arg == "even") p.a = 2; else { int k = arg.IndexOf('n'); if (k < 0) p.b = int.Parse(arg); else { p.a = arg[..k] switch { "" or "+" => 1, "-" => -1, var z => int.Parse(z) }; p.b = k + 1 < arg.Length ? int.Parse(arg[(k + 1)..]) : 0; } } }
                    ps.Add(p);
                }
                else { q.tag = Name().ToLowerInvariant(); c++; if (q.tag == "") throw new FormatException("선택자 " + s); }
            }
            q.cls = [.. cls]; q.attrs = [.. at]; q.ps = [.. ps]; parts.Add(q);
            char k2 = '\0'; while (i < n && (char.IsWhiteSpace(s[i]) || s[i] is '>' or '+' or '~')) { if (!char.IsWhiteSpace(s[i])) k2 = s[i]; else if (k2 == '\0') k2 = ' '; i++; }
            if (i < n) comb.Add(k2);
        }
        r.parts = [.. parts]; r.comb = [.. comb]; r.spec = a << 16 | b << 8 | c; return r;
    }
    static int Close(string s, int i) { int d = 0; for (; i < s.Length; i++) { if (s[i] == '(') d++; else if (s[i] == ')' && --d == 0) return i; } return s.Length - 1; }

    // ---- 무엇이 바뀌면 무엇을 다시 계산하나 ----
    internal const int SELF = 1, DESC = 2, SIB = 4, HAS = 8;
    static readonly Dictionary<string, int> fcls = [], fattr = []; internal static readonly List<Compound> emptyC = [], hoverC = [], activeC = [], focusC = []; internal static readonly List<Pseudo> has = [];
    internal static int ClsFeat(string c) => fcls.GetValueOrDefault(c); internal static int AttrFeat(string c) => fattr.GetValueOrDefault(c);
    static void Features(Complex c, int up = 0)
    {
        for (int i = 0; i < c.parts.Length; i++)
        {
            int f = up; if (i == c.parts.Length - 1) f |= up == 0 ? SELF : 0; else for (int j = i; j < c.comb.Length; j++) f |= c.comb[j] is '+' or '~' ? SIB : DESC;
            Feat(c.parts[i], f);
        }
    }
    static void Feat(Compound q, int f)
    {
        foreach (var k in q.cls) fcls[k] = ClsFeat(k) | f; foreach (var k in q.attrs) fattr[k.n] = AttrFeat(k.n) | f; if (q.id != null) fattr["id"] = AttrFeat("id") | f;
        foreach (var p in q.ps)
        {
            if (p.k == PC.Empty) emptyC.Add(q); if (p.k == PC.Hover) hoverC.Add(q); if (p.k == PC.Active) activeC.Add(q); if (p.k is PC.Focus or PC.FocusVisible) focusC.Add(q);
            if (p.sub == null) continue; if (p.k == PC.Has && p.sub[0].lead == ' ') has.Add(p);
            foreach (var s in p.sub) Features(s, p.k == PC.Has ? HAS : f);
        }
    }

    // ---- 화면 조건 ----
    /// (pointer: coarse) and (max-height: 345px) ...
    public static bool Media(string q, Document d)
    {
        foreach (var part in q.Split(','))
        {
            bool ok = true;
            foreach (var t0 in part.Split(" and "))
            {
                var t = t0.Trim().TrimStart('(').TrimEnd(')'); if (t is "screen" or "all") continue; int c = t.IndexOf(':'); var k = c < 0 ? t : t[..c].Trim(); var v = c < 0 ? "" : t[(c + 1)..].Trim();
                double px() => double.Parse(v.Replace("px", ""));
                ok &= k switch { "pointer" => (v == "coarse") == d.coarse, "hover" => (v == "none") == d.coarse, "max-width" => d.vw <= px(), "min-width" => d.vw >= px(), "max-height" => d.vh <= px(), "min-height" => d.vh >= px(), "orientation" => (v == "portrait") == (d.vh >= d.vw), "prefers-reduced-motion" => (v == "reduce") == d.reducedMotion, _ => Bad(k) };
            }
            if (ok) return true;
        }
        return false;
        static bool Bad(string k) { Dom.Warn("@media " + k); return false; }
    }
    /// 화면이 바뀌었을 때. 켜고 꺼진 규칙이 있으면 true
    internal static bool Remedia(Document d) { var on = new Dictionary<string, bool>(); foreach (var m in medias) on[m] = Media(m, d); bool ch = false; foreach (var r in rules) if (r.media != null) { bool v = on[r.media]; if (v != r.on) { r.on = v; ch = true; } } return ch; }

    // ---- 고르기 ----
    internal static void Match(Element e, List<Rule>[] o)
    {
        foreach (var l in o) l.Clear();
        void Try(List<Rule> l) { foreach (var r in l) if (r.on && r.sel.pseudo < 3 && r.sel.Match(e)) o[r.sel.pseudo].Add(r); }
        Try(any); if (byTag.TryGetValue(e.tag, out var a)) Try(a); if (e.id != "" && byId.TryGetValue(e.id, out a)) Try(a); foreach (var c in e.cls) if (byCls.TryGetValue(c, out a)) Try(a);
        foreach (var l in o) if (l.Count > 1) l.Sort(static (x, y) => x.key.CompareTo(y.key));
    }

    /// 브라우저 기본 모양 중 이 화면에 걸리는 것
    internal const string UA = """
        html, body, div, section, p, h1, h2, h3, ul, li { display: block } li { display: list-item } style, script, title, meta, link { display: none } [hidden] { display: none }
        h1, h2, h3, b, strong { font-weight: 700 } h1 { font-size: 2em; margin: .67em 0 } h2 { font-size: 1.5em; margin: .83em 0 } h3 { font-size: 1.17em; margin: 1em 0 } p { margin: 1em 0 } ul { margin: 1em 0; padding-left: 40px }
        small { font-size: smaller } u { text-decoration: underline } a[href] { color: #9e9eff; text-decoration: underline; cursor: pointer } kbd { font-family: monospace }
        button { display: inline-block; box-sizing: border-box; text-align: center; cursor: default; padding: 1px 6px; border: 2px solid #888; background: #6b6b6b; color: #fff; font-size: 13.3333px; text-shadow: none; line-height: normal }
        textarea { display: inline-block; font-family: monospace; font-size: 13.3333px; line-height: normal; white-space: pre-wrap; border: 1px solid #858585; padding: 2px; background: #3b3b3b; color: #fff; cursor: text; text-shadow: none; text-align: start }
        input { display: inline-block } canvas, img, svg { display: inline }
        """;
}
