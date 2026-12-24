// 임시: UI 엔진(Css/Layout/Paint/UiRoot)이 완성되기 전에 다른 파일이 Dom.cs 의 API 로 컴파일되게 하는 빈 껍데기. 완성되면 지워진다
using Godot;
namespace MechaScrap;
public class Decl { public string name, value; public bool important; }
public class SelectorList { public bool Matches(Element e) => false; }
public static class Css { public static List<Decl> ParseDecls(string s) => []; public static SelectorList Selector(string s) => new(); public static bool Media(string q, Document d) => false; public static Color Color(string s) => Colors.White; }
internal enum Pos { Static, Relative, Absolute, Fixed }
internal class Cs { public double zoom = 1, opacity = 1; public bool hiddenVis; public string display = ""; public Pos position; public string Var(string k) => ""; }
public partial class Element
{
    internal Cs cs; internal double lw, lh, bl, br, bt, bb, sbw, scrollH, scrollY; internal bool Rendered => false;
    internal void InvalidateInline() { } internal void InvalidateClass(string c) { } internal void InvalidateAttr(string k) { } internal void InvalidateKids(Element c) { } internal void InvalidateState() { } internal void TextChanged() { } internal void PaintDirty() { } internal void Unrender() { }
    DomRect ClientRect() => default; double OffsetIn(bool x) => 0; Element OffsetParent() => null; void ScrollTo(double y) { } void IntoView() { }
}
public partial class Document { public double vw, vh, dpr = 1; public void Flush() { } }
public partial class UiRoot : Node2D
{
    internal bool lastInputKey; internal void Capture(int id, Element e) { } internal void Removed(Element e) { } internal void FocusChanged(Element a, Element b) { }
    internal static void Click(Element e, DomEvent from) => e.dispatchEvent(new DomEvent("click"));
}
