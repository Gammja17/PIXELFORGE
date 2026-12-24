// 작은 DOM: page.html 과 ui.js 를 거의 그대로 쓰기 위한 요소 나무. 이름은 전부 브라우저와 같다
//
//  using static MechaScrap.Dom;   →  document, window, innerWidth, addEventListener, matchMedia, getComputedStyle ...
//  document.getElementById("hud").hidden = false;  el.classList.toggle("on", v);  el.style.width = $"{str(k * 100)}%";
//  el.innerHTML = $"<b>{name}</b>";  el.addEventListener("click", (e) => ...);  _ = el.offsetWidth; (스타일/배치 다시 계산)
//
//  브라우저와 다른 점: 글자 마디도 Element 다 (nodeType == 3, tagName "#text"). firstChild.style 처럼 이어 쓰기 쉽게.
//  모양 계산은 Css.cs, 자리 잡기는 Layout.cs, 그리기는 Paint.cs, 입력은 UiRoot.cs
using System.Text;

namespace MechaScrap;

// ---- 이벤트 ----
public class DomEvent(string type)
{
    public string type = type;
    public EventTarget target, currentTarget; public Element relatedTarget;
    public bool bubbles = true, cancelable = true, isTrusted;
    // 포인터 / 마우스 (CSS 픽셀)
    public double clientX, clientY, movementX, movementY, deltaY; public int pointerId, button, buttons; public string pointerType = "mouse";
    /// 대상 요소 왼쪽 위에서부터
    public double offsetX => target is Element t ? clientX - t.getBoundingClientRect().left : clientX;
    public double offsetY => target is Element t ? clientY - t.getBoundingClientRect().top : clientY;
    // 키보드: key 는 브라우저 KeyboardEvent.key 와 같다 (" ", "Enter", "a", "ArrowUp" ...)
    public string key = "", code = ""; public bool repeat, shiftKey, ctrlKey, altKey, metaKey;
    // animationend / transitionend
    public string animationName, propertyName;
    public bool defaultPrevented; internal bool stop, stopNow;
    public void preventDefault() { if (cancelable) defaultPrevented = true; }
    public void stopPropagation() => stop = true;
    public void stopImmediatePropagation() => stop = stopNow = true;
    /// e.target 을 요소로 (창이나 문서면 null)
    public Element el => target as Element;
}

public class EventTarget
{
    sealed class L { public string type; public Delegate key; public Action<DomEvent> fn; public bool cap, once, dead; }
    List<L> ls;
    public void addEventListener(string type, Action<DomEvent> fn, bool capture = false, bool once = false) { if (ls != null && ls.Exists((q) => !q.dead && q.type == type && q.key == (Delegate)fn && q.cap == capture)) return; (ls ??= []).Add(new L { type = type, key = fn, fn = fn, cap = capture, once = once }); }
    public void addEventListener(string type, Action fn, bool capture = false, bool once = false) => (ls ??= []).Add(new L { type = type, key = fn, fn = (_) => fn(), cap = capture, once = once });
    public void removeEventListener(string type, Action<DomEvent> fn, bool capture = false) => Off(type, fn, capture);
    public void removeEventListener(string type, Action fn, bool capture = false) => Off(type, fn, capture);
    void Off(string type, Delegate fn, bool capture) { if (ls == null) return; foreach (var q in ls) if (q.type == type && q.key == fn && q.cap == capture) q.dead = true; ls.RemoveAll((q) => q.dead); }
    public Action<DomEvent> onclick, onpointerdown, onpointerup, onpointermove, oninput, onchange, onkeydown;
    // 게임 입력처럼 먼저 불려야 하는 것
    internal void AddFirst(string type, Action<DomEvent> fn, int at) => (ls ??= []).Insert(System.Math.Min(at, ls.Count), new L { type = type, key = fn, fn = fn });
    internal void ClearListeners() { if (ls != null) foreach (var q in ls) q.dead = true; ls = null; onclick = onpointerdown = onpointerup = onpointermove = oninput = onchange = onkeydown = null; }
    internal bool Has(string type) => ls != null && ls.Exists((q) => q.type == type);
    internal void Fire(DomEvent e, bool capture)
    {
        e.currentTarget = this;
        if (ls != null) foreach (var q in ls.ToArray())
        {
            if (q.dead || q.type != e.type || q.cap != capture) continue;
            if (q.once) { q.dead = true; ls.Remove(q); }
            Dom.Guard(() => q.fn(e));
            if (e.stopNow) return;
        }
        if (capture) return;
        var on = e.type switch { "click" => onclick, "pointerdown" => onpointerdown, "pointerup" => onpointerup, "pointermove" => onpointermove, "input" => oninput, "change" => onchange, "keydown" => onkeydown, _ => null };
        if (on != null) Dom.Guard(() => on(e));
    }
    /// 캡처 → 대상 → 거품 순서. 막혔으면 (preventDefault) false
    public bool dispatchEvent(DomEvent e)
    {
        e.target = this;
        var path = new List<EventTarget>();
        if (this is Element el) { for (var q = el; q != null; q = q.parentElement) path.Add(q); if (path[^1] == (EventTarget)Dom.document?.documentElement) { path.Add(Dom.document); path.Add(Dom.window); } }
        else { path.Add(this); if (this is Document) path.Add(Dom.window); }
        for (int i = path.Count - 1; i >= 0 && !e.stop; i--) path[i].Fire(e, true);
        if (!e.stop) Fire(e, false);
        if (e.bubbles) for (int i = 1; i < path.Count && !e.stop; i++) path[i].Fire(e, false);
        e.currentTarget = null;
        return !e.defaultPrevented;
    }
}

public class Window : EventTarget { }

public struct DomRect(double left, double top, double width, double height)
{
    public double left = left, top = top, width = width, height = height;
    public readonly double right => left + width; public readonly double bottom => top + height; public readonly double x => left; public readonly double y => top;
    public override readonly string ToString() => $"{left:0.##},{top:0.##} {width:0.##}x{height:0.##}";
}

/// 숫자든 글자든 받는 CSS 값 (style.opacity = 0.5, style.zIndex = 30)
public readonly struct CssVal(string s)
{
    readonly string s = s;
    public static implicit operator CssVal(string v) => new(v);
    public static implicit operator CssVal(double v) => new(str(v));
    public static implicit operator CssVal(int v) => new(v.ToString());
    public static implicit operator string(CssVal v) => v.s ?? "";
    public override string ToString() => s ?? "";
}

/// el.style. 속성 이름은 camelCase 멤버로, 나머지는 style["fontSize"] 나 setProperty("font-size", ..)
public class InlineStyle(Element el)
{
    internal readonly OrderedDictionary<string, (string v, bool imp)> d = new(); internal Decl[] decls;
    static readonly Dictionary<string, string> kebabs = [];
    public static string kebab(string k)
    {
        if (kebabs.TryGetValue(k, out var r)) return r;
        if (k.StartsWith("--")) return kebabs[k] = k;
        var b = new StringBuilder(); foreach (char c in k) if (c is >= 'A' and <= 'Z') b.Append('-').Append((char)(c + 32)); else b.Append(c);
        return kebabs[k] = b.ToString();
    }
    public string this[string k] { get => getPropertyValue(kebab(k)); set => setProperty(kebab(k), value); }
    public string getPropertyValue(string k) => d.TryGetValue(k, out var v) ? v.v : "";
    public void setProperty(string k, string v, string priority = "")
    {
        if (string.IsNullOrEmpty(v)) { removeProperty(k); return; }
        bool imp = priority == "important"; v = v.Trim();
        if (d.TryGetValue(k, out var o) && o.v == v && o.imp == imp) return;
        d[k] = (v, imp); decls = null; if (imp || !el.QuickInline(k)) el.InvalidateInline();
    }
    public void setProperty(string k, double v) => setProperty(k, str(v));
    public void removeProperty(string k) { if (d.Remove(k)) Changed(); }
    void Changed() { decls = null; el.InvalidateInline(); }
    public string cssText
    {
        get { var b = new StringBuilder(); foreach (var (k, v) in d) b.Append(k).Append(": ").Append(v.v).Append(v.imp ? " !important; " : "; "); return b.ToString().TrimEnd(); }
        set { d.Clear(); foreach (var q in Css.ParseDecls(value ?? "")) d[q.name] = (q.value, q.important); Changed(); }
    }
    /// Object.assign(el.style, { position: 'fixed', zIndex: 95 }) → el.style.assign(("position", "fixed"), ("zIndex", 95))
    public InlineStyle assign(params (string k, CssVal v)[] a) { foreach (var (k, v) in a) this[k] = v; return this; }
    string G(string k) => getPropertyValue(k); void S(string k, string v) => setProperty(k, v);
    public string width { get => G("width"); set => S("width", value); }
    public string height { get => G("height"); set => S("height", value); }
    public string minWidth { get => G("min-width"); set => S("min-width", value); }
    public string maxWidth { get => G("max-width"); set => S("max-width", value); }
    public string minHeight { get => G("min-height"); set => S("min-height", value); }
    public string maxHeight { get => G("max-height"); set => S("max-height", value); }
    public string left { get => G("left"); set => S("left", value); }
    public string top { get => G("top"); set => S("top", value); }
    public string right { get => G("right"); set => S("right", value); }
    public string bottom { get => G("bottom"); set => S("bottom", value); }
    public string position { get => G("position"); set => S("position", value); }
    public string display { get => G("display"); set => S("display", value); }
    public string visibility { get => G("visibility"); set => S("visibility", value); }
    public string transform { get => G("transform"); set => S("transform", value); }
    public string translate { get => G("translate"); set => S("translate", value); }
    public string animation { get => G("animation"); set => S("animation", value); }
    public string transition { get => G("transition"); set => S("transition", value); }
    public string cursor { get => G("cursor"); set => S("cursor", value); }
    public string color { get => G("color"); set => S("color", value); }
    public string background { get => G("background"); set => S("background", value); }
    public string border { get => G("border"); set => S("border", value); }
    public string boxShadow { get => G("box-shadow"); set => S("box-shadow", value); }
    public string boxSizing { get => G("box-sizing"); set => S("box-sizing", value); }
    public string font { get => G("font"); set => S("font", value); }
    public string fontSize { get => G("font-size"); set => S("font-size", value); }
    public string lineHeight { get => G("line-height"); set => S("line-height", value); }
    public string textAlign { get => G("text-align"); set => S("text-align", value); }
    public string whiteSpace { get => G("white-space"); set => S("white-space", value); }
    public string padding { get => G("padding"); set => S("padding", value); }
    public string margin { get => G("margin"); set => S("margin", value); }
    public string pointerEvents { get => G("pointer-events"); set => S("pointer-events", value); }
    public CssVal opacity { get => G("opacity"); set => S("opacity", value); }
    public CssVal zIndex { get => G("z-index"); set => S("z-index", value); }
}

public class ClassList(Element el) : IEnumerable<string>
{
    public bool contains(string c) { foreach (var q in el.cls) if (q == c) return true; return false; }
    public void add(params ReadOnlySpan<string> c) { foreach (var q in c) toggle(q, true); }
    public void remove(params ReadOnlySpan<string> c) { foreach (var q in c) toggle(q, false); }
    public bool toggle(string c) => toggle(c, !contains(c));
    public bool toggle(string c, bool on)
    {
        if (string.IsNullOrEmpty(c) || contains(c) == on) return on;
        el.cls = on ? [.. el.cls, c] : Array.FindAll(el.cls, (q) => q != c);
        el.InvalidateClass(c); Dom.Mutated(el, "class");
        return on;
    }
    public int length => el.cls.Length;
    public IEnumerator<string> GetEnumerator() => ((IEnumerable<string>)el.cls).GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}

/// el.dataset["vol"] = data-vol. 없으면 null (JS 의 undefined)
public class DataSet(Element el)
{
    static readonly Dictionary<string, string> names = [];
    static string K(string k) => names.TryGetValue(k, out var r) ? r : names[k] = "data-" + InlineStyle.kebab(k);
    public string this[string k] { get => el.getAttribute(K(k)); set => el.setAttribute(K(k), value); }
    public bool has(string k) => el.hasAttribute(K(k));
    public void delete(string k) => el.removeAttribute(K(k));
}

/// <input type=file> 의 files[0]
public class DomFile { public string name; public long size; public Func<string> read; public string text() => read(); }

public partial class Element : EventTarget
{
    internal static readonly string[] NOCLS = [];
    public readonly string tagName;               // 대문자. 글자 마디는 "#text"
    internal readonly string tag;                 // 소문자
    public readonly int nodeType;                 // 1 요소, 3 글자
    internal string[] cls = NOCLS; string _id = ""; Dictionary<string, string> attrs;
    internal List<Element> kids = NOKIDS; static readonly List<Element> NOKIDS = [];
    internal Element parent; internal string data;  // data: 글자 마디의 글
    InlineStyle _style; ClassList _cl; DataSet _ds;

    internal Element(string tag, string text = null) { this.tag = tag; nodeType = text == null ? 1 : 3; tagName = text == null ? tag.ToUpperInvariant() : tag; data = text; }

    // ---- 이름과 속성 ----
    public string id { get => _id; set => setAttribute("id", value); }
    public string className { get => string.Join(' ', cls); set => setAttribute("class", value); }
    public ClassList classList => _cl ??= new(this);
    public DataSet dataset => _ds ??= new(this);
    public InlineStyle style => _style ??= new(this);
    internal InlineStyle StyleOrNull => _style;
    public string getAttribute(string k) => k switch { "id" => _id == "" ? null : _id, "class" => cls.Length == 0 ? null : className, "style" => _style?.cssText, _ => attrs != null && attrs.TryGetValue(k, out var v) ? v : null };
    public bool hasAttribute(string k) => k is "id" or "class" or "style" ? getAttribute(k) != null : attrs != null && attrs.ContainsKey(k);
    public void setAttribute(string k, string v)
    {
        v ??= "";
        switch (k)
        {
            case "id": if (_id == v) return; { bool on = isConnected; if (on) Dom.document.IdOff(this, _id); _id = v; if (on) Dom.document.IdOn(this); InvalidateAttr("id"); } return;
            case "class":
            {
                var n = v.Split((char[])[' ', '\t', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries); if (n.AsSpan().SequenceEqual(cls)) return;
                var o = cls; cls = n.Length == 0 ? NOCLS : n;
                foreach (var c in o) if (Array.IndexOf(n, c) < 0) InvalidateClass(c);
                foreach (var c in n) if (Array.IndexOf(o, c) < 0) InvalidateClass(c);
                Dom.Mutated(this, "class");
                return;
            }
            case "style": style.cssText = v; return;
        }
        if (attrs != null && attrs.TryGetValue(k, out var old) && old == v) return;
        (attrs ??= [])[k] = v; InvalidateAttr(k); Dom.Mutated(this, k);
    }
    public void setAttribute(string k, double v) => setAttribute(k, str(v));
    public void removeAttribute(string k) { if (k == "class") className = ""; else if (k == "id") id = ""; else if (k == "style") style.cssText = ""; else if (attrs != null && attrs.Remove(k)) { InvalidateAttr(k); Dom.Mutated(this, k); } }
    public bool toggleAttribute(string k, bool on) { if (on) setAttribute(k, ""); else removeAttribute(k); return on; }
    bool B(string k) => attrs != null && attrs.ContainsKey(k);
    string A(string k) => attrs != null && attrs.TryGetValue(k, out var v) ? v : "";
    public bool hidden { get => B("hidden"); set => toggleAttribute("hidden", value); }
    public bool disabled { get => B("disabled"); set => toggleAttribute("disabled", value); }
    public bool readOnly { get => B("readonly"); set => toggleAttribute("readonly", value); }
    public string title { get => A("title"); set => setAttribute("title", value); }
    public string alt { get => A("alt"); set => setAttribute("alt", value); }
    public string src { get => A("src"); set => setAttribute("src", value); }
    public string href { get => A("href"); set => setAttribute("href", value); }
    public string type { get => A("type"); set => setAttribute("type", value); }
    public string placeholder { get => A("placeholder"); set => setAttribute("placeholder", value); }
    public int rows { get => int.TryParse(A("rows"), out int v) ? v : 2; set => setAttribute("rows", value.ToString()); }
    public int tabIndex { get => int.TryParse(A("tabindex"), out int v) ? v : tag is "button" or "textarea" or "input" || tag == "a" && B("href") ? 0 : -1; set => setAttribute("tabindex", value.ToString()); }
    // textarea / input
    string _value; public List<DomFile> files;
    public string value { get => _value ?? (tag == "textarea" ? textContent : A("value")); set { value ??= ""; if (_value == value) return; _value = value; ValueChanged?.Invoke(); PaintDirty(); } }
    internal Action ValueChanged, SelectAll; internal void SetValueQuiet(string v) => _value = v;
    public void select() { focus(); SelectAll?.Invoke(); }
    // canvas
    public int width { get => int.TryParse(A("width"), out int v) ? v : 300; set => setAttribute("width", value.ToString()); }
    public int height { get => int.TryParse(A("height"), out int v) ? v : 150; set => setAttribute("height", value.ToString()); }

    // ---- 나무 ----
    public Element parentElement => parent; public Element parentNode => parent;
    public bool isConnected { get { if (Dom.document == null) return false; var q = this; while (q.parent != null) q = q.parent; return q == Dom.document.documentElement; } }
    public List<Element> childNodes => kids;
    public List<Element> children { get { var r = new List<Element>(kids.Count); foreach (var q in kids) if (q.nodeType == 1) r.Add(q); return r; } }
    public int childElementCount { get { int n = 0; foreach (var q in kids) if (q.nodeType == 1) n++; return n; } }
    public Element firstChild => kids.Count > 0 ? kids[0] : null;
    public Element lastChild => kids.Count > 0 ? kids[^1] : null;
    public Element firstElementChild { get { foreach (var q in kids) if (q.nodeType == 1) return q; return null; } }
    public Element lastElementChild { get { for (int i = kids.Count - 1; i >= 0; i--) if (kids[i].nodeType == 1) return kids[i]; return null; } }
    Element Sib(int d, bool elOnly) { if (parent == null) return null; var k = parent.kids; for (int i = k.IndexOf(this) + d; i >= 0 && i < k.Count; i += d) if (!elOnly || k[i].nodeType == 1) return k[i]; return null; }
    public Element nextSibling => Sib(1, false); public Element previousSibling => Sib(-1, false);
    public Element nextElementSibling => Sib(1, true); public Element previousElementSibling => Sib(-1, true);
    public bool contains(Element q) { for (; q != null; q = q.parent) if (q == this) return true; return false; }

    void Insert(int i, Element c)
    {
        if (c.contains(this)) throw new InvalidOperationException("appendChild: 자기 조상은 넣을 수 없다");
        if (c.parent != null) { if (c.parent == this && kids.IndexOf(c) < i) i--; c.remove(); }
        if (kids == NOKIDS) kids = [];
        kids.Insert(i, c); c.parent = this;
        if (isConnected) c.Connect();
        InvalidateKids(c);
    }
    List<Element> Watch => tag switch { "canvas" => Dom.document.canvases, "textarea" => Dom.document.areas, _ => null };
    void Connect() { if (_id != "") Dom.document.IdOn(this); Watch?.Add(this); foreach (var q in kids) q.Connect(); }
    void Disconnect() { if (_id != "") Dom.document.IdOff(this, _id); Watch?.Remove(this); Unrender(); foreach (var q in kids) q.Disconnect(); }
    public Element appendChild(Element c) { Insert(kids.Count, c); return c; }
    public void append(params ReadOnlySpan<Element> c) { foreach (var q in c) appendChild(q); }
    public void append(string text) => appendChild(new Element("#text", text));
    public void prepend(params ReadOnlySpan<Element> c) { int i = 0; foreach (var q in c) Insert(i++, q); }
    public Element insertBefore(Element c, Element at) { if (at == null) return appendChild(c); if (at == c) return c; Insert(kids.IndexOf(at), c); return c; }
    public void before(params ReadOnlySpan<Element> c) { foreach (var q in c) parent?.insertBefore(q, this); }
    public void after(params ReadOnlySpan<Element> c) { var n = nextSibling; foreach (var q in c) parent?.insertBefore(q, n); }
    public Element removeChild(Element c) { c.remove(); return c; }
    public void remove()
    {
        if (parent == null) return;
        var p = parent;
        if (isConnected) { Dom.document.BeforeRemove(this); Disconnect(); }
        p.kids.Remove(this); parent = null;
        p.InvalidateKids(null);
    }
    void Clear() { if (kids.Count == 0) return; bool on = isConnected; foreach (var q in kids.ToArray()) { if (on) { Dom.document.BeforeRemove(q); q.Disconnect(); } q.parent = null; } kids.Clear(); InvalidateKids(null); }
    public void replaceChildren(params ReadOnlySpan<Element> c) { Clear(); append(c); }
    public Element cloneNode(bool deep = false) { var r = nodeType == 3 ? new Element("#text", data) : new Element(tag); r.cls = cls; r._id = _id; if (attrs != null) r.attrs = new(attrs); if (_style != null) r.style.cssText = _style.cssText; if (deep) foreach (var q in kids) r.appendChild(q.cloneNode(true)); return r; }

    public string textContent
    {
        get { if (nodeType == 3) return data; if (kids.Count == 0) return ""; if (kids.Count == 1) return kids[0].textContent; var b = new StringBuilder(); foreach (var q in kids) b.Append(q.textContent); return b.ToString(); }
        set
        {
            value ??= "";
            if (nodeType == 3) { if (data != value) { data = value; TextChanged(); } return; }
            if (value == "") { Clear(); return; }
            if (kids.Count == 1 && kids[0].nodeType == 3) { kids[0].textContent = value; return; }
            Clear(); append(value);
        }
    }
    public string innerHTML
    {
        get { var b = new StringBuilder(); foreach (var q in kids) q.Html(b); return b.ToString(); }
        set { Clear(); if (!string.IsNullOrEmpty(value)) foreach (var q in HtmlParser.Parse(value)) appendChild(q); }
    }
    public string outerHTML { get { var b = new StringBuilder(); Html(b); return b.ToString(); } }
    void Html(StringBuilder b)
    {
        if (nodeType == 3) { b.Append(HtmlParser.Escape(data)); return; }
        b.Append('<').Append(tag);
        if (_id != "") b.Append(" id=\"").Append(_id).Append('"');
        if (cls.Length > 0) b.Append(" class=\"").Append(className).Append('"');
        if (attrs != null) foreach (var (k, v) in attrs) b.Append(' ').Append(k).Append("=\"").Append(HtmlParser.Escape(v).Replace("\"", "&quot;")).Append('"');
        if (_style != null && _style.d.Count > 0) b.Append(" style=\"").Append(_style.cssText.Replace("\"", "&quot;")).Append('"');
        b.Append('>'); if (HtmlParser.VOID.Contains(tag)) return;
        foreach (var q in kids) q.Html(b);
        b.Append("</").Append(tag).Append('>');
    }
    /// where: beforebegin, afterbegin, beforeend, afterend
    public void insertAdjacentHTML(string where, string html)
    {
        var a = HtmlParser.Parse(html);
        if (where == "afterbegin") { int i = 0; foreach (var q in a) Insert(i++, q); }
        else if (where == "beforeend") foreach (var q in a) appendChild(q);
        else if (where == "beforebegin") foreach (var q in a) parent.insertBefore(q, this);
        else { var n = nextSibling; foreach (var q in a) parent.insertBefore(q, n); }
    }

    // ---- 찾기 ----
    public bool matches(string sel) => nodeType == 1 && Css.Selector(sel).Matches(this);
    public Element closest(string sel) { var s = Css.Selector(sel); for (var q = nodeType == 1 ? this : parent; q != null; q = q.parent) if (s.Matches(q)) return q; return null; }
    public Element querySelector(string sel) => Find(Css.Selector(sel));
    Element Find(SelectorList s) { foreach (var q in kids) { if (q.nodeType != 1) continue; if (s.Matches(q)) return q; var r = q.Find(s); if (r != null) return r; } return null; }
    public List<Element> querySelectorAll(string sel) { var r = new List<Element>(); FindAll(Css.Selector(sel), r); return r; }
    void FindAll(SelectorList s, List<Element> r) { foreach (var q in kids) { if (q.nodeType != 1) continue; if (s.Matches(q)) r.Add(q); q.FindAll(s, r); } }

    // ---- 동작 ----
    /// 코드로 누르기 (isTrusted = false)
    public void click() { if (!disabled) UiRoot.Click(this, null); }
    /// focus({ preventScroll: true, focusVisible: false }) → focus(preventScroll: true, focusVisible: false)
    public void focus(bool preventScroll = false, bool? focusVisible = null) => Dom.document.SetFocus(this, focusVisible, preventScroll);
    public void blur() { if (Dom.document.focused == this) Dom.document.SetFocus(null, false, true); }
    public void setPointerCapture(int id) => Dom.root?.Capture(id, this);
    public void releasePointerCapture(int id) => Dom.root?.Capture(id, null);

    // ---- 자리 (읽으면 밀린 스타일/배치를 먼저 계산한다). 모두 CSS 픽셀 ----
    /// 화면에 보이는 자리 (zoom, transform 포함)
    public DomRect getBoundingClientRect() { Dom.document.Flush(); return ClientRect(); }
    /// 보이지 않으면 (display: none) 빈 목록
    public List<DomRect> getClientRects() { Dom.document.Flush(); return Rendered ? [ClientRect()] : []; }
    double Z => cs.zoom;
    double Off(Func<double> f) { Dom.document.Flush(); return Rendered && nodeType == 1 ? Math.round(f() / Z) : 0; }
    public double offsetWidth => Off(() => lw);
    public double offsetHeight => Off(() => lh);
    public double offsetTop => Off(() => OffsetIn(false));
    public double offsetLeft => Off(() => OffsetIn(true));
    public Element offsetParent { get { Dom.document.Flush(); return Rendered && this != Dom.document.body ? OffsetParent() : null; } }
    bool Inl => cs.display == Disp.Inline && !Replaced; // 글 사이 요소의 client* 는 0
    public double clientWidth => Off(() => Inl ? 0 : lw - bl - br - sbw);
    public double clientHeight => Off(() => Inl ? 0 : lh - bt - bb);
    public double scrollHeight => Off(() => Inl ? 0 : System.Math.Max(scrollH, lh - bt - bb));
    public double scrollTop { get { Dom.document.Flush(); return Rendered ? scrollY / Z : 0; } set { Dom.document.Flush(); if (Rendered) ScrollTo(value * Z); } }
    /// scrollIntoView({ block: 'nearest' })
    public void scrollIntoView() { Dom.document.Flush(); if (Rendered) IntoView(); }
    public override string ToString() => nodeType == 3 ? $"\"{data}\"" : $"<{tag}{(_id != "" ? "#" + _id : "")}{(cls.Length > 0 ? "." + string.Join('.', cls) : "")}>";
}

public partial class Document : EventTarget
{
    public readonly Element documentElement = new("html"), body = new("body");
    readonly Dictionary<string, Element> ids = [];
    internal Element focused; internal bool focusVisible; internal readonly List<Element> canvases = [], areas = [];
    public string title = "";
    /// 앱이 뒤로 갔나. 바뀌면 visibilitychange 가 온다
    public bool hidden { get; internal set; }
    public Element activeElement => focused ?? body;
    public Element getElementById(string id) => id != null && ids.TryGetValue(id, out var e) ? e : null;
    public Element querySelector(string s) => Css.Selector(s).Matches(documentElement) ? documentElement : documentElement.querySelector(s);
    public List<Element> querySelectorAll(string s) { var r = documentElement.querySelectorAll(s); if (Css.Selector(s).Matches(documentElement)) r.Insert(0, documentElement); return r; }
    public Element createElement(string tag) => new(tag.ToLowerInvariant());
    public Element createTextNode(string s) => new("#text", s ?? "");
    internal void IdOn(Element e) { if (e.id != "") ids.TryAdd(e.id, e); }
    internal void IdOff(Element e, string id) { if (ids.TryGetValue(id, out var q) && q == e) ids.Remove(id); }
    internal void BeforeRemove(Element e) { if (focused != null && e.contains(focused)) { var w = focused; focused = null; Dom.root?.FocusChanged(w, null); } Dom.root?.Removed(e); }

    internal void SetFocus(Element e, bool? visible, bool preventScroll)
    {
        if (e != null) { Flush(); if (e.nodeType != 1 || e.tabIndex < 0 && !e.hasAttribute("tabindex") || e.disabled || !e.isConnected || !e.Rendered || e.cs.hiddenVis) return; }
        bool vis = e != null && (visible ?? Dom.root?.lastInputKey ?? false);
        if (e == focused) { if (vis != focusVisible && visible != null) { focusVisible = vis; e?.InvalidateState(); } return; }
        var was = focused; focused = e; focusVisible = vis;
        was?.InvalidateState(); e?.InvalidateState();
        was?.dispatchEvent(new DomEvent("blur") { bubbles = false, relatedTarget = e });
        if (focused != e) return;
        e?.dispatchEvent(new DomEvent("focus") { bubbles = false, relatedTarget = was });
        if (e != null && !preventScroll && focused == e) e.scrollIntoView();
        Dom.root?.FocusChanged(was, focused);
    }
}

/// 원본의 전역 이름들 (window.*). using static MechaScrap.Dom;
public static class Dom
{
    public static Document document; public static readonly Window window = new();
    /// 화면에 붙은 뿌리 (UiRoot). 입력 상태와 그리기
    public static UiRoot root;
    public static double innerWidth => document.vw; public static double innerHeight => document.vh; public static double devicePixelRatio => document.dpr;
    public static void addEventListener(string type, Action<DomEvent> fn, bool capture = false) => window.addEventListener(type, fn, capture);
    public static void addEventListener(string type, Action fn, bool capture = false) => window.addEventListener(type, fn, capture);
    public static void dispatchEvent(DomEvent e) => window.dispatchEvent(e);
    /// matchMedia('(pointer: coarse)').matches → matchMedia("(pointer: coarse)")
    public static bool matchMedia(string q) => Css.Media(q, document);
    /// getComputedStyle(el): 계산된 값. visibility, display, opacity 와 --변수
    public static Computed getComputedStyle(Element e) { document.Flush(); return new Computed(e); }
    public class Computed(Element e)
    {
        public string visibility => e.cs == null ? "" : e.cs.hiddenVis ? "hidden" : "visible";
        public string display => e.cs == null ? "none" : e.cs.display.ToString().ToLowerInvariant();
        public string opacity => e.cs == null ? "" : str(e.cs.opacity);
        public string getPropertyValue(string k) => k.StartsWith("--") ? e.cs?.Var(k) ?? "" : k switch { "visibility" => visibility, "display" => display, "opacity" => opacity, _ => throw new NotSupportedException(k) };
    }
    /// 클립보드에 쓰기 (navigator.clipboard.writeText). 막혀 있으면 false
    public static bool writeClipboard(string s) { try { Godot.DisplayServer.ClipboardSet(s); return Godot.OS.HasFeature("web") || Godot.DisplayServer.ClipboardGet() == s; } catch { return false; } }
    public static string readClipboard() => Godot.DisplayServer.ClipboardGet();
    internal static void Guard(Action f) { try { f(); } catch (Exception x) { Telemetry.error(x); Godot.GD.PushError(x.ToString()); Godot.GD.Print("UI 오류: ", x); } }
    // ---- MutationObserver (속성만). 지금 도는 코드가 끝난 뒤에 불린다 ----
    static readonly List<(Element el, string attr, Action fn)> obs = []; static readonly HashSet<Action> due = [];
    /// new MutationObserver(fn).observe(el, { attributes: true, attributeFilter: [attr] })
    public static void observe(Element el, string attr, Action fn) => obs.Add((el, attr, fn));
    internal static void Mutated(Element el, string attr) { foreach (var o in obs) if (o.el == el && o.attr == attr) due.Add(o.fn); }
    internal static void Microtasks() { while (due.Count > 0) { var a = due.ToArray(); due.Clear(); foreach (var f in a) Guard(f); } }
    /// 화면을 처음부터 다시 만들기 전에 (location.reload 자리): window 와 문서의 이벤트, 관찰자, 밀린 일을 지우고 지금 UiRoot 를 없앤다. 그다음 new UiRoot(html)
    public static void reset()
    {
        window.ClearListeners(); obs.Clear(); due.Clear(); var r = root; var d = document; root = null;
        if (d != null) { d.ClearListeners(); d.focused = null; d.documentElement.Unrender(); d.moving.Clear(); }
        document = null; r?.Dispose2();
    }
    // ---- 모르는 CSS 기록 (한 번씩만) ----
    static readonly HashSet<string> warned = []; public static int warnings => warned.Count;
    internal static void Warn(string s) { if (warned.Add(s)) Godot.GD.Print("UI 미지원: ", s); }
}

/// 부분 HTML 읽기: page.html 과 ui.js 의 틀 문자열에 나오는 것 전부 (주석, 문자 참조, 빈 요소, 속성 따옴표 있음/없음)
public static class HtmlParser
{
    internal static readonly HashSet<string> VOID = ["img", "br", "input", "meta", "link", "hr"];
    static readonly Dictionary<string, string> ENT = new() { ["amp"] = "&", ["lt"] = "<", ["gt"] = ">", ["quot"] = "\"", ["apos"] = "'", ["nbsp"] = "\u00a0", ["times"] = "×", ["middot"] = "·", ["hellip"] = "…", ["mdash"] = "—", ["ndash"] = "–", ["larr"] = "←", ["rarr"] = "→" };
    public static string Escape(string s) => s.IndexOfAny(['&', '<', '>']) < 0 ? s : s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
    public static string Decode(string s)
    {
        if (!s.Contains('&')) return s;
        var b = new StringBuilder();
        for (int i = 0; i < s.Length; i++)
        {
            int e; if (s[i] != '&' || (e = s.IndexOf(';', i)) < 0 || e - i > 10) { b.Append(s[i]); continue; }
            var n = s[(i + 1)..e]; string r = null;
            if (n.StartsWith("#x") || n.StartsWith("#X")) { if (int.TryParse(n[2..], System.Globalization.NumberStyles.HexNumber, null, out int h)) r = char.ConvertFromUtf32(h); }
            else if (n.StartsWith('#')) { if (int.TryParse(n[1..], out int d)) r = char.ConvertFromUtf32(d); }
            else ENT.TryGetValue(n, out r);
            if (r == null) { b.Append('&'); continue; }
            b.Append(r); i = e;
        }
        return b.ToString();
    }
    public static List<Element> Parse(string s)
    {
        var top = new List<Element>(); var stack = new List<Element>(); int i = 0, n = s.Length;
        void Add(Element e) { if (stack.Count > 0) stack[^1].appendChild(e); else top.Add(e); }
        while (i < n)
        {
            if (s[i] != '<' || i + 1 >= n || !(char.IsAsciiLetter(s[i + 1]) || s[i + 1] is '/' or '!'))
            {
                int j = s.IndexOf('<', i + 1); if (j < 0) j = n;
                Add(new Element("#text", Decode(s[i..j]))); i = j; continue;
            }
            if (string.CompareOrdinal(s, i, "<!--", 0, 4) == 0) { int j = s.IndexOf("-->", i + 4, StringComparison.Ordinal); i = j < 0 ? n : j + 3; continue; }
            if (s[i + 1] == '!') { int j = s.IndexOf('>', i); i = j < 0 ? n : j + 1; continue; }
            if (s[i + 1] == '/')
            {
                int j = s.IndexOf('>', i); if (j < 0) j = n; var t = s[(i + 2)..j].Trim().ToLowerInvariant(); i = System.Math.Min(n, j + 1);
                int k = stack.FindLastIndex((q) => q.tag == t); if (k >= 0) stack.RemoveRange(k, stack.Count - k);
                continue;
            }
            int p = i + 1; while (p < n && (char.IsAsciiLetterOrDigit(s[p]) || s[p] == '-')) p++;
            var el = new Element(s[(i + 1)..p].ToLowerInvariant()); bool self = false;
            while (p < n && s[p] != '>')
            {
                if (char.IsWhiteSpace(s[p])) { p++; continue; }
                if (s[p] == '/') { self = true; p++; continue; }
                self = false; int a = p; while (p < n && s[p] is not ('=' or '>' or '/') && !char.IsWhiteSpace(s[p])) p++;
                if (p == a) { p++; continue; }
                var name = s[a..p].ToLowerInvariant(); var val = "";
                while (p < n && char.IsWhiteSpace(s[p])) p++;
                if (p < n && s[p] == '=')
                {
                    p++; while (p < n && char.IsWhiteSpace(s[p])) p++;
                    if (p < n && s[p] is '"' or '\'') { char q = s[p++]; int e = s.IndexOf(q, p); if (e < 0) e = n; val = s[p..e]; p = System.Math.Min(n, e + 1); }
                    else { int e = p; while (e < n && s[e] != '>' && !char.IsWhiteSpace(s[e])) e++; val = s[p..e]; p = e; }
                }
                el.setAttribute(name, Decode(val));
            }
            i = System.Math.Min(n, p + 1);
            if (el.tag == "li" && stack.Count > 0 && stack[^1].tag == "li") stack.RemoveAt(stack.Count - 1); // 닫지 않은 li
            Add(el);
            if (el.tag is "style" or "script" or "title") { int j = s.IndexOf("</" + el.tag, i, StringComparison.OrdinalIgnoreCase); if (j < 0) j = n; el.append(s[i..j]); int g = s.IndexOf('>', j); i = g < 0 ? n : g + 1; continue; }
            if (!self && !VOID.Contains(el.tag)) stack.Add(el);
        }
        return top;
    }
}
