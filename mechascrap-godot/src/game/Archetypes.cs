// 기체 계열: 격납고에서 고르는 시작 성향. 계열마다 시작 장비 하나와 고유 규칙 하나가 있다.
//  규칙은 다른 모듈을 고치지 않고 감싸서 붙인다 (runhooks.js 와 같은 방식)
//   striker 강습: 대시로 적을 꿰뚫어 베고, 대시 중 처치하면 대시가 바로 찬다
//   siege   포격: 멈춰 서면 거치 모드. 자동 무기 연사와 사거리가 오른다
//   carrier 모함: 처치할수록 호위 드론이 늘고, 드론이 대신 맞아 준다
//   bulwark 중장: 맞을 때마다 반격 충격파, 체력이 낮을수록 화력이 오른다
//  game/archetypes.js 이식
namespace MechaScrap;

public class ArchUnlock { public string text, chip; public Func<Game, bool> test; }
public class ArchDef
{
    public string name, tag, icon, rule, ruleDesc, kitText, flaw; public V3 color;
    public List<string[]> chips; public List<string[]> kit;       // kit: [[종류, id]] (weapon | module)
    public StatMods stats; public ArchUnlock unlock;              // null = 처음부터
}
public class Escort { public double a, cd, x, z, y, t; public double? yaw; }   // 모함의 호위 드론

public static class Archetypes
{
    public static readonly Obj<ArchDef> ARCHETYPES = new()
    {
        ["striker"] = new()
        {
            name = "강습", tag = "STRIKER", icon = "a_striker", color = [0.45, 0.85, 1],
            rule = "돌파 대시", chips = [["i_dash", "베고 지나감"], ["i_skull", "처치하면 재충전"], ["i_dash", "+1"]], ruleDesc = "대시로 적을 꿰뚫고 베어 낸다. 대시 중에 처치하면 대시가 바로 다시 찬다",
            kitText = "대시 +1회", kit = [], stats = new() { mul = new() { ["dashCd"] = 0.85, ["maxHp"] = 0.9 }, add = new() { ["dashCharges"] = 1 } },
            flaw = "최대 체력 -10%",
        },
        ["siege"] = new()
        {
            name = "포격", tag = "SIEGE", icon = "a_siege", color = [1, 0.62, 0.25],
            rule = "거치 포격", chips = [["i_first", "멈추면 포격 자세"], ["i_rate", "+50%"], ["i_bomb", "전차 포신"]], ruleDesc = "멈춰 서면 다리를 박고 거치 모드: 자동 무기 연사 +50%, 사거리 +20%, 방어 +2. 움직이면 풀린다",
            kitText = "전차 포신 장착", kit = [["weapon", "cannon"]], stats = new() { mul = new() { ["speed"] = 0.92 } },
            flaw = "기동 -8%",
        },
        ["carrier"] = new()
        {
            name = "모함", tag = "CARRIER", icon = "a_carrier", color = [0.45, 1, 0.8],
            rule = "호위 편대", chips = [["i_skull", "18기마다 드론"], ["i_shield", "대신 맞아 줌"], ["i_count", "비트"]], ruleDesc = "적 18기를 처치할 때마다 호위 드론 1기 (최대 5). 드론은 알아서 쏘고, 내가 맞으면 하나가 몸으로 막아 피해를 60% 줄인다",
            kitText = "호위 비트 장착, 드론 1기로 시작", kit = [["weapon", "funnel"]], stats = new() { mul = new() { ["maxHp"] = 0.92 } },
            flaw = "최대 체력 -8%", unlock = new() { text = "출격 2회", chip = "출격 2", test = (g) => (g.meta.data.life?.runs ?? 0) >= 2 },
        },
        ["bulwark"] = new()
        {
            name = "중장", tag = "BULWARK", icon = "a_bulwark", color = [1, 0.4, 0.35],
            rule = "반격 장갑", chips = [["i_burst", "맞으면 충격파"], ["i_dmg", "위기에 +50%"], ["i_shield", "장갑판"]], ruleDesc = "맞을 때마다 주변으로 반격 충격파. 체력이 낮을수록 화력이 오른다 (최대 +50%)",
            kitText = "복합 장갑판 Lv1", kit = [["module", "armor"]], stats = new() { mul = new() { ["speed"] = 0.9, ["dmgTaken"] = 0.88 } },
            flaw = "기동 -10%", unlock = new() { text = "방 6개 돌파", chip = "깊이 6", test = (g) => (g.best?.depth ?? 0) >= 6 },
        },
    };
    public static readonly List<string> ARCH_IDS = ARCHETYPES.keys;
    public static bool archUnlocked(Game g, string id) => ARCHETYPES[id]?.unlock == null || ARCHETYPES[id].unlock.test(g);

    // 계열 아이콘을 Icons.PIX 에 보탠다. 아이콘을 쓰기 전에 한 번 (installArchetypes 와 비교 덤프가 부른다)
    static bool added;
    public static void register()
    {
        if (added) return; added = true;
        Icons.PIX["a_striker"] = ["....cc....", "...cccc...", "..c.cc.c..", "....cc....", ".c..cc..c.", "cc..cc..cc", ".c..cc..c.", "....cc....", "...c..c...", "..c....c.."];
        Icons.PIX["a_siege"] = ["......oo..", ".....oo...", "....oo....", "..#oo#....", ".######...", ".#dddd#...", ".######...", "..#..#....", ".##..##...", ".........."];
        Icons.PIX["a_carrier"] = ["g......g..", ".g....g...", "..gggg....", "..g##g....", ".g####g...", "..g##g....", "..gggg....", ".g....g...", "g......g..", ".........."];
        Icons.PIX["a_bulwark"] = [".rrrrrrr..", ".r#####r..", ".r#rrr#r..", ".r#r#r#r..", ".r#rrr#r..", ".r#####r..", "..r###r...", "...r#r....", "....r.....", ".........."];
    }

    // 능력치 덧씌우기 (계열 고정치 + 거치/분노 같은 상태)
    public static StatMods archStatMods(string id, Player p = null)
    {
        var A = ARCHETYPES[id] ?? ARCHETYPES["striker"]; var mul = A.stats.mul.copy(); var add = A.stats.add.copy();
        double or1(string k) => mul[k] != 0 ? mul[k] : 1;
        if (p != null && id == "siege" && p.siege) { mul["rateMul"] = or1("rateMul") * 1.5; mul["rangeMul"] = or1("rangeMul") * 1.2; add["armor"] = add["armor"] + 2; }
        if (p != null && id == "bulwark" && (p.stats?.maxHp ?? 0) != 0) { var k = 1 - Math.max(0, p.hp) / p.stats.maxHp; mul["dmgMul"] = or1("dmgMul") * (1 + 0.5 * Math.max(0, k)); }
        return new StatMods { mul = mul, add = add };
    }

    public static void installArchetypes(Game game)
    {
        register();
        var p = game.player; var en = game.enemies; var fx = game.fx;
        string arch() => game.state == "hangar" ? null : !string.IsNullOrEmpty(game.arch) ? game.arch : "striker";

        // 능력치: 계열 배율
        //  안쪽 계산은 배율을 뺀 최대 체력으로 견줘서, 그대로 두면 배율이 1보다 작은 계열은 부를 때마다 체력이 찬다. 여기서 다시 정한다
        { var orig = p.refreshStats; p.refreshStats = () => {
            double? prevMax = p.stats?.maxHp; double prevHp = p.hp;
            orig();
            var id = !string.IsNullOrEmpty(game.arch) ? game.arch : "striker"; var sm = archStatMods(id, p);
            foreach (var (k, v) in sm.mul) p.stats[k] *= v;
            foreach (var (k, v) in sm.add) p.stats[k] += v;
            p.stats.maxHp = Math.max(1, Math.round(p.stats.maxHp));
            p.hp = Math.min(p.stats.maxHp, prevMax is double pm ? prevHp + Math.max(0, p.stats.maxHp - pm) : p.hp);
        }; }

        // ---- 호위 드론 (모함) ----
        var dg = new Geometry();
        dg.merge(Geometry.box(0.34, 0.16, 0.34, [0.85, 0.9, 0.95]));
        dg.merge(Geometry.box(0.7, 0.06, 0.14, [0.3, 0.32, 0.4]), position: [0, 0.02, 0]);
        dg.merge(Geometry.box(0.16, 0.08, 0.16, [0.45, 1, 0.8]), position: [0, 0.1, 0.06]);
        var droneMesh = game.scene.add(new InstancedMesh(dg, new Material { outline = true, castShadow = true }, 6));
        game.escorts = [];

        void addEscort()
        {
            if (game.escorts.length >= 5) return;
            var d = new Escort { a = Math.random() * 6.28, cd = 0.3, x = p.x, z = p.z, y = 1.6, t = 0 };
            game.escorts.push(d);
            fx.rise(p.x, p.z, 0.8, [0.45, 1, 0.8], 12);
            game.sfx.play("drone", vol: 0.5);
        }
        { var orig = en.kill; en.kill = (e) => {
            bool was = e.dead || e._killed;
            orig(e);
            if (was || game.state != "play") return;
            var a = arch();
            if (a == "striker" && (p.dashT > 0 || p.dashGrace > 0) && p._refund != p.dashId && p.charges < p.stats.dashCharges)
            {
                p._refund = p.dashId; p.charges++;
                fx.ring(p.x, 0.12, p.z, 1.2, [0.45, 0.85, 1], 0.16);
                game.sfx.play("ready", vol: 0.35, pitch: 1.6);
            }
            if (a == "carrier")
            {
                game.escortKills++;
                if (game.escortKills >= 18) { game.escortKills = 0; addEscort(); }
            }
        }; }

        // 피격: 모함은 드론이 막고, 중장은 반격
        { var orig = p.hurt; p.hurt = (dmg, dx, dz) => {
            var a = arch();
            Escort saved = null;
            if (a == "carrier" && game.escorts.length > 0 && p.invuln <= 0 && p.dashT <= 0) { saved = game.escorts.pop(); dmg *= 0.4; }
            bool hit = orig(dmg, dx, dz);
            if (saved != null)
            {
                if (hit) { fx.explosion(saved.x, saved.y, saved.z, 0.6, color: [0.45, 1, 0.8], scorch: false); game.ui.toast("드론이 막음", "i_shield"); }
                else game.escorts.push(saved);
            }
            if (hit && a == "bulwark" && game.state == "play")
            {
                double r = 3.8 * p.stats.areaMul;
                var prev = game.dmgSrc; game.dmgSrc = "counter";
                en.blast(p.x, p.z, r, (30 + game.power * 4) * p.stats.dmgMul * (1 + Math.max(0, game.rooms.depth) * 0.2), false, 0.08);
                game.dmgSrc = prev;
                fx.after(0.08, () => { fx.ring(p.x, 0.12, p.z, r, [1, 0.4, 0.35], 0.22); fx.impact([p.x, 1.2, p.z], [1, 0.45, 0.35], 1.2); });
            }
            if (hit && a == "bulwark") p.refreshStats();
            return hit;
        }; }
        { var orig = p.heal; p.heal = (v) => { orig(v); if (arch() == "bulwark") p.refreshStats(); }; }

        // 매 프레임 규칙
        game.archUpdate = (dt) =>
        {
            var a = arch();
            // 강습: 대시로 꿰뚫기
            p.dashGrace = Math.max(0, p.dashGrace - dt);
            if (a == "striker" && p.dashT > 0)
            {
                p.dashGrace = 0.2;
                en.each(p.x, p.z, 1.3 * (p.size != 0 ? p.size : 1), (e) =>
                {
                    if (e._dashCut == p.dashId || e.dead || e.spawnT < 0.2) return;
                    e._dashCut = p.dashId;
                    var prev = game.dmgSrc; game.dmgSrc = "dash";
                    en.hit(e, (16 + game.power * 2.5) * p.stats.dmgMul * (1 + Math.max(0, game.rooms.depth) * 0.2), p.dashDir[0], p.dashDir[1], 8, stun: 0.35);
                    game.dmgSrc = prev;
                    fx.slashArc(e.x, 1, e.z, 0.7, Math.atan2(p.dashDir[0], p.dashDir[1]) - 2.4, 1.6, [0.45, 0.85, 1], 0.12, 1, 1);
                    game.sfx.play("hit", pitch: 1.3, vol: 0.5);
                });
            }
            // 포격: 멈춰 서면 거치
            if (a == "siege")
            {
                bool still = p.moveMag < 0.2 && p.dashT <= 0;
                p.stillT = still ? p.stillT + dt : 0;
                bool want = p.stillT > 0.35;
                if (want != p.siege)
                {
                    p.siege = want; p.refreshStats();
                    if (want) { game.sfx.play("clank", pitch: 0.7); fx.ring(p.x, 0.12, p.z, 1.6, [1, 0.62, 0.25], 0.18); for (int i = 0; i < 4; i++) fx.dust(p.x, p.z, 2); }
                }
                if (p.siege && (game.frame & 3) == 0) for (int i = 0; i < 4; i++) { double q = (i / 4.0) * 6.28 + 0.78 + p.yaw; fx.pxr.emit(new Emit { position = [p.x + Math.sin(q) * 1.1, 0.08, p.z + Math.cos(q) * 1.1], velocity = [0, 0, 0], life = 0.07, size = 2, sizeEnd = 2, ramp = [[1, 0.62, 0.25]], emissive = 0.6, hard = true }); }
            }
            else if (p.siege) { p.siege = false; p.refreshStats(); }
            // 모함: 드론 비행과 사격
            int n = 0;
            if (a == "carrier" && game.state == "play")
            {
                int N = game.escorts.length;
                for (int i = 0; i < game.escorts.Count; i++)
                {
                    var d = game.escorts[i];
                    d.t += dt; d.a += dt * 1.6;
                    double ang = d.a * 0 + game.time * 1.6 + ((double)i / N) * 6.28, tx = p.x + Math.sin(ang) * 1.9, tz = p.z + Math.cos(ang) * 1.9;
                    d.x += (tx - d.x) * Math.min(1, dt * 8); d.z += (tz - d.z) * Math.min(1, dt * 8); d.y = 1.7 + Math.sin(game.time * 4 + i) * 0.12;
                    d.cd -= dt * p.stats.rateMul;
                    if (d.cd <= 0)
                    {
                        var t = en.nearest(d.x, d.z, 9);
                        if (t != null)
                        {
                            d.cd = 0.55;
                            double yaw = Math.atan2(t.x - d.x, t.z - d.z);
                            game.shots.add(new Shot { x = d.x, y = d.y - 0.3, z = d.z, vx = Math.sin(yaw) * 26, vz = Math.cos(yaw) * 26, dmg = (6 + game.power * 0.8) * p.stats.dmgMul * (1 + Math.max(0, game.rooms.depth) * 0.15), life = 0.45, pierce = 0, color = [0.45, 1, 0.8], scale = [0.1, 0.1, 0.5], knock = 1.5, quiet = true, src = "escort" });
                            fx.muzzle([d.x, d.y - 0.3, d.z], [Math.sin(yaw), 0, Math.cos(yaw)], [0.45, 1, 0.8], 0);
                            d.yaw = yaw;
                        }
                        else d.cd = 0.2;
                    }
                    droneMesh.setAt(n++, m4.fromTRS([d.x, d.y, d.z], [0, d.yaw is double y && y != 0 ? y : ang, 0], [1, 1, 1]), new V3(1, 1, 1), 0.15);
                    if ((game.frame & 1) == 0) fx.pxr.emit(new Emit { position = [d.x, d.y - 0.12, d.z], velocity = [0, -1.5, 0], life = 0.08, size = 1, sizeEnd = 1, ramp = [[0.45, 1, 0.8]], emissive = 0.6, hard = true });
                }
            }
            droneMesh.count = n; droneMesh.dirty = true;
        };

        // 런 시작: 계열 적용
        game.archStart = () =>
        {
            game.arch = !string.IsNullOrEmpty(game.selection.arch) ? game.selection.arch : "striker";
            game.escorts = []; game.escortKills = 0; p.siege = false; p.stillT = 0;
            if (game.arch == "carrier") addEscort();
            p.refreshStats(); p.hp = p.stats.maxHp; p.charges = p.stats.dashCharges;
        };
    }
}
