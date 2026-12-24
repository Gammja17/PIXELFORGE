// 저장소: 브라우저의 localStorage 와 JSON 자리.
//  localStorage 는 문자열 → 문자열 표 하나이고 user://storage.json 에 통째로 쓴다 (임시 파일에 쓴 뒤 이름 바꾸기).
//  키와 값의 모양은 웹 판과 같다. 그래서 웹에서 내보낸 저장 글을 그대로 가져올 수 있다 (game/Meta.cs)
//  웹 내보내기에서도 돌아야 하므로 System.IO 와 리플렉션 JSON 은 쓰지 않는다
using System.Globalization;
using System.Text;
using Godot;

namespace MechaScrap;

public static class localStorage
{
    public static string path = "user://storage.json";      // 시험에서는 다른 파일로 바꾼다 (바꾼 뒤 reload)
    static Obj<string> d;
    static Obj<string> D { get { if (d == null) reload(); return d; } }

    /// 이 실행 동안만 기억하는 저장소로 바꾼다 (telemetry 의 bench / autotest: 실제 저장을 건드리지 않는다)
    public static void useMemory(Obj<string> init) { memory = true; d = init; }
    static bool memory;

    public static int length => D.Count;
    public static string key(int i) => i >= 0 && i < D.Count ? D.keys[i] : null;
    public static string getItem(string k) => D[k];          // 없으면 null
    public static void setItem(string k, string v) { if (D.has(k) && D[k] == v) return; bool had = D.has(k); var old = D[k]; D[k] = v; try { flush(); } catch { if (had) D[k] = old; else D.delete(k); throw; } }
    public static void removeItem(string k) { if (D.delete(k)) flush(); }
    public static void clear() { D.clear(); flush(); }

    public static void reload()
    {
        d = read(path) ?? read(path + ".tmp") ?? new();      // 이름을 바꾸기 직전에 꺼졌으면 임시 파일이 최신
    }
    static Obj<string> read(string p)
    {
        if (!FileAccess.FileExists(p)) return null;
        try
        {
            if (JSON.parse(FileAccess.GetFileAsString(p)) is not Obj<object> o) return null;
            var r = new Obj<string>();
            foreach (var (k, v) in o) if (v is string s) r[k] = s;
            return r;
        }
        catch { return null; }
    }
    static void flush()
    {
        if (memory) return;
        var o = new Obj<object>();
        foreach (var (k, v) in D) o[k] = v;
        string tmp = path + ".tmp";
        using (var f = FileAccess.Open(tmp, FileAccess.ModeFlags.Write))
        {
            if (f == null) throw new Exception(FileAccess.GetOpenError().ToString());
            f.StoreString(JSON.stringify(o));
            if (f.GetError() != Error.Ok) throw new Exception(f.GetError().ToString());
        }
        var e = DirAccess.RenameAbsolute(tmp, path);
        if (e != Error.Ok) throw new Exception(e.ToString());
    }
}

// main.js 의 store: 'mechaforge.' 접두어 + JSON. 값은 JSON 모델 (아래) 그대로
public class Store
{
    // 없거나 깨졌으면 기본값. 기본값이 물건/배열이면 저장된 값도 물건/배열이어야 한다
    public object get(string k, object d = null)
    {
        try
        {
            var v = localStorage.getItem("mechaforge." + k);
            if (string.IsNullOrEmpty(v)) return d;
            var q = JSON.parse(v);
            return d is Obj<object> or List<object> && q is not (Obj<object> or List<object>) ? d : q;
        }
        catch { return d; }
    }
    public void set(string k, object v) { try { localStorage.setItem("mechaforge." + k, JSON.stringify(v)); } catch { /* 저장 불가 환경 */ } }

    public double num(string k, double d = 0) => JSON.num(get(k, d), d);
    public bool truthy(string k) => JSON.truthy(get(k));                      // !!store.get(k, 0)
    public Obj<object> obj(string k) => get(k) as Obj<object>;                // store.get(k, null) 이 물건일 때 (아니면 null)
    public Obj<double> nums(string k)                                         // store.get(k, {}) 이 { id: 1 } 꼴일 때
    {
        var r = new Obj<double>();
        if (obj(k) is { } o) foreach (var (id, v) in o) r[id] = JSON.num(v);
        return r;
    }
    public void set(string k, Obj<double> v) => set(k, JSON.from(v));
}

// JSON 모델: null, bool, double, string, List<object>, Obj<object> (키 순서 유지)
public static class JSON
{
    public static object parse(string s)
    {
        if (s == null) throw new FormatException("JSON");
        int i = 0;
        var v = value(s, ref i, 0);
        ws(s, ref i);
        if (i != s.Length) throw new FormatException($"JSON {i}");
        return v;
    }
    static void ws(string s, ref int i) { while (i < s.Length && s[i] is ' ' or '\t' or '\n' or '\r') i++; }
    static object value(string s, ref int i, int depth)
    {
        ws(s, ref i);
        if (i >= s.Length || depth > 200) throw new FormatException($"JSON {i}");
        char c = s[i];
        if (c == '{')
        {
            var o = new Obj<object>(); i++; ws(s, ref i);
            if (i < s.Length && s[i] == '}') { i++; return o; }
            while (true)
            {
                ws(s, ref i); var k = text(s, ref i); ws(s, ref i); expect(s, ref i, ':');
                o[k] = value(s, ref i, depth + 1); ws(s, ref i);
                if (i < s.Length && s[i] == ',') { i++; continue; }
                expect(s, ref i, '}'); return o;
            }
        }
        if (c == '[')
        {
            var l = new List<object>(); i++; ws(s, ref i);
            if (i < s.Length && s[i] == ']') { i++; return l; }
            while (true)
            {
                l.Add(value(s, ref i, depth + 1)); ws(s, ref i);
                if (i < s.Length && s[i] == ',') { i++; continue; }
                expect(s, ref i, ']'); return l;
            }
        }
        if (c == '"') return text(s, ref i);
        if (word(s, ref i, "true")) return true;
        if (word(s, ref i, "false")) return false;
        if (word(s, ref i, "null")) return null;
        int a = i;
        if (s[i] == '-') i++;
        int n0 = i; while (i < s.Length && char.IsAsciiDigit(s[i])) i++;
        if (i == n0 || (s[n0] == '0' && i > n0 + 1)) throw new FormatException($"JSON {i}");
        if (i < s.Length && s[i] == '.') { i++; int b = i; while (i < s.Length && char.IsAsciiDigit(s[i])) i++; if (i == b) throw new FormatException($"JSON {i}"); }
        if (i < s.Length && s[i] is 'e' or 'E') { i++; if (i < s.Length && s[i] is '+' or '-') i++; int b = i; while (i < s.Length && char.IsAsciiDigit(s[i])) i++; if (i == b) throw new FormatException($"JSON {i}"); }
        return double.Parse(s.AsSpan(a, i - a), NumberStyles.Float, CultureInfo.InvariantCulture);
    }
    static bool word(string s, ref int i, string w) { if (string.CompareOrdinal(s, i, w, 0, w.Length) != 0) return false; i += w.Length; return true; }
    static void expect(string s, ref int i, char c) { if (i >= s.Length || s[i] != c) throw new FormatException($"JSON {i}"); i++; }
    static string text(string s, ref int i)
    {
        expect(s, ref i, '"');
        var b = new StringBuilder();
        while (true)
        {
            if (i >= s.Length || s[i] < ' ') throw new FormatException($"JSON {i}");
            char c = s[i++];
            if (c == '"') return b.ToString();
            if (c != '\\') { b.Append(c); continue; }
            if (i >= s.Length) throw new FormatException($"JSON {i}");
            c = s[i++];
            switch (c)
            {
                case 'n': b.Append('\n'); break;
                case 't': b.Append('\t'); break;
                case 'r': b.Append('\r'); break;
                case 'b': b.Append('\b'); break;
                case 'f': b.Append('\f'); break;
                case '"' or '\\' or '/': b.Append(c); break;
                case 'u' when i + 4 <= s.Length && ushort.TryParse(s.AsSpan(i, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var u): b.Append((char)u); i += 4; break;
                default: throw new FormatException($"JSON {i}");
            }
        }
    }

    public static string stringify(object v) { var b = new StringBuilder(); write(b, v); return b.ToString(); }
    static void write(StringBuilder b, object v)
    {
        switch (v)
        {
            case null: b.Append("null"); break;
            case bool q: b.Append(q ? "true" : "false"); break;
            case string s: quote(b, s); break;
            case double n: b.Append(number(n)); break;
            case int n: b.Append(n.ToString(CultureInfo.InvariantCulture)); break;
            case Obj<object> o:
                { b.Append('{'); bool first = true; foreach (var (k, q) in o) { if (!first) b.Append(','); first = false; quote(b, k); b.Append(':'); write(b, q); } b.Append('}'); break; }
            case List<object> l:
                b.Append('['); for (int i = 0; i < l.Count; i++) { if (i > 0) b.Append(','); write(b, l[i]); } b.Append(']'); break;
            default: throw new InvalidOperationException($"JSON 으로 쓸 수 없는 값: {v.GetType().Name}");
        }
    }
    static string number(double n)
    {
        if (!double.IsFinite(n)) return "null";
        if (n == System.Math.Floor(n) && System.Math.Abs(n) < 9e15) return ((long)n).ToString(CultureInfo.InvariantCulture);
        return n.ToString("R", CultureInfo.InvariantCulture).Replace("E", "e");
    }
    static void quote(StringBuilder b, string s)
    {
        b.Append('"');
        foreach (char c in s)
            switch (c)
            {
                case '"': b.Append("\\\""); break;
                case '\\': b.Append("\\\\"); break;
                case '\n': b.Append("\\n"); break;
                case '\r': b.Append("\\r"); break;
                case '\t': b.Append("\\t"); break;
                case '\b': b.Append("\\b"); break;
                case '\f': b.Append("\\f"); break;
                default: if (c < ' ') b.Append("\\u").Append(((int)c).ToString("x4")); else b.Append(c); break;
            }
        b.Append('"');
    }

    // ---- 모델 값 꺼내기 / 넣기 ----
    public static bool truthy(object v) => v switch { null => false, bool b => b, double n => n != 0 && !double.IsNaN(n), int n => n != 0, string s => s != "", _ => true };
    // 숫자(또는 숫자로 읽히는 글, 참/거짓)가 아니면 d. JS 의 Number(v) 자리
    public static double num(object v, double d = 0) => v switch
    {
        double n => double.IsFinite(n) ? n : d,
        int n => n,
        bool b => b ? 1 : 0,
        string s => s.Trim() == "" ? 0 : double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && double.IsFinite(n) ? n : d,
        _ => d,
    };
    public static Obj<object> obj(object v) => v as Obj<object> ?? new();     // 물건이 아니면 빈 물건
    public static List<object> arr(object v) => v as List<object> ?? new();
    public static Obj<object> from<T>(Obj<T> o) { var r = new Obj<object>(); foreach (var (k, v) in o) r[k] = v; return r; }
    public static List<object> from<T>(IEnumerable<T> l) { var r = new List<object>(); foreach (var v in l) r.Add(v); return r; }
}

public static class JsDate
{
    public static double now() => System.Math.Floor(Time.GetUnixTimeFromSystem() * 1000);     // Date.now()
    public static string iso() => DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);   // new Date().toISOString()
}
