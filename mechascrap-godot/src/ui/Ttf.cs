// TrueType 글꼴 읽기 (윤곽선만): cmap, hmtx, loca, glyf. 웹용 엔진에서는 TextServer 를 C# 으로 부를 수 없어서 직접 읽는다
//  좌표는 TextServer.FontGetGlyphContours 와 같게: 1em = unit, 위쪽이 -y, z = 1 이면 곡선 위의 점, 0 이면 조절점
using Godot;

namespace MechaScrap;

internal sealed class Ttf
{
    readonly byte[] d; readonly Dictionary<string, int> t = []; readonly int cmap, format, longs, metrics, glyphs; readonly double k; public readonly double ascent, descent;
    int U8(int o) => d[o]; int U16(int o) => d[o] << 8 | d[o + 1]; int S16(int o) => (short)U16(o); long U32(int o) => (long)U16(o) << 16 | (uint)U16(o + 2);
    public Ttf(byte[] data, int unit)
    {
        d = data; int n = U16(4); for (int i = 0; i < n; i++) { int o = 12 + i * 16; t[System.Text.Encoding.ASCII.GetString(d, o, 4)] = (int)U32(o + 8); }
        int em = U16(t["head"] + 18); k = (double)unit / em; longs = U16(t["head"] + 50); metrics = U16(t["hhea"] + 34); glyphs = U16(t["maxp"] + 4); ascent = (double)S16(t["hhea"] + 4) / em; descent = -(double)S16(t["hhea"] + 6) / em;
        int c = t["cmap"]; n = U16(c + 2); for (int i = 0; i < n; i++) { int o = c + (int)U32(c + 4 + i * 8 + 4), f = U16(o); if (f == 12 || f == 4 && format != 12) { cmap = o; format = f; } }
    }
    /// 글자 번호. 없으면 0
    public int Index(int ch)
    {
        if (format == 12) { long n = U32(cmap + 12); long a = 0, b = n - 1; while (a <= b) { long m = (a + b) / 2; int o = cmap + 16 + (int)m * 12; if (ch < U32(o)) b = m - 1; else if (ch > U32(o + 4)) a = m + 1; else return (int)(U32(o + 8) + ch - U32(o)); } return 0; }
        if (format != 4 || ch > 0xffff) return 0; int s = U16(cmap + 6) / 2, e = cmap + 14, st = e + s * 2 + 2, dl = st + s * 2, ro = dl + s * 2;
        for (int i = 0; i < s; i++) { if (ch > U16(e + i * 2)) continue; int a = U16(st + i * 2); if (ch < a) return 0; int r = U16(ro + i * 2); if (r == 0) return ch + U16(dl + i * 2) & 0xffff; int g = U16(ro + i * 2 + r + (ch - a) * 2); return g == 0 ? 0 : g + U16(dl + i * 2) & 0xffff; }
        return 0;
    }
    public double Advance(int g) => U16(t["hmtx"] + System.Math.Min(g, metrics - 1) * 4) * k;
    public (Vector3[] pts, int[] ends) Outline(int g) { var p = new List<Vector3>(); var e = new List<int>(); Glyph(g, p, e, 1, 0, 0, 1, 0, 0, 0); return e.Count == 0 ? (null, null) : (p.ToArray(), e.ToArray()); }
    void Glyph(int g, List<Vector3> pts, List<int> ends, double a, double b, double c, double e, double dx, double dy, int deep)
    {
        if (g >= glyphs || deep > 5) return; int l = t["loca"]; int o0 = longs != 0 ? (int)U32(l + g * 4) : U16(l + g * 2) * 2, o1 = longs != 0 ? (int)U32(l + g * 4 + 4) : U16(l + g * 2 + 2) * 2; if (o1 <= o0) return; int o = t["glyf"] + o0, n = S16(o); o += 10;
        if (n < 0)
        {
            for (int f = 32; (f & 32) != 0;)
            {
                f = U16(o); int q = U16(o + 2); o += 4; double x, y, m0 = 1, m1 = 0, m2 = 0, m3 = 1; if ((f & 1) != 0) { x = S16(o); y = S16(o + 2); o += 4; } else { x = (sbyte)U8(o); y = (sbyte)U8(o + 1); o += 2; }
                if ((f & 8) != 0) { m0 = m3 = S16(o) / 16384.0; o += 2; } else if ((f & 64) != 0) { m0 = S16(o) / 16384.0; m3 = S16(o + 2) / 16384.0; o += 4; } else if ((f & 128) != 0) { m0 = S16(o) / 16384.0; m1 = S16(o + 2) / 16384.0; m2 = S16(o + 4) / 16384.0; m3 = S16(o + 6) / 16384.0; o += 8; }
                Glyph(q, pts, ends, a * m0 + c * m1, b * m0 + e * m1, a * m2 + c * m3, b * m2 + e * m3, a * x + c * y + dx, b * x + e * y + dy, deep + 1);
            }
            return;
        }
        int at = pts.Count; for (int i = 0; i < n; i++) ends.Add(at + U16(o + i * 2)); int count = n == 0 ? 0 : U16(o + n * 2 - 2) + 1; o += n * 2; o += 2 + U16(o);
        var fl = new byte[count]; for (int i = 0; i < count;) { byte f = d[o++]; fl[i++] = f; if ((f & 8) != 0) { int r = d[o++]; while (r-- > 0 && i < count) fl[i++] = f; } }
        var xs = new int[count]; int v = 0; for (int i = 0; i < count; i++) { if ((fl[i] & 2) != 0) v += (fl[i] & 16) != 0 ? d[o++] : -d[o++]; else if ((fl[i] & 16) == 0) { v += S16(o); o += 2; } xs[i] = v; }
        v = 0; for (int i = 0; i < count; i++) { if ((fl[i] & 4) != 0) v += (fl[i] & 32) != 0 ? d[o++] : -d[o++]; else if ((fl[i] & 32) == 0) { v += S16(o); o += 2; } pts.Add(new Vector3((float)((a * xs[i] + c * v + dx) * k), (float)(-(b * xs[i] + e * v + dy) * k), fl[i] & 1)); }
    }
}
