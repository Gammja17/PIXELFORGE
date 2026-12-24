// 장착 연출: 지원 드론이 날아와서 부품을 붙이거나 튜닝한다
//
//  'part'  : 드론이 새 부품을 매달고 화면 밖에서 날아옴 → 슬롯 위에서 놓음 → 철컥! (링·불꽃·빛) → 용접 → 떠남
//  'weld'  : 기존 무기 강화. 드론이 와서 해당 부위를 용접 (불꽃 + 깜빡이는 푸른 빛)
//  'tune'  : 능력치 업그레이드. 드론이 위에서 초록 스캔 빔을 쏜다
//  공격/대시/특수기/화면 터치로 건너뛸 수 있다. 진행 중엔 적이 멈춘다.
//  game/install.js 이식
namespace MechaScrap;

public class Installer
{
    static double ease(double t) => t * t * (3 - 2 * t);
    static double R() => Math.random();
    static double rr(double a, double b) => a + (b - a) * R();

    public Game game; public Node drone; public Mesh body, eye, beamMesh; public List<Node> arms;
    public Node carry; public List<Mesh> carryMeshes, parts;
    public bool active, snapped; public string kind, key, label; public double t, dur;
    public V3? salvage; public V3 target, from, hover;            // salvage: 노획 부품이 떨어져 있던 위치

    static Geometry droneGeo()
    {
        var g = new Geometry();
        g.merge(Geometry.box(0.7, 0.3, 0.7, [0.92, 0.75, 0.2]));
        g.merge(Geometry.box(0.5, 0.12, 0.5, [0.25, 0.26, 0.3]), position: [0, 0.3, 0]);
        foreach (var (x, z) in new (double, double)[] { (-0.55, -0.55), (0.55, -0.55), (-0.55, 0.55), (0.55, 0.55) })
        {
            g.merge(Geometry.box(0.5, 0.06, 0.08, [0.3, 0.3, 0.35]), position: [x * 0.55, 0.22, z * 0.55], rotation: [0, Math.atan2(x, z), 0]);
            g.merge(Geometry.cylinder(0.28, 0.28, 0.03, 8, [0.6, 0.62, 0.7]), position: [x, 0.28, z]);
        }
        return g;
    }
    static Geometry armGeo()
    {
        var g = new Geometry();
        g.merge(Geometry.box(0.08, 0.5, 0.08, [0.35, 0.35, 0.4]), position: [0, -0.5, 0]);
        g.merge(Geometry.box(0.16, 0.1, 0.06, [0.85, 0.85, 0.9]), position: [0, -0.56, 0]);
        return g;
    }

    public Installer(Game game)
    {
        this.game = game;
        var sc = game.scene;
        drone = sc.add(new Node("drone"));
        body = drone.add(new Mesh(droneGeo(), new Material { castShadow = true }));
        var eg = new Geometry(); eg.merge(Geometry.box(0.3, 0.1, 0.05, [0.4, 1, 0.9]), position: [0, 0.08, 0.36]);
        eye = drone.add(new Mesh(eg, new Material { emissive = 1, outline = false }));
        arms = new[] { -1, 1 }.map((s) => { var n = drone.add(new Node("arm")); n.position = [s * 0.25, 0, 0.2]; n.add(new Mesh(armGeo(), new Material())); return n; });
        beamMesh = sc.add(new Mesh(Geometry.cylinder(0.12, 0.6, 1, 6, [0.4, 1, 0.6]), new Material { emissive = 1, outline = false, castShadow = false, opacity = 0.6 }));
        drone.visible = false; beamMesh.visible = false;
        carry = null;
        active = false;
    }

    /**
     * kind: 'part' | 'weld' | 'tune'
     * key: 새 부품의 partKey ("w:armL", "m:booster"). part/weld 에서 위치를 잡는 데 사용
     *  null 은 부품 표시가 없는 몸통 메시 전부와 맞고(긴급 수리), "" 는 아무것과도 안 맞는다(원본의 undefined, 시스템 튜닝)
     */
    // from: 노획 부품이 떨어져 있던 위치. 드론 없이 부품이 거기서 날아와 붙는다
    public void start(string kind, string key, string label = "", V3? from = null)
    {
        var g = game; var p = g.player;
        this.kind = kind; this.key = key; t = 0; active = true; snapped = false;
        salvage = from;
        dur = salvage != null ? (kind == "part" ? 0.85 : 0.7) : kind == "part" ? 1.45 : kind == "weld" ? 1.05 : 0.95;
        drone.visible = salvage == null;
        this.label = label;
        // 부품의 현재 월드 위치 (숨겨진 메시들의 중심)
        p.mech.root.updateWorld();
        var parts = p.mech.meshes.concat(p.mech.glows).filter((m) => m.partKey == key);
        this.parts = parts;
        target = parts.length > 0 ? centerOf(parts) : [p.x, 1.6, p.z];
        if (kind == "weld" && parts.length == 0) target = [p.x, 1.5, p.z];
        // 화면 위쪽(카메라 반대편)에서 날아온다
        var cam = g.engine.camera; V3 up = cam.up, right = cam.right;
        this.from = v3.add(target, v3.add(v3.scale(up, 9), v3.scale(right, rr(-4, 4))));
        this.from[1] = Math.max(this.from[1], 7);
        hover = v3.add(target, [0, kind == "tune" ? 2.6 : 1.5, 0]);
        // 매달린 부품 사본 (진짜 부품은 숨겨 둔 상태)
        carry = null;
        if (kind == "part" && parts.length > 0)
        {
            carry = g.scene.add(new Node("carry"));
            carry.matrix = m4.identity();
            carryMeshes = parts.map((m) => { var c = carry.add(new Mesh(m.geometry, new Material { emissive = m.material.emissive })); c.matrix = m.world; return c; });
        }
        g.fx.light(target, [0.6, 0.9, 1], 4, 0.6, 0.3);
        if (salvage != null) { g.sfx.play("dash", pitch: 1.3); return; }
        g.sfx.play("drone");
        if (kind == "weld") setTimeout(() => { if (active) g.sfx.play("weld"); }, 380);
        if (kind == "tune") setTimeout(() => { if (active) g.sfx.play("tune"); }, 380);
    }

    public void skip() { if (active) { t = dur; finish(); } }

    // 노획 부품: 바닥에서 튀어 올라 포물선을 그리며 날아와 철컥
    void updateSalvage(double dt)
    {
        var g = game; var fx = g.fx; double t = this.t, fly = 0.45;
        double e = ease(Math.min(1, t / fly));
        var pos = v3.add(v3.lerp(salvage.Value, target, e), [0, Math.sin(Math.PI * e) * 2.2, 0]);
        if (carry != null && t < fly)
        {
            double k = 1.4 - 0.4 * e;
            carry.matrix = m4.multiply(m4.fromTRS(pos, [0, (1 - e) * 9, 0], [k, k, k]), m4.fromTRS(v3.scale(target, -1), [0, 0, 0], [1, 1, 1]));
        }
        if (t < fly) for (int i = 0; i < 2; i++) fx.trail.emit(new Emit { position = pos, velocity = [rr(-1, 1), rr(0, 1), rr(-1, 1)], life = 0.25, size = 3, sizeEnd = 1, color = [1, 0.9, 0.5], colorEnd = [1, 0.5, 0.1], emissive = 1, gravity = 0 });
        if (!snapped && t >= fly)
        {
            if (kind == "part") snap();
            else { snapped = true; g.player.buildFlash = 0.35; fx.ring(g.player.x, 0.15, g.player.z, 2.6, [1, 0.8, 0.3], 0.3); fx.hitSpark(target, [1, 0.8, 0.3], 14); g.sfx.play("clank"); }
        }
        if (snapped && Math.random() < 0.6)
        {
            var sp = v3.add(target, [rr(-0.25, 0.25), rr(-0.15, 0.15), rr(-0.25, 0.25)]);
            fx.sparks.emit(new Emit { position = sp, velocity = [rr(-3, 3), rr(1, 5), rr(-3, 3)], life = rr(0.15, 0.3), size = 2, sizeEnd = 1, color = [1, 1, 0.8], colorEnd = [1, 0.55, 0.2], emissive = 1, gravity = 1 });
        }
        if (t >= dur) finish();
    }

    public void update(double dt)
    {
        if (!active) return;
        var g = game; var fx = g.fx; var p = g.player;
        this.t += dt;
        if (salvage != null) { updateSalvage(dt); return; }
        double t = this.t, T = dur;
        V3 pos;
        double inEnd = 0.38, outStart = T - 0.3;
        if (t < inEnd) pos = v3.lerp(from, hover, ease(t / inEnd));
        else if (t < outStart) pos = v3.add(hover, [Math.sin(t * 9) * 0.06, Math.sin(t * 13) * 0.05, 0]);
        else pos = v3.lerp(hover, v3.add(from, [0, 3, 0]), ease((t - outStart) / 0.3));
        drone.position = pos;
        drone.rotation = [t < inEnd ? 0.35 : 0, t * 0.6, 0];
        // 팔 움직임
        bool working = t > inEnd && t < outStart;
        arms.forEach((a, i) => { a.rotation = [working ? -0.6 + Math.sin(t * 22 + i * 2) * 0.4 : -0.2, 0, (i != 0 ? -1 : 1) * 0.25]; });
        eye.material.color = new V3(1, 1, 1).map((_) => working ? 0.7 + R() * 0.5 : 1);

        if (kind == "part" && carry != null)
        {
            // 드론에 매달려 오다가 → 내려 꽂힘
            double drop0 = inEnd, drop1 = inEnd + 0.16;
            V3 off = t < drop0 ? v3.sub(pos, target) : t < drop1 ? v3.scale(v3.sub(hover, target), 1 - ease((t - drop0) / (drop1 - drop0))) : [0, 0, 0];
            double spin = t < drop0 ? (1 - t / drop0) * 2.5 : 0;
            double k = t < drop0 ? 1.6 : 1.6 - 0.6 * ease(Math.min(1, (t - drop0) / (drop1 - drop0)));
            carry.matrix = m4.multiply(m4.fromTRS(v3.add(target, v3.add(off, [0, -0.75 * (t < drop0 ? 1 : 0), 0])), [0, spin, 0], [k, k, k]), m4.fromTRS(v3.scale(target, -1), [0, 0, 0], [1, 1, 1]));
            if (t < drop1 && R() < 0.6) fx.trail.emit(new Emit { position = v3.add(target, off), velocity = [0, 0.4, 0], life = 0.25, size = 2, sizeEnd = 1, color = [0.6, 0.9, 1], colorEnd = [0.3, 0.5, 1], emissive = 1, gravity = 0 });
            if (!snapped && t >= drop1) snap();
        }
        if ((kind == "weld" || kind == "part") && working && (kind == "weld" || snapped))
        {
            // 용접 불꽃 + 깜빡이는 빛
            if (R() < 0.7)
            {
                var sp = v3.add(target, [rr(-0.25, 0.25), rr(-0.15, 0.15), rr(-0.25, 0.25)]);
                for (int i = 0; i < 3; i++) fx.sparks.emit(new Emit { position = sp, velocity = [rr(-3, 3), rr(1, 5), rr(-3, 3)], life = rr(0.15, 0.35), size = 2, sizeEnd = 1, color = [1, 1, 0.8], colorEnd = [1, 0.55, 0.2], emissive = 1, gravity = 1 });
            }
            if (R() < 0.5) fx.light(target, [0.6, 0.85, 1], 3, 0.6 + R() * 0.6, 0.06);
            if (kind == "weld") p.buildFlash = 0.15;
        }
        if (kind == "tune")
        {
            bool on = working;
            beamMesh.visible = on;
            if (on)
            {
                var top = v3.add(pos, [0, -0.2, 0]); double h = Math.max(0.5, top[1]);
                beamMesh.position = [top[0], 0, top[2]];
                beamMesh.scale = [1 + Math.sin(t * 20) * 0.1, h, 1 + Math.sin(t * 20) * 0.1];
                beamMesh.material.opacity = 0.35 + 0.25 * Math.sin(t * 30);
                double ry = (Math.sin(t * 6) * 0.5 + 0.5) * 2.2;
                if (R() < 0.8) for (int i = 0; i < 3; i++) { double a = R() * 6.28; fx.trail.emit(new Emit { position = [p.x + Math.cos(a) * 0.9, ry, p.z + Math.sin(a) * 0.9], velocity = [0, 0.5, 0], life = 0.3, size = 2, sizeEnd = 1, color = [0.6, 1, 0.7], colorEnd = [0.2, 1, 0.5], emissive = 1, gravity = 0 }); }
                p.buildFlash = 0.1;
            }
        }
        if (t >= T) finish();
    }

    // 철컥! 부품이 제자리에 붙는 순간
    void snap()
    {
        var g = game; var fx = g.fx; var p = g.player;
        snapped = true;
        if (carry != null) { g.scene.remove(carry); carry = null; }
        p.revealHidden();
        p.buildFlash = 0.22;
        fx.ring(p.x, 0.15, p.z, 3, [0.5, 0.9, 1], 0.35);
        fx.light(target, [0.7, 0.9, 1], 4, 0.7, 0.15);
        fx.hitSpark(target, [0.6, 0.9, 1], 14);
        fx.addTrauma(0.25);
        g.sfx.play("clank");
        g.ui.toast(label, "i_ok");
    }

    void finish()
    {
        var g = game; var p = g.player;
        if (kind == "part" && !snapped) snap();
        p.revealHidden();
        if (carry != null) { g.scene.remove(carry); carry = null; }
        drone.visible = false; beamMesh.visible = false;
        active = false;
        if (kind == "tune" || kind == "weld")
        {
            g.fx.ring(p.x, 0.15, p.z, 2.6, kind == "tune" ? [0.4, 1, 0.6] : [0.6, 0.9, 1], 0.3);
            g.ui.toast(label, "i_ok");
        }
        g.endInstall();
    }

    static V3 centerOf(List<Mesh> meshes)
    {
        V3 lo = [1e9, 1e9, 1e9], hi = [-1e9, -1e9, -1e9];
        foreach (var m in meshes)
        {
            var pp = m.geometry.pos; var w = m.world;
            for (int i = 0; i < pp.Count; i += 9)
            {
                double x = w.m0 * pp[i] + w.m4 * pp[i + 1] + w.m8 * pp[i + 2] + w.m12, y = w.m1 * pp[i] + w.m5 * pp[i + 1] + w.m9 * pp[i + 2] + w.m13, z = w.m2 * pp[i] + w.m6 * pp[i + 1] + w.m10 * pp[i + 2] + w.m14;
                lo = [Math.min(lo[0], x), Math.min(lo[1], y), Math.min(lo[2], z)]; hi = [Math.max(hi[0], x), Math.max(hi[1], y), Math.max(hi[2], z)];
            }
        }
        return [(lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, (lo[2] + hi[2]) / 2];
    }
}
