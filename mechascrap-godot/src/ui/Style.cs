// 스타일 계산: 규칙 + 인라인 → Cs, 바뀐 요소만 다시. transition / animation 은 계산된 값 위에 덧입힌다
//  클래스나 속성이 바뀌면 그 이름이 선택자 어디에 나오는지 (자기/자손/형제/:has) 보고 필요한 곳만 다시 고른다
using Godot;

namespace MechaScrap;

public static partial class Css
{
    static readonly HashSet<string> IGNORE = ["-webkit-font-smoothing", "-webkit-tap-highlight-color", "-webkit-user-select", "user-select", "color-scheme", "font-smooth", "font-style", "font-weight", "text-rendering", "touch-action", "letter-spacing", "scrollbar-gutter", "will-change", "src", "font-display"];
    static readonly HashSet<string> KNOWN = [.. ("align-content align-items align-self animation animation-delay background background-color border border-block border-bottom border-bottom-width border-color border-left border-radius border-right border-top border-top-color border-width bottom box-shadow box-sizing clip-path color content cursor display filter flex flex-basis flex-direction flex-grow flex-shrink flex-wrap "
        + "font font-family font-size gap column-gap row-gap grid-area grid-column grid-row grid-template grid-template-columns grid-template-rows height image-rendering inset justify-content justify-items justify-self left line-height margin margin-bottom margin-left margin-right margin-top max-height max-width min-height min-width object-fit opacity order outline outline-offset overflow overflow-x overflow-y "
        + "padding padding-bottom padding-inline padding-left padding-right padding-top place-content place-items pointer-events position resize right scrollbar-color scrollbar-width text-align text-decoration text-overflow text-shadow text-underline-offset top transform transform-origin transition translate font-variant-numeric visibility white-space width word-break z-index zoom").Split(' ')];
    internal static void Known(string n) { if (!n.StartsWith("--") && !KNOWN.Contains(n) && !IGNORE.Contains(n)) Dom.Warn("속성 " + n); }
    static void Bad(string p, V[] v) => Dom.Warn($"{p}: {string.Join(' ', (object[])v)}");

    /// 계산에 쓰는 바탕
    internal struct Env { public Cs c, p; public Element e; public Ctx x; public string bad; }

    /// var() 바꿔 넣기
    internal static string Subst(string s, Vars vars, int depth = 0)
    {
        int i = s.IndexOf("var(", StringComparison.Ordinal); if (i < 0) return s; if (depth > 20) return "";
        var b = new System.Text.StringBuilder(); int a = 0;
        while (i >= 0)
        {
            b.Append(s, a, i - a); int e = Close(s, i + 3), c = Out(s[(i + 4)..e], 0, ","); var name = (c < 0 ? s[(i + 4)..e] : s[(i + 4)..(i + 4 + c)]).Trim();
            var v = vars?.Get(name); if (v == null) { if (c < 0) return null; v = Subst(s[(i + 5 + c)..e].Trim(), vars, depth + 1); } else if (v.Contains("var(")) v = Subst(v, vars, depth + 1);
            if (v == null) return null;
            b.Append(v); a = e + 1; i = s.IndexOf("var(", a, StringComparison.Ordinal);
        }
        b.Append(s, a, s.Length - a); return b.ToString();
    }
    static List<Decl> cas;
    static void Cascade(List<Rule> rules, Decl[] inline, List<Decl> o)
    {
        o.Clear();
        foreach (var r in rules) foreach (var d in r.decls) if (!d.important) o.Add(d); if (inline != null) foreach (var d in inline) if (!d.important) o.Add(d);
        foreach (var r in rules) foreach (var d in r.decls) if (d.important) o.Add(d); if (inline != null) foreach (var d in inline) if (d.important) o.Add(d);
    }
    internal static Cs Compute(Element e, Cs p, List<Rule> rules, Decl[] inline, Document doc, Cs old)
    {
        var c = Cs.From(p); var o = cas ??= []; Cascade(rules, inline, o);
        if (p == null) c.zoom = doc.dpr;
        Dictionary<string, string> own = null; foreach (var d in o) if (d.name.StartsWith("--")) (own ??= [])[d.name] = d.value;
        if (own != null)
        {
            var nv = new Vars { up = p?.vars, own = own }; foreach (var k in own.Keys.ToArray()) { var v = own[k]; if (v.Contains("var(")) { v = Subst(v, nv); if (v == null) own.Remove(k); else own[k] = v; } }
            // 값이 그대로면 예전 것을 계속 써서 자식을 다시 계산하지 않게
            c.vars = old?.vars is { own: not null } ov && ov.up == nv.up && ov.own.Count == own.Count && own.All((q) => ov.own.TryGetValue(q.Key, out var z) && z == q.Value) ? ov : nv;
        }
        var env = new Env { c = c, p = p, e = e, x = new Ctx { vw = doc.vw, vh = doc.vh, doc = doc, rem = 16 } };
        foreach (var d in o) if (d.name == "zoom") Set(ref env, d);
        env.x.zoom = 1; env.x.em = p?.fontSize ?? 16; foreach (var d in o) if (d.name is "font" or "font-size" or "font-family" or "line-height") Set(ref env, d);
        env.x.em = c.fontSize; foreach (var d in o) if (d.name is "color") Set(ref env, d);
        env.x.zoom = c.zoom; foreach (var d in o) if (d.name[0] != '-' && d.name is not ("zoom" or "font" or "font-size" or "font-family" or "color" or "line-height")) Set(ref env, d);
        // 칸 안의 것과 띄운 것은 블록이 된다
        if (e.tag is "img" or "svg" or "canvas" && c.display == Disp.Inline) c.display = Disp.InlineBlock;
        if (c.abs || p != null && e.parent is { } q && InGrid(q) || p == null) c.display = c.display switch { Disp.Inline or Disp.InlineBlock => Disp.Block, Disp.InlineFlex => Disp.Flex, Disp.InlineGrid => Disp.Grid, var z => z };
        return c;
    }
    // 매 프레임 바뀌는 단순한 값은 (막대 길이, 표식 자리) 전체를 다시 계산하지 않고 그 값만 갈아 넣는다
    internal static readonly HashSet<string> SIMPLE = ["width", "height", "left", "top", "right", "bottom", "transform", "translate", "opacity"];
    internal static Cs Quick(Element e, Cs p, List<string> names, List<Rule> rules, Document doc)
    {
        foreach (var r in rules) foreach (var d in r.decls) if (d.important && names.Contains(d.name)) return null;
        var c = e.baseCs.Clone(); var env = new Env { c = c, p = p, e = e, x = new Ctx { vw = doc.vw, vh = doc.vh, doc = doc, rem = 16 } }; env.x.zoom = c.zoom; env.x.em = c.fontSize;
        foreach (var n in names) Set(ref env, MakeDecl(n, e.StyleOrNull.d[n].v, false)); return c;
    }
    static bool InGrid(Element q) { while (q != null && q.cs != null && q.cs.display == Disp.Contents) q = q.parent; return q?.cs != null && (q.cs.isFlex || q.cs.isGrid); }
    static void Set(ref Env env, Decl d)
    {
        var v = d.v; if (d.hasVar) { var s = Subst(d.value, env.c.vars); if (s == null) return; v = Values(s); }
        if (v.Length == 0) return;
        try { Apply(ref env, d.name, v); } catch (Exception x) when (x is IndexOutOfRangeException or ArgumentException) { Bad(d.name, v); }
    }
    static Color C(ref Env e, V v) { var c = v.Col(""); return c.R < 0 ? e.c.color : c; }
    static float Border(double w) => w <= 0 ? 0 : (float)Math.max(1, System.Math.Floor(w + 1e-6));
    static void Sides(ref Env e, V[] v, Action<Cs, Len> t, Action<Cs, Len> r, Action<Cs, Len> b, Action<Cs, Len> l)
    {
        var a = e.x.Len(v[0]); var q = v.Length > 1 ? e.x.Len(v[1]) : a; var z = v.Length > 2 ? e.x.Len(v[2]) : a; var w = v.Length > 3 ? e.x.Len(v[3]) : q;
        t(e.c, a); r(e.c, q); b(e.c, z); l(e.c, w);
    }
    static Al Align(string p, V v) => v.s switch { "normal" => Al.Normal, "auto" => Al.Auto, "start" or "flex-start" => Al.Start, "end" or "flex-end" => Al.End, "center" => Al.Center, "stretch" => Al.Stretch, "space-between" => Al.Between, "space-around" => Al.Around, "space-evenly" => Al.Evenly, "left" => Al.Left, "right" => Al.Right, _ => BadAl(p, v) };
    static Al BadAl(string p, V v) { Bad(p, [v]); return Al.Normal; }
    static double Sec(V v) => v.s == "ms" ? v.n / 1000 : v.n;
    static bool IsTime(V v) => v.k == VK.Num && v.s is "s" or "ms";
    static Timing Tf(V v)
    {
        if (v.k == VK.Ident) switch (v.s) { case "linear": return Timing.Linear; case "ease": return Timing.Ease; case "ease-in": return new Timing { x1 = .42, x2 = 1, y2 = 1 }; case "ease-out": return new Timing { x2 = .58, y2 = 1 }; case "ease-in-out": return new Timing { x1 = .42, x2 = .58, y2 = 1 }; case "step-end": return new Timing { steps = 1 }; case "step-start": return new Timing { steps = 1, start = true }; }
        if (v.F("steps")) return new Timing { steps = (int)v.a[0].n, start = v.a.Length > 2 && v.a[2].s is "start" or "jump-start" };
        if (v.F("cubic-bezier")) return new Timing { x1 = v.a[0].n, y1 = v.a[2].n, x2 = v.a[4].n, y2 = v.a[6].n };
        return null;
    }
    static GridPos Gp(V[] v) { if (v.Length == 0 || v[0].Is("auto")) return default; if (v[0].Is("span")) return new GridPos { span = (int)v[1].n }; return new GridPos { line = (int)v[0].n }; }
    static List<V[]> Slash(V[] v) { var r = new List<V[]>(); int a = 0; for (int i = 0; i <= v.Length; i++) if (i == v.Length || v[i].k == VK.Slash) { r.Add(v[a..i]); a = i + 1; } return r; }
    static GTrack Tk(ref Env e, V v)
    {
        if (v.k == VK.Num && v.s == "fr") return new GTrack { min = Len.Auto, max = new Len(v.n, 0, Len.FR) };
        if (v.F("minmax")) { var a = v.a; return new GTrack { min = e.x.Len(a[0]), max = a[2].k == VK.Num && a[2].s == "fr" ? new Len(a[2].n, 0, Len.FR) : e.x.Len(a[2]) }; }
        var l = e.x.Len(v); return new GTrack { min = l, max = l };
    }
    static TrackList Tl(ref Env e, V[] v)
    {
        if (v[0].Is("none")) return null; var r = new TrackList(); var t = new List<GTrack>();
        foreach (var q in v) { if (q.F("repeat")) { var l = new List<GTrack>(); for (int i = 2; i < q.a.Length; i++) l.Add(Tk(ref e, q.a[i])); if (q.a[0].k == VK.Num) for (int i = 0; i < (int)q.a[0].n; i++) t.AddRange(l); else { r.rep = [.. l]; r.at = t.Count; } } else t.Add(Tk(ref e, q)); }
        r.t = [.. t]; return r;
    }
    static Shadow[] Shadows(ref Env e, V[] v, bool text)
    {
        if (v[0].Is("none")) return []; var l = Split(v); var r = new Shadow[l.Count];
        for (int i = 0; i < r.Length; i++)
        {
            var s = new Shadow { c = e.c.color }; int n = 0;
            foreach (var q in l[i]) { if (q.Is("inset")) s.inset = true; else if (IsColor(q)) s.c = C(ref e, q); else { float d = (float)e.x.Calc(q).px; switch (n++) { case 0: s.x = d; break; case 1: s.y = d; break; case 2: s.blur = d; break; case 3: s.spread = d; break; } } }
            if (s.blur != 0) Bad(text ? "text-shadow 흐림" : "box-shadow 흐림", l[i]); r[i] = s;
        }
        return r;
    }
    static Len[] Clip(ref Env e, V[] v)
    {
        if (v[0].Is("none")) return null; if (!v[0].F("inset")) { Bad("clip-path", v); return null; }
        var a = v[0].a; var t = e.x.Len(a[0]); var r = a.Length > 1 ? e.x.Len(a[1]) : t; var b = a.Length > 2 ? e.x.Len(a[2]) : t; return [t, r, b, a.Length > 3 ? e.x.Len(a[3]) : r];
    }
    static Xf[] Transform(ref Env e, V[] v)
    {
        if (v[0].Is("none")) return null; var r = new List<Xf>();
        foreach (var q in v)
        {
            var a = Split(q.a); double N(int i, ref Env e) => i < a.Count ? e.x.Calc(a[i][0]).n : 0;
            switch (q.s)
            {
                case "translate": r.Add(new Xf { f = "t", x = e.x.Len(a[0][0]), y = a.Count > 1 ? e.x.Len(a[1][0]) : default }); break;
                case "translateX": case "translatex": r.Add(new Xf { f = "t", x = e.x.Len(a[0][0]) }); break;
                case "translateY": case "translatey": r.Add(new Xf { f = "t", y = e.x.Len(a[0][0]) }); break;
                case "rotate": r.Add(new Xf { f = "r", a = N(0, ref e) * Math.PI / 180 }); break;
                case "scale": r.Add(new Xf { f = "s", a = N(0, ref e), b = a.Count > 1 ? N(1, ref e) : N(0, ref e) }); break;
                default: Bad("transform", [q]); break;
            }
        }
        return [.. r];
    }
    static void Background(ref Env e, V[] v)
    {
        var c = e.c; c.bg = new Color(0, 0, 0, 0); c.bgImg = null; if (v.Length == 1 && (v[0].Is("none") || IsColor(v[0]))) { if (!v[0].Is("none")) c.bg = C(ref e, v[0]); return; }
        var ls = Split(v); var r = new List<BgLayer>();
        foreach (var l in ls)
        {
            BgLayer b = null; var pos = new List<Len>(); var size = new List<Len>(); bool sl = false, nr = false;
            foreach (var q in l)
            {
                if (IsColor(q)) c.bg = C(ref e, q); else if (q.k == VK.Slash) sl = true; else if (Ctx.IsLen(q)) (sl ? size : pos).Add(e.x.Len(q)); else if (q.Is("no-repeat")) nr = true;
                else if (q.k == VK.Url) b = new BgLayer { url = q.s };
                else if (q.k == VK.Func && q.s.EndsWith("gradient")) b = Gradient(ref e, q);
                else if (!q.Is("none")) Bad("background", [q]);
            }
            if (b == null) continue; b.norepeat = nr; if (pos.Count > 0) { b.posX = pos[0]; b.posY = pos.Count > 1 ? pos[1] : new Len(0, 50); } if (size.Count > 0) { b.sizeX = size[0]; b.sizeY = size.Count > 1 ? size[1] : Len.Auto; }
            b.key = string.Join(' ', (object[])l) + "|" + c.zoom + "|" + (b.url == null ? c.color.ToRgba32() : 0); r.Add(b);
        }
        if (r.Count > 0) c.bgImg = [.. r];
    }
    static BgLayer Gradient(ref Env e, V q)
    {
        var a = Split(q.a); var b = new BgLayer { angle = 180, linear = q.s.EndsWith("linear-gradient"), radial = q.s.EndsWith("radial-gradient"), repeat = q.s.StartsWith("repeating") }; int i = 0; var st = new List<Stop>();
        if (b.linear && a[0].Length == 1 && a[0][0].k == VK.Num) { b.angle = e.x.Calc(a[0][0]).n; i = 1; }
        else if (b.linear && a[0][0].Is("to")) { b.angle = a[0][1].s switch { "top" => 0, "right" => 90, "bottom" => 180, _ => 270 }; i = 1; }
        else if (b.radial && a[0][0].k == VK.Ident && !IsColor(a[0][0])) { if (string.Join(' ', (object[])a[0]) != "ellipse at center") Bad("radial-gradient", a[0]); i = 1; }
        for (; i < a.Count; i++)
        {
            Color col = default; int n = 0; foreach (var z in a[i]) if (IsColor(z)) col = C(ref e, z);
            foreach (var z in a[i]) if (!IsColor(z)) { st.Add(new Stop { c = col, at = e.x.Len(z), has = true }); n++; }
            if (n == 0) st.Add(new Stop { c = col });
        }
        b.stops = [.. st]; return b;
    }
    // 필터 사슬이 모든 색을 한 색으로 만드는 경우 (brightness(0) 으로 시작) 만 쓰인다 → 그 색으로 칠한 그림자 그림
    static Color? Filter(V[] v)
    {
        if (v[0].Is("none")) return null; if (!v[0].F("brightness") || v[0].a[0].n != 0) { Bad("filter", v); return null; }
        double r = 0, g = 0, b = 0;
        void M(double a0, double a1, double a2, double b0, double b1, double b2, double c0, double c1, double c2) { double x = a0 * r + a1 * g + a2 * b, y = b0 * r + b1 * g + b2 * b, z = c0 * r + c1 * g + c2 * b; r = System.Math.Clamp(x, 0, 1); g = System.Math.Clamp(y, 0, 1); b = System.Math.Clamp(z, 0, 1); }
        for (int i = 1; i < v.Length; i++)
        {
            double k = v[i].a.Length > 0 ? v[i].a[0].n : 1;
            switch (v[i].s)
            {
                case "brightness": r = Math.min(1, r * k); g = Math.min(1, g * k); b = Math.min(1, b * k); break;
                case "invert": r = k + r * (1 - 2 * k); g = k + g * (1 - 2 * k); b = k + b * (1 - 2 * k); break;
                case "sepia": { double q = 1 - Math.min(1, k); M(.393 + .607 * q, .769 - .769 * q, .189 - .189 * q, .349 - .349 * q, .686 + .314 * q, .168 - .168 * q, .272 - .272 * q, .534 - .534 * q, .131 + .869 * q); break; }
                case "saturate": M(.213 + .787 * k, .715 - .715 * k, .072 - .072 * k, .213 - .213 * k, .715 + .285 * k, .072 - .072 * k, .213 - .213 * k, .715 - .715 * k, .072 + .928 * k); break;
                case "hue-rotate": { double c = Math.cos(k * Math.PI / 180), s = Math.sin(k * Math.PI / 180); M(.213 + c * .787 - s * .213, .715 - c * .715 - s * .715, .072 - c * .072 + s * .928, .213 - c * .213 + s * .143, .715 + c * .285 + s * .140, .072 - c * .072 - s * .283, .213 - c * .213 - s * .787, .715 - c * .715 + s * .715, .072 + c * .928 + s * .072); break; }
                default: Bad("filter", [v[i]]); break;
            }
        }
        return new Color((float)r, (float)g, (float)b);
    }
    static void BorderSide(ref Env e, string p, V[] v, int mask)
    {
        float w = 0; Color c = e.c.color; bool line = false, hasW = false; foreach (var q in v) { if (Ctx.IsLen(q)) { w = Border(e.x.Calc(q).px); hasW = true; } else if (q.Is("solid")) line = true; else if (q.Is("none")) line = false; else if (IsColor(q)) c = C(ref e, q); else Bad(p, [q]); }
        if (!hasW && line) w = Border(3 * e.x.zoom); if (!line) w = 0; byte s = (byte)(line ? 1 : 0); var o = e.c;
        if ((mask & 1) != 0) { o.bt = w; o.bct = c; o.bst = s; } if ((mask & 2) != 0) { o.br = w; o.bcr = c; o.bsr = s; } if ((mask & 4) != 0) { o.bb = w; o.bcb = c; o.bsb = s; } if ((mask & 8) != 0) { o.bl = w; o.bcl = c; o.bsl = s; }
    }
    static void Overflow(Cs c, V v) { if (v.s is "auto" or "scroll") c.scrollY = true; else if (v.s is "hidden" or "clip") { c.clip = true; } }

    internal static void Apply(ref Env e, string p, V[] v)
    {
        var c = e.c; var f = v[0]; var par = e.p;
        if (f.Is("inherit") && v.Length == 1) { switch (p) { case "color": c.color = par.color; return; case "font": c.font = par.font; c.fontSize = par.fontSize; c.lh = par.lh; c.lhPx = par.lhPx; return; case "font-size": c.fontSize = par.fontSize; return; case "background": c.bg = par.bg; return; default: Bad(p, v); return; } }
        switch (p)
        {
            case "zoom": c.zoom = (par?.zoom ?? e.x.doc.dpr) * f.n; break;
            case "font":
            {
                int i = 0; while (i < v.Length && !Ctx.IsLen(v[i]) || i < v.Length && v[i].k == VK.Num && v[i].s == "") i++;
                c.fontSize = e.x.Calc(v[i++]).px; c.lh = c.lhPx = double.NaN; if (i < v.Length && v[i].k == VK.Slash) { i++; Lh(ref e, v[i++], c.fontSize); }
                c.font = FontSet.For(string.Join(' ', (object[])v[i..])); break;
            }
            case "font-size": { if (f.k == VK.Ident) c.fontSize = f.s == "smaller" ? e.x.em / 1.2 : e.x.em; else { var n = e.x.Calc(f); c.fontSize = n.px + n.pct * e.x.em / 100; } break; }
            case "font-family": c.font = FontSet.For(string.Join(' ', (object[])v)); break;
            case "line-height": Lh(ref e, f, c.fontSize); break;
            case "color": { var q = f.Col(p); if (q.R >= 0) c.color = q; else if (par != null) c.color = par.color; break; }
            case "display": c.display = f.s switch { "none" => Disp.None, "block" => Disp.Block, "inline" => Disp.Inline, "inline-block" => Disp.InlineBlock, "flex" => Disp.Flex, "inline-flex" => Disp.InlineFlex, "grid" => Disp.Grid, "inline-grid" => Disp.InlineGrid, "contents" => Disp.Contents, "list-item" => Disp.ListItem, _ => Disp.Block }; break;
            case "position": c.position = f.s switch { "relative" => Pos.Relative, "absolute" => Pos.Absolute, "fixed" => Pos.Fixed, _ => Pos.Static }; break;
            case "left": c.left = e.x.Len(f); break; case "right": c.right = e.x.Len(f); break; case "top": c.top = e.x.Len(f); break; case "bottom": c.bottom = e.x.Len(f); break;
            case "inset": Sides(ref e, v, (c, l) => c.top = l, (c, l) => c.right = l, (c, l) => c.bottom = l, (c, l) => c.left = l); break;
            case "width": c.width = e.x.Len(f); break; case "height": c.height = e.x.Len(f); break;
            case "min-width": c.minW = e.x.Len(f); break; case "min-height": c.minH = e.x.Len(f); break; case "max-width": c.maxW = e.x.Len(f); break; case "max-height": c.maxH = e.x.Len(f); break;
            case "margin": Sides(ref e, v, (c, l) => c.mt = l, (c, l) => c.mr = l, (c, l) => c.mb = l, (c, l) => c.ml = l); break;
            case "margin-top": c.mt = e.x.Len(f); break; case "margin-right": c.mr = e.x.Len(f); break; case "margin-bottom": c.mb = e.x.Len(f); break; case "margin-left": c.ml = e.x.Len(f); break;
            case "padding": Sides(ref e, v, (c, l) => c.pt = l, (c, l) => c.pr = l, (c, l) => c.pb = l, (c, l) => c.pl = l); break;
            case "padding-top": c.pt = e.x.Len(f); break; case "padding-right": c.pr = e.x.Len(f); break; case "padding-bottom": c.pb = e.x.Len(f); break; case "padding-left": c.pl = e.x.Len(f); break;
            case "padding-inline": c.pl = e.x.Len(f); c.pr = e.x.Len(v[^1]); break;
            case "border": BorderSide(ref e, p, v, 15); break; case "border-top": BorderSide(ref e, p, v, 1); break; case "border-right": BorderSide(ref e, p, v, 2); break; case "border-bottom": BorderSide(ref e, p, v, 4); break; case "border-left": BorderSide(ref e, p, v, 8); break; case "border-block": BorderSide(ref e, p, v, 5); break;
            case "border-width": { float W(int i, ref Env e) => Border(e.x.Calc(v[i]).px); int n = v.Length; float t = W(0, ref e), r = n > 1 ? W(1, ref e) : t, b = n > 2 ? W(2, ref e) : t, l = n > 3 ? W(3, ref e) : r; c.bt = c.bst == 0 ? 0 : t; c.br = c.bsr == 0 ? 0 : r; c.bb = c.bsb == 0 ? 0 : b; c.bl = c.bsl == 0 ? 0 : l; break; }
            case "border-bottom-width": c.bb = c.bsb == 0 ? 0 : Border(e.x.Calc(f).px); break;
            case "border-color": c.bct = c.bcr = c.bcb = c.bcl = C(ref e, f); break; case "border-top-color": c.bct = C(ref e, f); break;
            case "border-radius": c.radius = e.x.Len(f); break;
            case "box-sizing": c.borderBox = f.s == "border-box"; break;
            case "overflow": c.clip = c.scrollY = false; Overflow(c, f); break;
            case "overflow-x": if (f.s != "hidden") Bad(p, v); c.clip = true; break;
            case "overflow-y": c.scrollY = false; if (f.s != "auto") Bad(p, v); Overflow(c, f); break;
            case "scrollbar-width": c.noScrollbar = f.s == "none"; break; case "scrollbar-color": c.thumb = C(ref e, f); break;
            case "flex":
                if (f.Is("none")) { c.grow = c.shrink = 0; c.basis = Len.Auto; break; }
                if (f.Is("auto")) { c.grow = c.shrink = 1; c.basis = Len.Auto; break; }
                { int n = 0; c.grow = c.shrink = 1; c.basis = Len.Zero; foreach (var q in v) if (q.k == VK.Num && q.s == "" && n < 2) { if (n++ == 0) c.grow = q.n; else c.shrink = q.n; } else c.basis = e.x.Len(q); }
                break;
            case "flex-grow": c.grow = f.n; break; case "flex-shrink": c.shrink = f.n; break; case "flex-basis": c.basis = e.x.Len(f); break;
            case "flex-direction": c.column = f.s == "column"; if (f.s is not ("row" or "column")) Bad(p, v); break;
            case "flex-wrap": c.wrap = f.s == "wrap"; break; case "order": c.order = (int)f.n; break;
            case "align-items": c.alignItems = Align(p, f); break; case "align-self": c.alignSelf = Align(p, f); break; case "align-content": c.alignContent = Align(p, f); break;
            case "justify-content": c.justifyContent = Align(p, f); break; case "justify-items": c.justifyItems = Align(p, f); break; case "justify-self": c.justifySelf = Align(p, f); break;
            case "place-items": c.alignItems = Align(p, f); c.justifyItems = Align(p, v[^1]); break; case "place-content": c.alignContent = Align(p, f); c.justifyContent = Align(p, v[^1]); break;
            case "gap": c.gapR = e.x.Len(f); c.gapC = e.x.Len(v[^1]); break; case "row-gap": c.gapR = e.x.Len(f); break; case "column-gap": c.gapC = e.x.Len(f); break;
            case "grid-template-columns": c.cols = Tl(ref e, v); break; case "grid-template-rows": c.rows = Tl(ref e, v); break;
            case "grid-template": { var s = Slash(v); c.rows = Tl(ref e, s[0]); c.cols = s.Count > 1 ? Tl(ref e, s[1]) : null; break; }
            case "grid-column": { var s = Slash(v); c.c0 = Gp(s[0]); c.c1 = s.Count > 1 ? Gp(s[1]) : default; break; }
            case "grid-row": { var s = Slash(v); c.r0 = Gp(s[0]); c.r1 = s.Count > 1 ? Gp(s[1]) : default; break; }
            case "z-index": c.zIndex = f.Is("auto") ? null : (int)f.n; break;
            case "opacity": c.opacity = System.Math.Clamp(e.x.Calc(f).n + e.x.Calc(f).pct / 100, 0, 1); break;
            case "transform": c.transform = Transform(ref e, v); break;
            case "translate": c.hasTr = !f.Is("none"); if (c.hasTr) { c.trX = e.x.Len(f); c.trY = v.Length > 1 ? e.x.Len(v[1]) : default; } else c.trX = c.trY = default; break;
            case "transform-origin": { static V O(V q) => q.k != VK.Ident ? q : new V { k = VK.Num, s = "%", n = q.s is "left" or "top" ? 0 : q.s == "center" ? 50 : 100 }; c.orX = e.x.Len(O(f)); c.orY = v.Length > 1 ? e.x.Len(O(v[1])) : new Len(0, 50); break; }
            case "clip-path": c.clipPath = Clip(ref e, v); break;
            case "background": Background(ref e, v); break; case "background-color": c.bg = C(ref e, f); break;
            case "box-shadow": c.boxShadow = Shadows(ref e, v, false); break; case "text-shadow": e.x.zoom = 1; c.textShadow = Shadows(ref e, v, true); e.x.zoom = c.zoom; break;
            case "outline": { c.outline = 0; bool line = false; foreach (var q in v) if (Ctx.IsLen(q)) c.outline = Border(e.x.Calc(q).px); else if (q.Is("solid")) line = true; else if (q.Is("none")) line = false; else c.outColor = C(ref e, q); if (!line) c.outline = 0; break; }
            case "outline-offset": c.outOff = (float)e.x.Calc(f).px; break;
            case "object-fit": c.contain = f.s == "contain"; if (f.s is not ("contain" or "fill")) Bad(p, v); break;
            case "image-rendering": c.pixelated = f.s is "pixelated" or "crisp-edges"; break;
            case "filter": c.flat = Filter(v); break;
            case "text-decoration": c.underline = f.s == "underline"; break; case "text-underline-offset": c.ulOffset = f.Is("auto") ? float.NaN : (float)(e.x.Calc(f).px / e.x.zoom); break;
            case "text-align": c.textAlign = Align(p, f); break; case "text-overflow": c.ellipsis = f.s == "ellipsis"; break;
            case "white-space": c.nowrap = f.s is "nowrap" or "pre"; c.pre = f.s is "pre" or "pre-wrap"; c.preLine = f.s is "pre-line" or "pre" or "pre-wrap"; if (f.s is not ("normal" or "nowrap" or "pre" or "pre-line" or "pre-wrap")) Bad(p, v); break;
            case "word-break": c.keepAll = f.s == "keep-all"; c.breakAll = f.s == "break-all"; break;
            case "font-variant-numeric": c.tnum = f.s == "tabular-nums"; break;
            case "visibility": c.hiddenVis = f.s == "hidden"; break; case "pointer-events": c.noEvents = f.s == "none"; break;
            case "cursor": c.cursor = f.k == VK.Url ? f.s : f.s; break; case "resize": c.resize = f.s is "vertical" or "both"; break;
            case "content": c.content = f.k == VK.Str ? f.s : f.F("attr") ? e.e.parent.getAttribute(f.a[0].s) ?? "" : null; if (f.k is not (VK.Str or VK.Func) && !f.Is("none")) Bad(p, v); break;
            case "animation": c.anims = Anims(v); break;
            case "animation-delay": { var l = c.anims; if (l.Length > 0) { var n = new AnimDef[l.Length]; for (int i = 0; i < n.Length; i++) { var a = l[i]; n[i] = new AnimDef { name = a.name, dur = a.dur, delay = Sec(f), iter = a.iter, tf = a.tf, alternate = a.alternate, reverse = a.reverse, fillF = a.fillF, fillB = a.fillB, paused = a.paused }; } c.anims = n; } break; }
            case "transition":
                if (f.Is("none")) { c.trans = []; break; }
                { var r = new List<TransDef>(); foreach (var l in Split(v)) { var t = new TransDef { prop = "all" }; int n = 0; foreach (var q in l) if (IsTime(q)) { if (n++ == 0) t.dur = Sec(q); else t.delay = Sec(q); } else if (Tf(q) is { } tf) t.tf = tf; else t.prop = q.s; if (t.prop is not ("width" or "background" or "opacity" or "transform" or "height")) Bad(p, l); r.Add(t); } c.trans = [.. r]; }
                break;
            default: if (!IGNORE.Contains(p)) Dom.Warn("속성 " + p); break;
        }
    }
    static void Lh(ref Env e, V v, double fs) { var c = e.c; c.lh = c.lhPx = double.NaN; if (v.Is("normal")) return; var n = e.x.Calc(v); if (n.len) { double z = e.x.zoom; c.lhPx = n.px + n.pct * fs / 100; } else c.lh = n.n; }
    static AnimDef[] Anims(V[] v)
    {
        if (v.Length == 1 && v[0].Is("none")) return [];
        var r = new List<AnimDef>();
        foreach (var l in Split(v))
        {
            var a = new AnimDef(); int n = 0;
            foreach (var q in l)
            {
                if (IsTime(q)) { if (n++ == 0) a.dur = Sec(q); else a.delay = Sec(q); } else if (Tf(q) is { } tf) a.tf = tf; else if (q.k == VK.Num) a.iter = q.n;
                else switch (q.s) { case "infinite": a.iter = double.PositiveInfinity; break; case "alternate": a.alternate = true; break; case "reverse": a.reverse = true; break; case "both": a.fillF = a.fillB = true; break; case "forwards": a.fillF = true; break; case "backwards": a.fillB = true; break; case "paused": a.paused = true; break; case "running" or "normal" or "none": break; default: a.name = q.s; if (!frames.ContainsKey(q.s)) Dom.Warn("@keyframes " + q.s); break; }
            }
            if (a.name != null) r.Add(a);
        }
        return [.. r];
    }

    // ---- 사이 값 ----
    static Color Mix(Color a, Color b, double t) { if (a == b) return a; float w = (float)t, al = a.A + (b.A - a.A) * w; if (al <= 0) return new Color(0, 0, 0, 0); float M(float s, float q) => (s * a.A * (1 - w) + q * b.A * w) / al; return new Color(M(a.R, b.R), M(a.G, b.G), M(a.B, b.B), al); }
    /// p 속성 하나를 a 와 b 사이 t 만큼으로 정해 c 에 넣는다
    internal static void Lerp(Cs c, Cs a, Cs b, string p, double t)
    {
        switch (p)
        {
            case "opacity": c.opacity = a.opacity + (b.opacity - a.opacity) * t; break;
            case "width": c.width = Len.Lerp(a.width, b.width, t); break; case "height": c.height = Len.Lerp(a.height, b.height, t); break;
            case "margin-top": c.mt = Len.Lerp(a.mt, b.mt, t); break;
            case "background": case "background-color":
                c.bg = Mix(a.bg, b.bg, t);
                if (a.bgImg != null && b.bgImg != null && a.bgImg.Length == 1 && b.bgImg.Length == 1 && a.bgImg[0].stops is { } s && b.bgImg[0].stops is { } q && s.Length == q.Length) { if (t <= 0) c.bgImg = a.bgImg; else if (t >= 1) c.bgImg = b.bgImg; else { var g = b.bgImg[0]; var n = new Stop[s.Length]; for (int i = 0; i < n.Length; i++) n[i] = new Stop { c = Mix(s[i].c, q[i].c, t), at = Len.Lerp(s[i].at, q[i].at, t), has = s[i].has && q[i].has }; c.bgImg = [new BgLayer { linear = g.linear, radial = g.radial, repeat = g.repeat, angle = g.angle, stops = n, key = $"{a.bgImg[0].key}>{g.key}@{t:0.####}" }]; } }
                else c.bgImg = t < 0.5 ? a.bgImg : b.bgImg;
                break;
            case "clip-path": if (a.clipPath != null && b.clipPath != null) { var r = new Len[4]; for (int i = 0; i < 4; i++) r[i] = Len.Lerp(a.clipPath[i], b.clipPath[i], t); c.clipPath = r; } else c.clipPath = t < 0.5 ? a.clipPath : b.clipPath; break;
            case "translate": c.hasTr = true; c.trX = Len.Lerp(a.trX, b.trX, t); c.trY = Len.Lerp(a.trY, b.trY, t); break;
            case "transform":
            {
                var x = a.transform; var y = b.transform; if (x == null && y == null) { c.transform = null; break; } static Xf[] Id(Xf[] o) { var r = new Xf[o.Length]; for (int i = 0; i < r.Length; i++) r[i] = new Xf { f = o[i].f, a = o[i].f == "s" ? 1 : 0, b = o[i].f == "s" ? 1 : 0 }; return r; }
                x ??= []; y ??= []; if (x.Length < y.Length) x = [.. x, .. Id(y[x.Length..])]; else if (y.Length < x.Length) y = [.. y, .. Id(x[y.Length..])];
                var n = new Xf[x.Length]; for (int i = 0; i < n.Length; i++) { if (x[i].f != y[i].f) { Dom.Warn("transform 사이 값: 함수가 다름"); n = t < 0.5 ? x : y; break; } n[i] = new Xf { f = x[i].f, x = Len.Lerp(x[i].x, y[i].x, t), y = Len.Lerp(x[i].y, y[i].y, t), a = x[i].a + (y[i].a - x[i].a) * t, b = x[i].b + (y[i].b - x[i].b) * t }; }
                c.transform = n; break;
            }
            default: Dom.Warn("움직일 수 없는 속성 " + p); break;
        }
    }
    static bool SameProp(Cs a, Cs b, string p) => p switch { "opacity" => a.opacity == b.opacity, "width" => a.width == b.width, "height" => a.height == b.height, "background" => a.bg == b.bg && (a.bgImg == b.bgImg || a.bgImg?.Length == b.bgImg?.Length && (a.bgImg == null || a.bgImg[0].key == b.bgImg[0].key)), "transform" => a.transform == b.transform, _ => true };

    // ---- 움직임 ----
    internal sealed class Anim { public AnimDef d; public double start; public bool done; public double last = double.NaN; }
    internal sealed class Trans { public TransDef d; public Cs from; public double start; }
    /// 새로 계산한 바탕 값 (b) 에 맞춰 움직임을 시작하거나 멈춘다
    internal static void Motion(Element e, Cs was, Cs b, double now)
    {
        if (b.anims.Length == 0) e.anims = null;
        else { var l = new List<Anim>(); foreach (var d in b.anims) { var q = e.anims?.Find((z) => z.d.name == d.name); if (q != null) { q.d = d; q.last = double.NaN; l.Add(q); } else l.Add(new Anim { d = d, start = now }); } e.anims = l; }
        if (e.trans != null) e.trans.RemoveAll((t) => !b.trans.Any((q) => q.prop == t.d.prop));
        if (was != null && e.baseCs != null) foreach (var d in b.trans) if (d.dur + d.delay > 0 && !SameProp(e.baseCs, b, d.prop)) { (e.trans ??= []).RemoveAll((q) => q.d.prop == d.prop); e.trans.Add(new Trans { d = d, from = was, start = now }); }
        else if (!SameProp(e.baseCs, b, d.prop)) e.trans?.RemoveAll((q) => q.d.prop == d.prop);
        if (e.trans?.Count == 0) e.trans = null;
    }
    /// 바탕 값 위에 지금 움직임을 얹은 값. 끝난 것은 ends 에
    internal static Cs Animated(Element e, double now, List<(Element, string)> ends)
    {
        var b = e.baseCs; if (e.anims == null && e.trans == null) return b;
        var c = b.Clone();
        if (e.trans != null) { for (int i = 0; i < e.trans.Count; i++) { var t = e.trans[i]; double k = t.d.dur <= 0 ? (now >= t.start + t.d.delay ? 1 : 0) : (now - t.start - t.d.delay) / t.d.dur; if (k >= 1) { e.trans.RemoveAt(i--); continue; } Lerp(c, t.from, b, t.d.prop, k <= 0 ? 0 : t.d.tf.At(k)); } if (e.trans.Count == 0) e.trans = null; }
        if (e.anims != null) foreach (var a in e.anims)
        {
            var d = a.d; if (!frames.TryGetValue(d.name, out var kf)) continue;
            double t = now - a.start - d.delay, k; if (t < 0) { if (!d.fillB) continue; k = 0; }
            else { k = d.dur > 0 ? t / d.dur : d.iter; if (k >= d.iter) { if (!a.done) { a.done = true; ends?.Add((e, d.name)); } if (!d.fillF) continue; k = d.iter; double q = k - System.Math.Floor(k); int it = (int)k; if (q == 0 && k > 0) { q = 1; it--; } k = d.alternate && it % 2 == 1 ? 1 - q : q; } else { int it = (int)k; k -= it; if (d.alternate && it % 2 == 1) k = 1 - k; } if (d.reverse) k = 1 - k; }
            Frame(e, c, kf, d.tf, k);
        }
        return c;
    }
    static void Frame(Element e, Cs c, Keyframes kf, Timing tf, double k)
    {
        var done = new HashSet<string>();
        foreach (var (_, ds) in kf.f) foreach (var d0 in ds)
        {
            var p = d0.name; if (!done.Add(p)) continue;
            double a = 0, b = 1; Decl x = null, y = null;
            foreach (var (at, l) in kf.f) foreach (var d in l) if (d.name == p) { if (at <= k) { a = at; x = d; } else if (y == null) { b = at; y = d; } }
            if (y == null && x != null && a < 1) b = 1; // 뒤 칸이 없으면 원래 값으로
            Cs One(Decl d) { if (d == null) return e.baseCs; var q = e.baseCs.Clone(); var env = new Env { c = q, p = e.parent?.cs, e = e, x = new Ctx { vw = Dom.document.vw, vh = Dom.document.vh, doc = Dom.document, rem = 16, em = q.fontSize, zoom = q.zoom } }; Set(ref env, d); return q; }
            double t = b > a ? (k - a) / (b - a) : 0; if (x != null && a >= 1) { Lerp(c, One(x), One(x), p, 0); continue; }
            Lerp(c, One(x), One(y), p, tf.At(System.Math.Clamp(t, 0, 1)));
        }
    }
}

public partial class Element
{
    internal Cs cs, baseCs; List<Rule>[] rules; internal bool matchDirty = true, styleDirty = true, kidStyle, subMatch; internal bool hovered, pressed;
    internal List<Css.Anim> anims; internal List<Css.Trans> trans; internal Element pbef, paft;
    internal bool HasCls(string c) { foreach (var q in cls) if ((object)q == c || q == c) return true; return false; }
    internal bool Rendered => cs != null && cs.display != Disp.None;

    void MarkStyle() { styleDirty = true; for (var q = parent; q != null && !q.kidStyle; q = q.parent) q.kidStyle = true; Dom.document.styleWork = true; }
    void MarkMatch(bool sub) { matchDirty = true; if (sub) subMatch = true; MarkStyle(); }
    void Feature(int f)
    {
        if (f == 0 || parent == null && this != Dom.document?.documentElement) return;
        if ((f & (Css.SELF | Css.DESC)) != 0) MarkMatch((f & Css.DESC) != 0);
        if ((f & Css.SIB) != 0) { bool on = false; foreach (var q in parent?.kids ?? NOKIDS) { if (on && q.nodeType == 1) q.MarkMatch(true); if (q == this) on = true; } }
        if ((f & Css.HAS) != 0) { Dom.document.hasDirty = true; Dom.document.styleWork = true; }
    }
    internal void InvalidateInline() => MarkStyle();
    internal void InvalidateClass(string c) => Feature(Css.ClsFeat(c));
    internal void InvalidateAttr(string k)
    {
        Feature(Css.AttrFeat(k)); if (k == "id") MarkMatch(true);
        if (k == "disabled" && disabled && Dom.document.focused == this) blur();
        if (tag is "img" && k is "src" || tag is "svg" or "canvas" or "textarea") { if (Rendered) { MarkLayout(); PaintDirty(); } }
        if (tag == "a" && k == "href") MarkMatch(false);
    }
    internal void InvalidateKids(Element c)
    {
        if (Dom.document == null) return;
        foreach (var q in kids) if (q.nodeType == 1) { q.matchDirty = q.styleDirty = true; } else q.styleDirty = true;
        c?.MarkMatch(true); foreach (var q in Css.emptyC) if (q.Core(this)) { matchDirty = true; break; }
        MarkStyle(); kidStyle = true; if (Rendered) { MarkLayout(); Dom.document.treeDirty = true; }
        if (id != "" && Css.AttrFeat("id") != 0) { }
    }
    internal List<string> quick;
    internal bool QuickInline(string k)
    {
        if (!Css.SIMPLE.Contains(k) || !Rendered || baseCs == null || styleDirty || matchDirty) return false;
        quick ??= []; if (!quick.Contains(k)) quick.Add(k); if (quick.Count == 1) { MarkStyle(); styleDirty = false; } return true;
    }
    internal void InvalidateState()
    {
        static bool Any(List<Compound> l, Element e) { foreach (var q in l) if (q.Core(e)) return true; return false; }
        if (Any(Css.hoverC, this) || Any(Css.activeC, this) || Any(Css.focusC, this)) MarkMatch(false);
    }
    internal void TextChanged() { if (parent == null) return; foreach (var q in Css.emptyC) if (q.Core(parent)) { parent.MarkMatch(false); break; } if (Rendered) { parent.TextLayout(this); } }
    /// 화면에서 빠질 때: 스타일과 움직임을 잊는다 (다시 보이면 애니메이션이 처음부터)
    internal void Unrender()
    {
        if (cs == null) return; cs = baseCs = null; quick = null; anims = null; trans = null; styleDirty = true; Dom.document.moving.Remove(this); DropPaint(); layoutDirty = true;
        pbef?.Unrender(); paft?.Unrender(); pbef = paft = null; scrollY = 0; Dom.document.treeDirty = true;
        foreach (var q in kids) q.Unrender();
    }
    static readonly List<(Element, string)> endsTmp = [];
    /// force: 물려받는 값이 바뀌었다
    internal void Recalc(Cs p, bool force, bool rematch, double now)
    {
        if (nodeType == 3) { if (cs != p) { var o = cs; cs = p; styleDirty = false; int f = o == null ? Cs.LAYOUT | Cs.TREE : Cs.Diff(o, p); if (o == null || f != 0) { if ((f & Cs.LAYOUT) != 0) MarkLayout(); PaintDirty(); } if (o == null) Dom.document.treeDirty = true; } return; }
        rematch |= subMatch; subMatch = false; bool kidForce = false;
        if (styleDirty || force || rematch || matchDirty || cs == null)
        {
            if (rules == null) { rules = [[], [], []]; matchDirty = true; }
            if (matchDirty || rematch) Css.Match(this, rules); matchDirty = false; styleDirty = false;
            var inl = _style; if (inl != null && inl.decls == null) { var l = new List<Decl>(inl.d.Count); foreach (var (k, v) in inl.d) l.Add(Css.MakeDecl(k, v.v, v.imp)); inl.decls = [.. l]; }
            var was = cs; var b = Css.Compute(this, p, rules[0], inl?.decls, Dom.document, baseCs);
            if (b.display == Disp.None)
            {
                if (was == null || was.display != Disp.None) { foreach (var q in kids) q.Unrender(); pbef?.Unrender(); paft?.Unrender(); pbef = paft = null; anims = null; trans = null; Dom.document.moving.Remove(this); if (was != null) { MarkLayout(); DropPaint(); } Dom.document.treeDirty = true; scrollY = 0; }
                cs = baseCs = b; kidStyle = false; return;
            }
            if (was != null && was.display == Disp.None) was = null; if (was == null) baseCs = null;
            Css.Motion(this, was, b, now); baseCs = b; if (anims != null || trans != null) Dom.document.moving.Add(this); else Dom.document.moving.Remove(this);
            kidForce = SetCs(Css.Animated(this, now, null)) || was == null;
            quick = null; Pseudo(ref pbef, 1, now, kidForce || rematch); Pseudo(ref paft, 2, now, kidForce || rematch);
        }
        else if (quick != null)
        {
            var l = quick; quick = null; l.RemoveAll((k) => !_style.d.ContainsKey(k)); var b = Css.Quick(this, p, l, rules[0], Dom.document); if (b == null) { styleDirty = true; Recalc(p, force, rematch, now); return; }
            Css.Motion(this, cs, b, now); baseCs = b; if (anims != null || trans != null) Dom.document.moving.Add(this); else Dom.document.moving.Remove(this); kidForce = SetCs(Css.Animated(this, now, null));
        }
        if (cs.display == Disp.None) { kidStyle = false; return; }
        if (kidStyle || kidForce || rematch) { kidStyle = false; for (int i = 0; i < kids.Count; i++) { var q = kids[i]; if (kidForce || rematch || q.styleDirty || q.quick != null || q.kidStyle || q.cs == null || q.nodeType == 3) q.Recalc(cs, kidForce, rematch, now); } }
    }
    void Pseudo(ref Element q, int n, double now, bool force)
    {
        if (rules[n].Count == 0) { if (q != null) { q.Unrender(); q = null; MarkLayout(); Dom.document.treeDirty = true; } return; }
        var o = q ?? new Element(n == 1 ? "::before" : "::after") { parent = this }; var b = Css.Compute(o, cs, rules[n], null, Dom.document, o.baseCs);
        if (b.content == null || b.display == Disp.None) { if (q != null) { q.Unrender(); q = null; MarkLayout(); Dom.document.treeDirty = true; } return; }
        if (q == null) { q = o; Dom.document.treeDirty = true; MarkLayout(); }
        if (b.content != "" || o.kids.Count > 0) { if (o.kids.Count == 0) { o.kids = [new Element("#text", b.content) { parent = o }]; Dom.document.treeDirty = true; } else if (o.kids[0].data != b.content) { o.kids[0].data = b.content; o.TextLayout(o.kids[0]); } }
        Css.Motion(o, o.cs, b, now); o.baseCs = b; if (o.anims != null || o.trans != null) Dom.document.moving.Add(o); o.SetCs(Css.Animated(o, now, null)); foreach (var t in o.kids) t.Recalc(o.cs, true, false, now);
    }
    /// 계산한 값을 넣고 할 일을 표시. 자식이 물려받는 값이 바뀌었으면 true
    internal bool SetCs(Cs n)
    {
        var o = cs; cs = n; if (o == null || o.display == Disp.None) { MarkLayout(); Dom.document.treeDirty = true; PaintDirty(); return true; }
        if (o == n) return false; int f = Cs.Diff(o, n);
        if ((f & Cs.LAYOUT) != 0) { MarkLayout(); if (o.position != n.position || o.abs) MarkParentLayout(o, n); }
        if ((f & Cs.TREE) != 0) Dom.document.treeDirty = true; if ((f & Cs.PAINT) != 0) PaintDirty(); if ((f & Cs.XF) != 0) XfDirty();
        bool inh = !Cs.SameInherited(o, n); if (inh || o.display != n.display) return true;
        // 글자 마디는 부모의 Cs 를 그대로 쓴다
        foreach (var q in kids) if (q.nodeType == 3) q.cs = n;
        return false;
    }
}

public partial class Document
{
    public double vw = 800, vh = 450, dpr = 1; internal readonly double[] safe = new double[4]; public bool coarse, reducedMotion;
    internal bool styleWork = true, treeDirty = true, hasDirty; internal readonly HashSet<Element> moving = []; internal double time;
    readonly Dictionary<Pseudo, bool> hasLast = []; bool flushing;
    /// 화면 크기나 배율이 바뀌었을 때
    internal void Resized() { foreach (var q in documentElement.kids) { } Css.Remedia(this); documentElement.subMatch = documentElement.styleDirty = true; styleWork = true; ForceAll(documentElement); }
    static void ForceAll(Element e) { e.styleDirty = true; e.kidStyle = true; e.layoutDirty = true; foreach (var q in e.kids) ForceAll(q); }
    /// 밀린 스타일과 배치를 계산한다
    public void Flush()
    {
        if (flushing) return; flushing = true;
        try
        {
            if (hasDirty) { hasDirty = false; foreach (var p in Css.has) { bool on = false; foreach (var s in p.sub) if (new Compound { ps = [p] }.Match(body)) { on = true; break; } if (!hasLast.TryGetValue(p, out bool w) || w != on) { hasLast[p] = on; documentElement.subMatch = true; documentElement.styleDirty = true; styleWork = true; } } }
            if (styleWork) { styleWork = false; documentElement.Recalc(null, false, false, time); }
            LayoutAll();
        }
        finally { flushing = false; }
    }
    readonly List<(Element, string)> ends = [];
    /// 프레임마다: 움직이는 요소들의 값을 새로
    internal void Tick(double now)
    {
        time = now; if (moving.Count == 0) return;
        foreach (var e in moving.ToArray())
        {
            if (e.baseCs == null) { moving.Remove(e); continue; }
            var c = Css.Animated(e, now, ends); if (c == e.baseCs && e.cs == e.baseCs) { if (e.anims == null && e.trans == null) moving.Remove(e); continue; }
            if (e.SetCs(c)) { foreach (var q in e.kids) q.Recalc(e.cs, true, false, now); }
            if (e.trans == null && (e.anims == null || e.anims.TrueForAll((a) => a.done))) moving.Remove(e);
        }
        if (ends.Count > 0) { var l = ends.ToArray(); ends.Clear(); foreach (var (e, n) in l) e.dispatchEvent(new DomEvent("animationend") { animationName = n, isTrusted = true, cancelable = false }); }
    }
}

public partial class Document
{
    static readonly HashSet<string> sheets = []; // 규칙은 한 번만 읽는다 (Dom.reset 뒤에 다시 만들어도)
    /// page.html 넣기: style 은 시트로, title 은 title 로, 나머지는 body 로
    internal void Load(string html)
    {
        Dom.document = this; if (sheets.Add("ua")) Css.AddSheet(Css.UA, true);
        documentElement.appendChild(body);
        foreach (var q in HtmlParser.Parse(html)) { if (q.tag == "style") { if (sheets.Add(q.textContent)) Css.AddSheet(q.textContent); } else if (q.tag == "title") title = q.textContent; else if (q.tag is not ("meta" or "link" or "script")) body.appendChild(q); }
        Css.Remedia(this);
    }
}
