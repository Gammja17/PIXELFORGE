// 자바스크립트 원본을 이름 그대로 옮기기 위한 얇은 받침.
//  - Math.*        : JS 와 같은 이름과 동작 (round 는 0.5 를 위로)
//  - V3            : [x, y, z] 배열 자리에 쓰는 값 타입. 식 [a, b, c] 로 바로 만든다
//  - Obj<V>        : { 키: 값 } 객체 자리. 넣은 순서를 지키고, 없는 키는 default
//  - List/배열 확장 : length, push, filter, map, slice ... (정렬은 JS 처럼 안정 정렬)
//  - setTimeout    : 실제 시간 기준 지연 실행 (엔진이 매 프레임 확인)
global using System;
global using System.Collections.Generic;
global using System.Linq;
global using Math = MechaScrap.Math;
global using static MechaScrap.Js;
using System.Collections;
using System.Runtime.CompilerServices;

namespace MechaScrap;

public static class Math
{
    public const double PI = System.Math.PI, E = System.Math.E, SQRT2 = 1.4142135623730951;
    public static Random Rnd = new();
    public static double random() => Rnd.NextDouble();
    /// 흐름 비교(src/dev/Sim.cs)에서만 켠다: 브라우저와 .NET 은 sin, pow 등의 맨 끝자리가 달라서, 양쪽 다 float 로 깎아 같게 만든다
    public static bool coarse;
    static double q(double v) => coarse ? (float)v : v;
    public static (double, double) sincos(double a) => coarse ? (sin(a), cos(a)) : System.Math.SinCos(a);
    public static double sin(double a) => q(System.Math.Sin(a));
    public static double cos(double a) => q(System.Math.Cos(a));
    public static double tan(double a) => q(System.Math.Tan(a));
    public static double asin(double a) => q(System.Math.Asin(a));
    public static double acos(double a) => q(System.Math.Acos(a));
    public static double atan(double a) => q(System.Math.Atan(a));
    public static double atan2(double y, double x) => q(System.Math.Atan2(y, x));
    public static double sqrt(double a) => System.Math.Sqrt(a);
    public static double cbrt(double a) => q(System.Math.Cbrt(a));
    public static double pow(double a, double b) => q(System.Math.Pow(a, b));
    public static double exp(double a) => q(System.Math.Exp(a));
    public static double log(double a) => q(System.Math.Log(a));
    public static double log2(double a) => q(System.Math.Log2(a));
    public static double log10(double a) => q(System.Math.Log10(a));
    public static double abs(double a) => System.Math.Abs(a);
    public static int abs(int a) => System.Math.Abs(a);
    public static double sign(double a) => a > 0 ? 1 : a < 0 ? -1 : a;
    // 결과가 double 이라 뒤에 나눗셈이 와도 JS 와 같다. 배열 번호로 쓸 때는 floori/roundi/ceili
    public static double floor(double a) => System.Math.Floor(a);
    public static double ceil(double a) => System.Math.Ceiling(a);
    public static double trunc(double a) => System.Math.Truncate(a);
    public static double round(double a) => System.Math.Floor(a + 0.5);
    public static int floori(double a) => (int)System.Math.Floor(a);
    public static int ceili(double a) => (int)System.Math.Ceiling(a);
    public static int roundi(double a) => (int)System.Math.Floor(a + 0.5);
    public static double hypot(double a, double b) => q(System.Math.Sqrt(a * a + b * b));
    public static double hypot(double a, double b, double c) => q(System.Math.Sqrt(a * a + b * b + c * c));
    // JS 의 Math.max/min 은 NaN 이 섞이면 NaN. 게임 코드는 그 경우에 기대지 않는다
    public static double max(double a, double b) => a > b ? a : b;
    public static double min(double a, double b) => a < b ? a : b;
    public static int max(int a, int b) => a > b ? a : b;
    public static int min(int a, int b) => a < b ? a : b;
    public static double max(double a, double b, double c) => max(max(a, b), c);
    public static double min(double a, double b, double c) => min(min(a, b), c);
    public static int max(int a, int b, int c) => max(max(a, b), c);
    public static int min(int a, int b, int c) => min(min(a, b), c);
    public static double max(double a, double b, double c, double d) => max(max(a, b), max(c, d));
    public static double min(double a, double b, double c, double d) => min(min(a, b), min(c, d));
    /// Math.max(...arr)
    public static double max(IEnumerable<double> a) { double m = double.NegativeInfinity; foreach (var v in a) if (v > m) m = v; return m; }
    public static double min(IEnumerable<double> a) { double m = double.PositiveInfinity; foreach (var v in a) if (v < m) m = v; return m; }
}

/// JS 의 [x, y, z]. 값 타입이라 대입하면 복사된다 (JS 에서 같은 배열을 일부러 함께 쓰는 곳은 클래스 필드로 옮길 것)
[CollectionBuilder(typeof(V3), nameof(V3.Create))]
public struct V3 : IEnumerable<double>
{
    public double x, y, z;
    public V3(double x, double y, double z) { this.x = x; this.y = y; this.z = z; }
    public static V3 Create(ReadOnlySpan<double> s) => new(s[0], s[1], s[2]);
    public double this[int i]
    {
        readonly get => i == 0 ? x : i == 1 ? y : z;
        set { if (i == 0) x = value; else if (i == 1) y = value; else z = value; }
    }
    /// c.map((v) => ...)
    public readonly V3 map(Func<double, double> f) => new(f(x), f(y), f(z));
    public readonly V3 map(Func<double, int, double> f) => new(f(x, 0), f(y, 1), f(z, 2));
    public readonly int length => 3;
    public readonly Godot.Vector3 G => new((float)x, (float)y, (float)z);
    public readonly Godot.Color Col(double a = 1) => new((float)x, (float)y, (float)z, (float)a);
    public static implicit operator V3((double x, double y, double z) a) => new(a.x, a.y, a.z);
    public static bool operator ==(V3 a, V3 b) => a.x == b.x && a.y == b.y && a.z == b.z;
    public static bool operator !=(V3 a, V3 b) => !(a == b);
    public override readonly bool Equals(object o) => o is V3 b && this == b;
    public override readonly int GetHashCode() => HashCode.Combine(x, y, z);
    public override readonly string ToString() => $"{x},{y},{z}";
    public readonly IEnumerator<double> GetEnumerator() { yield return x; yield return y; yield return z; }
    readonly IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// JS 의 { a: 1, b: 2 }. new() { ["a"] = 1, ["b"] = 2 } 로 만든다
public class Obj<V> : IEnumerable<KeyValuePair<string, V>>
{
    readonly OrderedDictionary<string, V> d = new();
    public Obj() { }
    public Obj(IEnumerable<KeyValuePair<string, V>> src) { if (src != null) foreach (var (k, v) in src) d[k] = v; }
    /// 없는 키는 default (JS 의 undefined 자리)
    public V this[string k] { get => k != null && d.TryGetValue(k, out var v) ? v : default; set => d[k] = value; }
    public bool has(string k) => k != null && d.ContainsKey(k);
    public bool delete(string k) => d.Remove(k);
    public List<string> keys => [.. d.Keys];
    public List<V> values => [.. d.Values];
    public List<KeyValuePair<string, V>> entries => [.. d];
    public int Count => d.Count;
    public void clear() => d.Clear();
    /// { ...this }
    public Obj<V> copy() => new(d);
    /// Object.assign(this, o)
    public Obj<V> assign(IEnumerable<KeyValuePair<string, V>> o) { if (o != null) foreach (var (k, v) in o) d[k] = v; return this; }
    public IEnumerator<KeyValuePair<string, V>> GetEnumerator() => d.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

public static class Js
{
    // ---- 시간 ----
    sealed class Timer { public int id; public double at; public Action fn; public double every; }
    static readonly List<Timer> timers = [];
    static int timerId;
    /// 브라우저 performance.now() (ms)
    public static double now() => clock?.Invoke() ?? Godot.Time.GetTicksUsec() / 1000.0;
    public static Func<double> clock;                                              // 시험용 가짜 시계 (ms). null = 실제 시간
    /// 실제 시간 기준 (게임이 멈춰 있어도 흐른다). 게임 시간 기준은 fx.after
    public static int setTimeout(Action fn, double ms = 0) { if (virt) { vq.Add(new Timer { id = ++timerId, at = vNow + Math.max(0, ms), fn = fn }); return timerId; } return realTimeout(fn, ms); }
    public static int realTimeout(Action fn, double ms = 0) { timers.Add(new Timer { id = ++timerId, at = now() + ms, fn = fn }); return timerId; }
    public static void clearTimers() { timers.Clear(); vq.Clear(); }
    public static int setInterval(Action fn, double ms) { timers.Add(new Timer { id = ++timerId, at = now() + ms, fn = fn, every = ms }); return timerId; }
    public static void clearTimeout(int id) { timers.RemoveAll((t) => t.id == id); vq.RemoveAll((t) => t.id == id); }
    public static void clearInterval(int id) => clearTimeout(id);
    public static void requestAnimationFrame(Action fn) => realTimeout(fn, 0);
    // 가짜 시계 (telemetry 의 자동 완주): 켜 두면 그 뒤의 setTimeout 이 advanceVirtual 로 흘려보낸 시간으로만 돈다. setInterval 과 rAF 는 실제 시간 그대로
    static bool virt; static double vNow; static readonly List<Timer> vq = [];
    public static void useVirtualTime(bool on) { virt = on; vNow = 0; }
    /// ms 만큼 흘리고 때가 된 것을 이른 순서로 부른다 (같으면 건 순서)
    public static void advanceVirtual(double ms, Action<Exception> onErr)
    {
        vNow += ms;
        for (int guard = 0; guard < 500; guard++)
        {
            Timer q = null;
            foreach (var v in vq) if (v.at <= vNow && (q == null || v.at < q.at)) q = v;
            if (q == null) return;
            vq.Remove(q);
            try { q.fn(); } catch (Exception e) { onErr(e); }
        }
    }
    /// 엔진이 매 프레임 처음에 부른다
    public static void runTimers()
    {
        double t = now();
        var due = timers.FindAll((q) => q.at <= t);
        if (due.Count == 0) return;
        due.Sort((a, b) => a.at != b.at ? a.at.CompareTo(b.at) : a.id.CompareTo(b.id));
        foreach (var q in due)
        {
            if (!timers.Contains(q)) continue; // 앞 타이머가 취소했다
            if (q.every > 0) q.at = t + q.every; else timers.Remove(q);
            q.fn();
        }
    }

    // ---- 배열 / 문자열 (JS 이름 그대로) ----
    extension<T>(List<T> l)
    {
        public int length => l.Count;
        public int push(T v) { l.Add(v); return l.Count; }
        public void push(params ReadOnlySpan<T> v) { foreach (var q in v) l.Add(q); }
        public T pop() { if (l.Count == 0) return default; var v = l[^1]; l.RemoveAt(l.Count - 1); return v; }
        public T shift() { if (l.Count == 0) return default; var v = l[0]; l.RemoveAt(0); return v; }
        public void unshift(T v) => l.Insert(0, v);
        /// 지운 것들을 돌려준다
        public List<T> splice(int i, int n = int.MaxValue) { if (i < 0) i = System.Math.Max(0, l.Count + i); i = System.Math.Min(i, l.Count); n = System.Math.Max(0, System.Math.Min(n, l.Count - i)); var r = l.GetRange(i, n); l.RemoveRange(i, n); return r; }
        /// 그 자리에서 정렬 (JS 처럼 안정 정렬). f(a, b) < 0 이면 a 가 먼저
        public List<T> sort(Func<T, T, double> f)
        {
            var a = l.ToArray(); var idx = new int[a.Length]; for (int i = 0; i < idx.Length; i++) idx[i] = i;
            Array.Sort(idx, (p, q) => { double d = f(a[p], a[q]); return d < 0 ? -1 : d > 0 ? 1 : p.CompareTo(q); });
            for (int i = 0; i < idx.Length; i++) l[i] = a[idx[i]];
            return l;
        }
        public List<T> reverse() { l.Reverse(); return l; }
    }
    extension<T>(T[] l) { public int length => l.Length; }
    extension<T>(IEnumerable<T> l)
    {
        public List<T> filter(Func<T, bool> f) { var r = new List<T>(); foreach (var v in l) if (f(v)) r.Add(v); return r; }
        public List<T> filter(Func<T, int, bool> f) { var r = new List<T>(); int i = 0; foreach (var v in l) if (f(v, i++)) r.Add(v); return r; }
        public List<R> map<R>(Func<T, R> f) { var r = new List<R>(); foreach (var v in l) r.Add(f(v)); return r; }
        public List<R> map<R>(Func<T, int, R> f) { var r = new List<R>(); int i = 0; foreach (var v in l) r.Add(f(v, i++)); return r; }
        public List<R> flatMap<R>(Func<T, IEnumerable<R>> f) { var r = new List<R>(); foreach (var v in l) r.AddRange(f(v)); return r; }
        public void forEach(Action<T> f) { foreach (var v in l) f(v); }
        public void forEach(Action<T, int> f) { int i = 0; foreach (var v in l) f(v, i++); }
        public bool some(Func<T, bool> f) { foreach (var v in l) if (f(v)) return true; return false; }
        public bool every(Func<T, bool> f) { foreach (var v in l) if (!f(v)) return false; return true; }
        public T find(Func<T, bool> f) { foreach (var v in l) if (f(v)) return v; return default; }
        public int findIndex(Func<T, bool> f) { int i = 0; foreach (var v in l) { if (f(v)) return i; i++; } return -1; }
        public bool includes(T q) { var c = EqualityComparer<T>.Default; foreach (var v in l) if (c.Equals(v, q)) return true; return false; }
        public int indexOf(T q) { var c = EqualityComparer<T>.Default; int i = 0; foreach (var v in l) { if (c.Equals(v, q)) return i; i++; } return -1; }
        public R reduce<R>(Func<R, T, R> f, R init) { foreach (var v in l) init = f(init, v); return init; }
        public string join(string sep = ",") => string.Join(sep, l);
        /// 음수도 JS 처럼 뒤에서부터
        public List<T> slice(int a = 0, int b = int.MaxValue) { var s = l as IList<T> ?? l.ToList(); int n = s.Count; if (a < 0) a = System.Math.Max(0, n + a); if (b < 0) b = n + b; b = System.Math.Min(b, n); var r = new List<T>(); for (int i = a; i < b; i++) r.Add(s[i]); return r; }
        public List<T> concat(IEnumerable<T> o) { var r = new List<T>(l); r.AddRange(o); return r; }
        /// 원본을 두고 정렬한 새 목록: [...l].sort(f)
        public List<T> sorted(Func<T, T, double> f) => new List<T>(l).sort(f);
    }
    extension(string s)
    {
        public int length => s.Length;
        public bool startsWith(string q) => s.StartsWith(q, StringComparison.Ordinal);
        public bool endsWith(string q) => s.EndsWith(q, StringComparison.Ordinal);
        public bool includes(string q) => s.Contains(q, StringComparison.Ordinal);
        public string slice(int a, int b = int.MaxValue) { int n = s.Length; if (a < 0) a = System.Math.Max(0, n + a); if (b < 0) b = n + b; b = System.Math.Min(b, n); return a >= b ? "" : s[a..b]; }
        public string padStart(int n, string c = " ") => s.PadLeft(n, c[0]);
        public string repeat(int n) => string.Concat(Enumerable.Repeat(s, n));
        public string trim() => s.Trim();
        public string toUpperCase() => s.ToUpperInvariant();
        public string toLowerCase() => s.ToLowerInvariant();
        public string replaceAll(string a, string b) => s.Replace(a, b);
        public List<string> splitJs(string sep) => [.. s.Split(sep)];
    }
    /// n.toFixed(d)
    public static string toFixed(double v, int d = 0) => (System.Math.Floor(System.Math.Abs(v) * System.Math.Pow(10, d) + 0.5) / System.Math.Pow(10, d) * (v < 0 ? -1 : 1)).ToString("F" + d);
    /// n.toLocaleString() : 천 단위 쉼표
    public static string toLocale(double v) => v == System.Math.Floor(v) ? v.ToString("#,0") : v.ToString("#,0.###");
    /// `${v}` 에 숫자를 넣을 때 (JS 와 같은 꼴: 1 → "1", 0.5 → "0.5")
    public static string str(double v) => v.ToString("0.################");
}
