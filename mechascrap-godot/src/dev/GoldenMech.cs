// tools/golden/{mechgeo,vfxgeo,parts}.golden.mjs 의 짝: 메카 부품 표, 모양, 조립, 움직임
using static MechaScrap.Golden;
using static MechaScrap.Parts;
namespace MechaScrap;

public static class GoldenMech
{
    static string b(bool q) => q ? "true" : "false";
    static string vs(params double[] a) => a.map(num).join(" ");
    static string vo(V3? q) => q is V3 p ? v(p) : "null";

    [GoldenDump] static Obj<string> mechgeo()
    {
        var o = new Obj<string>(); string[] PT = ["rx", "crimson", "galaxy", "boss"];
        foreach (var (k, r) in Mechgeo.LEG_RIG) o["rig " + k] = $"{vs(r.L1, r.L2, r.ankleY, r.z, r.stride, r.lift)} {b(r.radial)}";
        foreach (var (k, r) in Mechgeo.ARM_RIG) o["arm " + k] = $"{vs(r.y, r.w)} {b(r.ball)} {b(r.blade)}";
        o["rotors"] = Mechgeo.ROTORS.map((q) => vs(q.x, q.z, q.dir)).join(" | ") + " " + num(Mechgeo.ROTOR_Y);
        o["jetglow"] = geo(Mechgeo.jetGlowGeo()); o["rotorglow"] = geo(Mechgeo.rotorGlowGeo());
        o["cleat s"] = geo(Mechgeo.cleatGeo(0.5, 0.36, 1.1, 0.53, 0.16)); o["cleat b"] = geo(Mechgeo.cleatGeo(0.62, 0.42, 1.5, 0.67, 0.2));
        foreach (var p in PT)
        {
            var P = PAINTS[p];
            foreach (var l in Mechgeo.LEG_RIG.keys) foreach (var s in new[] { "thigh", "shin", "foot" }) o[$"{p} leg {l} {s}"] = geo(Mechgeo.legGeo(l, s, P));
            foreach (var q in new[] { false, true }) o[$"{p} hips {b(q)}"] = geo(Mechgeo.hipsGeo(P, q));
            foreach (var (n, f) in new (string, Func<Paint, Geometry>)[] { ("quadBodyGeo", Mechgeo.quadBodyGeo), ("spiderBodyGeo", Mechgeo.spiderBodyGeo), ("treadGeo", Mechgeo.treadGeo), ("tankBaseGeo", Mechgeo.tankBaseGeo), ("hoverGeo", Mechgeo.hoverGeo), ("bikeGeo", Mechgeo.bikeGeo), ("jetGeo", Mechgeo.jetGeo), ("rotorGeo", Mechgeo.rotorGeo), ("rotorBladeGeo", Mechgeo.rotorBladeGeo) }) o[$"{p} {n}"] = geo(f(P));
            foreach (var q in new[] { false, true }) o[$"{p} wheel {b(q)}"] = geo(Mechgeo.wheelGeo(P, q));
            foreach (var (k, A) in Mechgeo.ARM_RIG) foreach (var s in new[] { "upper", "fore" }) foreach (var L in new[] { 0.31, 0.47 }) o[$"{p} armGeo {k} {s} {num(L)}"] = geo(Mechgeo.armGeo(s, P, A, L));
            foreach (var f in FRAMES.keys.concat(["nope"])) { o[$"{p} frame {f}"] = geo(Mechgeo.frameGeo(f, P)); var x = Mechgeo.frameExtra(f, P); o[$"{p} extra {f}"] = $"{geo(x.glow)} / {geo(x.gun)}"; }
            foreach (var h in HEADS.keys.concat(["nope"])) { var x = Mechgeo.headGeo(h, P); o[$"{p} head {h}"] = $"{geo(x.geo)} / {geo(x.glow)} / {vo(x.glowColor)}"; }
            foreach (var k in new[] { "", "pylon", "pod", "sponson" }) o[$"{p} fist {k}"] = geo(Mechgeo.fistGeo(P, k));
        }
        return o;
    }

    [GoldenDump] static Obj<string> vfxgeo()
    {
        var o = new Obj<string>();
        foreach (var (k, f) in Vfxgeo.SHOT_GEO) o["shot " + k] = geo(f());
        foreach (var (k, f) in Vfxgeo.FLASH_GEO) o["flash " + k] = geo(f());
        o["missileGeo"] = geo(Vfxgeo.missileGeo()); o["harpoonGeo"] = geo(Vfxgeo.harpoonGeo()); o["linkGeo"] = geo(Vfxgeo.linkGeo()); o["drillGeo"] = geo(Vfxgeo.drillGeo()); o["flameTongue"] = geo(Vfxgeo.flameTongue()); o["shockGeo"] = geo(Vfxgeo.shockGeo());
        o["shock9"] = geo(Vfxgeo.shockGeo(9));
        return o;
    }

    // ---- 노드 그래프 덤프 ----
    static string W(Node n) { var a = new double[16]; for (int i = 0; i < 16; i++) a[i] = n.world[i]; return vs(a); }
    static string mat(Material m) => $"{v(m.color)} {num(m.emissive)} {num(m.opacity)} {num(m.rim)} {num(m.gloss)} {b(m.outline)} {b(m.castShadow)} {(m.pattern != null ? $"{m.pattern.id} {v(m.pattern.@base)} {v(m.pattern.a)} {v(m.pattern.b)}" : "null")}";
    static void tree(Obj<string> o, Node root, string key)
    {
        root.updateWorld(); int i = 0;
        root.traverse((Node n) => { o[$"{key} #{i++}"] = $"{(string.IsNullOrEmpty(n.name) ? "-" : n.name)} {b(n.visible)} {W(n)}{(n is Mesh q ? $" [{q.partKey ?? "null"}] {mat(q.material)} {geo(q.geometry)}" : "")}"; });
    }
    static void mech(Obj<string> o, Mech m, string key)
    {
        tree(o, m.root, key);
        o[key + " info"] = new[] { m.legs, num(m.hip), m.paint.name, b(m.hips != null), $"{m.legNodes.length}", m.cleats != null ? num(m.cleats.gap) : "null", m.rotors.map((r) => num(r.dir)).join(), b(m.gun != null), $"{m.meshes.length}", $"{m.glows.length}", b(m.bubble != null), m.shield.map((q) => $"{q.node.partKey} {v(q.p0)}").join(",") }.join(" ; ");
        o[key + " keys"] = m.meshes.map((q) => q.partKey ?? "-").join() + " ; " + m.glows.map((q) => q.partKey ?? "-").join();
        foreach (var l in m.legNodes) if (l.rig != null) { var r = l.rig; o[$"{key} rig {m.legNodes.indexOf(l)}"] = $"{v(r.rest)} {vs(r.side, r.L1, r.L2, r.ankleY, r.z, r.stride, r.lift)} {b(r.radial)} {r.thigh.name} {r.shin.name} {r.foot.name}"; }
        foreach (var a in m.arms) o[$"{key} arm {a.slot}"] = $"{vs(a.side, a.L1, a.L2, a.y)} {v(a.home)}";
        foreach (var s in SLOT_IDS) { var q = m.slotInfo[s]; o[$"{key} slot {s}"] = $"{v(m.slotNodes[s].position)} {v(m.muzzle(s))} " + (q != null ? $"{num(q.@base)} {v(q.muzzle)} {b(q.blade != null)} {q.moving.map((w) => $"{num(w.v)} {num(w.a)} {b(w.gl != null)}").join(",")}" : "null"); }
    }

    [GoldenDump] static Obj<string> parts()
    {
        var o = new Obj<string>();
        // ---- 표 ----
        foreach (var (k, P) in PAINTS) { if (new[] { "skyace", "blade", "veteran", "inferno", "void" }.includes(k)) continue; o["paint " + k] = $"{P.name} {new[] { P.main, P.sub, P.trim, P.acc, P.eye }.map(v).join(" | ")} | {(P.fx != null ? $"{P.fx.id} {v(P.fx.a)} {v(P.fx.b)}" : "null")}"; }
        o["special"] = SPECIAL_PAINTS.join(); o["hangar"] = HANGAR_PAINTS.join(); o["slotIds"] = SLOT_IDS.join(); o["slotKind"] = SLOT_KIND.map((q) => q.Key + ":" + q.Value).join();
        string mods(Mods m) => vs(m.hp, m.armor, m.speedMul, m.dashCdMul, m.dmgMul, m.crit, m.magnetMul);
        foreach (var (k, L) in LEGS) { var S = L.stats; o["legs " + k] = $"{L.name} / {L.tag} / {L.desc} / {L.anim} {vs(L.hip, L.step, L.swing, L.bob)} {(L.upperY is double uy ? num(uy) : "null")} {vs(S.maxHp, S.speed, S.accel, S.dashCharges, S.dashCd, S.armor, S.dashSpeed, S.ram, S.knockResist)}"; }
        string vm(Obj<V3> m) => m != null ? m.map((q) => $"{q.Key} {v(q.Value)}").join(", ") : "null";
        foreach (var (k, F) in FRAMES) o["frames " + k] = $"{F.name} / {F.tag} / {F.desc} / {mods(F.mods)} / {num(F.headY)} {(F.chestZ is double cz ? num(cz) : "null")} {F.fist ?? "null"} {num(F.sink)} {vo(F.hatch)} / {vm(F.off)} / {vm(F.slots)}";
        foreach (var (k, H) in HEADS) o["heads " + k] = $"{H.name} / {H.tag} / {H.desc} / {mods(H.mods)}";
        foreach (var (k, M) in MODULES) { o["modules " + k] = $"{M.name} / {M.tag} {M.max} {b(M.salvage)}"; for (int l = 1; l <= 3; l++) { o[$"modules {k} desc {l}"] = M.desc(l); for (int n = 1; n <= l; n++) o[$"modules {k} fx {n} {l}"] = M.fx(n, l).map((q) => q.join(":")).join(" | "); } }
        o["modules shield desc 4"] = MODULES["shield"].desc(4);
        // ---- 모듈 모양 ----
        foreach (var p in new[] { "rx", "midnight" })
        {
            var P = PAINTS[p]; o["bit " + p] = geo(funnelBitGeo(P));
            foreach (var id in MODULES.keys) for (int l = 1; l <= 3; l++) foreach (var f in new List<string> { null }.concat(FRAMES.keys)) { var m = moduleGeo(id, l, P, FRAMES[f]); o[$"mod {p} {id} {l} {f ?? "undefined"}"] = $"{geo(m.geo)} / {geo(m.glow)} / {vo(m.glowColor)}"; }
        }
        List<string> legs = LEGS.keys, frames = FRAMES.keys, heads = HEADS.keys, weapons = Weaponmodels.WEAPON_MODELS.keys, paints = PAINTS.keys.slice(0, 18), modIds = MODULES.keys, sets = Sets.SETS.keys, evo = Evomodels.EVO_ADD.keys; var slots = SLOT_IDS;
        // 모든 프레임 x 모든 다리. 무기, 모듈, 머리, 도색, 세트는 차례로 돌린다
        int c = 0;
        Loadout loadout(string l, string f, int k)
        {
            var w = new List<WeaponInst>(); for (int i = 0; i < k % 8; i++) { var id = weapons[(k * 3 + i * 5) % weapons.length]; w.push(new WeaponInst { id = id, slot = slots[(i + k) % 7], evo = (k + i) % 3 == 0 && evo.includes(id) }); }
            var m = new Obj<int>(); modIds.forEach((id, i) => { int lv = (k + i * 2) % 4; if ((k + i) % 2 == 0) m[id] = lv; });
            return new() { legs = l, frame = f, head = heads[k % heads.length], paint = paints[k % paints.length], weapons = w, modules = m, sets = k % 5 == 0 ? [sets[k % sets.length], sets[(k + 1) % sets.length]] : [], transcend = k % 11 == 0 };
        }
        foreach (var f in frames) foreach (var l in legs) { mech(o, buildMech(loadout(l, f, c)), $"mech {f} {l}"); c++; }
        // 무기마다 모든 슬롯 (진화 포함)
        foreach (var id in weapons) foreach (var e in new[] { false, true }) { if (e && !evo.includes(id)) continue; mech(o, buildMech(new() { legs = "walker", frame = "heavy", head = "mono", paint = "ace", weapons = slots.map((slot) => new WeaponInst { id = id, slot = slot, evo = e }) }), $"weapon {id} {b(e)}"); }
        // 이상한 값, 겹친 슬롯, 없는 슬롯
        mech(o, buildMech(new() { legs = "nope", frame = "nope", head = "nope", paint = "nope", weapons = [new() { id = "mg", slot = "zz" }, new() { id = "laser", slot = "armR" }, new() { id = "saber", slot = "armR" }], modules = new() { ["shield"] = 2 } }), "odd");
        mech(o, buildMech(new() { legs = "walker", paint = "boss", weapons = [new() { id = "laser", slot = "armR" }, new() { id = "missile", slot = "shL" }], modules = new() { ["armor"] = 3, ["booster"] = 2, ["antenna"] = 1 } }), "boss");
        // ---- 카드 그림 ----
        void prev(string kind, string id, string p) { var r = partPreview(kind, id, p); o[$"prev {kind} {id} {p} yaw"] = r.previewYaw is double y ? num(y) : "null"; tree(o, r, $"prev {kind} {id} {p}"); }
        foreach (var p in new[] { "rx", "tiger" })
        {
            foreach (var id in heads) prev("head", id, p); foreach (var id in frames) prev("frame", id, p); foreach (var id in legs) prev("legs", id, p); foreach (var id in modIds) prev("module", id, p);
            foreach (var id in weapons) prev("weapon", id, p); foreach (var id in evo) prev("evolve", id, p);
        }
        // ---- 움직임 ----
        void snap(Mech m, string key) { m.root.updateWorld(); int i = 0; var acc = new List<string>(); m.root.traverse((Node n) => { acc.push(v(n.position)); acc.push(v(n.rotation)); acc.push(W(n)); if (++i % 6 == 0) { o[$"{key} ~{i / 6}"] = acc.join(" "); acc = []; } }); if (acc.length != 0) o[$"{key} ~end"] = acc.join(" "); }
        c = 0;
        foreach (var l in legs) foreach (var (f, extra) in new[] { ("standard", 0), ("fortress", 1), ("ninja", 2), ("heavy", 3) })
        {
            int N = weapons.length; string w3 = weapons[(c + 11) % N];
            var lo = new Loadout { legs = l, frame = f, head = "vfin", paint = "rx", modules = f == "fortress" ? new() { ["reactor"] = 1 } : new() { ["shield"] = 1 + (c % 3), ["booster"] = 2 }, weapons = [new() { id = weapons[c % N], slot = "armR" }, new() { id = weapons[(c + 7) % N], slot = "shR" }, new() { id = w3, slot = "back", evo = evo.includes(w3) }] };
            if (extra > 1) lo.weapons.push(new WeaponInst { id = weapons[(c + 4) % N], slot = "armL" });
            var m = buildMech(lo); var st = new MechAnim(); double t = 0;
            for (int i = 0; i < 240; i++)
            {
                double dt = i % 50 == 0 ? 0.06 : 1 / 60.0; t += dt; int s = i / 40;
                double move = new[] { 0, 1, 0.6, 1, 0, 0.8 }[s % 6]; double since(string slot) => (t + (slot == "armR" ? 0 : slot == "shR" ? 0.4 : 0.9)) % 1.7;
                var q = new MechPose { move = move, dt = dt, t = t, legs = l, aimRel = Math.sin(t * 1.7) * 0.6, dir = s == 3 ? 2.4 : s == 2 ? -1 : 0 };
                if (s > 0) q.lean = [Math.sin(t) * 0.25, Math.cos(t * 1.3) * 0.25];
                if (extra != 3) q.since = since;
                if (s == 4) { q.crouch = 0.7; q.step = 0.9; } if (s == 5) q.tuck = 0.8;
                if (s == 2 || s == 5) q.arms = new() { ["armR"] = new() { yaw = 0.4, reach = 0.3, lift = 0.24, flat = s == 2 }, ["armL"] = extra % 2 != 0 ? new() { yaw = -0.3, reach = -0.15, lift = 0.17 } : null };
                if (s == 3) foreach (var (k, si) in m.slotInfo) si.inner.position[2] = -0.2 * Math.max(0, 1 - since(k) * 3);
                animateMech(m, st, q); animateWeapons(m, t, dt, since);
                if (i % 24 == 23 || i == 0) snap(m, $"anim {l} {f} {i}");
            }
            o[$"anim {l} {f} st"] = $"{vs(st.phase, st.k ?? 0, st.lx, st.lz, st.pm ?? 0, st.sv, st.sx, st.roll, st.ah ?? 0, st.av)} {(st.r["armR"] is double a ? num(a) : "null")} {(st.r["armL"] is double a2 ? num(a2) : "null")} {num(m.gunK)} {m.slotInfo.map((q) => q.Value.moving.map((w) => $"{num(w.v)} {num(w.a)}").join()).join(" ; ")}";
            c++;
        }
        return o;
    }
}
