// PixelForge — 씬 그래프 (노드 / 메시 / 머티리얼 / 씬). engine/scene.js 이식
// Godot 의 노드 트리가 아니라 원본과 같은 가벼운 그래프다. 그릴 때 Renderer 가 RenderingServer 인스턴스로 맞춘다.
using Godot;
using static MechaScrap.MathUtil;

namespace MechaScrap;

/// 무늬 도색 { id: 1~6, base, a, b }
public class Pattern { public int id; public V3 @base, a, b; }

public class Material
{
    //  color     기본색 (정점색과 곱해짐)
    //  emissive  0~1, 빛을 받지 않고 스스로 빛남 + 블룸
    //  outline   외곽선/하이라이트 대상 여부
    //  castShadow 그림자 드리우기
    //  opacity   0~1, 베이어 디더링으로 표현하는 반투명 (이펙트 페이드에 사용)
    //  pattern   무늬 도색. base 색(정점색)인 면에만 무늬를 그린다 (mesh.gdshaderinc paintPattern)
    //  rim       0~1, 행성 대기처럼 실루엣 가장자리만 빛나는 껍질
    //  gloss     0~1, 금속 광택: 해를 비추는 면이 번쩍이고 윤곽이 살짝 밝다
    public V3 color = [1, 1, 1];
    public double emissive, opacity = 1, rim, gloss;
    public bool outline = true, castShadow = true;
    public Pattern pattern;

    // ---- 렌더러가 쓰는 값: 마지막으로 보낸 값과 다를 때만 다시 보낸다 ----
    internal readonly MatGpu[] gpu = new MatGpu[4];
}
internal sealed class MatGpu
{
    public Rid rid; public long usedFrame;
    public V3 color; public double emissive, opacity, rim, gloss; public bool outline; public Pattern pattern;
}

public class Node(string name = "")
{
    public string name = name;
    public V3 position, rotation, scale = [1, 1, 1];  // rotation: 오일러 (x, y, z) 라디안
    public List<Node> children = [];
    public Node parent;
    public bool visible = true;
    public M4 world = m4.identity();
    public M4? matrix;               // 지정하면 position/rotation/scale 대신 이 로컬 행렬을 사용
    public string partKey;           // 'w:슬롯', 'm:모듈' (parts.js)
    public double? previewYaw;       // 아이콘 렌더 방향 (icons.js)

    public T add<T>(T n) where T : Node { n.parent?.remove(n); n.parent = this; children.Add(n); return n; }
    public void add(Node a, Node b, params Node[] rest) { add(a); add(b); foreach (var n in rest) add(n); }
    public void remove(Node n) { if (children.Remove(n)) n.parent = null; }
    public Node setScale(Scl s) { scale = s; return this; }
    public void updateWorld() { world = matrix ?? m4.fromTRS(position, rotation, scale); foreach (var c in children) c.updateWorld(world); }
    public void updateWorld(in M4 parentWorld)
    {
        world = m4.multiply(parentWorld, matrix ?? m4.fromTRS(position, rotation, scale));
        foreach (var c in children) c.updateWorld(world);
    }
    public V3 worldPosition() => new(world.m12, world.m13, world.m14);
    /// fn 이 false 를 돌려주면 그 아래로 내려가지 않는다
    public void traverse(Func<Node, bool> fn) { if (!fn(this)) return; foreach (var c in children) c.traverse(fn); }
    public void traverse(Action<Node> fn) { fn(this); foreach (var c in children) c.traverse(fn); }
}

public class Mesh(Geometry geometry, Material material = null, string name = "") : Node(name)
{
    public Geometry geometry = geometry;
    public Material material = material ?? new();
    internal InstGpu gpu;
}

/**
 * 같은 모양을 수백~수천 개 한 번에 그리는 메시 (적, 탄, 파편 등).
 *   var trees = new InstancedMesh(geo, mat, 5000);
 *   trees.setAt(i, matrix, [r,g,b], emissive); trees.count = n;
 * 인스턴스 행렬은 이 노드 기준 로컬 좌표.
 */
public class InstancedMesh : Node
{
    public Geometry geometry; public Material material; public int capacity, count; public bool dirty = true;
    internal readonly float[] buf;      // Godot MultiMesh 버퍼: 행렬 12칸(행 우선) + 색 4칸 (a = 발광)
    internal InstGpu gpu; internal Rid multi; internal int sent;
    public InstancedMesh(Geometry geometry, Material material = null, int capacity = 1000, string name = "") : base(name)
    {
        this.geometry = geometry; geometry.shared = true; this.material = material ?? new(); this.capacity = capacity;
        buf = new float[capacity * 16];
        for (int i = 0; i < capacity; i++) { int o = i * 16; buf[o] = buf[o + 5] = buf[o + 10] = 1; buf[o + 12] = buf[o + 13] = buf[o + 14] = 1; }
    }
    public void setAt(int i, in M4 m, V3? color = null, double? emissive = null)
    {
        int o = i * 16; var b = buf;
        b[o] = m.m0; b[o + 1] = m.m4; b[o + 2] = m.m8; b[o + 3] = m.m12;
        b[o + 4] = m.m1; b[o + 5] = m.m5; b[o + 6] = m.m9; b[o + 7] = m.m13;
        b[o + 8] = m.m2; b[o + 9] = m.m6; b[o + 10] = m.m10; b[o + 11] = m.m14;
        if (color is V3 c) { b[o + 12] = (float)c.x; b[o + 13] = (float)c.y; b[o + 14] = (float)c.z; }
        if (emissive is double e) b[o + 15] = (float)e;
        dirty = true;
    }
    /// 이 배치만의 버퍼(위치, 색)를 지운다. 모양(geometry)은 함께 쓰는 곳이 있을 수 있어 따로
    public void dispose() { gpu?.free(); gpu = null; if (multi.IsValid) RenderingServer.FreeRid(multi); multi = default; dirty = true; }
}

/// RenderingServer 인스턴스 하나와 마지막으로 보낸 상태
internal sealed class InstGpu
{
    public Rid rid, baseRid, matRid; public long seen; public bool shown; public uint layers; public Transform3D xf;
    public void free() { if (rid.IsValid) RenderingServer.FreeRid(rid); rid = default; }
}

public class Light { public V3 position, color; public double radius, intensity, @base, age, life; }
public class Sun { public V3 direction = [0.5, 0.8, 0.3], color = [1.0, 0.95, 0.85]; public double intensity = 1.0; } // direction: 빛이 오는 방향(표면→태양)
public class Fog { public V3 color = [0.55, 0.75, 0.9]; public double near = 40, far = 90; }

public class Scene() : Node("scene")
{
    public Sun sun = new();
    public V3 ambientSky = [0.42, 0.48, 0.62], ambientGround = [0.30, 0.26, 0.24], skyColor = [0.55, 0.75, 0.9];
    public Fog fog = new();
    public List<ParticleSystem> particles = [];
    public List<Light> lights = [];    // 점광원 (세기 순 최대 8개)
}
