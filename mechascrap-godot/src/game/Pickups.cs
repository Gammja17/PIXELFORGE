// 드롭 아이템: 경험치 결정(XP), 수리 키트, 자석, 보스 코어
//  game/pickups.js 이식
using static MechaScrap.Icons;
using static MechaScrap.Parts;
using static MechaScrap.Propmodels;
using static MechaScrap.Weapons;

namespace MechaScrap;

public class GemTier { public double min, s; public V3 color; }
public class Gem { public double x, z, y, vx, vz, vy, value, t; public bool pull; }
public class Item { public string kind; public double x, z, y, vy, t; }                    // kind: kit | magnet | core | crate
public class DropPart { public string kind, id, label, badge; public double x, z, y, vx, vz, vy, t, spin; public Node node; public Mesh beam; }

public delegate bool SalvageFn(string kind, string id, double x, double z, string src = null, bool big = false);

public class Pickups
{
    public static readonly GemTier[] GEM_TIERS = [ // 값이 클수록 큰 결정
        new() { min = 25, color = [1, 0.35, 0.9], s = 1.6 },
        new() { min = 5, color = [0.35, 0.6, 1], s = 1.25 },
        new() { min = 0, color = [0.4, 1, 0.5], s = 1 },
    ];
    public static readonly Obj<V3> ITEM_COLORS = new() { ["kit"] = [0.4, 1, 0.45], ["magnet"] = [1, 0.85, 0.25], ["core"] = [1, 0.4, 0.9], ["crate"] = [1, 0.7, 0.2] };
    public static readonly Obj<V3> PART_COLORS = new() { ["weapon"] = [1, 0.55, 0.2], ["module"] = [0.4, 0.9, 1] };

    // 바닥 테두리: 네 모서리 ㄱ자 브래킷 (드롭이 뭔지 색으로 구분)
    static Geometry bracketGeo()
    {
        var g = new Geometry(); double h = 0.7, L = 0.4, w = 0.13;
        foreach (int sx in (int[])[-1, 1]) foreach (int sz in (int[])[-1, 1])
        {
            g.merge(Geometry.box(L, 0.04, w), [sx * (h - L / 2), 0, sz * h]);
            g.merge(Geometry.box(w, 0.04, L), [sx * h, 0, sz * (h - L / 2)]);
        }
        return g;
    }

    public Game game;
    public List<Gem> gems = [];
    public List<Item> items = [];
    public List<DropPart> parts = [];
    public InstancedMesh gemMesh, frameMesh;
    public Obj<InstancedMesh> itemMesh = new();
    public Geometry bracket;
    int nf;

    // 갈아끼우는 메서드
    public Action<double, double, double> gem;       // (x, z, value)  prologue
    public Action<string, double, double> drop;      // (kind, x, z)   runhooks, tutorial, prologue
    public SalvageFn salvage;                        // tutorial, prologue

    public Pickups(Game game)
    {
        this.game = game;
        gem = _gem; drop = _drop; salvage = _salvage;
        gemMesh = game.scene.add(new InstancedMesh(gemGeo(), new Material { emissive = 0.4, castShadow = false }, 450));
        foreach (var (k, make) in ITEM_MODELS) itemMesh[k] = game.scene.add(new InstancedMesh(make(), new Material { emissive = 0.45 }, 12));
        bracket = bracketGeo();
        frameMesh = game.scene.add(new InstancedMesh(bracket, new Material { emissive = 1, outline = false, castShadow = false }, 50));
    }

    void _gem(double x, double z, double value)
    {
        if (gems.length >= gemMesh.capacity - 5)
        {
            // 너무 많으면 가장 오래된 결정에 값을 합친다
            var o = gems[(int)(Math.random() * 50)];
            o.value += value;
            return;
        }
        // 바닥에 많이 깔리면 옆에 놓인 결정에 합친다: 초록 점 여럿 대신 큰 결정 하나
        if (gems.length > 40)
        {
            double lim = gems.length > 90 ? 9 : 3.2;
            foreach (var o in gems) if (!o.pull && Math.pow(o.x - x, 2) + Math.pow(o.z - z, 2) < lim) { o.value += value; o.vy = 3; return; }
        }
        double a = Math.random() * Math.PI * 2, sp = 1.5 + Math.random() * 2;
        gems.push(new Gem { x = x, z = z, y = 0.6, vx = Math.cos(a) * sp, vz = Math.sin(a) * sp, vy = 4, value = value, t = Math.random() * 6, pull = false });
    }
    void _drop(string kind, double x, double z)
    {
        // 바닥이 어질러지지 않게: 수리 키트는 셋, 자석은 하나까지. 더 나올 차례면 있던 것의 남은 시간만 다시 채운다
        int lim = kind == "kit" ? 3 : kind == "magnet" ? 1 : 0; var same = lim > 0 ? items.filter((q) => q.kind == kind) : [];
        if (lim > 0 && same.length >= lim) { same.sort((a, b) => b.t - a.t)[0].t = 1; return; }
        items.push(new Item { kind = kind, x = x, z = z, y = 1.5, vy = 5, t = 0 });
    }

    // ---- 노획 부품: 적에게서 뜯겨 나온 실제 부품이 바닥에 떨어진다 ----
    //  kind: 'weapon' | 'module', id: 무기/모듈 id
    bool _salvage(string kind, string id, double x, double z, string src = null, bool big = false)
    {
        var g = game;
        // 바닥에는 셋까지, 같은 부품은 하나만 (못 떨어뜨리면 정예는 정비 포인트를 준다)
        if (parts.length >= 3 || parts.some((q) => q.kind == kind && q.id == id)) return false;
        // 이미 최대 레벨이거나 자리가 없는 부품은 떨어뜨리지 않는다 (줍자마자 분해 → 경험치로 기체만 계속 커지던 문제)
        if (g.salvageChoice(kind, id, parts.filter((q) => q.kind == kind && q.id == id).length) == null) return false;
        var node = g.scene.add(partPreview(kind, id, g.player.loadout.paint));
        var beam = g.scene.add(new Mesh(Geometry.cylinder(0.11, 0.11, 1, 6, [1, 0.8, 0.3]), new Material { emissive = 1, outline = false, castShadow = false, opacity = 0.5 }));
        double a = Math.random() * 6.28;
        var P = new DropPart { kind = kind, id = id, x = x, z = z, y = 1.2, vx = Math.cos(a) * 3, vz = Math.sin(a) * 3, vy = 7, t = 0, node = node, beam = beam, spin = (Math.random() - 0.5) * 14 };
        parts.push(P);
        string name = kind == "weapon" ? WEAPONS[id].name : MODULES[id].name;
        bool owned = kind == "weapon" ? g.weapons.get(id) != null : g.player.loadout.modules[id] != 0;
        P.label = name;
        P.badge = owned ? "강화" : "새 부품";
        if (big)
        {
            // 뜯어내는 순간: 잠깐 느려지고 금빛 섬광, 노획 알림
            g.slowMo(0.45); g.fx.starPx([x, 1.4, z], 8, [1, 0.85, 0.3], 1.6, 0.3, Math.random()); g.fx.ring(x, 0.15, z, 3.2, [1, 0.85, 0.3], 0.4);
            g.ui.banner($"노획: {name}", false, "i_pick");
        }
        else g.ui.toast(name, "i_pick");
        g.sfx.play("clank", vol: 0.6);
        g.fx.ring(x, 0.15, z, 2, [1, 0.8, 0.3], 0.3);
        return true;
    }
    // 바닥 테두리 하나 찍기 (천천히 돌며 숨쉬듯 커졌다 작아짐)
    public void frame(double x, double z, double t, V3 color, double s = 1)
    {
        if (nf >= frameMesh.capacity) return;
        double k = s * (1 + Math.sin(t * 5) * 0.06);
        frameMesh.setAt(nf++, m4.fromTRS([x, 0.06, z], [0, t * 0.8, 0], [k, 1, k]), color, 1);
    }
    void updateParts(double dt)
    {
        var g = game; var p = g.player; var fx = g.fx;
        nf = 0;
        for (int i = parts.length - 1; i >= 0; i--)
        {
            var q = parts[i];
            q.t += dt;
            // 튕겨 나와 떨어진 뒤 제자리에서 빙글빙글
            if (q.y > 0.45 || q.vy > 0) { q.vy -= 22 * dt; q.y = Math.max(0.45, q.y + q.vy * dt); q.x += q.vx * dt; q.z += q.vz * dt; if (q.y <= 0.45 && q.vy < 0) { q.vy = Math.abs(q.vy) > 4 ? -q.vy * 0.35 : 0; q.vx *= 0.5; q.vz *= 0.5; fx.dust(q.x, q.z, 1); } }
            q.spin *= Math.exp(-2 * dt);
            q.node.position = [q.x, q.y + Math.sin(q.t * 3) * 0.08, q.z];
            q.node.rotation = [0.3, q.t * (1.2 + Math.abs(q.spin)), 0];
            q.node.scale = [1.5, 1.5, 1.5];
            q.beam.position = [q.x, 0, q.z]; q.beam.scale = [1, 4 + Math.sin(q.t * 6) * 0.3, 1];
            q.beam.material.opacity = 0.35 + 0.2 * Math.sin(q.t * 8);
            q.beam.material.color = PART_COLORS[q.kind];
            frame(q.x, q.z, q.t, PART_COLORS[q.kind], 1.25);
            if (Math.random() < 0.03) fx.sparks.emit(new() { position = [q.x, q.y + 0.3, q.z], velocity = [0, 2, 0], life = 0.4, size = 2, sizeEnd = 1, color = [1, 0.9, 0.5], colorEnd = [1, 0.5, 0.1], emissive = 1, gravity = -0.2 });
            double dx = p.x - q.x, dz = p.z - q.z, d = Math.hypot(dx, dz);
            if (q.t > 0.6 && d < p.r + 0.9 && g.state == "play")
            {
                parts.RemoveAt(i);
                g.scene.remove(q.node); g.scene.remove(q.beam);
                g.salvageInstall(q.kind, q.id, [q.x, q.y + 0.3, q.z]);
                return; // 장착 연출이 시작되므로 이번 프레임은 여기까지
            }
        }
    }

    public void update(double dt)
    {
        updateParts(dt);
        var g = game; var p = g.player; var fx = g.fx;
        double mr = p.stats.magnet;
        int n = 0;
        for (int i = gems.length - 1; i >= 0; i--)
        {
            var q = gems[i];
            q.t += dt;
            double dx = p.x - q.x, dz = p.z - q.z, d = Math.hypot(dx, dz);
            if (d < mr || q.pull) q.pull = true;
            if (q.pull)
            {
                // 자석: 가까울수록 빨라짐
                double sp = 9 + q.t * 4, D = d != 0 ? d : 1;
                q.vx += ((dx / D) * sp - q.vx) * Math.min(1, dt * 8);
                q.vz += ((dz / D) * sp - q.vz) * Math.min(1, dt * 8);
            }
            else { q.vx *= Math.exp(-5 * dt); q.vz *= Math.exp(-5 * dt); }
            q.x += q.vx * dt; q.z += q.vz * dt;
            q.vy -= 20 * dt; q.y = Math.max(0.35, q.y + q.vy * dt); if (q.y <= 0.35) q.vy = 0;
            if (d < p.r + 0.35)
            {
                g.addXp(q.value); g.sfx.play("gem", pitch: 1 + Math.min(0.6, q.value * 0.05));
                fx.sparks.emit(new() { position = [q.x, 1, q.z], velocity = [0, 3, 0], life = 0.2, size = 2, sizeEnd = 1, color = [0.8, 1, 0.8], colorEnd = [0.3, 1, 0.5], emissive = 1, gravity = 0 });
                gems.splice(i, 1);
                continue;
            }
            var T = GEM_TIERS.find((t) => q.value >= t.min);
            double s = T.s;
            gemMesh.setAt(n++, m4.fromTRS([q.x, q.y + Math.sin(q.t * 4) * 0.08, q.z], [0, q.t * 2, 0], [s, s, s]), T.color, 0.4);
        }
        gemMesh.count = n;
        gemMesh.dirty = true;

        var m = new Obj<int>() { ["kit"] = 0, ["magnet"] = 0, ["core"] = 0, ["crate"] = 0 };
        for (int i = items.length - 1; i >= 0; i--)
        {
            var it = items[i];
            it.t += dt;
            it.vy -= 20 * dt; it.y = Math.max(0.5, it.y + it.vy * dt);
            double dx = p.x - it.x, dz = p.z - it.z, d = Math.hypot(dx, dz);
            if (d < (it.kind == "crate" ? 3.5 : 2.2)) { it.x += (dx / d) * 10 * dt; it.z += (dz / d) * 10 * dt; }
            if (d < p.r + 0.5)
            {
                items.splice(i, 1);
                if (it.kind == "kit") { p.heal(p.stats.maxHp * 0.3); g.ui.toast("+30%", "heart"); }
                else if (it.kind == "magnet") { foreach (var q in gems) q.pull = true; g.ui.toast("결정 회수", "magnet"); }
                else if (it.kind == "crate") { if (g.pendingCrates > 0) g.addChips(2, "부품 상자"); else { g.pendingCrates = 1; g.ui.toast("부품 상자", "supply"); } } // 방마다 하나만 카드로, 나머지는 정비 포인트
                else if (it.kind == "core") { p.heal(p.stats.maxHp); g.addXp(g.xpNeed - g.xp + 1); g.ui.toast("완전 수리 + 레벨 업", "heart"); }
                fx.ring(p.x, 0.15, p.z, 2.5, ITEM_COLORS[it.kind], 0.3);
                fx.light([p.x, 1.5, p.z], ITEM_COLORS[it.kind], 4, 0.8, 0.3);
                continue;
            }
            if (it.t > 30 && it.kind != "core" && it.kind != "crate") { items.splice(i, 1); continue; }
            bool blink = it.t > 25 && Math.sin(it.t * 20) < 0;
            double s = it.kind == "core" ? 1.8 : it.kind == "crate" ? 1.7 + Math.sin(it.t * 6) * 0.1 : 1;
            if (it.kind == "crate" && Math.random() < 0.3) fx.trail.emit(new() { position = [it.x, it.y + 0.3, it.z], velocity = [0, 2, 0], life = 0.4, size = 2, sizeEnd = 1, color = [1, 0.85, 0.4], colorEnd = [1, 0.5, 0.1], emissive = 1, gravity = 0 });
            if (m[it.kind] < 12) itemMesh[it.kind].setAt(m[it.kind]++, m4.fromTRS([it.x, it.y + 0.1 + Math.sin(it.t * 3) * 0.1, it.z], [0, it.t * 1.5, 0], blink ? [0, 0, 0] : [s, s, s]), [1, 1, 1], 0.45);
            if (!blink) frame(it.x, it.z, it.t, ITEM_COLORS[it.kind], it.kind == "crate" || it.kind == "core" ? 1.15 : 0.7);
        }
        foreach (var (k, v) in m) { itemMesh[k].count = v; itemMesh[k].dirty = true; }
        frameMesh.count = nf;
        frameMesh.dirty = true;
    }

    // 오버레이: 떨어진 부품 위에 이름표
    //  project(p) → [디바이스 x, y] | null, px: 도트 1칸 (디바이스 픽셀)
    public void drawLabels(Ctx2D ctx, Func<V3, double[]> project, double px)
    {
        var g = game;
        if (g.state != "play" && g.state != "install") return;
        // 도트 글꼴 (12px 배수로만 또렷하다)
        double fs = 12 * Math.max(1, Math.round(px / 2));
        ctx.font = $"{str(fs)}px Galmuri, sans-serif";
        ctx.imageSmoothingEnabled = false;
        ctx.textBaseline = "middle";
        double t = g.time;
        // 종이 이름표: 잉크 테두리 + 아래로 화살 꼬리. 새 부품이면 빨간 딱지
        void tag(double[] s, string text, string badge, string icon)
        {
            double e = Math.round(px * 1.5), bw = badge != null ? Math.round(ctx.measureText(badge).width + px * 6) : 0, iw = icon != null ? fs * 2 : px * 4;
            double tw = ctx.measureText(text).width, w = Math.round(iw + tw + px * 4 + bw), h = fs * 2;
            double x = Math.round(s[0] - w / 2), y = Math.round(s[1] - fs * 2 - h - (Math.sin(t * 5) > 0 ? px : 0));
            ctx.fillStyle = "#14172b"; ctx.fillRect(x - e, y - e, w + e * 2, h + e * 2);
            for (int k = 0; k < 4; k++) ctx.fillRect(Math.round(s[0] - (4 - k) * px), y + h + e + k * px, (4 - k) * px * 2, px);
            ctx.fillStyle = "#303b5c"; ctx.fillRect(x, y, w, h);
            if (icon != null) ctx.drawImage(pixIcon(icon, Math.max(1, Math.roundi(fs / 6))), x, y, fs * 2, fs * 2);
            ctx.fillStyle = "#fff"; ctx.fillText(text, x + iw + px, y + h / 2 + px * 0.3);
            if (badge != null) { ctx.fillStyle = "#ffc72e"; ctx.fillRect(x + w - bw, y, bw, h); ctx.fillStyle = "#14172b"; ctx.fillText(badge, x + w - bw + px * 3, y + h / 2 + px * 0.3); }
        }
        foreach (var q in parts) { var s = project([q.x, q.y + 0.3, q.z]); if (s != null) tag(s, q.label, q.badge, "part"); }
        // 수리 키트, 자석, 코어, 상자는 모양과 바닥 테두리 색으로 알아본다 (이름표 없음)
    }

    public void clear() { foreach (var q in parts) { game.scene.remove(q.node); game.scene.remove(q.beam); } parts = []; gems = []; items = []; gemMesh.count = 0; foreach (var m in itemMesh.values) m.count = 0; frameMesh.count = 0; }
}
