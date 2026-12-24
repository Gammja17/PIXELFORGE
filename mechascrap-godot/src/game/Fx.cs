// 이펙트: 파티클, 점광원 폭발, 충격파 고리, 그을음, 파편, 데미지 숫자, 화면 흔들림
//  game/fx.js 이식
using static MechaScrap.Vfxgeo;

namespace MechaScrap;

// 게임 시간 배율(히트스톱/슬로모션)을 따르는 파티클
public class GameParticles(Fx fx, int max, V3 gravity, double drag) : ParticleSystem(max, gravity, drag)
{
    public override void update(double dt) => base.update(dt * fx.timeScale);
}

public class DamageNumber { public V3 p; public string text; public double sum; public object key; public V3 color; public bool big, pin; public double t, life, vx; }
public class Debris { public V3 p, v, r, w, color; public double s, life, age; }          // w: 초당 회전 (x, y)
public class Flash { public V3 p, color; public double yaw, size, life, t, roll; public string kind; }
public class Shock { public double x, y, z, radius, life, t; public V3 color; }
public class ScorchMark { public double x, y, z, r, s, t; public V3 c; }
public class FxTimer { public double t; public Action fn; }

// runhooks 등이 갈아끼우는 number 의 꼴
public delegate void NumberFn(V3 p, double value, V3? color = null, bool big = false, object key = null, bool pin = false);

public class Fx
{
    static double R() => Math.random();
    static double rr(double a, double b) => a + (b - a) * R();

    // 도트 팔레트: 수명 따라 계단식으로 바뀌는 색 (흰 섬광 → 밝은색 → 본색 → 어두운색)
    public static readonly V3[] FIRE = [[1, 1, 1], [1, 0.95, 0.55], [1, 0.72, 0.22], [1, 0.42, 0.12], [0.72, 0.18, 0.1], [0.32, 0.24, 0.24]];
    static readonly V3[] SMOKE = [[0.42, 0.38, 0.4], [0.3, 0.27, 0.3], [0.2, 0.18, 0.21]];
    static readonly V3 EMBER = [0.3, 0.24, 0.3];
    public static V3[] rampOf(V3 c) => [[1, 1, 1], [(1 + c[0]) / 2, (1 + c[1]) / 2, (1 + c[2]) / 2], c, c.map((v) => v * 0.6), c.map((v) => v * 0.35)];
    static V3[] ramp4(V3 c) => [[1, 1, 1], .. rampOf(c)[1..4]];                            // [흰색, ...rampOf(c).slice(1, 4)]
    static bool isFire(V3 c) => c[0] > 0.8 && c[1] < 0.8 && c[2] < 0.45;

    // 3x5 도트 숫자 (데미지 표시용, 폰트 로딩과 무관하게 또렷함)
    static readonly Dictionary<char, string> GLYPHS = new()
    {
        ['0'] = "111101101101111", ['1'] = "010110010010111", ['2'] = "111001111100111", ['3'] = "111001111001111", ['4'] = "101101111001001",
        ['5'] = "111100111001111", ['6'] = "111100111101111", ['7'] = "111001010010010", ['8'] = "111101111101111", ['9'] = "111101111001111",
        ['+'] = "000010111010000", ['!'] = "010010010000010",
    };

    public Scene scene;
    public double timeScale = 1;
    public GameParticles sparks, smoke, trail, px, pxr;
    public List<Light> lights = [];
    public double trauma;
    public List<DamageNumber> numbers = [];
    public InstancedMesh scorch; public int scorchN;
    public InstancedMesh debrisMesh; public List<Debris> debris = [];
    public List<Flash> flashes = []; public List<Shock> shocks = [];
    public Obj<InstancedMesh> flashMesh = new(); public InstancedMesh shockMesh;
    // 다른 모듈이 붙이는 것
    public double? shakeScale;                       // ui.js 화면 흔들림 설정 (null = 0.45)
    public V3? floor;                                // rooms.js 그 구역 바닥색
    public PixelCamera camera;                       // main.js
    public List<Light> extraLights;                  // rooms.js / main.js 방에 붙은 점광원
    List<ScorchMark> marks = [];
    List<FxTimer> timers = [];
    readonly List<V3> booms = [];                    // (x, z, 시각)
    double clock;

    public NumberFn number;                          // 갈아끼우는 메서드 (prologue)

    public Fx(Scene scene)
    {
        number = _number;
        this.scene = scene;
        sparks = new(this, 1600, [0, -9, 0], 2.2);
        smoke = new(this, 500, [0, 1.6, 0], 2.6);
        trail = new(this, 1400, [0, 0.4, 0], 3);
        // 도트 이펙트: px = 흩뿌려지는 점 (중력, 공기 저항), pxr = 일정한 속도로 퍼지는 점 (고리, 섬광 갈래, 번개)
        px = new(this, 3200, [0, -16, 0], 2.6);
        pxr = new(this, 2400, [0, 0, 0], 0);
        scene.particles.push(trail, smoke, sparks, px, pxr);

        // 그을음 자국 (바닥 원판, 오래된 것부터 덮어씀)
        scorch = scene.add(new InstancedMesh(Geometry.cylinder(0.5, 0.5, 0.02, 7, [1, 1, 1]), new Material { outline = false, castShadow = false }, 20));
        // 파편 (튀는 작은 상자)
        debrisMesh = scene.add(new InstancedMesh(Geometry.box(0.2, 0.2, 0.2), new Material { castShadow = true }, 160));
        // 총구 섬광과 충격파 띠: 모양이 있는 짧은 메시 (Vfxgeo.cs)
        foreach (var (k, make) in FLASH_GEO) flashMesh[k] = scene.add(new InstancedMesh(make(), new Material { emissive = 1, outline = false, castShadow = false }, 24));
        shockMesh = scene.add(new InstancedMesh(shockGeo(), new Material { emissive = 1, outline = false, castShadow = false }, 32));
    }
    // 총구 섬광: kind = cross | fan | blast | ring | star | vent
    public void flash(V3 p, double yaw, string kind, V3 color, double size = 1, double life = 0.07)
    {
        if (flashes.length > 60) flashes.shift();
        flashes.push(new Flash { p = p, yaw = yaw, kind = kind, color = color, size = size, life = life, t = 0, roll = R() * 6.28 });
        light(p, color, 2 + size * 1.4, 0.6 + size * 0.25, life + 0.03);
    }
    // 바닥 충격파 띠: 빠르게 퍼지며 얇아진다
    public void shock(double x, double z, double radius, V3 color, double life = 0.26, double y = 0.06) { if (shocks.length < 30) shocks.push(new Shock { x = x, y = y, z = z, radius = radius, color = color, life = life, t = 0 }); }
    void updateFlashes(double dt)
    {
        var n = new Obj<int>();
        foreach (var k in flashMesh.keys) n[k] = 0;
        flashes = flashes.filter((f) => (f.t += dt) < f.life);
        foreach (var f in flashes)
        {
            var M = flashMesh[f.kind]; double k = f.t / f.life, s = f.size * (0.75 + k * 0.45), th = f.size * (1 - k * 0.75);
            if (n[f.kind] >= M.capacity) continue;
            var c = k < 0.4 ? f.color.map((v) => 0.55 + v * 0.45) : f.color;
            bool ring = f.kind == "ring";
            M.setAt(n[f.kind]++, m4.fromTRS(f.p, [0, f.yaw, ring ? f.roll : 0], [ring ? s : th, ring ? s : th, s]), c, 1);
        }
        foreach (var (k, M) in flashMesh) { M.count = n[k]; M.dirty = true; }
        int i = 0;
        shocks = shocks.filter((f) => (f.t += dt) < f.life);
        foreach (var f in shocks) { double k = f.t / f.life, e = 1 - Math.pow(1 - k, 3), r = f.radius * (0.2 + 0.8 * e); shockMesh.setAt(i++, m4.fromTRS([f.x, f.y, f.z], [0, 0, 0], [r, 4 * (1 - k), r]), k < 0.25 ? f.color.map((v) => 0.5 + v * 0.5) : f.color.map((v) => v * (0.85 - k * 0.5)), 0.8); }
        shockMesh.count = i; shockMesh.dirty = true;
    }

    // 화면 흔들림: 설정 배율(shakeScale) 적용 + 이미 흔들리는 중이면 덜 쌓이게 (물량전에서 계속 흔들리지 않도록)
    public void addTrauma(double v) => trauma = Math.min(0.7, trauma + v * (shakeScale ?? 0.45) * (1 - trauma));

    public void light(V3 position, V3 color, double radius, double intensity, double life)
    {
        // 가까운 곳에 이미 빛이 있으면 합치기 (겹쳐서 하얗게 타는 것 방지)
        foreach (var l in lights)
        {
            double dx = l.position[0] - position[0], dz = l.position[2] - position[2];
            if (dx * dx + dz * dz < 2.5)
            {
                // 더 센 빛이 오면 교체, 약한 빛은 무시 (약한 머즐 플래시가 큰 빛을 연장하지 않게)
                if (intensity >= l.intensity) { l.position = position; l.color = color; l.radius = radius; l.intensity = l.@base = intensity; l.age = 0; l.life = life; }
                return;
            }
        }
        if (lights.length > 20) lights.shift();
        lights.push(new Light { position = position, color = color, radius = radius, intensity = intensity, @base = intensity, age = 0, life = life });
    }

    // 충격파 고리: 점들이 원으로 퍼져 나간다 (바닥 평면)
    public void ring(double x, double y, double z, double radius, V3 color, double life = 0.35)
    {
        life = Math.max(0.16, life);
        int n = Math.max(12, Math.min(80, Math.roundi(radius * 11))); var ramp = rampOf(color)[1..]; double a0 = R() * 6.28;
        for (int i = 0; i < n; i++)
        {
            double a = a0 + ((double)i / n) * Math.PI * 2, c = Math.cos(a), s = Math.sin(a), r0 = radius * 0.12, sp = (radius - r0) / life * rr(0.92, 1.04);
            pxr.emit(new() { position = [x + c * r0, y + 0.05, z + s * r0], velocity = [c * sp, 0, s * sp], life = life, size = i % 3 != 0 ? 2 : 3, sizeEnd = 1, ramp = ramp, emissive = 0.45, hard = true });
        }
    }

    public void scorchMark(double x, double z, double size)
    {
        foreach (var o in marks) if (o != null && o.t < 8 && Math.pow(o.x - x, 2) + Math.pow(o.z - z, 2) < Math.pow(o.s * 0.55, 2)) { o.t = Math.min(o.t, 2); return; } // 같은 자리에는 겹쳐 찍지 않는다
        int i = scorchN++ % scorch.capacity;
        double s = size * rr(0.9, 1.2);
        double k = rr(0.66, 0.76); V3 f = floor ?? [0.4, 0.38, 0.4]; // 그 구역 바닥색을 어둡게 한 자국
        var q = new ScorchMark { x = x, y = 0.015 + (i % 7) * 0.002, z = z, r = R() * 6, s = s, t = 0, c = [f[0] * k, f[1] * k, f[2] * k] };
        while (marks.Count <= i) marks.Add(null);
        marks[i] = q;
        scorch.setAt(i, m4.fromTRS([x, q.y, z], [0, q.r, 0], [s, 1, s]), q.c, 0);
        scorch.count = Math.min(scorchN, scorch.capacity);
    }

    public void clearMarks() { marks = []; scorchN = 0; scorch.count = 0; }
    // 그을음은 8초 뒤 줄어들며 사라진다 (바닥이 얼룩으로 덮이지 않게)
    void fadeMarks(double dt)
    {
        for (int i = 0; i < marks.Count; i++)
        {
            var q = marks[i];
            if (q == null || q.t > 10) continue;
            q.t += dt;
            if (q.t < 8) continue;
            double s = q.s * Math.max(0, 1 - (q.t - 8) / 2);
            scorch.setAt(i, m4.fromTRS([q.x, q.y, q.z], [0, q.r, 0], [s, 1, s]), q.c, 0); scorch.dirty = true;
        }
    }

    public void chunk(double x, double y, double z, V3 color, double power = 6)
    {
        if (debris.length >= debrisMesh.capacity) debris.shift();
        double a = R() * Math.PI * 2, sp = rr(0.4, 1) * power;
        debris.push(new Debris { p = [x, y, z], v = [Math.cos(a) * sp * 0.6, rr(4, 8), Math.sin(a) * sp * 0.6], r = [R() * 6, R() * 6, 0], w = [rr(-12, 12), rr(-12, 12), 0], s = rr(0.6, 1.3), life = rr(1.2, 2.2), age = 0, color = color });
    }

    // ---- 도트 이펙트 기본 재료 ----
    // 파편 점: 사방(또는 dir 부채꼴)으로 튀고 중력에 떨어진다
    public void shrapnel(V3 p, double n, V3[] ramp, double[] speed = null, double[] size = null, double[] life = null, (double x, double z)? dir = null, double spread = 6.28, double[] up = null, double gravity = 1, double em = 0.6)
    {
        speed ??= [4, 10]; size ??= [1, 2]; life ??= [0.18, 0.4]; up ??= [0.5, 4];
        for (int i = 0; i < n; i++)
        {
            double a = dir is var (dx, dz) ? Math.atan2(dx, dz) + rr(-spread, spread) / 2 : R() * 6.28, sp = rr(speed[0], speed[1]);
            px.emit(new() { position = p, velocity = [Math.sin(a) * sp, rr(up[0], up[1]), Math.cos(a) * sp], life = rr(life[0], life[1]), size = Math.round(rr(size[0], size[1])), sizeEnd = 1, ramp = ramp, emissive = em, gravity = gravity, hard = true });
        }
    }
    // 불덩이: 큰 점들이 뭉쳐서 부풀었다가 색이 바뀌며 사라진다
    public void fireball(V3 p, double size, V3[] ramp = null)
    {
        ramp ??= FIRE;
        double n = Math.round(8 + size * 18), big = Math.min(1.8, 0.7 + size * 0.45);
        for (int i = 0; i < n; i++)
        {
            double a = R() * 6.28, e = rr(-0.3, 1.2), r = Math.sqrt(R()) * 0.5 * size, ox = Math.cos(a) * Math.cos(e), oz = Math.sin(a) * Math.cos(e), oy = Math.sin(e);
            double sp = rr(1, 3.2) * Math.sqrt(size);
            px.emit(new() { position = [p[0] + ox * r, p[1] + oy * r * 0.7, p[2] + oz * r], velocity = [ox * sp, oy * sp + 1.2, oz * sp], life = rr(0.16, 0.38) * (0.8 + size * 0.15), size = Math.round(rr(3, 6) * big), sizeEnd = 1, ramp = ramp, emissive = 0.7, gravity = -0.12, hard = true });
        }
    }
    // 화면을 향한 갈래 섬광: 점들이 arms 갈래 직선으로 뻗어 나간다
    public void starPx(V3 p, int arms, V3 color, double size = 1, double life = 0.16, double rot = 0)
    {
        var cam = camera; if (cam == null || !cam.ready) return;
        V3 r = cam.right, u = cam.up; double k = Math.max(2, Math.round(2 + size * 2)); var ramp = ramp4(color);
        for (int i = 0; i < arms; i++)
        {
            double a = rot + ((double)i / arms) * Math.PI * 2, @long = arms == 8 && i % 2 != 0 ? 0.6 : 1, c = Math.cos(a), s = Math.sin(a);
            V3 d = [r[0] * c + u[0] * s, r[1] * c + u[1] * s, r[2] * c + u[2] * s];
            for (int j = 1; j <= k; j++)
            {
                double sp = (size * @long * 2.2 * j) / k / life;
                pxr.emit(new() { position = p, velocity = [d[0] * sp, d[1] * sp, d[2] * sp], life = life * (1 - j / (k + 2)), size = j < k / 2 ? 2 : 1, sizeEnd = 1, ramp = ramp, emissive = 0.6, hard = true });
            }
        }
        pxr.emit(new() { position = p, velocity = [0, 0, 0], life = life * 0.5, size = Math.round(2 + size), sizeEnd = 1, ramp = ramp, emissive = 0.9, hard = true });
    }

    // 게임 시간 기준 지연 실행 (히트스톱, 일시정지를 따른다)
    public void after(double t, Action fn) => timers.push(new FxTimer { t = t, fn = fn });
    // 맞는 순간: 한 프레임 흰 사각 + 짧은 4갈래 + 작은 파편. 크기를 키워도 화면을 덮지 않게 상한
    public void impact(V3 p, V3 color, double s = 1)
    {
        s = Math.min(2, s);
        var ramp = ramp4(color);
        pxr.emit(new() { position = p, velocity = [0, 0, 0], life = 0.045, size = Math.round(3 + s * 2), sizeEnd = Math.round(2 + s), ramp = [[1, 1, 1]], emissive = 0.9, hard = true });
        starPx(p, 4, color, 0.5 + s * 0.45, 0.11, R() * 6.28);
        shrapnel(p, Math.round(4 + s * 5), ramp, speed: [5, 10 + s * 4], life: [0.12, 0.3], up: [1, 4], size: [1, 2]);
    }
    // 칼바람 호: 바닥과 나란한 원호를 따라 점이 늘어서고 접선 방향으로 흩어진다
    public void slashArc(double x, double y, double z, double r, double a0, double arc, V3 color, double life = 0.16, double dir = 1, int thick = 2)
    {
        var ramp = ramp4(color); var tail = ramp[1..]; int n = Math.max(8, Math.roundi(r * Math.abs(arc) * 4.5));
        for (int i = 0; i < n; i++)
        {
            double k = (double)i / (n - 1), a = a0 + arc * k, s = Math.sin(a), c = Math.cos(a), t = dir * 3.5;
            int lead = k > 0.7 ? 1 : 0;
            for (int j = 0; j < thick; j++)
            {
                double rj = r - j * 0.18;
                pxr.emit(new() { position = [x + s * rj, y, z + c * rj], velocity = [c * t, 0, -s * t], life = life * (0.55 + k * 0.45), size = j == 0 ? 2 + lead : 1, sizeEnd = 1, ramp = j == 0 ? ramp : tail, emissive = 0.7, hard = true });
            }
        }
    }
    // 솟는 기둥: 발밑 원 둘레에서 점들이 위로 솟는다 (기 모으기, 각성)
    public void rise(double x, double z, double r, V3 color, int n = 24, double[] speed = null)
    {
        speed ??= [5, 9];
        var ramp = ramp4(color);
        for (int i = 0; i < n; i++)
        {
            double a = ((double)i / n) * 6.28 + rr(-0.1, 0.1), q = r * rr(0.7, 1);
            pxr.emit(new() { position = [x + Math.sin(a) * q, rr(0, 0.4), z + Math.cos(a) * q], velocity = [0, rr(speed[0], speed[1]), 0], life = rr(0.18, 0.34), size = i % 3 != 0 ? 1 : 2, sizeEnd = 1, ramp = ramp, emissive = 0.7, hard = true });
        }
    }
    // 빨려드는 점: 둘레에서 중심으로 모인다 (예비 동작)
    public void gather(V3 p, double r, V3 color, int n = 16, double life = 0.14)
    {
        V3[] ramp = [rampOf(color)[2], rampOf(color)[1], [1, 1, 1]];
        for (int i = 0; i < n; i++)
        {
            double a = R() * 6.28, b = rr(-0.5, 0.5);
            V3 o = [Math.cos(a) * r, b * r * 0.6, Math.sin(a) * r];
            pxr.emit(new() { position = [p[0] + o[0], p[1] + o[1], p[2] + o[2]], velocity = o.map((v) => -v / life), life = life, size = i % 2 != 0 ? 1 : 2, sizeEnd = 1, ramp = ramp, emissive = 0.8, hard = true });
        }
    }

    // 폭발: size 0.5(작은 드론) ~ 3(보스). 흰 핵 → 불덩이 점 뭉치 → 파편 점 → 바닥 고리 → 연기 점
    public void explosion(double x, double y, double z, double size = 1, V3? color = null, V3? debris = null, bool ring = true, bool scorch = true)
    {
        V3 col = color ?? [1, 0.6, 0.2], deb = debris ?? [0.3, 0.3, 0.34];
        // 같은 자리에서 연달아 터지면 불덩이가 겹쳐 적을 가린다: 겹칠수록 작게, 4번째부터는 번쩍임과 파편만
        double now = clock; var B = booms;
        while (B.length > 0 && now - B[0][2] > 0.26) B.shift();
        int n = 0; foreach (var b in B) if (Math.pow(b[0] - x, 2) + Math.pow(b[1] - z, 2) < 5) n++;
        B.push(new V3(x, z, now));
        if (n > 0 && size < 1.8)
        {
            if (n >= 3)
            {
                V3 Q = [x, y + 0.2, z];
                pxr.emit(new() { position = Q, velocity = [0, 0, 0], life = 0.05, size = 4, sizeEnd = 2, ramp = [[1, 1, 0.85]], emissive = 0.4, hard = true });
                shrapnel(Q, 4, [[1, 1, 0.8], col], speed: [6, 12], life: [0.2, 0.4], up: [2, 6]);
                return;
            }
            size *= n == 1 ? 0.75 : 0.55; if (n == 2) ring = false;
        }
        V3 P = [x, y + 0.2, z]; V3[] ramp = isFire(col) ? FIRE : [.. rampOf(col), EMBER];
        pxr.emit(new() { position = P, velocity = [0, 0, 0], life = 0.05, size = Math.round(4 + size * 2), sizeEnd = 3, ramp = [[1, 1, 0.85]], emissive = 0.4, hard = true });
        fireball(P, size, ramp);
        shrapnel(P, Math.round(6 + size * 10), [[1, 1, 0.8], ramp[1], ramp[2], ramp[3]], speed: [5, 11 + size * 4], size: [1, 2.4], life: [0.25, 0.55], up: [2, 7], gravity: 1);
        for (int i = 0; i < Math.round(2 + size * 3); i++)
        {
            px.emit(new() { position = [x + rr(-0.4, 0.4) * size, y + 0.3 + rr(0, 0.4) * size, z + rr(-0.4, 0.4) * size], velocity = [rr(-1, 1), rr(1, 2.5), rr(-1, 1)], life = rr(0.6, 1.1), size = Math.round(rr(3, 5) * Math.min(1.6, 0.6 + size * 0.4)), sizeEnd = 1, ramp = SMOKE, emissive = 0, gravity = -0.12, hard = true });
        }
        for (int i = 0; i < Math.round(size * 3); i++) chunk(x, y, z, deb, 5 + size * 2);
        light([x, y + 1, z], col, 2.2 + size * 1.5, 0.75 + size * 0.15, 0.12 + size * 0.06);
        if (ring) this.ring(x, 0.12, z, 1.4 + size * 1.6, isFire(col) ? [1, 0.7, 0.3] : col, 0.24 + size * 0.06);
        if (ring && size >= 0.55) shock(x, z, 1.1 + size * 1.5, isFire(col) ? [1, 0.8, 0.45] : col, 0.2 + size * 0.05);
        if (scorch && size >= 0.8) scorchMark(x, z, 1 + size * 0.7);
        if (size >= 1) addTrauma((size - 0.7) * 0.12);
    }

    // 작은 펑 (떼거리 적 처치용): 작은 불덩이 + 파편 몇 점
    public void pop(double x, double y, double z, V3? color = null)
    {
        V3 col = color ?? [1, 0.6, 0.25];
        V3 P = [x, y + 0.1, z];
        fireball(P, 0.3, isFire(col) ? FIRE : [.. rampOf(col), EMBER]);
        shrapnel(P, 4, [[1, 1, 0.8], .. rampOf(col)[2..]], speed: [3, 7], life: [0.15, 0.35], up: [2, 5]);
        if (R() < 0.3) chunk(x, y, z, [0.35, 0.25, 0.2], 4);
    }

    public void muzzle(V3 p, V3 dir, V3? color = null, double power = 1)
    {
        V3 col = color ?? [1, 0.85, 0.4];
        light(p, col, 2 + power, 0.6 + 0.25 * power, 0.07);
        // 총구: 흰 점 하나 번쩍 + 쏘는 방향으로 짧게 뻗는 점
        pxr.emit(new() { position = p, velocity = [0, 0, 0], life = 0.05, size = 2 + power, sizeEnd = 2, ramp = [[1, 1, 0.9], col], emissive = 0.9, hard = true });
        for (int j = 1; j <= 2 + power; j++) { double sp = 6 + j * 4; pxr.emit(new() { position = p, velocity = [dir[0] * sp, 0, dir[2] * sp], life = 0.06, size = j < 2 ? 2 : 1, sizeEnd = 1, ramp = [[1, 1, 0.85], col], emissive = 0.9, hard = true }); }
        shrapnel(p, power, [[1, 1, 0.8], col], dir: (dir[0], dir[2]), spread: 0.9, speed: [6, 12], life: [0.06, 0.14], up: [0, 1.5], size: [1, 1]);
    }

    // ---- 예전 '모양 이펙트' 호출을 도트로 ----
    //  star4 / star8: 갈래 섬광, burst: 불덩이, hex: 바닥 고리, streak: 파편 점
    //  (원본 호출에 남아 있는 grow, spin 옵션은 원본에서도 무시된다)
    public void flare(V3 p, string shape, V3 color, double size = 1, double life = 0.18, double? rot = null)
    {
        double ro = rot ?? R() * 6.28;
        // 크기 상한: 섬광이 화면을 덮지 않게 (큰 값을 넘겨도 기체 두세 칸 정도까지만)
        if (shape == "star4") starPx(p, 4, color, Math.min(size, 2.2), Math.min(life, 0.2), ro);
        else if (shape == "star8") starPx(p, 8, color, Math.min(size, 2.2), Math.min(life, 0.22), ro);
        else if (shape == "burst") fireball(p, Math.min(1.2, size * 0.4), isFire(color) || color[0] + color[1] + color[2] > 2.5 ? FIRE : [.. rampOf(color), EMBER]);
        else if (shape == "hex") ring(p[0], 0.12, p[2], size * 0.75, color, life);
        else shrapnel(p, 1, rampOf(color));
    }
    // 줄기: 머리 점 + 뒤따르는 꼬리 점 (빠른 파편)
    public void streaks(V3 p, double n, V3 color, (double x, double z)? dir = null, double spread = Math.PI, double[] speed = null, double life = 0.2, double up = 0.4)
    {
        speed ??= [6, 14];
        V3[] ramp = ramp4(color), tail = rampOf(color)[2..];
        for (int i = 0; i < n; i++)
        {
            double a = dir is var (dx, dz) ? Math.atan2(dx, dz) + rr(-spread, spread) / 2 : R() * 6.28, sp = rr(speed[0], speed[1]);
            V3 v = [Math.sin(a) * sp, rr(-0.1, 1) * sp * up, Math.cos(a) * sp]; double L = life * rr(0.8, 1.2);
            px.emit(new() { position = p, velocity = v, life = L, size = 2, sizeEnd = 1, ramp = ramp, emissive = 0.6, gravity = 0.6, hard = true });
            px.emit(new() { position = p, velocity = v.map((q) => q * 0.82), life = L * 0.9, size = 1, sizeEnd = 1, ramp = tail, emissive = 0.6, gravity = 0.6, hard = true });
        }
    }

    // 맞은 자리: 흰 점 번쩍 + 맞은 방향으로 튀는 점 몇 개
    public void hitSpark(V3 p, V3? color = null, int n = 4, (double x, double z)? dir = null)
    {
        pxr.emit(new() { position = p, velocity = [0, 0, 0], life = 0.05, size = 2, sizeEnd = 2, ramp = [[1, 0.95, 0.8]], emissive = 0.35, hard = true });
        shrapnel(p, Math.min(6, 1 + (n >> 1)), rampOf(color ?? [1, 0.9, 0.6])[1..4], dir: dir, spread: dir != null ? 1.6 : 6.28, speed: [3, 8], life: [0.1, 0.24], up: [0.5, 3.5]);
    }

    public void dust(double x, double z, int n = 1, V3? color = null)
    {
        V3 col = color ?? [0.5, 0.42, 0.36];
        for (int i = 0; i < n; i++) smoke.emit(new() { position = [x + rr(-0.3, 0.3), 0.1, z + rr(-0.3, 0.3)], velocity = [rr(-0.6, 0.6), rr(0.2, 0.8), rr(-0.6, 0.6)], life = rr(0.4, 0.8), size = rr(2, 3), sizeEnd = 1, color = col, colorEnd = col.map((c) => c * 0.7), fadeIn = 0.15 });
    }

    // 큰 숫자는 동시에 4개까지: 자리가 없으면 가장 약한 것을 작게 줄이고 들어간다
    bool roomForBig(double v)
    {
        var L = numbers.filter((n) => n.big && !n.pin);
        if (L.length < 4) return true;
        var m = L.reduce((a, b) => b.sum < a.sum ? b : a, L[0]);
        if (m.sum >= v) return false;
        m.big = false; return true;
    }
    void _number(V3 p, double value, V3? color = null, bool big = false, object key = null, bool pin = false)
    {
        V3 col = color ?? [1, 1, 1];
        if (value < 0.5) return;
        // 같은 적을 연달아 때리면 숫자 하나에 더해 간다 (화면이 숫자로 덮이지 않게)
        var old = key != null ? numbers.find((n) => Equals(n.key, key) && n.t < 0.45) : null;
        if (old != null) { old.sum += value; old.text = str(Math.round(old.sum)); old.t = Math.min(old.t, 0.06); if (big) { old.color = col; old.life = 0.9; old.big = old.big || roomForBig(old.sum); } return; }
        if (numbers.length > 18) numbers.shift();
        double life = big ? 0.9 : 0.6; if (big && !pin) big = roomForBig(value);
        numbers.push(new DamageNumber { p = [p[0] + rr(-0.3, 0.3), p[1] + 0.6, p[2] + rr(-0.3, 0.3)], text = str(Math.round(value)), sum = value, key = key, color = col, big = big, pin = pin, t = 0, life = life, vx = rr(-0.8, 0.8) });
    }

    public void update(double dt, double realDt)
    {
        double sdt = dt;
        clock += sdt;
        if (timers.length > 0) { var due = new List<Action>(); timers = timers.filter((q) => { if ((q.t -= sdt) > 0) return true; due.push(q.fn); return false; }); foreach (var f in due) f(); }
        updateFlashes(sdt); fadeMarks(sdt);
        // 점광원 감쇠
        for (int i = lights.length - 1; i >= 0; i--)
        {
            var l = lights[i];
            l.age += sdt;
            double k = 1 - l.age / l.life;
            if (k <= 0) { lights.RemoveAt(i); continue; }
            l.intensity = l.@base * k * k;
        }
        // 파편 물리 (바닥에 튕김)
        int n = 0;
        for (int i = debris.length - 1; i >= 0; i--)
        {
            var d = debris[i];
            d.age += sdt;
            if (d.age > d.life) { debris.RemoveAt(i); continue; }
            d.v.y -= 22 * sdt;
            d.p.x += d.v.x * sdt; d.p.y += d.v.y * sdt; d.p.z += d.v.z * sdt;
            if (d.p.y < 0.08) { d.p.y = 0.08; d.v.y *= -0.35; d.v.x *= 0.6; d.v.z *= 0.6; d.w.x *= 0.5; d.w.y *= 0.5; }
            d.r.x += d.w.x * sdt; d.r.y += d.w.y * sdt;
            double s = d.s * Math.min(1, (d.life - d.age) * 3);
            debrisMesh.setAt(n++, m4.fromTRS(d.p, d.r, [s, s, s]), d.color, 0);
        }
        debrisMesh.count = n;
        debrisMesh.dirty = true;
        // 데미지 숫자는 실제 시간으로 (히트스톱 중에도 보이게)
        for (int i = numbers.length - 1; i >= 0; i--)
        {
            var q = numbers[i];
            q.t += realDt;
            if (q.t > q.life) { numbers.RemoveAt(i); continue; }
            q.p.y += realDt * (2.2 - q.t * 3);
            q.p.x += q.vx * realDt;
        }
        trauma = Math.max(0, trauma - realDt * 2.4);
        scene.lights = extraLights != null ? [.. lights, .. extraLights] : lights;
    }

    // 오버레이 캔버스에 데미지 숫자 그리기. project(p) → [디바이스 x, y] 또는 null, px: 도트 1칸 크기(디바이스 픽셀)
    public void drawNumbers(Ctx2D ctx, Func<V3, double[]> project, double px)
    {
        foreach (var q in numbers)
        {
            var s = project(q.p);
            if (s == null) continue;
            double k = q.big ? 2 : 1;
            double pop = q.t < 0.08 ? 1.5 : 1;
            double u = Math.max(1, Math.round(px * k * pop));
            double alpha = Math.min(1, (q.life - q.t) * 5);
            double w = q.text.Length * 4 * u - u;
            double x0 = Math.round(s[0] - w / 2), y0 = Math.round(s[1] - 2.5 * u);
            ctx.globalAlpha = alpha;
            // 테두리 → 본색 2번 그림
            for (int pass = 0; pass < 2; pass++)
            {
                ctx.fillStyle = pass != 0 ? $"rgb({q.color.map((c) => Math.round(c * 255)).join(",")})" : "#120f18";
                double x = x0;
                foreach (char ch in q.text)
                {
                    if (GLYPHS.TryGetValue(ch, out var g)) for (int j = 0; j < 15; j++)
                    {
                        if (g[j] != '1') continue;
                        double gx = x + (j % 3) * u, gy = y0 + (j / 3) * u;
                        if (pass != 0) ctx.fillRect(gx, gy, u, u); else ctx.fillRect(gx - u, gy - u, u * 3, u * 3);
                    }
                    x += 4 * u;
                }
            }
        }
        ctx.globalAlpha = 1;
    }
}
