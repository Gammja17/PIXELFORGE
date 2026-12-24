// PixelForge — 픽셀 렌더 파이프라인. engine/renderer.js 이식
//
//  [그림자맵] → [장면: 저해상도에 색/발광/법선/외곽선 표시를 한 번에 묶어 그림] → [외곽선 판정]
//            → [블룸 추출/블러] → [합성: 외곽선·하이라이트·색보정] → [업스케일: 정수배율+서브픽셀]
//
// 단계마다 RenderingServer 뷰포트 하나. 부모-자식으로 이어 두면 Godot 이 안쪽부터 그린다.
// 원본 엔진에 있지만 이 게임이 쓰지 않는 기능(잔디, 물, 스프라이트, 별, 제한 팔레트, 잔상)은 옮기지 않았다.
using Godot;
using RS = Godot.RenderingServer;

namespace MechaScrap;

public class RenderSettings
{
    public bool outline = true;
    public double depthThreshold = 0.45; // 월드 단위. 이보다 깊이 차이가 크면 외곽선
    public double outlineDarkness = 0.5; // 외곽선 픽셀 밝기 배율
    public double highlight = 0.28;      // 볼록 모서리 하이라이트 세기
    public bool bloom = true;
    public double bloomStrength = 1.3, saturation = 1.12, contrast = 1.04, vignette = 0.22;
    public V3 grade = [1, 1, 1];
    public bool clouds = true;
    public double shadowSize = 22;       // 그림자맵이 덮는 반경 (월드 단위)
    public int shadowResolution = 2048;
    public RenderSettings copy() => (RenderSettings)MemberwiseClone();
}

public class Renderer
{
    const uint L_MAIN = 1, L_SHADOW = 2, L_QUAD = 4;
    static readonly Aabb HUGE = new(new Vector3(-2000, -2000, -2000), new Vector3(4000, 4000, 4000));

    public RenderSettings settings = new();
    public int lowW, lowH, scale = 1;
    public long frameN;

    readonly string pre; readonly int slot;        // 전투 화면 "g"/0, 아이콘 "t"/1
    readonly Rid scenario, shadowVP, shadowCam, sceneVP, sceneCam, env, extractVP, finalVP, resolveMat, quadMesh, quadInst;
    readonly Rid[] blurVP = new Rid[4], blurMat = new Rid[4];
    readonly Rid extractMat, compositeMat;
    readonly List<Rid> passRects = [];              // 뷰포트 크기가 바뀌면 다시 그릴 사각형들
    readonly Rid meshShader, instShader, particleShader, shadowTex;
    readonly HashSet<InstGpu> live = [];
    readonly Dictionary<InstGpu, Node> owner = [];
    readonly HashSet<Material> mats = [];
    static readonly HashSet<Geometry> geos = [];
    readonly List<Rid> canvases = []; readonly HashSet<ParticleSystem> systems = [];   // dispose 때 돌려줄 것
    static readonly Dictionary<string, Shader> shaders = [];
    readonly Dictionary<string, Variant> sent = [];

    static Shader load(string n) { if (!shaders.TryGetValue(n, out var s)) shaders[n] = s = GD.Load<Shader>($"res://shaders/{n}.gdshader"); return s; }
    static readonly StringName N_color = "uMatColor", N_emis = "uEmissive", N_outline = "uOutline", N_opacity = "uOpacity", N_gloss = "uGloss", N_rim = "uRim", N_pat = "uPat", N_pb = "uPatBase", N_pa = "uPatA", N_pbb = "uPatB", N_shadow = "uShadowMap", N_dir = "uDir";

    /// 합성까지 끝난 저해상도 그림
    public Rid texture => RS.ViewportGetTexture(finalVP);

    public Renderer(Rid rootViewport, bool thumb = false, int shadowRes = 0)
    {
        render = _render;
        pre = thumb ? "t" : "g"; slot = thumb ? 1 : 0;
        string v = thumb ? "thumb" : "main";
        if (shadowRes > 0) settings.shadowResolution = shadowRes;
        meshShader = load("mesh_" + v).GetRid(); instShader = load("inst_" + v).GetRid(); particleShader = load("particle_" + v).GetRid();
        scenario = RS.ScenarioCreate();
        env = RS.EnvironmentCreate();
        RS.EnvironmentSetBackground(env, RS.EnvironmentBG.Color); RS.EnvironmentSetBgColor(env, Colors.White);
        RS.ScenarioSetEnvironment(scenario, env);

        Rid vp(int w, int h, Rid parent, bool d3, bool hdr)
        {
            var r = RS.ViewportCreate();
            RS.ViewportSetSize(r, w, h);
            RS.ViewportSetParentViewport(r, parent);
            RS.ViewportSetUpdateMode(r, RS.ViewportUpdateMode.Always);
            RS.ViewportSetClearMode(r, RS.ViewportClearMode.Always);
            RS.ViewportSetDisable3D(r, !d3); RS.ViewportSetDisable2D(r, d3);
            RS.ViewportSetUseHdr2D(r, hdr);
            RS.ViewportSetDefaultCanvasItemTextureFilter(r, RS.CanvasItemTextureFilter.Nearest);
            RS.ViewportSetActive(r, true);
            return r;
        }
        Rid pass(Rid target, string shader)
        {
            var canvas = RS.CanvasCreate(); RS.ViewportAttachCanvas(target, canvas); canvases.Add(canvas);
            var item = RS.CanvasItemCreate(); RS.CanvasItemSetParent(item, canvas);
            var m = RS.MaterialCreate(); RS.MaterialSetShader(m, load(shader).GetRid()); RS.CanvasItemSetMaterial(item, m);
            passRects.Add(item);
            return m;
        }
        finalVP = vp(8, 8, rootViewport, false, false);
        for (int i = 3; i >= 0; i--) blurVP[i] = vp(8, 8, i == 3 ? finalVP : blurVP[i + 1], false, false);
        extractVP = vp(8, 8, blurVP[0], false, false);
        sceneVP = vp(8, 8, extractVP, true, true);
        int res = settings.shadowResolution;
        shadowVP = vp(res, res, sceneVP, true, false);
        extractMat = pass(extractVP, "bloom_extract");
        for (int i = 0; i < 4; i++) blurMat[i] = pass(blurVP[i], "blur");
        compositeMat = pass(finalVP, "composite");
        RS.MaterialSetParam(extractMat, "uColor", RS.ViewportGetTexture(sceneVP));
        for (int i = 0; i < 4; i++) RS.MaterialSetParam(blurMat[i], "uImage", RS.ViewportGetTexture(i == 0 ? extractVP : blurVP[i - 1]));
        RS.MaterialSetParam(compositeMat, "uColor", RS.ViewportGetTexture(sceneVP));
        RS.MaterialSetParam(compositeMat, "uBloom", RS.ViewportGetTexture(blurVP[3]));

        shadowCam = RS.CameraCreate(); RS.CameraSetCullMask(shadowCam, L_SHADOW); RS.ViewportAttachCamera(shadowVP, shadowCam); RS.ViewportSetScenario(shadowVP, scenario);
        sceneCam = RS.CameraCreate(); RS.CameraSetCullMask(sceneCam, L_MAIN | L_QUAD); RS.ViewportAttachCamera(sceneVP, sceneCam); RS.ViewportSetScenario(sceneVP, scenario);
        shadowTex = RS.ViewportGetTexture(shadowVP);

        // 외곽선 판정용 화면 전체 판
        resolveMat = RS.MaterialCreate(); RS.MaterialSetShader(resolveMat, load("resolve_" + v).GetRid()); RS.MaterialSetRenderPriority(resolveMat, 127);
        var a = new Godot.Collections.Array(); a.Resize((int)Godot.Mesh.ArrayType.Max);
        a[(int)Godot.Mesh.ArrayType.Vertex] = new Vector3[] { new(-0.5f, -0.5f, 0), new(1.5f, -0.5f, 0), new(-0.5f, 1.5f, 0) };
        quadMesh = RS.MeshCreate(); RS.MeshAddSurfaceFromArrays(quadMesh, RS.PrimitiveType.Triangles, a);
        quadInst = RS.InstanceCreate2(quadMesh, scenario);
        RS.InstanceSetCustomAabb(quadInst, HUGE); RS.InstanceGeometrySetMaterialOverride(quadInst, resolveMat); RS.InstanceSetLayerMask(quadInst, L_QUAD);
    }

    /// 끝낼 때: 만든 것을 모두 돌려준다
    public void dispose()
    {
        sweep(-1);
        foreach (var ps in systems) { foreach (var r in (Rid[])[ps.inst, ps.mesh, ps.mat]) if (r.IsValid) RS.FreeRid(r); ps.inst = ps.mesh = ps.mat = default; }
        systems.Clear();
        if (slot == 0) { foreach (var g in geos) g.dispose(); geos.Clear(); }   // 함께 쓰는 모양까지 (전투 화면을 마지막에 지운다)
        foreach (var r in passRects) RS.FreeRid(r);
        passRects.Clear();
        foreach (var r in (Rid[])[quadInst, quadMesh, resolveMat, extractMat, compositeMat, .. blurMat, shadowCam, sceneCam, shadowVP, sceneVP, extractVP, .. blurVP, finalVP, .. canvases, scenario, env]) RS.FreeRid(r);
    }

    /// 이 렌더러의 뷰포트를 켜고 끈다 (아이콘을 그릴 때 전투 화면을 쉬게)
    public void setActive(bool on) { foreach (var r in (Rid[])[finalVP, .. blurVP, extractVP, sceneVP, shadowVP]) RS.ViewportSetActive(r, on); }

    /** 한 장을 바로 그려서 W x H 그림으로 돌려준다 (부품 그림용 렌더러에서). main: 그동안 쉬게 할 전투 화면 렌더러 */
    public Image grab(Scene scene, PixelCamera camera, int W, int H, int scale, Renderer main)
    {
        main.setActive(false); setActive(true);
        render(scene, camera, W, H, scale, 0);
        RS.ForceDraw(false);
        var low = RS.Texture2DGet(texture); if (low.GetFormat() != Image.Format.Rgba8) low.Convert(Image.Format.Rgba8);
        setActive(false); main.setActive(true);
        sweep(-1);   // 그림은 한 번 만들고 끝이라 바로 비운다
        byte[] src = low.GetData(), dst = new byte[W * H * 4];
        for (int y = 0; y < H; y++)
        {
            int sy = lowH - 1 - ((H - 1 - y) / scale + 1);      // 원본은 아래가 0
            for (int x = 0; x < W; x++) { int o = (y * W + x) * 4, q = (sy * lowW + x / scale + 1) * 4; dst[o] = src[q]; dst[o + 1] = src[q + 1]; dst[o + 2] = src[q + 2]; dst[o + 3] = 255; }
        }
        return Image.CreateFromData(W, H, false, Image.Format.Rgba8, dst);
    }

    /// 단계별 결과를 파일로 (문제 찾기용)
    public void dump(string dir)
    {
        var names = new (string, Rid)[] { ("shadow", shadowVP), ("scene", sceneVP), ("extract", extractVP), ("blur", blurVP[3]), ("final", finalVP) };
        foreach (var (n, r) in names)
        {
            var im = RS.Texture2DGet(RS.ViewportGetTexture(r));
            GD.Print(n, " ", im.GetSize(), " ", im.GetFormat(), " ", im.GetPixel(im.GetWidth() / 2, im.GetHeight() / 2), " ", im.GetPixel(2, 2));
            if (n == "scene") { im.SaveExr($"{dir}/{n}.exr"); } else im.SavePng($"{dir}/{n}.png");
        }
    }

    void ensureTargets(int w, int h)
    {
        if (lowW == w && lowH == h) return;
        lowW = w; lowH = h;
        int bw = System.Math.Max(1, w >> 1), bh = System.Math.Max(1, h >> 1);
        RS.ViewportSetSize(sceneVP, w, h); RS.ViewportSetSize(finalVP, w, h);
        RS.ViewportSetSize(extractVP, bw, bh); foreach (var b in blurVP) RS.ViewportSetSize(b, bw, bh);
        for (int i = 0; i < passRects.Count; i++)
        {
            RS.CanvasItemClear(passRects[i]);
            RS.CanvasItemAddRect(passRects[i], i == passRects.Count - 1 ? new Rect2(0, 0, w, h) : new Rect2(0, 0, bw, bh), Colors.White);
        }
    }

    /// 값이 바뀐 것만 보낸다
    void global(string n, Variant v) { if (sent.TryGetValue(n, out var o) && o.Equals(v)) return; sent[n] = v; RS.GlobalShaderParameterSet($"{pre}_{n}", v); }
    void param(Rid m, string key, StringName n, double v) { if (sent.TryGetValue(key, out var o) && o.AsDouble() == v) return; sent[key] = v; RS.MaterialSetParam(m, n, v); }

    MatGpu material(Material m, bool inst)
    {
        int k = slot * 2 + (inst ? 1 : 0);
        var g = m.gpu[k];
        if (g == null || !g.rid.IsValid)
        {
            g = m.gpu[k] = new MatGpu { rid = RS.MaterialCreate(), color = [double.NaN, 0, 0], emissive = -1, opacity = -1, rim = -1, gloss = -1, outline = !m.outline };
            RS.MaterialSetShader(g.rid, inst ? instShader : meshShader);
            RS.MaterialSetParam(g.rid, N_shadow, shadowTex);
            mats.Add(m);
        }
        g.usedFrame = frameN;
        if (g.color != m.color) { g.color = m.color; RS.MaterialSetParam(g.rid, N_color, m.color.G); }
        if (g.emissive != m.emissive) { g.emissive = m.emissive; RS.MaterialSetParam(g.rid, N_emis, m.emissive); }
        if (g.outline != m.outline) { g.outline = m.outline; RS.MaterialSetParam(g.rid, N_outline, m.outline ? 1.0 : 0.0); }
        if (g.opacity != m.opacity) { g.opacity = m.opacity; RS.MaterialSetParam(g.rid, N_opacity, m.opacity); }
        if (g.gloss != m.gloss) { g.gloss = m.gloss; RS.MaterialSetParam(g.rid, N_gloss, m.gloss); }
        if (g.rim != m.rim) { g.rim = m.rim; RS.MaterialSetParam(g.rid, N_rim, m.rim); }
        if (!inst && g.pattern != m.pattern)
        {
            g.pattern = m.pattern; RS.MaterialSetParam(g.rid, N_pat, m.pattern != null ? (double)m.pattern.id : 0.0);
            if (m.pattern != null) { RS.MaterialSetParam(g.rid, N_pb, m.pattern.@base.G); RS.MaterialSetParam(g.rid, N_pa, m.pattern.a.G); RS.MaterialSetParam(g.rid, N_pbb, m.pattern.b.G); }
        }
        return g;
    }

    InstGpu instance(InstGpu g, Node n, Rid baseRid, Rid mat, uint layers)
    {
        if (g == null || !g.rid.IsValid)
        {
            g = new InstGpu { rid = RS.InstanceCreate2(baseRid, scenario), baseRid = baseRid, shown = true, xf = Transform3D.Identity };
            if (n is not Mesh) RS.InstanceSetCustomAabb(g.rid, HUGE);
            live.Add(g); owner[g] = n;
        }
        if (g.baseRid != baseRid) { g.baseRid = baseRid; RS.InstanceSetBase(g.rid, baseRid); }
        if (g.matRid != mat) { g.matRid = mat; RS.InstanceGeometrySetMaterialOverride(g.rid, mat); }
        if (g.layers != layers) { g.layers = layers; RS.InstanceSetLayerMask(g.rid, layers); }
        var xf = n.world.G;
        if (g.xf != xf) { g.xf = xf; RS.InstanceSetTransform(g.rid, xf); }
        if (!g.shown) { g.shown = true; RS.InstanceSetVisible(g.rid, true); }
        g.seen = frameN;
        return g;
    }

    /** 오래 안 그린 모델의 GPU 자원을 돌려준다 (다시 그리면 새로 올린다). 부품을 갈 때마다 새로 조립하는 기체, 지나간 보스가 쌓이지 않게 */
    void sweep(long frames)
    {
        foreach (var g in live.Where((q) => !q.rid.IsValid || frameN - q.seen > frames).ToList())
        {
            live.Remove(g);
            if (owner.Remove(g, out var n)) { if (n is Mesh m && m.gpu == g) m.gpu = null; if (n is InstancedMesh im && im.gpu == g) im.dispose(); }
            g.free();
        }
        foreach (var m in mats.ToList())
        {
            bool any = false;
            for (int k = slot * 2; k < slot * 2 + 2; k++) { var g = m.gpu[k]; if (g == null) continue; if (frameN - g.usedFrame > frames) { RS.FreeRid(g.rid); m.gpu[k] = null; } else any = true; }
            if (!any) mats.Remove(m);
        }
        if (slot == 0) foreach (var g in geos.ToList()) if (!g._gpu.IsValid) geos.Remove(g); else if (!g.shared && frameN - g.usedFrame > frames) { g.dispose(); geos.Remove(g); }
    }

    readonly List<Mesh> meshes = []; readonly List<InstancedMesh> instanced = [];
    void collect(Node n)
    {
        if (!n.visible) return;
        if (n is InstancedMesh im) { if (im.count > 0) instanced.Add(im); }
        else if (n is Mesh m) meshes.Add(m);
        foreach (var c in n.children) collect(c);
    }

    /**
     * canvasW, canvasH  실제 캔버스 픽셀 크기
     * scale             저해상도 픽셀 1칸 = 화면 픽셀 몇 칸 (정수)
     */
    public Action<Scene, PixelCamera, int, int, int, double> render;   // 갈아끼울 수 있다 (telemetry.js)
    void _render(Scene scene, PixelCamera camera, int canvasW, int canvasH, int scale, double time)
    {
        if (++frameN % 240 == 0) sweep(1200);
        var st = settings; this.scale = scale;
        ensureTargets((int)System.Math.Ceiling((double)canvasW / scale) + 2, (int)System.Math.Ceiling((double)canvasH / scale) + 2);
        camera.update(lowW, lowH, (double)canvasH / scale);

        // ---- 씬 그래프 → 인스턴스 ----
        meshes.Clear(); instanced.Clear();
        scene.updateWorld();
        collect(scene);
        foreach (var m in meshes)
        {
            var g = m.geometry; if (g.vertexCount == 0) continue;
            if (!g._gpu.IsValid) geos.Add(g);
            g.usedFrame = frameN;
            var mt = m.material;
            bool cast = mt.castShadow && mt.emissive < 1 && mt.opacity >= 0.5;
            m.gpu = instance(m.gpu, m, g.upload(), material(mt, false).rid, cast ? L_MAIN | L_SHADOW : L_MAIN);
        }
        foreach (var m in instanced)
        {
            if (!m.multi.IsValid)
            {
                m.multi = RS.MultimeshCreate(); RS.MultimeshAllocateData(m.multi, m.capacity, RS.MultimeshTransformFormat.Transform3D, true, false);
                RS.MultimeshSetMesh(m.multi, m.geometry.upload()); geos.Add(m.geometry); RS.MultimeshSetCustomAabb(m.multi, HUGE); m.dirty = true; m.sent = -1;
            }
            if (m.dirty) { RS.MultimeshSetBuffer(m.multi, m.buf); m.dirty = false; }
            if (m.sent != m.count) { m.sent = m.count; RS.MultimeshSetVisibleInstances(m.multi, m.count); }
            m.gpu = instance(m.gpu, m, m.multi, material(m.material, true).rid, m.material.castShadow && m.material.opacity >= 0.5 ? L_MAIN | L_SHADOW : L_MAIN);
        }
        foreach (var g in live) if (g.shown && g.seen != frameN) { g.shown = false; RS.InstanceSetVisible(g.rid, false); }

        // ---- 점광원 (세기 순으로 최대 8개) ----
        var lights = scene.lights.Where((l) => l.intensity > 0.01).OrderByDescending((l) => l.intensity).Take(8).ToList();
        for (int i = 0; i < lights.Count; i++)
        {
            var l = lights[i];
            global("pp" + i, new Vector4((float)l.position.x, (float)l.position.y, (float)l.position.z, (float)l.radius));
            global("pc" + i, new Vector4((float)l.color.x, (float)l.color.y, (float)l.color.z, (float)l.intensity));
        }
        global("point_count", lights.Count);

        // ---- 태양 빛 행렬 (그림자맵 텍셀 단위로 스냅해서 그림자 가장자리 지글거림 방지) ----
        var sunDir = v3.norm(scene.sun.direction);
        double S2 = st.shadowSize; int res = settings.shadowResolution;
        var lv0 = m4.lookDir([0, 0, 0], v3.scale(sunDir, -1));
        var c = m4.transformPoint(lv0, camera.target);
        double texel = (S2 * 2) / res, cx = Math.round(c.x / texel) * texel, cy = Math.round(c.y / texel) * texel;
        V3 right = [lv0[0], lv0[4], lv0[8]], up = [lv0[1], lv0[5], lv0[9]];
        double along = v3.dot(camera.target, sunDir);
        var center = v3.add(v3.add(v3.scale(right, cx), v3.scale(up, cy)), v3.scale(sunDir, along));
        var lightEye = v3.add(center, v3.scale(sunDir, 70));
        RS.CameraSetOrthogonal(shadowCam, (float)(S2 * 2), 1, 160);
        RS.CameraSetTransform(shadowCam, new Transform3D(new Basis(right.G, up.G, sunDir.G), lightEye.G));
        Vector4 row(V3 d, double k, double o) => new((float)(d.x * k), (float)(d.y * k), (float)(d.z * k), (float)(-v3.dot(d, lightEye) * k + o));
        global("light_x", row(right, 0.5 / S2, 0.5)); global("light_y", row(up, 0.5 / S2, 0.5)); global("light_z", row(sunDir, -1 / 159.0, -1 / 159.0));

        // ---- 장면 값 ----
        global("sun_dir", sunDir.G); global("sun_color", v3.scale(scene.sun.color, scene.sun.intensity).G);
        global("sky_amb", scene.ambientSky.G); global("ground_amb", scene.ambientGround.G);
        global("fog_color", scene.fog.color.G); global("fog", new Vector2((float)scene.fog.near, (float)scene.fog.far));
        global("view_dir", v3.scale(camera.forward, -1).G); global("time", time); global("clouds", st.clouds ? 1.0 : 0.0);
        RS.CameraSetOrthogonal(sceneCam, (float)(lowH * camera.pixelWorld), (float)camera.near, (float)camera.far);
        RS.CameraSetTransform(sceneCam, new Transform3D(new Basis(camera.right.G, camera.up.G, v3.scale(camera.forward, -1).G), camera.eye.G));
        param(resolveMat, "far", "uFar", camera.far - camera.near); param(resolveMat, "ol", "uDoOutline", st.outline ? 1 : 0); param(resolveMat, "dt", "uDepthThresh", st.depthThreshold);

        // ---- 파티클 ----
        if (scene.particles.Count > 0)
        {
            var light = v3.add(v3.scale(v3.add(scene.ambientSky, scene.ambientGround), 0.5), v3.scale(scene.sun.color, scene.sun.intensity * Math.max(0, sunDir[1]) * 0.8));
            global("part_light", light.G); global("part_px", Math.max(1, ((double)canvasH / scale / 180) * 0.85));
            foreach (var ps in scene.particles)
            {
                ps.upload();
                if (!ps.inst.IsValid)
                {
                    systems.Add(ps); ps.mat = RS.MaterialCreate(); RS.MaterialSetShader(ps.mat, particleShader);
                    ps.inst = RS.InstanceCreate2(ps.mesh, scenario); RS.InstanceSetCustomAabb(ps.inst, HUGE); RS.InstanceGeometrySetMaterialOverride(ps.inst, ps.mat); ps.shownLayers = uint.MaxValue;
                }
                uint want = ps.sent > 0 ? L_MAIN : 0;
                if (ps.shownLayers != want) { ps.shownLayers = want; RS.InstanceSetLayerMask(ps.inst, L_MAIN); RS.InstanceSetVisible(ps.inst, want != 0); }
            }
        }

        // ---- 블룸 / 합성 ----
        double bk = Math.max(1, (double)canvasH / scale / 200); // 번짐 폭을 해상도와 무관하게
        if (!sent.TryGetValue("bk", out var obk) || obk.AsDouble() != bk) { sent["bk"] = bk; for (int i = 0; i < 4; i++) RS.MaterialSetParam(blurMat[i], N_dir, i % 2 == 0 ? new Vector2((float)bk, 0) : new Vector2(0, (float)bk)); }
        param(compositeMat, "od", "uOutlineDark", st.outlineDarkness); param(compositeMat, "hl", "uHighlight", st.highlight);
        param(compositeMat, "bs", "uBloomStrength", st.bloom ? st.bloomStrength : 0); param(compositeMat, "sat", "uSaturation", st.saturation);
        param(compositeMat, "con", "uContrast", st.contrast); param(compositeMat, "vig", "uVignette", st.vignette);
        if (!sent.TryGetValue("grade", out var og) || og.AsVector3() != st.grade.G) { sent["grade"] = st.grade.G; RS.MaterialSetParam(compositeMat, "uGrade", st.grade.G); }
    }
}
