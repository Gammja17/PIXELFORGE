// 자리 잡기: 블록, 줄(글자), flex, grid, absolute/fixed, 스크롤. 단위는 모두 디바이스 픽셀
//  lx, ly : lp(자리 부모) 의 테두리 상자 왼쪽 위에서부터.  lw, lh : 테두리 상자 크기
//  absolute/fixed 는 바깥에 영향을 주지 않으므로 그 안에서 바뀐 것은 그 안만 다시 잡는다 (매 프레임 바뀌는 막대들)
using Godot;

namespace MechaScrap;

internal struct Frag { public Element e; public string s; public double x, w; } // 글자 조각 (atom 이면 s == null)
internal sealed class Line { public double y, h, baseY, x; public List<Frag> f = []; }

public partial class Element
{
    internal double lx, ly, lw, lh, bl, br, bt, bb, sbw, scrollH, scrollY, pl, pr, pt, pb, ml, mr, mt, mb, cmt, cmb, sx, sy;
    internal double baseY = double.NaN, lastBase = double.NaN; internal Element lp, sp; internal List<Line> lines; internal bool layoutDirty = true, bfc;
    internal Element[] boxes = []; internal List<Element> absKids; double kW, kH, kw, kh; bool laid; internal double cmin = double.NaN, cmax = double.NaN; int nm; readonly double[] mk = new double[18]; internal int depth;
    internal static int laidCount;

    internal void MarkLayout()
    {
        var q = this; if (nodeType == 3 && parent != null && !(parent.cs != null && (parent.cs.isFlex || parent.cs.isGrid))) q = parent;
        var d = Dom.document; if (d == null) return; d.layoutWork = true;
        for (; q != null; q = q.parent) { q.layoutDirty = true; q.cmin = q.cmax = double.NaN; q.nm = 0; if (q.nodeType == 1 && q.cs != null && q.cs.abs) { d.absDirty.Add(q); return; } }
        d.rootDirty = true;
    }
    void MarkParentLayout(Cs o, Cs n) { if (o.position == n.position && o.abs) return; parent?.MarkLayout(); Dom.document.treeDirty = true; }
    internal void TextLayout(Element t) { t.layoutDirty = true; t.cmin = t.cmax = double.NaN; t.nm = 0; MarkLayout(); if (cs.isFlex || cs.isGrid) t.MarkLayout(); PaintDirty(); t.PaintDirty(); }

    // ---- 상자 ----
    internal bool Replaced => tag is "img" or "svg" or "canvas" or "textarea" or "input";
    double PadW => pl + pr + bl + br; double PadH => pt + pb + bt + bb;
    static double Z0(double v) => double.IsNaN(v) ? 0 : v;
    internal void Box(double cbW)
    {
        var c = cs; if (nodeType == 3) { pl = pr = pt = pb = bl = br = bt = bb = ml = mr = mt = mb = 0; return; }
        double b = Z0(cbW); pl = c.pl.Of(b); pr = c.pr.Of(b); pt = c.pt.Of(b); pb = c.pb.Of(b); bl = c.bl; br = c.br; bt = c.bt; bb = c.bb; ml = Z0(c.ml.Of(b)); mr = Z0(c.mr.Of(b)); mt = Z0(c.mt.Of(b)); mb = Z0(c.mb.Of(b));
    }
    double BW(double v) => cs.borderBox ? Math.max(v, PadW) : v + PadW; double BH(double v) => cs.borderBox ? Math.max(v, PadH) : v + PadH;
    double ClampW(double w, double cbW) { if (nodeType == 3) return w; double m = cs.maxW.Of(cbW); if (!double.IsNaN(m)) w = Math.min(w, BW(m)); m = cs.minW.Of(cbW); if (!double.IsNaN(m)) w = Math.max(w, BW(m)); return Math.max(w, PadW); }
    double ClampH(double h, double cbH) { if (nodeType == 3) return h; double m = cs.maxH.Of(cbH); if (!double.IsNaN(m)) h = Math.min(h, BH(m)); m = cs.minH.Of(cbH); if (!double.IsNaN(m)) h = Math.max(h, BH(m)); return Math.max(h, PadH); }
    /// 정해진 폭/높이. 없으면 NaN (clamp 하지 않은 값)
    double SpecW(double cbW) => nodeType == 3 ? double.NaN : cs.width.Of(cbW) is var v && !double.IsNaN(v) ? BW(v) : double.NaN;
    double SpecH(double cbH) => nodeType == 3 ? double.NaN : cs.height.Of(cbH) is var v && !double.IsNaN(v) ? BH(v) : double.NaN;
    double UsedW(double cbW, bool stretch)
    {
        double w = SpecW(cbW); if (!double.IsNaN(w)) return ClampW(w, cbW);
        if (Replaced) return ClampW(Natural(cbW).w + PadW, cbW);
        double av = cbW - ml - mr; if (stretch) return ClampW(av, cbW);
        MinMax(); return ClampW(Math.min(Math.max(cmin, av), cmax), cbW);
    }
    /// 그림 등의 원래 크기 (안쪽)
    (double w, double h) Natural(double cbW)
    {
        double z = cs.zoom, w = 0, h = 0;
        if (tag == "img") { var s = src == "" ? null : ImageUrl.get(src); if (s != null) { w = s.w * z; h = s.h * z; } }
        else if (tag == "canvas") { w = width * z; h = height * z; }
        else if (tag == "svg") { w = (double.TryParse(getAttribute("width"), out var a) ? a : 300) * z; h = (double.TryParse(getAttribute("height"), out a) ? a : 150) * z; }
        else if (tag == "textarea") { w = 20 * cs.font.Advance('0') * cs.px + 2; h = rows * cs.lineHeight; }
        double H = cs.height.Of(double.NaN); if (tag != "textarea" && !double.IsNaN(H) && h > 0) w = w * H / h; // 비율
        return (w, h);
    }

    // ---- 본체 ----
    /// 자리 잡기. w: 테두리 상자 폭 (항상 정해져 있다), h: 정해진 높이 또는 NaN
    void Lay(double cbW, double cbH, double w, double h, bool measure = false)
    {
        if (!layoutDirty)
        {
            if (laid && kW.Equals(cbW) && kH.Equals(cbH) && kw.Equals(w) && kh.Equals(h)) return;
            if (measure) for (int i = 0; i < nm; i++) if (mk[i * 6].Equals(cbW) && mk[i * 6 + 1].Equals(cbH) && mk[i * 6 + 2].Equals(w) && mk[i * 6 + 3].Equals(h)) { lh = mk[i * 6 + 4]; baseY = mk[i * 6 + 5]; lw = w; laid = false; return; }
        }
        else nm = 0;
        layoutDirty = false; laid = true; kW = cbW; kH = cbH; kw = w; kh = h; laidCount++; Box(cbW); lw = w; sbw = 0; baseY = lastBase = double.NaN; cmt = mt; cmb = mb; PaintSize();
        if (nodeType == 3) { lines = []; lh = LayLines([this], w, 0, 0, 0); baseY = lines.Count > 0 ? lines[0].baseY : double.NaN; }
        else
        {
            double sh = double.IsNaN(h) ? SpecH(cbH) is var v && !double.IsNaN(v) ? ClampH(v, cbH) : double.NaN : h, natural;
            if (Replaced) { lines = null; if (double.IsNaN(sh)) { var (nw, nh) = Natural(cbW); sh = ClampH(tag != "textarea" && nw > 0 && !double.IsNaN(SpecW(cbW)) ? (w - PadW) * nh / nw + PadH : nh + PadH, cbH); } lh = sh; scrollH = 0; }
            else
            {
                bool def = !double.IsNaN(sh); double iw = w - PadW; natural = Content(iw, def ? sh - PadH : double.NaN);
                if (!def) { double a = natural + PadH; sh = ClampH(a, cbH); if (System.Math.Abs(a - sh) > 0.01 && (cs.isFlex || cs.isGrid)) natural = Content(iw, sh - PadH); }
                if (cs.scrollY && !cs.noScrollbar && !Dom.document.coarse && natural + PadH > sh + 0.5) { sbw = Dom.document.Scrollbar(); double n2 = Content(iw - sbw, sh - PadH); if (!def) { double a = ClampH(n2 + PadH, cbH); if (a > sh + 0.01) { sh = a; n2 = Content(iw - sbw, sh - PadH); } } natural = n2; }
                lh = sh; scrollH = natural + pt + pb;
                if (tag == "button" && !cs.isFlex && !cs.isGrid && natural < sh - PadH - 0.01) Shift((sh - PadH - natural) / 2);
                if (scrollY > 0) Dom.document.clamp.Add(this); // 재는 도중의 높이로 자르지 않게 배치가 다 끝난 뒤에
            }
        }
        if (nm < 3) { int o = nm++ * 6; mk[o] = cbW; mk[o + 1] = cbH; mk[o + 2] = w; mk[o + 3] = h; mk[o + 4] = lh; mk[o + 5] = baseY; }
        if (absKids != null) foreach (var q in absKids) q.LayAbs();
    }
    void Shift(double d) { if (lines != null) foreach (var l in lines) { l.y += d; l.baseY += d; foreach (var f in l.f) if (f.s == null) f.e.ly += d; else for (var q = f.e; q != this && q != null; q = q.parent) q.ly = double.NaN; } foreach (var q in boxes) if (q.nodeType == 1 && !q.cs.abs && q.cs.display != Disp.Inline && !q.cs.inlineLevel) q.ly += d; if (lines != null) Union(); baseY += d; lastBase += d; }
    double Content(double w, double h)
    {
        lines = null; baseY = lastBase = double.NaN;
        return cs.isFlex ? Flex(w, h) : cs.isGrid ? GridBox(w, h) : Block(w, h);
    }
    static double Coll(double a, double b) => Math.max(0, Math.max(a, b)) + Math.min(0, Math.min(a, b));
    double Block(double w, double h)
    {
        double y = 0, pend = 0, x0 = bl + pl, y0 = bt + pt; bool top = !bfc && pt == 0 && bt == 0, any = false; var run = new List<Element>(); lines = [];
        void Run()
        {
            if (run.Count == 0) return; int n = lines.Count; double yy = y + pend, hh = LayLines(run, w, x0, y0 + yy, y0); run.Clear(); if (lines.Count == n) return;
            y = yy + hh; pend = 0; top = false; any = true; if (double.IsNaN(baseY)) baseY = lines[n].baseY; lastBase = lines[^1].baseY;
        }
        foreach (var q in boxes)
        {
            if (q.nodeType == 3 || q.cs.inlineLevel && !q.cs.abs) { run.Add(q); continue; }
            if (q.cs.abs) { q.sx = x0; q.sy = y0 + y + pend; continue; }
            Run(); q.Box(w); double qw = q.UsedW(w, !q.Replaced && q.tag != "button"); q.Lay(w, h, qw, double.NaN); double m = q.cmt;
            if (top) { cmt = Coll(cmt, m); pend = 0; } else { y += Coll(pend, m); pend = 0; }
            double free = w - qw - q.ml - q.mr; q.lx = x0 + q.ml + (q.cs.ml.isAuto ? q.cs.mr.isAuto ? Math.max(0, free / 2) : free : 0); q.ly = y0 + y; y += q.lh; pend = q.cmb; top = false; any = true; q.Moved();
            if (double.IsNaN(baseY) && !double.IsNaN(q.baseY)) baseY = q.ly + q.baseY; if (!double.IsNaN(q.lastBase)) lastBase = q.ly + q.lastBase;
        }
        Run(); if (lines.Count == 0) lines = null;
        if (any && !bfc && pb == 0 && bb == 0 && double.IsNaN(h)) cmb = Coll(cmb, pend); else y += pend;
        return y;
    }

    // ---- 글자 줄 ----
    struct Ch { public int c; public double a; public Element e; public bool sp, nb; public double pre, post; } // e: 글자 마디 또는 통짜 상자, sp: 접히는 빈칸, pre/post: 앞뒤로 붙는 여백
    static void Flat(List<Ch> o, IEnumerable<Element> run, Cs box, double cbW, ref bool prev, ref double open)
    {
        foreach (var q in run)
        {
            if (q.nodeType == 3)
            {
                var c = q.cs; double px = c.px; int last = 0; bool tn = c.tnum && c.font == FontSet.Galmuri;
                foreach (var r in q.data.EnumerateRunes())
                {
                    int v = r.Value; bool ws = v is ' ' or '\t' or '\n' or '\r';
                    if (v == '\n' && c.preLine) { while (o.Count > 0 && o[^1].sp && !c.pre) o.RemoveAt(o.Count - 1); o.Add(new Ch { c = '\n', e = q }); prev = true; continue; }
                    if (ws && !c.pre) { last = 0; if (prev) continue; prev = true; o.Add(new Ch { c = ' ', a = c.font.Advance(' ') * px, e = q, sp = true, nb = c.nowrap, pre = open }); open = 0; continue; }
                    if (tn) v = v switch { '1' => 0xF001, '7' => 0xF007, _ => v }; // 폭이 같은 숫자
                    double kn = c.font.Kern(last, v); if (kn != 0 && open == 0) { var l = o[^1]; l.a += kn * px; o[^1] = l; } last = v;
                    prev = false; o.Add(new Ch { c = v, a = c.font.Advance(v) * px, e = q, nb = c.nowrap, pre = open }); open = 0;
                }
            }
            else if (q.cs.abs) { q.sx = double.NaN; o.Add(new Ch { c = 1, e = q, nb = true }); }
            else if (q.cs.display == Disp.Inline)
            {
                if (q.tag == "br") { o.Add(new Ch { c = '\n', e = q }); prev = true; continue; }
                q.Box(cbW); q.lw = double.NaN; open += q.ml + q.bl + q.pl; int n = o.Count; Flat(o, q.boxes, box, cbW, ref prev, ref open); double z = q.mr + q.br + q.pr; if (z != 0) { if (o.Count > n) { var l = o[^1]; l.post += z; o[^1] = l; } else open += z; }
            }
            else { q.Box(cbW); prev = false; o.Add(new Ch { c = 0xFFFC, e = q, nb = box.nowrap, pre = open }); open = 0; }
        }
    }
    // 줄 바꿈 갈래 (UAX #14 를 이 글들에 필요한 만큼)
    enum BC : byte { AL, ID, OP, CL, QU, NU, PO, PR, HY, BA, B2, IN, GL, CB }
    static BC Cls(int c)
    {
        if (c == 0xFFFC) return BC.CB; if (c is >= '0' and <= '9' or 0xF001 or 0xF007) return BC.NU;
        if (c is >= 0xAC00 and <= 0xD7A3 or >= 0x3130 and <= 0x318F or >= 0x3040 and <= 0x30FA or >= 0x4E00 and <= 0x9FFF or >= 0xFF10 and <= 0xFF5A) return BC.ID;
        return c switch { '(' or '[' or '{' or '「' or '『' or '（' or 0x2018 or 0x201C or '¿' => c is 0x2018 or 0x201C ? BC.QU : BC.OP, ')' or ']' or '}' or '」' or '』' or '）' or ',' or '.' or ':' or ';' or '!' or '?' or '/' or '、' or '。' or '，' or '．' or '！' or '？' => BC.CL, '"' or '\'' or 0x2019 or 0x201D => BC.QU, '%' or '％' or '°' or '¢' => BC.PO, '+' or '$' or '\\' or '±' or '−' or '₩' => BC.PR, '-' => BC.HY, 0x2013 or 0x2010 or '|' or '\t' => BC.BA, 0x2014 => BC.B2, '…' => BC.IN, 0xA0 or 0x2060 or 0x202F => BC.GL, _ => BC.AL };
    }
    static bool CanBreak(int a, int b, Cs ca, Cs cb)
    {
        var x = Cls(a); var y = Cls(b);
        if (x == BC.CB || y == BC.CB) return !(y == BC.CL || x == BC.OP || x is BC.GL || y is BC.GL || x == BC.QU || y == BC.QU);
        if (x == BC.GL || y == BC.GL || y is BC.CL || x == BC.OP || x == BC.QU || y == BC.QU || y is BC.BA or BC.HY) return x != BC.GL && y != BC.GL && ca.breakAll && x is not (BC.OP or BC.QU) && y is not (BC.CL or BC.QU);
        if (ca.breakAll) return true;
        if (x == BC.BA) return true; if (x == BC.HY) return y != BC.NU; if (y == BC.IN) return false;
        if (x == BC.B2 || y == BC.B2) return x != y;
        if (a == '/' && y != BC.NU) return y != BC.AL || !char.IsLetter((char)System.Math.Min(b, 0xFFFF)) || true;
        if (x == BC.CL) return y is BC.ID or BC.OP && a is not '.' and not ',' || y == BC.ID;
        if (ca.keepAll && (x == BC.ID || y == BC.ID) && x is BC.ID or BC.AL or BC.NU && y is BC.ID or BC.AL or BC.NU) return false;
        if (x == BC.ID && y is BC.PO || x == BC.PR && y is BC.ID) return false;
        if (x == BC.ID || y == BC.ID) return true;
        if (x is BC.AL or BC.NU && y == BC.OP) return false;
        return x == BC.IN;
    }
    static bool BreakAt(List<Ch> t, int i) // t[i] 앞에서 바꿀 수 있나
    {
        var a = t[i - 1]; var b = t[i]; if (b.c == 1) return false; if (a.c == 1) { int j = i - 1; while (j > 0 && t[j].c == 1) j--; if (t[j].c == 1) return false; a = t[j]; }
        if (a.c == '\n') return true; if (b.sp || b.c is ' ' or '\n') return false; if (a.nb && b.nb) return false; if (a.sp || a.c == ' ') return !a.nb;
        return CanBreak(a.c, b.c, a.e.cs, b.e.cs);
    }
    /// 줄들을 만들어 lines 에 더한다. 높이를 돌려준다
    double LayLines(List<Element> run, double w, double x0, double y0, double _)
    {
        var t = new List<Ch>(); bool prev = true; double open = 0; Flat(t, run, cs, w, ref prev, ref open); if (t.Count == 0) return 0;
        if (!t.Exists((q) => !q.sp && q.c != 1)) { foreach (var q in t) if (q.c == 1) { q.e.sx = x0; q.e.sy = y0; } return 0; }
        for (int i = 0; i < t.Count; i++) if (t[i].c == 0xFFFC) { var q = t[i]; q.e.Lay(w, double.NaN, q.e.UsedW(w, false), double.NaN, true); q.a = q.e.lw + q.e.ml + q.e.mr; t[i] = q; }
        double y = y0; int s = 0; int first = lines.Count;
        while (s < t.Count)
        {
            while (s < t.Count && t[s].sp) s++; if (s >= t.Count) break;
            double x = 0; int e = s, brk = -1; bool hard = false;
            for (; e < t.Count; e++)
            {
                var q = t[e]; if (e > s && BreakAt(t, e)) brk = e; if (q.c == '\n') { hard = true; break; }
                double nx = x + q.pre + q.a + q.post; if (!q.sp && nx > w + 0.02 && brk > s) { e = brk; break; }
                x = nx;
            }
            int end = e; while (end > s && t[end - 1].sp) end--; double used = 0; for (int i = s; i < end; i++) used += t[i].pre + t[i].a + t[i].post;
            y += MakeLine(t, s, end, w, used, x0, y); s = hard ? e + 1 : e;
        }
        Union(first); return y - y0;
    }
    double MakeLine(List<Ch> t, int s, int e, double w, double used, double x0, double y)
    {
        var l = new Line { y = y }; double A = -1e9, D = -1e9; Cs last = null;
        void Strut(Cs c) { if (c == last) return; last = c; double a = c.Asc, d = c.Desc, h = c.lineHeight, up = a + System.Math.Floor((h - (a + d)) / 2); A = Math.max(A, up); D = Math.max(D, h - up); }
        Strut(cs); for (int i = s; i < e; i++) { var q = t[i]; if (q.c == 1) continue; if (q.c == 0xFFFC) { var b = q.e; double up = double.IsNaN(b.Base) ? b.lh + b.mt + b.mb : b.Base + b.mt; A = Math.max(A, up); D = Math.max(D, b.lh + b.mt + b.mb - up); } else { Strut(q.e.cs); for (var z = q.e.parent; z != this && z?.cs != null && z.cs.display == Disp.Inline; z = z.parent) Strut(z.cs); } }
        l.h = A + D; l.baseY = y + A; double x = x0 + cs.textAlign switch { Al.Center => (w - used) / 2, Al.End or Al.Right => w - used, _ => 0 }; if (nodeType == 1 && cs.textAlign == Al.Center && used > w) x = x0; l.x = x;
        var sb = new System.Text.StringBuilder(); Element cur = null; double fx = 0;
        void End() { if (cur != null && sb.Length > 0) l.f.Add(new Frag { e = cur, s = sb.ToString(), x = fx, w = x - fx }); sb.Clear(); cur = null; }
        for (int i = s; i < e; i++)
        {
            var q = t[i]; if (q.c == 1) { q.e.sx = x; q.e.sy = y; continue; }
            if (q.pre != 0) { End(); x += q.pre; }
            if (q.c == 0xFFFC) { End(); var b = q.e; double up = double.IsNaN(b.Base) ? b.lh + b.mt + b.mb : b.Base + b.mt; b.lx = x + b.ml; b.ly = l.baseY - up + b.mt; b.Lay(w, double.NaN, b.lw, double.NaN); b.Moved(); l.f.Add(new Frag { e = b, x = x, w = q.a }); x += q.a; }
            else { if (cur != q.e) { End(); cur = q.e; fx = x; } sb.Append(char.ConvertFromUtf32(q.c)); x += q.a; }
            if (q.post != 0) { End(); x += q.post; }
        }
        End(); lines.Add(l); return l.h;
    }
    double Base => cs.scrollY || cs.clip ? double.NaN : Replaced ? double.NaN : cs.display == Disp.InlineBlock && !double.IsNaN(lastBase) ? lastBase : baseY;
    /// 글자 마디와 인라인 요소의 자리 = 조각들을 감싼 상자
    void Union(int first = 0)
    {
        for (int i = first; i < lines.Count; i++) foreach (var f in lines[i].f) for (var q = f.e; q != null && q != this; q = q.parent) { if (f.s == null && q == f.e) continue; q.lw = double.NaN; }
        for (int i = first; i < lines.Count; i++) foreach (var f in lines[i].f)
        {
            double x = f.x, w = f.w, y = f.s == null ? f.e.ly : lines[i].baseY - f.e.cs.Asc, h = f.s == null ? f.e.lh : f.e.cs.Asc + f.e.cs.Desc;
            if (f.s != null && f.e == this) continue;
            for (var q = f.e; q != null && q != this; q = q.parent)
            {
                if (f.s == null && q == f.e) continue; double ax = x, ay = y, aw = w, ah = h; if (q.nodeType == 1) { double a = q.cs.Asc; ay = lines[i].baseY - a - q.pt - q.bt; ah = a + q.cs.Desc + q.pt + q.pb + q.bt + q.bb; if (q.pl + q.bl != 0 || q.pr + q.br != 0) { ax -= q.pl + q.bl; aw += q.PadW; } }
                if (double.IsNaN(q.lw)) { q.lx = ax; q.ly = ay; q.lw = aw; q.lh = ah; q.Moved(); } else { double r = Math.max(q.lx + q.lw, ax + aw), b = Math.max(q.ly + q.lh, ay + ah); q.lx = Math.min(q.lx, ax); q.ly = Math.min(q.ly, ay); q.lw = r - q.lx; q.lh = b - q.ly; }
            }
        }
    }

    // ---- 내용으로 정해지는 폭 ----
    /// 테두리 상자 폭의 최소/최대 (바깥 여백 빼고). cmin, cmax: 스스로 정한 width 를 뺀 값
    void MinMax()
    {
        if (!double.IsNaN(cmin)) return; double a = 0, b = 0;
        if (nodeType == 3) { Inline([this], ref a, ref b); cmin = a; cmax = b; return; }
        if (Replaced) { double n = Natural(double.NaN).w + PadW; cmin = cmax = n; return; }
        if (cs.isFlex)
        {
            int n = 0; double gap = Z0(cs.gapC.Of(0)); foreach (var q in boxes) { if (Skip(q)) continue; var (x, y) = q.Contrib(); if (cs.column) { a = Math.max(a, x); b = Math.max(b, y); } else { b += y; if (cs.wrap) a = Math.max(a, x); else a += x; n++; } }
            if (!cs.column && n > 1) { b += gap * (n - 1); if (!cs.wrap) a += gap * (n - 1); }
        }
        else if (cs.isGrid) { var g = new Grid(this); a = g.Intrinsic(false); b = g.Intrinsic(true); }
        else
        {
            var run = new List<Element>(); foreach (var q in boxes) { if (q.nodeType == 3 || q.cs.inlineLevel && !q.cs.abs) { run.Add(q); continue; } if (q.cs.abs) continue; if (run.Count > 0) { Inline(run, ref a, ref b); run.Clear(); } var (x, y) = q.Contrib(); a = Math.max(a, x); b = Math.max(b, y); }
            if (run.Count > 0) Inline(run, ref a, ref b);
        }
        Box(double.NaN); cmin = a + PadW; cmax = Math.max(b, a) + PadW;
    }
    /// 부모가 폭을 정할 때 쓰는 값 (여백 포함, 스스로 정한 폭과 min/max 반영)
    (double, double) Contrib()
    {
        MinMax(); Box(double.NaN); double a = cmin, b = cmax;
        if (nodeType == 1) { if (cs.width.isLen && cs.width.pct == 0) a = b = BW(cs.width.px); double m; if (cs.maxW.isLen && cs.maxW.pct == 0) { m = BW(cs.maxW.px); a = Math.min(a, m); b = Math.min(b, m); } if (cs.minW.isLen && cs.minW.pct == 0) { m = BW(cs.minW.px); a = Math.max(a, m); b = Math.max(b, m); } if (Replaced && cs.width.isLen && cs.width.pct != 0) a = 0; }
        return (a + ml + mr, b + ml + mr);
    }
    void Inline(List<Element> run, ref double min, ref double max)
    {
        var t = new List<Ch>(); bool prev = true; double open = 0; Flat(t, run, cs, double.NaN, ref prev, ref open); double x = 0, seg = 0, u = 0;
        for (int i = 0; i < t.Count; i++)
        {
            var q = t[i]; if (q.c == 1) continue; if (q.c == '\n') { x = seg = u = 0; continue; } double lo = q.a, hi = q.a; if (q.c == 0xFFFC) (lo, hi) = q.e.Contrib();
            if (i > 0 && BreakAt(t, i)) seg = 0;
            x += q.pre + hi + q.post; if (!q.sp) { seg += u + q.pre + lo + q.post; u = 0; max = Math.max(max, x); min = Math.max(min, seg); } else if (q.nb) u += q.a;
        }
    }
    static bool Skip(Element q) => q.nodeType == 3 ? string.IsNullOrWhiteSpace(q.data) : q.cs.abs;

    // ---- flex ----
    sealed class FI { public Element e; public double bas, hyp, min, max, size, ms, me, cs, ce, cross; public bool frozen, a0, a1, c0, c1; public Al al; }
    double Flex(double w, double h)
    {
        bool col = cs.column; double x0 = bl + pl, y0 = bt + pt, mainAv = col ? h : w, crossAv = col ? w : h, gM = Z0((col ? cs.gapR : cs.gapC).Of(mainAv)), gC = Z0((col ? cs.gapC : cs.gapR).Of(crossAv)); var it = new List<FI>();
        foreach (var q in boxes)
        {
            if (Skip(q)) { if (q.nodeType == 1) { q.sx = x0; q.sy = y0; } continue; }
            q.Box(w); var c = q.cs; bool tx = q.nodeType == 3; var al = tx || c.alignSelf == Al.Auto ? cs.alignItems : c.alignSelf; if (al == Al.Normal) al = Al.Stretch;
            var f = new FI { e = q, al = al }; if (col) { f.ms = q.mt; f.me = q.mb; f.cs = q.ml; f.ce = q.mr; } else { f.ms = q.ml; f.me = q.mr; f.cs = q.mt; f.ce = q.mb; }
            if (!tx) { f.a0 = (col ? c.mt : c.ml).isAuto; f.a1 = (col ? c.mb : c.mr).isAuto; f.c0 = (col ? c.ml : c.mt).isAuto; f.c1 = (col ? c.mr : c.mb).isAuto; }
            double spec = col ? q.SpecH(h) : q.SpecW(w), content = double.NaN; double Cont() { if (double.IsNaN(content)) { if (col) { q.Lay(w, double.NaN, CrossW(q, f, w), double.NaN, true); content = q.lh; } else { q.MinMax(); content = q.cmax; } } return content; }
            if (tx || c.basis.isAuto) f.bas = !double.IsNaN(spec) ? spec : q.Replaced && !col ? q.Natural(w).w + q.PadW : Cont(); else { double b = c.basis.Of(mainAv); f.bas = double.IsNaN(b) ? Cont() : col ? q.BH(b) : q.BW(b); }
            // 최소: auto 면 내용 크기 (스크롤 칸은 0)
            double mn = tx ? double.NaN : (col ? c.minH : c.minW).Of(mainAv), mx = tx ? double.NaN : (col ? c.maxH : c.maxW).Of(mainAv); f.max = double.IsNaN(mx) ? double.PositiveInfinity : col ? q.BH(mx) : q.BW(mx);
            if (!double.IsNaN(mn)) f.min = col ? q.BH(mn) : q.BW(mn);
            else if (!tx && c.overflowSet) f.min = col ? q.PadH : q.PadW;
            else if ((tx ? 1 : c.shrink) == 0) f.min = 0; // 줄지 않으니 볼 필요가 없다
            else { double m; if (col) m = Cont(); else { q.MinMax(); m = q.cmin; } if (!double.IsNaN(spec)) m = Math.min(m, spec); f.min = Math.min(m, f.max); }
            f.hyp = Math.max(f.min, Math.min(f.max, f.bas)); it.Add(f);
        }
        if (it.Exists((q) => q.e.nodeType == 1 && q.e.cs.order != 0)) it = it.OrderBy((q) => q.e.nodeType == 1 ? q.e.cs.order : 0).ToList();
        if (it.Count == 0) { baseY = double.NaN; return 0; }
        // 줄 나누기
        var ls = new List<List<FI>>(); { var l = new List<FI>(); double x = 0; foreach (var f in it) { double o = f.hyp + f.ms + f.me; if (cs.wrap && !double.IsNaN(mainAv) && l.Count > 0 && x + gM + o > mainAv + 0.02) { ls.Add(l); l = []; x = 0; } x += (l.Count > 0 ? gM : 0) + o; l.Add(f); } ls.Add(l); }
        double mainMax = 0, crossSum = 0; var lc = new double[ls.Count];
        for (int k = 0; k < ls.Count; k++)
        {
            var l = ls[k]; double sum = gM * (l.Count - 1); foreach (var f in l) sum += f.hyp + f.ms + f.me; double av = double.IsNaN(mainAv) ? sum : mainAv; Resolve(l, av - gM * (l.Count - 1), sum < av);
            double used = gM * (l.Count - 1), cr = 0; foreach (var f in l)
            {
                used += f.size + f.ms + f.me; var q = f.e;
                if (col) { f.cross = CrossW(q, f, w); q.Lay(w, h, f.cross, f.size, true); } else { q.Lay(w, h, f.size, double.NaN, true); f.cross = q.lh; }
                cr = Math.max(cr, f.cross + f.cs + f.ce);
            }
            lc[k] = cr; crossSum += cr; mainMax = Math.max(mainMax, used);
        }
        crossSum += gC * (ls.Count - 1); double cOff = 0, cGap = gC;
        if (!double.IsNaN(crossAv)) { if (!cs.wrap) lc[0] = crossAv; else { double fr = crossAv - crossSum; if (cs.alignContent is Al.Normal or Al.Stretch) { if (fr > 0) for (int k = 0; k < lc.Length; k++) lc[k] += fr / lc.Length; } else (cOff, cGap) = Dist(cs.alignContent, fr, ls.Count, gC); } }
        double cp = cOff;
        for (int k = 0; k < ls.Count; k++)
        {
            var l = ls[k]; double used = gM * (l.Count - 1); int autos = 0; foreach (var f in l) { used += f.size + f.ms + f.me; autos += (f.a0 ? 1 : 0) + (f.a1 ? 1 : 0); }
            double free = (double.IsNaN(mainAv) ? used : mainAv) - used, am = autos > 0 && free > 0 ? free / autos : 0; var (mp, mg) = am > 0 ? (0, gM) : Dist(cs.justifyContent, free, l.Count, gM);
            foreach (var f in l)
            {
                var q = f.e; bool auto = q.nodeType == 3 || (col ? cs2(q).width : cs2(q).height).isAuto; if (f.a0) f.ms += am; if (f.a1) f.me += am;
                double cr = f.cross; if (f.al == Al.Stretch && auto && !f.c0 && !f.c1 && !(q.Replaced && col)) { cr = lc[k] - f.cs - f.ce; cr = col ? q.ClampW(cr, w) : q.ClampH(cr, h); if (!col && q.tag == "img") cr = f.cross; }
                bool force = cr != f.cross || f.al == Al.Stretch && auto && !col; if (col) q.Lay(w, h, cr, f.size); else q.Lay(w, h, f.size, force ? cr : double.NaN);
                double cf = lc[k] - cr - f.cs - f.ce, co = f.cs; if (f.c0 || f.c1) co += f.c0 && f.c1 ? Math.max(0, cf / 2) : f.c0 ? Math.max(0, cf) : 0; else if (f.al == Al.Center) co += cf / 2; else if (f.al == Al.End) co += cf;
                double m = mp + f.ms; if (col) { q.lx = x0 + cp + co; q.ly = y0 + m; } else { q.lx = x0 + m; q.ly = y0 + cp + co; } q.Moved();
                if (double.IsNaN(baseY)) baseY = q.ly + (double.IsNaN(q.baseY) ? q.lh : q.baseY);
                mp += f.ms + f.size + f.me + mg;
            }
            cp += lc[k] + cGap;
        }
        return col ? mainMax : crossSum;
        static Cs cs2(Element q) => q.cs;
    }
    static double CrossW(Element q, FI f, double w) { double s = q.SpecW(w); if (!double.IsNaN(s)) return q.ClampW(s, w); if (q.Replaced) return q.UsedW(w, false); if (f.al == Al.Stretch && !f.c0 && !f.c1) return q.ClampW(w - q.ml - q.mr, w); q.MinMax(); return q.ClampW(Math.min(Math.max(q.cmin, w - q.ml - q.mr), q.cmax), w); }
    static (double, double) Dist(Al a, double free, int n, double gap) => a switch
    {
        Al.Center => (free / 2, gap), Al.End or Al.Right => (free, gap), Al.Between => n > 1 && free > 0 ? (0, gap + free / (n - 1)) : (0, gap),
        Al.Around => free > 0 ? (free / n / 2, gap + free / n) : (free / 2, gap), Al.Evenly => free > 0 ? (free / (n + 1), gap + free / (n + 1)) : (free / 2, gap), _ => (0, gap),
    };
    static void Resolve(List<FI> l, double av, bool grow)
    {
        foreach (var f in l) { f.frozen = false; f.size = f.bas; double k = f.e.nodeType == 3 ? (grow ? 0 : 1) : grow ? f.e.cs.grow : f.e.cs.shrink; if (k == 0 || grow && f.bas > f.hyp || !grow && f.bas < f.hyp) { f.size = f.hyp; f.frozen = true; } }
        double init = av; foreach (var f in l) init -= f.ms + f.me + (f.frozen ? f.size : f.bas);
        while (l.Exists((f) => !f.frozen))
        {
            double free = av, sum = 0, ssum = 0; foreach (var f in l) { free -= f.ms + f.me + (f.frozen ? f.size : f.bas); if (!f.frozen) { double g = f.e.nodeType == 3 ? (grow ? 0 : 1) : grow ? f.e.cs.grow : f.e.cs.shrink; sum += g; ssum += g * f.bas; } }
            if (sum < 1 && System.Math.Abs(init * sum) < System.Math.Abs(free)) free = init * sum;
            double viol = 0; var v = new double[l.Count];
            for (int i = 0; i < l.Count; i++) { var f = l[i]; if (f.frozen) continue; double g = f.e.nodeType == 3 ? 1 : grow ? f.e.cs.grow : f.e.cs.shrink, s = grow ? f.bas + free * g / sum : ssum > 0 ? f.bas + free * g * f.bas / ssum : f.bas, q = Math.max(f.min, Math.min(f.max, s)); v[i] = q - s; viol += v[i]; f.size = q; }
            for (int i = 0; i < l.Count; i++) if (!l[i].frozen && (System.Math.Abs(viol) < 1e-6 || viol > 0 && v[i] > 0 || viol < 0 && v[i] < 0)) l[i].frozen = true;
        }
    }

    // ---- grid ----
    sealed class GI { public Element e; public int r = -1, c = -1, rs = 1, cs = 1; public double w; }
    sealed class Grid
    {
        readonly Element g; readonly Cs s; public readonly List<GI> it = []; public GTrack[] cols, rows; double[] cw, rh;
        public Grid(Element g) { this.g = g; s = g.cs; foreach (var q in g.boxes) if (!Skip(q)) it.Add(new GI { e = q }); if (it.Exists((q) => q.e.nodeType == 1 && q.e.cs.order != 0)) it = it.OrderBy((q) => q.e.nodeType == 1 ? q.e.cs.order : 0).ToList(); }
        static readonly GTrack AUTO = new() { min = Len.Auto, max = Len.Auto };
        GTrack[] Expand(TrackList t, double av, double gap)
        {
            if (t == null) return []; if (t.rep == null) return t.t; double one = 0, fix = 0; foreach (var q in t.rep) one += TrackPx(q, av) + gap; foreach (var q in t.t) fix += TrackPx(q, av) + gap;
            int n = double.IsNaN(av) || one <= 0 ? 1 : (int)Math.max(1, System.Math.Floor((av + gap - fix) / one + 1e-6)); var l = new List<GTrack>(t.t); for (int i = 0; i < n; i++) l.InsertRange(t.at, t.rep); return [.. l];
        }
        static double TrackPx(GTrack q, double av) { double a = q.max.k == Len.LEN ? q.max.Of(Z0(av)) : 0, b = q.min.k == Len.LEN ? q.min.Of(Z0(av)) : 0; return Math.max(a, b); }
        static void Span(GridPos a, GridPos b, int n, out int at, out int span)
        {
            int L(int v) => v < 0 ? n + 1 + v : v - 1; at = -1; span = 1;
            if (a.line != 0 && b.line != 0) { int x = L(a.line), y = L(b.line); if (y < x) (x, y) = (y, x); at = x; span = System.Math.Max(1, y - x); }
            else if (a.line != 0) { at = L(a.line); span = System.Math.Max(1, b.span); } else if (b.line != 0) { span = System.Math.Max(1, a.span); at = L(b.line) - span; } else span = System.Math.Max(1, System.Math.Max(a.span, b.span));
        }
        void Place(int nc, int nr)
        {
            var occ = new HashSet<(int, int)>(); int cols = System.Math.Max(1, nc);
            foreach (var q in it) { if (q.e.nodeType == 3) { q.r = q.c = -1; q.rs = q.cs = 1; continue; } var c = q.e.cs; Span(c.c0, c.c1, nc, out q.c, out q.cs); Span(c.r0, c.r1, nr, out q.r, out q.rs); cols = System.Math.Max(cols, (q.c < 0 ? 0 : q.c) + q.cs); }
            bool Free(GI q, int r, int c) { for (int i = 0; i < q.rs; i++) for (int j = 0; j < q.cs; j++) if (occ.Contains((r + i, c + j))) return false; return true; }
            void Take(GI q, int r, int c) { q.r = r; q.c = c; for (int i = 0; i < q.rs; i++) for (int j = 0; j < q.cs; j++) occ.Add((r + i, c + j)); }
            foreach (var q in it) if (q.r >= 0 && q.c >= 0) Take(q, q.r, q.c);
            foreach (var q in it) if (q.r >= 0 && q.c < 0) { int c = 0; while (!Free(q, q.r, c)) c++; cols = System.Math.Max(cols, c + q.cs); Take(q, q.r, c); }
            int cr = 0, cc = 0;
            foreach (var q in it) if (q.r < 0)
            {
                if (q.c >= 0) { if (q.c < cc) cr++; cc = q.c; while (!Free(q, cr, cc)) cr++; Take(q, cr, cc); }
                else { while (true) { if (cc + q.cs > cols) { cr++; cc = 0; } if (Free(q, cr, cc)) break; cc++; } Take(q, cr, cc); }
            }
            ncols = cols; nrows = nr; foreach (var q in it) nrows = System.Math.Max(nrows, q.r + q.rs);
        }
        int ncols, nrows;
        static GTrack[] Pad(GTrack[] t, int n) { if (t.Length >= n) return t; var r = new GTrack[n]; for (int i = 0; i < n; i++) r[i] = i < t.Length ? t[i] : AUTO; return r; }
        // 칸 크기 정하기. mode: 0 보통, 1 최소 내용, 2 최대 내용
        static double[] Size(GTrack[] t, List<(int at, int n, double auto, double min, double max)> it, double av, double gap, int mode, bool stretch)
        {
            int n = t.Length; var b = new double[n]; var lim = new double[n]; bool Fr(int i) => t[i].max.k == Len.FR;
            for (int i = 0; i < n; i++) { double m = t[i].min.k == Len.LEN ? t[i].min.Of(av) : double.NaN; b[i] = double.IsNaN(m) ? 0 : m; m = t[i].max.k == Len.LEN ? t[i].max.Of(av) : double.NaN; lim[i] = Fr(i) ? b[i] : double.IsNaN(m) ? double.PositiveInfinity : Math.max(m, b[i]); }
            double Min(int i, in (int at, int n, double auto, double min, double max) q) => t[i].min.k switch { Len.MAXC => q.max, Len.MINC => q.min, _ => q.auto };
            foreach (var q in it) if (q.n == 1) { int i = q.at; if (t[i].min.k != Len.LEN) b[i] = Math.max(b[i], Min(i, q)); if (!Fr(i) && t[i].max.k != Len.LEN) lim[i] = Math.max(double.IsInfinity(lim[i]) ? 0 : lim[i], t[i].max.k == Len.MINC ? q.min : q.max); }
            foreach (var q in it.OrderBy((q) => q.n)) if (q.n > 1)
            {
                var ix = new List<int>(); bool fr = false; for (int i = q.at; i < q.at + q.n; i++) if (Fr(i)) fr = true; for (int i = q.at; i < q.at + q.n; i++) if (t[i].min.k != Len.LEN && (!fr || Fr(i))) ix.Add(i); if (ix.Count == 0) continue;
                double have = gap * (q.n - 1), hl = have; for (int i = q.at; i < q.at + q.n; i++) { have += b[i]; hl += double.IsInfinity(lim[i]) ? b[i] : lim[i]; }
                double ex = q.auto - have; if (ex > 0) Spread(b, ix, ex, lim); if (!fr) { hl = gap * (q.n - 1); for (int i = q.at; i < q.at + q.n; i++) { if (lim[i] < b[i]) lim[i] = b[i]; hl += double.IsInfinity(lim[i]) ? b[i] : lim[i]; } ex = q.max - hl; if (ex > 0) foreach (int i in ix) lim[i] = (double.IsInfinity(lim[i]) ? b[i] : lim[i]) + ex / ix.Count; }
            }
            for (int i = 0; i < n; i++) { if (double.IsInfinity(lim[i])) lim[i] = b[i]; if (lim[i] < b[i]) lim[i] = b[i]; }
            double gaps = gap * Math.max(0, n - 1); double Sum() { double z = gaps; foreach (double v in b) z += v; return z; }
            if (mode == 2) { for (int i = 0; i < n; i++) b[i] = lim[i]; }
            else if (mode == 0)
            {
                double free = double.IsNaN(av) ? double.PositiveInfinity : av - Sum();
                while (free > 1e-6) { var o = new List<int>(); for (int i = 0; i < n; i++) if (!Fr(i) && b[i] < lim[i] - 1e-6) o.Add(i); if (o.Count == 0) break; double d = free / o.Count; foreach (int i in o) d = Math.min(d, lim[i] - b[i]); foreach (int i in o) b[i] += d; free -= d * o.Count; }
            }
            bool any = false; for (int i = 0; i < n; i++) any |= Fr(i);
            if (any && mode != 1)
            {
                double f = 0;
                if (double.IsNaN(av)) { for (int i = 0; i < n; i++) if (Fr(i)) f = Math.max(f, b[i] / Math.max(1, t[i].max.px)); foreach (var q in it) { double sp = q.max - gap * (q.n - 1), fs = 0; for (int i = q.at; i < q.at + q.n; i++) if (Fr(i)) fs += t[i].max.px; else sp -= b[i]; if (fs > 0) f = Math.max(f, sp / Math.max(1, fs)); } }
                else { var inf = new bool[n]; while (true) { double left = av - gaps, fs = 0; for (int i = 0; i < n; i++) if (Fr(i) && !inf[i]) fs += t[i].max.px; else left -= b[i]; f = Math.max(0, left / Math.max(1, fs)); bool again = false; for (int i = 0; i < n; i++) if (Fr(i) && !inf[i] && f * t[i].max.px < b[i] - 1e-9) { inf[i] = true; again = true; } if (!again) break; } }
                for (int i = 0; i < n; i++) if (Fr(i)) b[i] = Math.max(b[i], f * t[i].max.px);
            }
            if (mode == 0 && stretch && !double.IsNaN(av)) { int k = 0; for (int i = 0; i < n; i++) if (t[i].max.isAuto) k++; double free = av - Sum(); if (k > 0 && free > 0) for (int i = 0; i < n; i++) if (t[i].max.isAuto) b[i] += free / k; }
            return b;
        }
        static void Spread(double[] b, List<int> ix, double ex, double[] lim)
        {
            var o = new List<int>(ix); while (ex > 1e-6 && o.Count > 0) { double d = ex / o.Count; foreach (int i in o) if (!double.IsInfinity(lim[i])) d = Math.min(d, Math.max(0, lim[i] - b[i])); foreach (int i in o) b[i] += d; ex -= d * o.Count; o.RemoveAll((i) => !double.IsInfinity(lim[i]) && lim[i] - b[i] < 1e-6); }
            if (ex > 1e-6) foreach (int i in ix) b[i] += ex / ix.Count;
        }
        List<(int, int, double, double, double)> ColItems()
        {
            var l = new List<(int, int, double, double, double)>();
            foreach (var q in it) { var (a, b) = q.e.Contrib(); double au = a; if (q.e.nodeType == 1 && (q.e.cs.overflowSet || !q.e.cs.minW.isAuto) && !(q.e.cs.width.isLen && q.e.cs.width.pct == 0)) au = (q.e.cs.minW.isLen ? q.e.BW(q.e.cs.minW.px) : q.e.PadW) + q.e.ml + q.e.mr; l.Add((q.c, q.cs, au, a, b)); }
            return l;
        }
        public double Intrinsic(bool max)
        {
            double gap = Z0(s.gapC.Of(0)); var t = Expand(s.cols, double.NaN, gap); Place(t.Length, s.rows?.t.Length ?? 0); t = Pad(t, ncols); var b = Size(t, ColItems(), double.NaN, gap, max ? 2 : 1, false); double z = gap * (b.Length - 1); foreach (double v in b) z += v; return it.Count == 0 && s.cols == null ? 0 : z;
        }
        static double Off(double[] b, double[] pos, int at, int n) => pos[at + n - 1] + b[at + n - 1] - pos[at];
        public double Lay(double w, double h)
        {
            double gc = Z0(s.gapC.Of(w)), gr = Z0(s.gapR.Of(h)), x0 = g.bl + g.pl, y0 = g.bt + g.pt; foreach (var q in g.boxes) if (q.nodeType == 1 && q.cs.abs) { q.sx = x0; q.sy = y0; }
            cols = Expand(s.cols, w, gc); int er = s.rows?.t.Length ?? 0; Place(cols.Length, er); cols = Pad(cols, ncols); if (it.Count == 0 && er == 0) return 0;
            cw = Size(cols, ColItems(), w, gc, 0, s.justifyContent is Al.Normal or Al.Stretch); var cx = Pos(cw, gc, w, s.justifyContent);
            var ri = new List<(int, int, double, double, double)>();
            foreach (var q in it)
            {
                double aw = Off(cw, cx, q.c, q.cs); var e = q.e; e.Box(aw); var js = Just(e); q.w = e.UsedW(aw, js == Al.Stretch); e.Lay(aw, double.NaN, q.w, double.NaN, true);
                double o = e.lh + e.mt + e.mb, au = o; if (e.nodeType == 1 && (e.cs.overflowSet || !e.cs.minH.isAuto) && e.cs.height.isAuto) au = Math.min(o, (e.cs.minH.isLen ? e.BH(e.cs.minH.px) : e.PadH) + e.mt + e.mb); ri.Add((q.r, q.rs, au, o, o));
            }
            rows = Pad(Expand(s.rows, h, gr), nrows); rh = Size(rows, ri, h, gr, 0, s.alignContent is Al.Normal or Al.Stretch); var ry = Pos(rh, gr, h, s.alignContent);
            foreach (var q in it)
            {
                double aw = Off(cw, cx, q.c, q.cs), ah = Off(rh, ry, q.r, q.rs); var e = q.e; var c = e.cs; bool tx = e.nodeType == 3; var al = tx || c.alignSelf == Al.Auto ? s.alignItems : c.alignSelf; if (al == Al.Normal) al = e.Replaced ? Al.Start : Al.Stretch;
                bool ah0 = tx || c.height.isAuto; double fh = double.NaN; if (al == Al.Stretch && ah0 && !e.Replaced && !(!tx && (c.mt.isAuto || c.mb.isAuto))) fh = e.ClampH(ah - e.mt - e.mb, ah);
                e.Lay(aw, ah, q.w, fh); double fx = aw - e.lw - e.ml - e.mr, fy = ah - e.lh - e.mt - e.mb; var js = Just(e);
                e.lx = x0 + cx[q.c] + e.ml + (!tx && c.ml.isAuto ? c.mr.isAuto ? fx / 2 : fx : js switch { Al.Center => fx / 2, Al.End or Al.Right => fx, _ => 0 }); e.ly = y0 + ry[q.r] + e.mt + (!tx && c.mt.isAuto ? c.mb.isAuto ? fy / 2 : fy : al switch { Al.Center => fy / 2, Al.End => fy, _ => 0 }); e.Moved();
            }
            var f = it.Count == 0 ? null : it.MinBy((q) => q.r * 1000 + q.c); if (f != null) g.baseY = f.e.ly + (double.IsNaN(f.e.baseY) ? f.e.lh : f.e.baseY);
            double z = gr * Math.max(0, rh.Length - 1); foreach (double v in rh) z += v; return z;
        }
        Al Just(Element e) { var j = e.nodeType == 3 || e.cs.justifySelf == Al.Auto ? s.justifyItems : e.cs.justifySelf; if (j == Al.Normal) j = e.Replaced ? Al.Start : Al.Stretch; if (e.nodeType == 1 && (e.cs.ml.isAuto || e.cs.mr.isAuto) && j == Al.Stretch) j = Al.Start; return j; }
        static double[] Pos(double[] b, double gap, double av, Al a) { double z = gap * Math.max(0, b.Length - 1); foreach (double v in b) z += v; var (p, g) = double.IsNaN(av) ? (0, gap) : Dist(a, av - z, b.Length, gap); var r = new double[b.Length]; for (int i = 0; i < b.Length; i++) { r[i] = p; p += b[i] + g; } return r; }
    }
    double GridBox(double w, double h) => new Grid(this).Lay(w, h);

    // ---- 띄운 것 ----
    internal void LayAbs()
    {
        var p = lp; var d = Dom.document; double cw, ch; if (p == d.documentElement) { cw = Math.round(d.vw * d.dpr); ch = Math.round(d.vh * d.dpr); } else { cw = p.lw - p.bl - p.br - p.sbw; ch = p.lh - p.bt - p.bb; }
        Box(cw); var c = cs; double l = c.left.Of(cw), r = c.right.Of(cw), t = c.top.Of(ch), b = c.bottom.Of(ch), w = SpecW(cw), h = SpecH(ch); bool stat = double.IsNaN(l) && double.IsNaN(r);
        if (!double.IsNaN(w)) w = ClampW(w, cw);
        else if (!stat && !double.IsNaN(l) && !double.IsNaN(r) && !Replaced && tag != "button") w = ClampW(Math.max(0, cw - l - r - ml - mr), cw);
        else if (Replaced) w = ClampW(Natural(cw).w + PadW, cw);
        else { double av = cw - Z0(l) - Z0(r) - ml - mr; MinMax(); w = ClampW(Math.min(Math.max(cmin, av), cmax), cw); }
        if (!double.IsNaN(h)) h = ClampH(h, ch); else if (!double.IsNaN(t) && !double.IsNaN(b) && !Replaced && tag != "button") h = ClampH(Math.max(0, ch - t - b - mt - mb), ch);
        // 높이가 내용으로 정해지면 max-height 의 % 도 여기서 (cb 높이 기준)
        Lay(cw, ch, w, h);
        double ox = 0, oy = 0; if (stat || double.IsNaN(t) && double.IsNaN(b)) { for (var q = sp; q != null && q != p; q = q.lp) { ox += q.lx; oy += q.ly - (q.lp?.scrollY ?? 0); } var z = sp.cs; if (z.isGrid || z.isFlex) { double iw = sp.lw - sp.PadW, ih = sp.lh - sp.PadH; var j = z.isGrid ? z.justifyItems : z.justifyContent; var a = z.alignItems; if (j == Al.Center) ox += (iw - lw) / 2; else if (j == Al.End) ox += iw - lw; if (a == Al.Center) oy += (ih - lh) / 2; else if (a == Al.End) oy += ih - lh; } }
        lx = !double.IsNaN(l) ? p.bl + l + ml : !double.IsNaN(r) ? p.bl + cw - r - mr - lw : ox + Z0(sx) + ml; ly = !double.IsNaN(t) ? p.bt + t + mt : !double.IsNaN(b) ? p.bt + ch - b - mb - lh : oy + Z0(sy) + mt; Moved();
    }

    // ---- 상자 나무 ----
    internal void Build(int dep)
    {
        depth = dep; absKids = null; var l = new List<Element>(); Collect(this, l, dep); boxes = l.Count == 0 ? [] : [.. l];
    }
    void Collect(Element p, List<Element> l, int dep)
    {
        void One(Element q)
        {
            if (q.cs == null || q.cs.display == Disp.None) return; if (q.nodeType == 3) { if (q.data != "") { q.lp = this; q.depth = dep + 1; l.Add(q); } return; }
            if (q.cs.display == Disp.Contents) { Collect(q, l, dep); return; }
            q.lp = this; q.sp = this; if (cs.display == Disp.Inline) q.lp = lp; q.bfc = cs.isFlex || cs.isGrid || q.cs.abs || q.cs.overflowSet || q.cs.inlineLevel || q.tag == "button";
            if (q.cs.abs) { var c = this; if (q.cs.position == Pos.Fixed) while (c.lp != null && !c.cs.hasXf) c = Up(c); else while (c.lp != null && c.cs.position == Pos.Static && !c.cs.hasXf) c = Up(c); q.lp = c; Dom.document.absAll.Add(q); }
            q.Build(dep + 1);
            l.Add(q);
        }
        static Element Up(Element c) => c.parent == null ? c.lp : c.cs.abs ? c.lp : Real(c);
        static Element Real(Element c) { var q = c.parent; while (q.parent != null && q.cs.display == Disp.Contents) q = q.parent; return q; }
        if (p.pbef != null) One(p.pbef); foreach (var q in p.kids) One(q); if (p.paft != null) One(p.paft);
    }
    // 인라인 요소의 lp 는 줄을 가진 상자
    internal void FixInline(Element box) { foreach (var q in boxes) { if (q.nodeType == 3 || !q.cs.abs) q.lp = box; if (q.nodeType == 1 && q.cs.display == Disp.Inline) q.FixInline(box); } }

    // ---- 화면 자리 ----
    /// 부모(lp) 상자에서 이 상자로: 위치 + translate + transform
    internal Transform2D LocalXf()
    {
        var m = new Transform2D(0, new Vector2((float)lx, (float)ly)); var c = cs; if (nodeType == 3 || !c.hasXf) return m; return m * OwnXf();
    }
    internal Transform2D OwnXf()
    {
        var c = cs; var m = Transform2D.Identity; if (c.hasTr) m = m.TranslatedLocal(new Vector2((float)c.trX.Of(lw), (float)c.trY.Of(lh)));
        if (c.transform != null)
        {
            var o = new Vector2((float)c.orX.Of(lw), (float)c.orY.Of(lh)); m = m.TranslatedLocal(o);
            foreach (var x in c.transform) m *= x.f switch { "t" => new Transform2D(0, new Vector2((float)x.x.Of(lw), (float)x.y.Of(lh))), "r" => new Transform2D((float)x.a, Vector2.Zero), _ => new Transform2D(new Vector2((float)x.a, 0), new Vector2(0, (float)x.b), Vector2.Zero) };
            m = m.TranslatedLocal(-o);
        }
        return m;
    }
    internal Transform2D ScreenXf() { var m = LocalXf(); for (var q = lp; q != null; q = q.lp) { if (q.scrollY != 0) m = new Transform2D(0, new Vector2(0, -(float)q.scrollY)) * m; m = q.LocalXf() * m; } return m; }
    DomRect ClientRect()
    {
        double d = Dom.document.dpr; if (!Rendered || cs.display == Disp.Contents || nodeType == 3 && lp == null) return default;
        double x = 0, y = 0; bool plain = true; for (var q = this; q != null; q = q.lp) { if (q.nodeType == 1 && q.cs.hasXf) { plain = false; break; } x += q.lx; y += q.ly; if (q.lp != null) y -= q.lp.scrollY; }
        if (double.IsNaN(lw)) return default; if (plain) return new DomRect(x / d, y / d, lw / d, lh / d);
        var r = ScreenXf() * new Rect2(0, 0, (float)lw, (float)lh); return new DomRect(r.Position.X / d, r.Position.Y / d, r.Size.X / d, r.Size.Y / d);
    }
    /// 크롬과 같은 규칙: 확대율(zoom)이 바뀌는 곳에서도 멈춘다. fixed 는 보통 null 이지만 자기에게 zoom 이 걸려 있으면 부모가 나온다 (#boss, #hud …)
    Element OffsetParent()
    {
        bool fix = cs.position == Pos.Fixed;
        for (var q = parent; q != null; q = q.parent) if (q.cs.hasXf || q.cs.zoom != cs.zoom || !fix && (q.cs.position != Pos.Static || q == Dom.document.body)) return q;
        return null;
    }
    double OffsetIn(bool x)
    {
        static double At(Element e, bool x) { double v = 0; for (var q = e; q != null; q = q.lp) v += x ? q.lx : q.ly; return v; }
        var o = OffsetParent(); return At(this, x) - (o == null ? 0 : At(o, x) + (x ? o.bl : o.bt));
    }
    internal double MaxScroll => Math.max(0, scrollH - (lh - bt - bb));
    internal void ScrollTo(double y) { y = System.Math.Clamp(y, 0, MaxScroll); if (!cs.scrollY && !cs.clip || y == scrollY) return; scrollY = y; ScrollDirty(); }
    void IntoView()
    {
        for (var q = lp; q != null; q = q.lp) if (q.cs.overflowSet && q.MaxScroll > 0)
        {
            double y = 0; for (var z = this; z != null && z != q; z = z.lp) y += z.ly; double top = y - q.bt, bot = top + lh, view = q.lh - q.bt - q.bb;
            if (top < q.scrollY && bot > q.scrollY + view) continue; if (top < q.scrollY) q.ScrollTo(top); else if (bot > q.scrollY + view) q.ScrollTo(bot - view);
        }
    }
    /// 글자 마디의 자리 (시험용): 조각들을 감싼 상자
    internal DomRect TextRect()
    {
        if (lines == null || lp == null) return ClientRect(); double x0 = 1e9, x1 = -1e9, y0 = 1e9, y1 = -1e9; foreach (var l in lines) foreach (var f in l.f) { x0 = Math.min(x0, f.x); x1 = Math.max(x1, f.x + f.w); y0 = Math.min(y0, l.baseY - cs.Asc); y1 = Math.max(y1, l.baseY + cs.Desc); }
        var r = ScreenXf() * new Rect2((float)x0, (float)y0, (float)(x1 - x0), (float)(y1 - y0)); double d = Dom.document.dpr; return new DomRect(r.Position.X / d, r.Position.Y / d, r.Size.X / d, r.Size.Y / d);
    }
    internal void RootLay(double w, double h) => Lay(w, h, w, h);
}

public partial class Document
{
    internal bool layoutWork = true, rootDirty = true, paintTree = true; internal readonly HashSet<Element> absDirty = []; internal readonly List<Element> absAll = []; internal readonly HashSet<Element> clamp = [];
    /// 고전 스크롤 막대 (thin) 의 두께
    internal double Scrollbar() => Math.round(10 * dpr);
    internal void LayoutAll()
    {
        var root = documentElement; if (root.cs == null) return;
        if (treeDirty)
        {
            treeDirty = false; paintTree = true; absAll.Clear(); root.lp = null; root.bfc = true; root.Build(0); Inl(root);
            foreach (var q in absAll) (q.lp.absKids ??= []).Add(q);
            static void Inl(Element e) { foreach (var q in e.boxes) if (q.nodeType == 1) { if (q.cs.display == Disp.Inline) q.FixInline(e); Inl(q); } }
        }
        if (!layoutWork) return; layoutWork = false; double w = Math.round(vw * dpr), h = Math.round(vh * dpr);
        if (rootDirty) { rootDirty = false; root.RootLay(w, h); }
        if (absDirty.Count > 0) { var l = absDirty.Where((q) => q.Rendered && q.lp != null).OrderBy((q) => q.depth).ToArray(); absDirty.Clear(); foreach (var q in l) if (q.layoutDirty) q.LayAbs(); }
        if (clamp.Count > 0) { foreach (var q in clamp) if (q.Rendered && q.scrollY > q.MaxScroll) { q.scrollY = q.MaxScroll; q.ScrollDirty(); } clamp.Clear(); }
    }
}
