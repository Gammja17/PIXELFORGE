// PixelForge — 픽셀 파티클 시스템. engine/particles.js 이식
// 파티클 하나 = 저해상도 화면의 정사각형 점. 크기는 "저해상도 픽셀" 단위라 항상 또렷하다.
// 투명도는 반투명 블렌딩 대신 베이어 디더링(스크린도어)으로 표현 → 픽셀아트스러운 페이드
using System.Runtime.InteropServices;
using Godot;

namespace MechaScrap;

/// emit 에 넘기는 값
public struct Emit()
{
    public V3 position, velocity;
    public double life = 1, size = 2;       // life: 초, size: 시작 크기(픽셀)
    public double? sizeEnd;                 // 끝 크기 (없으면 size)
    public V3? color, colorEnd;
    public double emissive, fadeIn, gravity = 1; // fadeIn: 0~1 수명 비율만큼 서서히 나타남
    public V3[] ramp;                       // 수명에 따라 계단식으로 바뀌는 색 (color/colorEnd 대신)
    public bool hard;                       // true 면 끝까지 또렷하다가 수명이 다하면 바로 사라짐
    public Action<Particle, double> update; // 개별 움직임을 덮어쓰고 싶을 때
}

public sealed class Particle
{
    public V3 p, v, color, colorEnd; public double life, age, size, sizeEnd, emissive, fadeIn, gravity, seed; public V3[] ramp; public bool hard; public Action<Particle, double> update;
}

public class ParticleSystem
{
    public int max; public V3 gravity; public double drag;
    public List<Particle> list = [];
    readonly Stack<Particle> pool = new();   // 매번 새로 만들지 않고 돌려 쓴다
    int w;
    // GPU: 점(POINTS) 메시 하나. 정점 = 위치, CUSTOM0 = 색+발광, CUSTOM1 = 투명도+크기
    internal Rid mesh, inst, mat; internal int sent; internal uint shownLayers;
    float[] vtx, att; byte[] vb, ab;

    public ParticleSystem(int max = 1000, V3? gravity = null, double drag = 1.5) { this.max = max; this.gravity = gravity ?? new V3(0, -4, 0); this.drag = drag; }

    public void emit(in Emit o)
    {
        // 꽉 차면 배열을 밀지 않고 한 칸을 돌아가며 덮어쓴다
        Particle q;
        if (list.Count >= max) { w = (w + 1) % list.Count; q = list[w]; }
        else { q = pool.Count > 0 ? pool.Pop() : new Particle(); list.Add(q); }
        q.p = o.position; q.v = o.velocity; q.life = o.life; q.age = 0;
        q.size = o.size; q.sizeEnd = o.sizeEnd ?? o.size;
        q.color = o.color ?? new V3(1, 1, 1); q.colorEnd = o.colorEnd ?? o.color ?? new V3(1, 1, 1);
        q.emissive = o.emissive; q.fadeIn = o.fadeIn; q.ramp = o.ramp; q.hard = o.hard; q.gravity = o.gravity; q.update = o.update; q.seed = Math.random() * 100;
    }

    public virtual void update(double dt)
    {
        var g = gravity; double k = Math.exp(-drag * dt);
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var p = list[i];
            p.age += dt;
            if (p.age >= p.life) { var last = list[^1]; list.RemoveAt(list.Count - 1); if (i < list.Count) list[i] = last; p.update = null; pool.Push(p); continue; } // 맨 끝 것과 바꿔서 지우기
            p.update?.Invoke(p, dt);
            double gm = p.gravity * dt;
            p.v.x = p.v.x * k + g.x * gm; p.v.y = p.v.y * k + g.y * gm; p.v.z = p.v.z * k + g.z * gm;
            p.p.x += p.v.x * dt; p.p.y += p.v.y * dt; p.p.z += p.v.z * dt;
        }
    }

    // GPU 버퍼로 패킹, 그릴 개수 반환
    int pack()
    {
        int n = 0;
        foreach (var p in list)
        {
            double t = p.age / p.life; int o = n * 3, c = n * 6;
            vtx[o] = (float)p.p.x; vtx[o + 1] = (float)p.p.y; vtx[o + 2] = (float)p.p.z;
            if (p.ramp != null) { var r = p.ramp[System.Math.Min(p.ramp.Length - 1, (int)(t * p.ramp.Length))]; att[c] = (float)r.x; att[c + 1] = (float)r.y; att[c + 2] = (float)r.z; }
            else { att[c] = (float)(p.color.x + (p.colorEnd.x - p.color.x) * t); att[c + 1] = (float)(p.color.y + (p.colorEnd.y - p.color.y) * t); att[c + 2] = (float)(p.color.z + (p.colorEnd.z - p.color.z) * t); }
            att[c + 3] = (float)p.emissive;
            double fadeOut = Math.min(1, (1 - t) * 3), fadeIn = p.fadeIn > 0 ? Math.min(1, t / p.fadeIn) : 1;
            att[c + 4] = (float)(p.hard ? 1 : fadeOut * fadeIn);
            att[c + 5] = (float)(p.size + (p.sizeEnd - p.size) * t);
            n++;
        }
        return n;
    }

    internal void upload()
    {
        if (!mesh.IsValid)
        {
            vtx = new float[max * 3]; att = new float[max * 6]; vb = new byte[max * 12]; ab = new byte[max * 24];
            var a = new Godot.Collections.Array(); a.Resize((int)Godot.Mesh.ArrayType.Max);
            a[(int)Godot.Mesh.ArrayType.Vertex] = new Vector3[max]; a[(int)Godot.Mesh.ArrayType.Custom0] = new float[max * 4]; a[(int)Godot.Mesh.ArrayType.Custom1] = new float[max * 2];
            mesh = RenderingServer.MeshCreate();
            RenderingServer.MeshAddSurfaceFromArrays(mesh, RenderingServer.PrimitiveType.Points, a, null, null, (RenderingServer.ArrayFormat)(
                ((long)Godot.Mesh.ArrayCustomFormat.RgbaFloat << (int)Godot.Mesh.ArrayFormat.FormatCustom0Shift) | ((long)Godot.Mesh.ArrayCustomFormat.RgFloat << (int)Godot.Mesh.ArrayFormat.FormatCustom1Shift)
                | (long)Godot.Mesh.ArrayFormat.FlagUseDynamicUpdate));
        }
        int n = pack(), upto = System.Math.Max(n, sent);
        if (upto == 0) return;
        for (int i = n; i < sent; i++) att[i * 6 + 4] = -1; // 사라진 점: 셰이더가 화면 밖으로 치운다
        MemoryMarshal.AsBytes(vtx.AsSpan(0, upto * 3)).CopyTo(vb); MemoryMarshal.AsBytes(att.AsSpan(0, upto * 6)).CopyTo(ab);
        RenderingServer.MeshSurfaceUpdateVertexRegion(mesh, 0, 0, vb.AsSpan(0, upto * 12));
        RenderingServer.MeshSurfaceUpdateAttributeRegion(mesh, 0, 0, ab.AsSpan(0, upto * 24));
        sent = n;
    }
}
