// 플레이어 기체: 이동/대시/체력/능력치/자세/잔상, 변형 모드(걷기/비행/저격/섬멸), 오버드라이브
//  game/player.js 이식
using static MechaScrap.MathUtil;
using static MechaScrap.Parts;

namespace MechaScrap;

public class StatUpDef { public string name, tag, desc; public int max; public Func<int, List<string[]>> fx; }
public class ModeDef { public string name, tag, desc; }

// 시스템 카드 단계 + 엔진이 붙이는 칸 (_lv 레벨, _od 오버드라이브, _mhp/_mdmg/_mmag/_mxp 연구). 없는 칸은 0
public class Ups : Obj<double>
{
    public string _mode;                                          // walk | fly | snipe | storm (null = walk)
    public Ups() { }
    public Ups(IEnumerable<KeyValuePair<string, double>> src) : base(src) { }
    public new Ups copy() => new(this) { _mode = _mode };
}

// 최종 능력치. 파일럿/계열/위협 배율은 이름으로 곱하고 더한다: st["dmgMul"] *= 1.2
public class Stats
{
    public double maxHp, speed, accel, armor, dashCd, dashSpeed, knockResist, ram, dmgMul, rateMul, rangeMul, pierce, dmgTaken, chain, areaMul, crit, magnet, xpMul, shieldCd, specialCd;
    public int dashCharges;
    public HashSet<string> sets = []; public bool transcend, autoFire, flying;
    public Stats copy() => (Stats)MemberwiseClone();
    public double this[string k]
    {
        get => k switch
        {
            "maxHp" => maxHp, "speed" => speed, "accel" => accel, "armor" => armor, "dashCharges" => dashCharges, "dashCd" => dashCd, "dashSpeed" => dashSpeed, "knockResist" => knockResist,
            "ram" => ram, "dmgMul" => dmgMul, "rateMul" => rateMul, "rangeMul" => rangeMul, "pierce" => pierce, "dmgTaken" => dmgTaken, "chain" => chain, "areaMul" => areaMul, "crit" => crit,
            "magnet" => magnet, "xpMul" => xpMul, "shieldCd" => shieldCd, "specialCd" => specialCd, _ => throw new KeyNotFoundException(k),
        };
        set
        {
            switch (k)
            {
                case "maxHp": maxHp = value; break; case "speed": speed = value; break; case "accel": accel = value; break; case "armor": armor = value; break;
                case "dashCharges": dashCharges = (int)value; break; case "dashCd": dashCd = value; break; case "dashSpeed": dashSpeed = value; break; case "knockResist": knockResist = value; break;
                case "ram": ram = value; break; case "dmgMul": dmgMul = value; break; case "rateMul": rateMul = value; break; case "rangeMul": rangeMul = value; break;
                case "pierce": pierce = value; break; case "dmgTaken": dmgTaken = value; break; case "chain": chain = value; break; case "areaMul": areaMul = value; break; case "crit": crit = value; break;
                case "magnet": magnet = value; break; case "xpMul": xpMul = value; break; case "shieldCd": shieldCd = value; break; case "specialCd": specialCd = value; break;
                default: throw new KeyNotFoundException(k);
            }
        }
    }
}

// 휘두르기 자세 (weapons.js animSwing 이 setSwing 으로 매 프레임 정한다). arms 가 null 이면 평소 팔
public class SwingPose
{
    public double t, rel, spin, k = 1, dir = 1; public bool fin, fist; public string slot = "armR";
    public double body, twist, arm, hand, step, crouch, hop, tilt, dip, reach, pitch, tiltK, lift;
    public Obj<ArmPose> arms;
}
public class Ghost { public List<Mesh> meshes, src; public double t; }        // 대시 잔상 한 장
public class ModeMix { public double fly, snipe, storm; }                      // 변형 자세 섞임 0~1

public delegate bool HurtFn(double dmg, double dx, double dz);

public class Player : Body
{
    // 시스템 카드 (스탯)
    public static readonly Obj<StatUpDef> STAT_UPS = new() {
      ["power"] =   new() { name = "출력 증폭기", tag = "POWER", max = 5, desc = "모든 무기 피해 +12%", fx = (n) => [["i_dmg", $"+{n * 12}%"]] },
      ["cooling"] = new() { name = "냉각 장치", tag = "COOL", max = 5, desc = "발사, 휘두르기 속도 +8%", fx = (n) => [["i_rate", $"+{n * 8}%"]] },
      ["servo"] =   new() { name = "고속 서보", tag = "SERVO", max = 3, desc = "이동 속도 +7%", fx = (n) => [["i_speed", $"+{n * 7}%"]] },
      ["frame"] =   new() { name = "강화 프레임", tag = "FRAME", max = 5, desc = "최대 체력 +20, 즉시 회복 20", fx = (n) => [["i_hp", $"+{n * 20}"]] },
      ["focus"] =   new() { name = "조준 보정기", tag = "CRIT", max = 3, desc = "치명타 확률 +6% (피해 2배)", fx = (n) => [["i_range", $"치명 +{n * 6}%"]] },
      ["field"] =   new() { name = "확산 필드", tag = "AREA", max = 3, desc = "폭발, 빔, 베기 범위 +12%", fx = (n) => [["i_area", $"+{n * 12}%"]] },
      ["chain"] =   new() { name = "연쇄 기폭 장치", tag = "CHAIN", max = 4, desc = "처치한 적이 15% 확률로 폭발해 주변 적까지 날린다", fx = (n) => [["i_bomb", $"+{n * 15}%"]] },
    };
    public static readonly Obj<ModeDef> MODES = new() {
      ["walk"] =  new() { name = "보행 모드", tag = "WALK", desc = "균형 잡힌 기본 형태" },
      ["fly"] =   new() { name = "비행 모드", tag = "FLY", desc = "떠올라 빠르게 이동. 지상 적과 부딪혀도 다치지 않음. 피해 -15%" },
      ["snipe"] = new() { name = "저격 모드", tag = "SNIPE", desc = "자세를 낮추고 정밀 사격. 피해 +60%, 치명 +20%, 사거리 +60%, 관통 +2. 이동 느림" },
      ["storm"] = new() { name = "섬멸 모드", tag = "STORM", desc = "모든 무기 자동 난사. 연사 +50%, 범위 +25%. 받는 피해 +30%" },
    };
    public static readonly string[] MODE_ORDER = ["walk", "fly", "snipe", "storm"];

    public static Stats computeStats(Loadout loadout, Ups ups)
    {
        var L = LEGS[loadout.legs].stats; var M = loadout.modules ?? new(); var U = ups ?? new();
        var F = (FRAMES[loadout.frame] ?? FRAMES["standard"]).mods; var H = (HEADS[loadout.head] ?? HEADS["vfin"]).mods;
        double lv(string k) => M[k]; double u(string k) => U[k];
        double or1(double v) => v != 0 ? v : 1;
        string mode = U._mode ?? "walk"; bool MF = mode == "fly", MS = mode == "snipe", MX = mode == "storm";
        HashSet<string> SETS = [.. loadout.sets ?? []]; double TR = loadout.transcend ? 1.3 : 1;
        return new Stats
        {
            maxHp = Math.round((L.maxHp + F.hp + lv("armor") * 25 + u("frame") * 20 + u("_lv") * 4 + u("_mhp") * 12) * TR),
            speed = L.speed * or1(F.speedMul) * (1 + lv("booster") * 0.1) * (1 + u("servo") * 0.07) * (u("_od") != 0 ? 1.15 : 1) * (MF ? 1.45 : MS ? 0.5 : MX ? 0.85 : 1) * (TR > 1 ? 1.15 : 1),
            accel = L.accel,
            armor = L.armor + F.armor + lv("armor") + lv("spike"),
            dashCharges = L.dashCharges,
            dashCd = L.dashCd * or1(F.dashCdMul) * or1(H.dashCdMul) * (1 - lv("booster") * 0.15) * (MF ? 0.75 : 1),
            dashSpeed = L.dashSpeed != 0 ? L.dashSpeed : 25,
            knockResist = L.knockResist,
            ram = L.ram + lv("spike") * 30,
            dmgMul = (1 + F.dmgMul + H.dmgMul + u("power") * 0.12 + u("_lv") * 0.03 + u("_mdmg") * 0.06) * (u("_od") != 0 ? 1.5 : 1) * (MF ? 0.85 : MS ? 1.6 : 1) * TR,
            rateMul = (1 + lv("reactor") * 0.12) * (1 + u("cooling") * 0.08) * (u("_od") != 0 ? 1.8 : 1) * (MX ? 1.5 : 1) * TR,
            sets = SETS, transcend = TR > 1,
            rangeMul = MS ? 1.6 : 1, pierce = MS ? 2 : 0, dmgTaken = MX ? 1.3 : 1, autoFire = MX, flying = MF,
            chain = u("chain") * 0.15,
            areaMul = (1 + u("field") * 0.12) * (MX ? 1.25 : 1),
            crit = 0.08 + F.crit + H.crit + u("focus") * 0.06 + (MS ? 0.2 : 0) + (SETS.Contains("railgun") ? 0.3 : 0),
            magnet = 2.4 * or1(F.magnetMul) * or1(H.magnetMul) * (1 + lv("antenna") * 0.45) * (1 + u("_mmag") * 0.2),
            xpMul = 1 + lv("antenna") * 0.1 + u("_mxp") * 0.08,
            shieldCd = lv("shield") != 0 ? new double[] { 12, 9, 6 }[(int)lv("shield") - 1] : 0,
            specialCd = 6.5 * (1 - lv("reactor") * 0.12) * (1 - u("cooling") * 0.04),
        };
    }

    public Game game;
    public double r = 0.65, hit;                                  // 몸 반지름, 탄 판정 반지름
    public List<Ghost> ghosts = []; public Mech mech;
    public double mouseYaw; public bool mouseActive;              // ui 가 정한다
    public SwingPose sw;
    public double vx, vz, ex, ez;                                 // 이동 속도, 밀려나는 속도
    public double yaw, aimYaw, aimGoal, aimHold, moveYaw, moveMag, attackSlow;
    public Loadout loadout; public Ups ups; public bool revived;
    public Stats stats;                                           // 첫 reset 전에는 null
    public double hp;
    public int charges, dashId; public double chargeT, dashT, dashGrace, dashLean; public double[] dashDir;
    public double invuln, hitFlash, buildFlash;
    public bool shieldReady; public double shieldT;
    public double size, od, odT, stompT;
    public MechAnim anim; public double ghostT, upperY; public List<Mesh> hidden;
    public double modeCd, transformT; public ModeMix mk; public Mesh sight; public List<Mesh> guide;
    public double slowK = 1;                                      // 흡착 드론이 거는 감속. 매 프레임 1 로 되돌린다 (원본의 `|| 1` 은 이 초깃값)
    public double waist, recoil; public double? face; public bool backing;
    public int _refund;                                           // 이 대시에서 이미 재충전했는가 (dashId)
    public double stillT; public bool siege;                      // 포격 계열 (archetypes)

    // 갈아끼우는 메서드
    public Action refreshStats;                                   // runhooks, archetypes
    public HurtFn hurt;                                           // archetypes, mobile, prologue, telemetry. true = 맞았다
    public Action<double> heal;                                   // runhooks, archetypes
    public Action<double> addOd;                                  // tutorial
    public Func<bool> overdrive;                                  // mobile

    public Player(Game game) { this.game = game; refreshStats = _refreshStats; hurt = _hurt; heal = _heal; addOd = _addOd; overdrive = _overdrive; }

    public void reset(Loadout loadout)
    {
        sw = new SwingPose(); // 베기 자세 (swingPose)
        x = 0; z = 0; vx = 0; vz = 0; ex = 0; ez = 0; yaw = Math.PI * 0.25; aimYaw = Math.PI * 0.25; aimGoal = Math.PI * 0.25; aimHold = 0; moveYaw = Math.PI * 0.25; moveMag = 0; attackSlow = 0;
        this.loadout = loadout;
        ups = game.meta != null ? game.meta.ups() : new();
        revived = false;
        stats = computeStats(loadout, ups);
        hp = stats.maxHp;
        charges = stats.dashCharges; chargeT = 0;
        dashT = 0; dashId = 0; invuln = 0; hitFlash = 0; buildFlash = 0;
        shieldReady = stats.shieldCd != 0; shieldT = 0;
        size = 1; od = 0; odT = 0; stompT = 0;
        anim = new MechAnim();
        ghostT = 0;
        rebuild();
    }

    // 로드아웃이 바뀌면 다시 조립. hideKey: 장착 연출 동안 숨겨 둘 부품 (partKey)
    public void rebuild(bool flash = false, string hideKey = null)
    {
        var sc = game.scene;
        bool visible = mech != null ? mech.root.visible : true;
        if (mech != null) sc.remove(mech.root);
        mech = buildMech(loadout);
        upperY = mech.upper.position[1]; // 변형 움찔이 누적되지 않게 기준 높이 기억
        mech.root.visible = visible;
        sc.add(mech.root);
        hidden = [];
        if (!string.IsNullOrEmpty(hideKey)) foreach (var m in mech.meshes.concat(mech.glows)) if (m.partKey == hideKey) { m.visible = false; hidden.push(m); }
        place();
        foreach (var gh in ghosts) foreach (var m in gh.meshes) sc.remove(m);
        ghosts = [];
        var src = mech.meshes.concat(mech.glows).filter((m) => m.material.rim == 0);
        for (int i = 0; i < 4; i++)
        {
            var meshes = src.map((s) => { var m = sc.add(new Mesh(s.geometry, new Material { color = [0.35, 0.85, 1], emissive = 0.85, outline = false, castShadow = false, opacity = 0.5 })); m.visible = false; m.matrix = new M4(); return m; });
            ghosts.push(new Ghost { meshes = meshes, src = src, t = 1 });
        }
        if (flash) buildFlash = 0.45;
        refreshStats();
        game.weapons.syncBits();
        mech.root.updateWorld();
    }
    public void revealHidden() { if (hidden != null) foreach (var m in hidden) m.visible = true; hidden = []; }

    void _refreshStats() // 주의: 원본은 stats 가 이미 있다고 본다
    {
        double prevMax = stats.maxHp;
        stats = computeStats(loadout, ups);
        if (stats.maxHp > prevMax) hp += stats.maxHp - prevMax;
        hp = Math.min(hp, stats.maxHp);
        if (charges > stats.dashCharges) charges = stats.dashCharges;
        if (stats.shieldCd != 0 && !shieldReady && shieldT == 0) shieldReady = true;
    }

    public void place()
    {
        double k = size != 0 ? size : 1;
        mech.root.position = [x, game.state == "hangar" ? 0.225 : 0, z]; // 격납고에서는 승강대 위에 선다
        mech.root.rotation = [0, yaw, 0];
        mech.root.scale = [k, k, k];
        r = 0.65 * Math.pow(k, 0.6);
        // 탄 판정은 몸집과 따로: 가운데 작은 코어만 (탄막 사이로 빠져나갈 수 있게)
        hit = 0.3 * Math.pow(k, 0.25);
    }

    // ---- 성장: 레벨이 오를수록 기체가 커진다 ----
    public double baseSize => 1 + Math.min(0.85, (game.power - 1) * 0.04) + (loadout?.transcend == true ? 0.3 : 0);
    public double sizeGoal => baseSize + (odT > 0 ? 0.55 : 0);

    // ---- 변형 모드 ----
    public string mode => string.IsNullOrEmpty(ups._mode) ? "walk" : ups._mode;
    public void switchMode(string next = null)
    {
        var g = game; var fx = g.fx;
        if (modeCd > 0 || g.state != "play" || !g.featOn("mode")) return; // 첫 판: 깊이 3 에서 열림 (tutorial.js)
        if (string.IsNullOrEmpty(next)) next = MODE_ORDER[(MODE_ORDER.indexOf(mode) + 1) % MODE_ORDER.Length];
        ups._mode = next; refreshStats();
        modeCd = 0.6; buildFlash = 0.3; transformT = 0.35;
        V3 col = next switch { "walk" => [0.6, 0.9, 1], "fly" => [0.5, 0.8, 1], "snipe" => [1, 0.35, 0.35], _ => [1, 0.55, 0.15] };
        fx.ring(x, 0.15, z, 2.8, col, 0.3);
        fx.light([x, 1.5, z], col, 5, 1, 0.25);
        for (int i = 0; i < 12; i++) { double a = Math.random() * 6.28; fx.sparks.emit(new() { position = [x, 1.2 * size, z], velocity = [Math.cos(a) * 4, Math.random() * 4, Math.sin(a) * 4], life = 0.3, size = 2, sizeEnd = 1, color = [1, 1, 1], colorEnd = col, emissive = 1, gravity = 1 }); }
        g.sfx.play("clank"); g.sfx.play("tune", vol: 0.6);
        g.ui.toast(MODES[next].name, "i_" + next);
    }
    // 모드별 자세 (애니메이션 뒤에 덧씌움)
    void applyModePose(double dt)
    {
        var m = mech; var g = game; var fx = g.fx; string mode = this.mode; double k = 1 - Math.exp(-10 * dt);
        mk ??= new ModeMix();
        mk.fly += ((mode == "fly" ? 1 : 0) - mk.fly) * k;
        mk.snipe += ((mode == "snipe" ? 1 : 0) - mk.snipe) * k;
        mk.storm += ((mode == "storm" ? 1 : 0) - mk.storm) * k;
        modeCd = Math.max(0, modeCd - dt);
        double F = mk.fly, S = mk.snipe, X = mk.storm;
        if (transformT > 0) transformT -= dt;
        // 비행: 떠오르고 다리를 접는다, 아래로 추진 화염
        if (F > 0.01)
        {
            m.body.position.y += F * (1.1 + Math.sin(g.time * 3) * 0.08);
            if (F > 0.5 && Math.random() < 0.8) fx.trail.emit(new() { position = [x + (Math.random() - 0.5) * 0.4, (0.9 + F * 0.3) * size, z + (Math.random() - 0.5) * 0.4], velocity = [0, -5, 0], life = 0.15, size = 3, sizeEnd = 1, color = [0.8, 1, 1], colorEnd = [0.2, 0.5, 1], emissive = 1, gravity = 0 });
        }
        // 저격: 자세를 낮추고 다리를 벌림 + 조준선
        if (sight == null)
        {
            sight = g.scene.add(new Mesh(Geometry.box(1, 1, 1, [1, 0.25, 0.25]), new Material { emissive = 1, outline = false, castShadow = false, opacity = 0.6 }));
            sight.visible = false;
        }
        sight.visible = S > 0.6 && g.state == "play";
        if (sight.visible)
        {
            V3 mz = m.muzzle("armR"); double len = 18 * stats.rangeMul, yaw = muzzleYaw(mz, attackYaw(len), len);
            sight.position = [mz[0] + Math.sin(yaw) * len / 2, mz[1] - 0.02, mz[2] + Math.cos(yaw) * len / 2];
            sight.rotation = [0, yaw, 0]; sight.scale = [0.04, 0.04, len];
            sight.material.opacity = 0.35 + 0.2 * Math.sin(g.time * 10);
        }
        // 섬멸: 등에서 붉은 열기
        if (X > 0.5 && Math.random() < 0.5) fx.sparks.emit(new() { position = [x - Math.sin(yaw) * 0.4 * size, 1.5 * size, z - Math.cos(yaw) * 0.4 * size], velocity = [(Math.random() - 0.5) * 2, 3, (Math.random() - 0.5) * 2], life = 0.35, size = 2, sizeEnd = 1, color = [1, 0.8, 0.3], colorEnd = [1, 0.2, 0.1], emissive = 1, gravity = -0.3 });
        // 변형 순간: 몸이 살짝 움찔
        if (transformT > 0) { double t = transformT / 0.35; m.upper.position.y += Math.sin(t * Math.PI) * 0.12; }
    }

    // ---- 조준 가이드: 주무장이 실제로 닿는 범위를 바닥에 그린다 ----
    //  부채꼴 무기(화염, 베기, 채찍) = 양쪽 테두리 + 끝 호, 총/빔 = 화살표 한 줄. 쏘는 중엔 더 밝게
    void updateAimGuide()
    {
        var g = game; var st = stats;
        if (guide == null)
        {
            guide = [];
            for (int i = 0; i < 14; i++) { var m = g.scene.add(new Mesh(Geometry.box(1, 1, 1, [1, 1, 1]), new Material { emissive = 1, outline = false, castShadow = false })); m.visible = false; guide.push(m); }
        }
        int n = 0;
        void bar(double x0, double z0, double x1, double z1, double w, V3 col, double op)
        {
            int at = n++; if (at >= guide.Count) return;
            var m = guide[at];
            double dx = x1 - x0, dz = z1 - z0, len = Math.hypot(dx, dz);
            m.position = [(x0 + x1) / 2, 0.08, (z0 + z1) / 2]; m.rotation = [0, Math.atan2(dx, dz), 0]; m.scale = [w, 0.03, len];
            m.material.color = col.map((c) => c * op); m.visible = true; // 반투명은 디더링으로 점선이 돼서 밝기로 조절
        }
        bool show = g.state == "play" && !g.attract && mode != "snipe"; // 저격 모드는 자체 조준선
        var w = g.weapons.primary;
        if (show)
        {
            var L = w != null ? Weapons.lvOf(w) : null; var W = w != null ? Weapons.WEAPONS[w.id] : null;
            double yaw = attackYaw(W != null ? W.range * st.rangeMul : 4);
            bool firing = g.ctl?.attack == true || g.weapons.swingLock > 0;
            V3 col = mouseActive ? [1, 0.6, 0.15] : [0.5, 0.9, 1]; double op = firing ? 0.7 : 0.45;
            double x = this.x, z = this.z, r0 = r + 0.3;
            double reach = 0, half = 0;
            if (w == null) { reach = 1.9 * st.areaMul; half = 0.95; }                                       // 주먹
            else if (L.cone != 0) { reach = W.range * st.rangeMul * (L.far != 0 ? L.far : 1); half = (L.cone * st.areaMul) / 2; } // 화염
            else if (L.arc != 0 && L.reach != 0) { reach = L.reach * st.rangeMul; half = L.arc / 2; }          // 채찍
            else if (L.arc != 0) { reach = L.radius * st.areaMul; half = Math.min(3.1, L.arc / 2); }      // 사벨
            if (reach != 0)
            {
                (double x, double z) pt(double a, double r) => (x + Math.sin(a) * r, z + Math.cos(a) * r);
                for (int s = -1; s <= 1; s += 2) { var a = pt(yaw + s * half, Math.max(r0, reach * 0.78)); var b = pt(yaw + s * half, reach); bar(a.x, a.z, b.x, b.z, 0.1, col, op); } // 끝 모서리만
                int seg = Math.max(3, Math.min(10, Math.roundi(half * 4)));
                for (int i = 0; i < seg; i++) { var a = pt(yaw - half + (2 * half * (i + 0.2)) / seg, reach); var b = pt(yaw - half + (2 * half * (i + 0.8)) / seg, reach); bar(a.x, a.z, b.x, b.z, 0.1, col, op); } // 끊어진 호: 닿는 거리만 알려 주고 전투를 가리지 않는다
            }
            else
            {
                // 총/빔: 6칸까지 가는 화살표
                double len = Math.min(6, W.range * st.rangeMul), ex = x + Math.sin(yaw) * len, ez = z + Math.cos(yaw) * len;
                bar(x + Math.sin(yaw) * r0, z + Math.cos(yaw) * r0, ex, ez, 0.12, col, op);
                for (int s = -1; s <= 1; s += 2) bar(ex, ez, ex - Math.sin(yaw + s * 0.5) * 0.7, ez - Math.cos(yaw + s * 0.5) * 0.7, 0.16, col, op);
            }
        }
        for (int i = n; i < guide.Count; i++) guide[i].visible = false;
    }

    // ---- 오버드라이브 ----
    void _addOd(double v) { if (odT > 0 || !game.featOn("od")) return; bool was = od >= 1; od = Math.min(1, od + v * (1 + ups["_mod"] * 0.15)); if (!was && od >= 1) { game.ui.toast("오버드라이브!", "i_od"); game.sfx.play("ready"); } }
    bool _overdrive()
    {
        var g = game; var fx = g.fx;
        if (od < 1 || odT > 0 || !g.featOn("od")) return false; // 첫 판: 깊이 2 에서 열림 (tutorial.js)
        od = 0; odT = 8;
        ups["_od"] = 1; refreshStats();
        invuln = Math.max(invuln, 0.8);
        g.enemies.blast(x, z, 6.5 * stats.areaMul, 60 * stats.dmgMul, false, 0.12);
        fx.light([x, 2, z], [1, 0.6, 0.25], 5, 1, 0.22);
        fx.addTrauma(0.5); g.hitStop(0.12);
        return true;
    }
    void updateOverdrive(double dt)
    {
        var g = game; var fx = g.fx;
        if (odT <= 0) return;
        odT -= dt;
        // 발 구르기: 주변을 주기적으로 날린다
        stompT -= dt;
        if (stompT <= 0)
        {
            stompT = 0.45;
            double R = 3.2 * size * stats.areaMul;
            g.enemies.each(x, z, R, (e) => { double dx = e.x - x, dz = e.z - z, d = Math.hypot(dx, dz); if (d == 0) d = 1; g.enemies.hit(e, 22 * stats.dmgMul, dx / d, dz / d, 10, noNum: true, launch: 4); });
            fx.ring(x, 0.12, z, R, [1, 0.55, 0.2], 0.25);
            fx.dust(x, z, 3);
            fx.addTrauma(0.04);
        }
        if (Math.random() < 0.8) fx.trail.emit(new() { position = [x + (Math.random() - 0.5) * 1.6 * size, Math.random() * 2.5 * size, z + (Math.random() - 0.5) * 1.6 * size], velocity = [0, 3, 0], life = 0.4, size = 3, sizeEnd = 1, color = [1, 0.85, 0.4], colorEnd = [1, 0.3, 0.1], emissive = 1, gravity = 0 });
        if (odT <= 0) { odT = 0; ups["_od"] = 0; refreshStats(); }
    }

    public void lookAt(double yaw, double hold = 0.45) { aimGoal = yaw; aimHold = hold; }
    public void kick(double x, double z) { ex += x; ez += z; }
    // 공격하며 앞으로 내딛기 (하데스식 전진 베기)
    public void lunge(double yaw, double power) { ex += Math.sin(yaw) * power; ez += Math.cos(yaw) * power; this.yaw = yaw; }
    void _heal(double v)
    {
        double before = hp;
        hp = Math.min(stats.maxHp, hp + v);
        if (hp - before >= 1) game.fx.number([x, 2.2, z], hp - before, color: [0.4, 1, 0.5]);
    }

    // 총구는 기체 중심에서 벗어나 있다 (오른팔). 중심 기준 방향 yaw 로 노린 자리에 탄이 모이게 총구 기준 방향으로 바꾼다
    //  거리는 그 방향에 걸리는 가장 가까운 적까지, 없으면 사거리의 60%
    public double muzzleYaw(V3 mz, double yaw, double range = 12)
    {
        double s = Math.sin(yaw), c = Math.cos(yaw);
        double D = range * 0.6, seeT = 0;
        void see(Enemy e)
        {
            double dx = e.x - x, dz = e.z - z, t = dx * s + dz * c;
            if (t > 1 && t < range && Math.abs(dx * c - dz * s) < e.r + 0.5 && (seeT == 0 || t < seeT)) seeT = D = t;
        }
        foreach (var e in game.enemies.list) if (!e.dead && !e.under) see(e);
        var B = game.enemies.boss; if (B != null && B.y < 3) see(B);
        D = Math.max(D, 2.5 * size);
        double to = Math.atan2(x + s * D - mz[0], z + c * D - mz[2]);
        return yaw + Math.max(-0.3, Math.min(0.3, angDiff(to, yaw))); // 코앞의 적이라도 총이 옆으로 꺾이지 않게
    }

    // 공격 방향: 마우스 > 조준 보조(앞쪽 부채꼴 안의 적) > 바라보는 방향
    public double attackYaw(double range = 12)
    {
        var g = game;
        if (mouseActive) return mouseYaw;
        double @base = moveMag > 0.2 ? moveYaw : yaw;
        const double cone = 1.25;
        double? best = null; double bs = 1e9;
        void consider(Enemy e, double r)
        {
            double dx = e.x - x, dz = e.z - z, d = Math.hypot(dx, dz) - r;
            if (d > range) return;
            double a = Math.atan2(dx, dz), da = Math.abs(angDiff(a, @base));
            if (da > cone && d > 4.5) return;
            double s = d * (1 + da * 1.5);
            if (s < bs) { bs = s; best = a; }
        }
        foreach (var e in g.enemies.list) if (e.spawnT > 0.2 && !e.dead) consider(e, e.r);
        var B = g.enemies.boss;
        if (B != null && B.y < 3) consider(B, B.r);
        return best ?? @base;
    }

    bool _hurt(double dmg, double dx, double dz)
    {
        var g = game;
        if (invuln > 0 || dashT > 0 || g.state != "play") return false;
        var fx = g.fx;
        if (shieldReady)
        {
            shieldReady = false; shieldT = stats.shieldCd;
            invuln = 0.6;
            fx.ring(x, 1.2, z, 2.6, [0.5, 0.9, 1], 0.3);
            fx.light([x, 1.5, z], [0.5, 0.9, 1], 5, 1, 0.3);
            fx.hitSpark([x, 1.4, z], [0.5, 0.9, 1], 10);
            g.ui.toast("막음", "i_shield"); g.sfx.play("shield");
            return true;
        }
        double d = Math.max(1, Math.round((dmg - stats.armor) * (odT > 0 ? 0.35 : 1) * (stats.dmgTaken != 0 ? stats.dmgTaken : 1)));
        g.stats.taken += Math.min(d, hp);
        hp -= d;
        invuln = 1.0; hitFlash = 0.18;
        double l = Math.hypot(dx, dz), kr = 1 - stats.knockResist; if (l == 0) l = 1;
        kick((dx / l) * 9 * kr, (dz / l) * 9 * kr);
        fx.number([x, 2.4, z], d, color: [1, 0.3, 0.3], big: true, pin: true);
        g.sfx.play("hurt");
        fx.hitSpark([x, 1.3, z], [1, 0.4, 0.3], 8);
        // 내가 맞은 건 확실하게: 붉은 8갈래 섬광 + 충격 고리
        fx.flare([x, 1.3 * (size != 0 ? size : 1), z], "star8", [1, 0.25, 0.2], 3.2, 0.25);
        fx.ring(x, 0.15, z, 2.2, [1, 0.3, 0.25], 0.25);
        fx.addTrauma(0.45);
        g.hitStop(0.07);
        g.ui.hurtFlash();
        if (hp <= 0 && !revived && g.meta.level("revive") != 0)
        {
            // 비상 재기동: 런마다 한 번
            revived = true; hp = Math.round(stats.maxHp * 0.4); invuln = 2.5;
            g.enemies.blast(x, z, 6, 80 * stats.dmgMul, false, 0.05);
            g.ui.banner("비상 재기동!", false, "power"); g.sfx.play("overdrive"); g.slowMo(0.8);
        }
        if (hp <= 0) { hp = 0; g.gameOver(); }
        return true;
    }

    public void update(double dt, Input input, Ctl ctl)
    {
        var g = game; var st = stats; var fx = g.fx; var cam = g.engine.camera;
        var ax = input.axis();
        V3 dir = g.botAxis != null ? [g.botAxis.x, 0, g.botAxis.z] : cam.groundDirection(ax.x, ax.y); // botAxis: 밸런스 시뮬용
        double mag = Math.hypot(dir[0], dir[2]);
        moveMag = mag;
        if (mag > 0.2) moveYaw = Math.atan2(dir[0], dir[2]);
        var legs = loadout.legs; string anim = LEGS[legs]?.anim ?? "walk"; // walk/roll/hover/wheel/jet/rotor

        // ---- 대시 ----
        if (ctl.dash && charges > 0 && dashT <= 0)
        {
            double dx = dir[0], dz = dir[2];
            if (mag < 0.2) { dx = Math.sin(yaw); dz = Math.cos(yaw); }
            double l = Math.hypot(dx, dz); if (l == 0) l = 1;
            dashDir = [dx / l, dz / l];
            dashT = 0.17; dashId++; game.sfx.play("dash");
            invuln = Math.max(invuln, 0.3);
            charges--;
            yaw = Math.atan2(dx, dz);
            fx.ring(x, 0.12, z, 1.6, [0.5, 0.9, 1], 0.22);
            for (int i = 0; i < 5; i++) fx.dust(x, z, 1);
            fx.light([x, 0.8, z], [0.4, 0.8, 1], 3.5, 0.7, 0.15);
            // 출발: 뒤쪽으로 추진 화염이 확 터진다
            double sz0 = size != 0 ? size : 1;
            for (int i = 0; i < 16; i++) { double sp = 6 + Math.random() * 8, sx = (Math.random() - 0.5) * 3; fx.trail.emit(new() { position = [x - dashDir[0] * 0.5 * sz0, 0.9 * sz0, z - dashDir[1] * 0.5 * sz0], velocity = [-dashDir[0] * sp + dashDir[1] * sx, Math.random() * 2, -dashDir[1] * sp - dashDir[0] * sx], life = 0.18 + Math.random() * 0.15, size = 3 + Math.random() * 3, sizeEnd = 1, color = [1, 0.95, 0.7], colorEnd = [1, 0.4, 0.1], emissive = 1, gravity = 0 }); }
            // 속도선: 진행 반대 방향으로 가는 줄기 + 출발점 십자 섬광
            fx.flare([x, 0.9 * sz0, z], "star4", [0.6, 0.95, 1], 1.6 * sz0, 0.14);
            fx.streaks([x, 0.9 * sz0, z], 8, [0.55, 0.9, 1], dir: (-dashDir[0], -dashDir[1]), spread: 0.7, speed: [14, 24], life: 0.2, up: 0.15);
            dashLean = 1;
            ghostT = 0;
            g.weapons.cancelCombo();
        }
        if (charges < st.dashCharges) { chargeT += dt; if (chargeT >= st.dashCd) { charges++; chargeT = 0; } }
        else chargeT = 0;

        attackSlow = Math.max(0, attackSlow - dt);
        double speed = st.speed * (attackSlow > 0 ? 0.45 : 1) * (slowK != 0 ? slowK : 1); // slowK: 흡착 드론 (troops.js leech)
        slowK = 1;
        if (dashT > 0)
        {
            dashT -= dt;
            double sp = st.dashSpeed;
            vx = dashDir[0] * sp; vz = dashDir[1] * sp;
            ghostT -= dt;
            if (ghostT <= 0) { ghostT = 0.035; snapGhost(); }
            double szd = size != 0 ? size : 1;
            for (int i = 0; i < 3; i++) fx.trail.emit(new() { position = [x - dashDir[0] * 0.45 * szd + (Math.random() - 0.5) * 0.3, (1.1 + Math.random() * 0.3) * szd, z - dashDir[1] * 0.45 * szd + (Math.random() - 0.5) * 0.3], velocity = [-dashDir[0] * 7, 0.3, -dashDir[1] * 7], life = 0.16, size = 4, sizeEnd = 1, color = [0.8, 1, 1], colorEnd = [0.2, 0.5, 1], emissive = 1, gravity = 0 });
            if (dashT <= 0)
            {
                vx = dashDir[0] * st.speed * 0.6; vz = dashDir[1] * st.speed * 0.6;
                for (int i = 0; i < 6; i++) fx.dust(x + dashDir[0] * 0.4, z + dashDir[1] * 0.4, 1); // 브레이크 먼지
            }
        }
        else
        {
            double k = 1 - Math.exp(-st.accel * dt);
            vx += (dir[0] * speed - vx) * k;
            vz += (dir[2] * speed - vz) * k;
        }
        x += (vx + ex) * dt; z += (vz + ez) * dt;
        double ek = Math.exp(-9 * dt);
        ex *= ek; ez *= ek;
        g.rooms.clamp(this, r, true);

        // ---- 방향: 하체는 이동 방향, 상체는 조준 방향 ----
        double spd = Math.hypot(vx, vz);
        if (mag > 0.2 && dashT <= 0 && attackSlow <= 0) yaw = dampAngle(yaw, moveYaw, anim == "roll" ? 7 : anim == "wheel" ? 10 : 16, dt);
        aimHold -= dt;
        if (aimHold <= 0)
        {
            if (mouseActive) aimGoal = mouseYaw;
            else if (mag > 0.2) aimGoal = moveYaw;
            else aimGoal = yaw;
        }
        aimYaw = dampAngle(aimYaw, aimGoal, 24, dt);

        // ---- 타이머 ----
        invuln = Math.max(0, invuln - dt);
        hitFlash = Math.max(0, hitFlash - dt);
        buildFlash = Math.max(0, buildFlash - dt);
        if (st.shieldCd != 0 && !shieldReady) { shieldT -= dt; if (shieldT <= 0) { shieldReady = true; shieldT = 0; fx.ring(x, 1.2, z, 1.8, [0.5, 0.9, 1], 0.25); } }

        // ---- 이동 이펙트 ----
        double moveK = Math.min(1, spd / st.speed);
        // 제트: 등 아래로 추진 화염
        if (anim == "jet" && Math.random() < 0.7) fx.trail.emit(new() { position = [x - Math.sin(yaw) * 0.5 * size + (Math.random() - 0.5) * 0.3, 0.5 * size, z - Math.cos(yaw) * 0.5 * size + (Math.random() - 0.5) * 0.3], velocity = [-Math.sin(yaw) * 4, -1.5, -Math.cos(yaw) * 4], life = 0.18, size = 3, sizeEnd = 1, color = [1, 0.9, 0.6], colorEnd = [1, 0.4, 0.15], emissive = 1, gravity = 0 });
        if (anim == "rotor" && Math.random() < 0.12) fx.dust(x + (Math.random() - 0.5) * 1.6, z + (Math.random() - 0.5) * 1.6, 1);
        if (anim == "hover" && Math.random() < 0.6) fx.trail.emit(new() { position = [x + (Math.random() - 0.5) * 0.8, 0.15, z + (Math.random() - 0.5) * 0.8], velocity = [-vx * 0.2, 0.2, -vz * 0.2], life = 0.25, size = 2, sizeEnd = 1, color = [0.6, 0.95, 1], colorEnd = [0.2, 0.5, 1], emissive = 1, gravity = 0 });
        if ((anim == "roll" || anim == "wheel") && moveK > 0.3 && Math.random() < 0.35) fx.dust(x - Math.sin(yaw) * 0.7, z - Math.cos(yaw) * 0.7, 1);
        double prevPhase = this.anim.phase;
        animate(dt, moveK);
        if (anim == "walk" && Math.floor(prevPhase / Math.PI) != Math.floor(this.anim.phase / Math.PI) && moveK > 0.3) fx.dust(x, z, 2);
        updateOverdrive(dt);
        updateGhosts(dt);
    }

    // 하체 방향: 허리는 정해진 각도까지만 돌고, 그보다 옆이나 뒤를 보면 다리까지 따라 돈다 (포탑은 끝까지 돈다)
    //  움직임과 사격 방향(yaw, aimYaw)은 그대로 두고 보이는 몸만 정한다. waist = 하체 기준 상체 각도
    double bodyYaw(double dt, double moveK)
    {
        string anim = LEGS[loadout.legs]?.anim ?? "walk";
        if (game.state == "hangar") { waist = 0; face = yaw; return yaw; }
        double lim = FRAMES[loadout.frame]?.hatch != null ? 9 : anim == "walk" ? 0.8 : anim == "roll" || anim == "wheel" ? 1.1 : 0.3;
        double goal = yaw;
        if (dashT <= 0)
        {
            double d = Math.abs(angDiff(aimYaw, yaw));
            backing = lim < 9 && moveK > 0.15 && d > (backing ? 1.5 : 1.9);   // 뒤를 보며 물러날 때는 뒷걸음
            if (backing) goal += Math.PI;
            double rr = angDiff(aimYaw, goal);
            if (Math.abs(rr) > lim) goal = aimYaw - Math.sign(rr) * lim;
        }
        double f = dampAngle(face ?? yaw, goal, sw?.t > 0 ? 26 : 15, dt);
        face = f;
        double r = angDiff(aimYaw, f), m = lim + 0.3;
        waist = Math.max(-m, Math.min(m, r));
        return f;
    }

    // 베기 자세. weapons.js animSwing 이 매 프레임 칼 각도(rel: 몸 정면 기준)와 회전량(spin)을 넣어 주면
    //  골반 → 허리 → 어깨 → 손목으로 나눠 싣는다. 끝나면 잠깐 멈췄다(잔심) 부드럽게 돌아온다
    public void setSwing(double tiltK, double rel, double spin, double k, double dir, bool fin, bool fist, string slot)
    {
        sw.tiltK = tiltK; sw.rel = rel; sw.spin = spin; sw.k = k; sw.dir = dir; sw.fin = fin; sw.fist = fist; sw.slot = slot; sw.t = 0.13;
    }
    SwingPose swingPose(double dt)
    {
        var S = sw;
        S.t -= dt;
        bool on = S.t > 0;
        void to(ref double q, double v, double r) => q += (v - q) * (1 - Math.exp(-r * dt));
        double lim(double v, double a) => Math.max(-a, Math.min(a, v)); double bell = on ? Math.sin(Math.PI * Math.min(1, S.k)) : 0;
        bool walk = (LEGS[loadout.legs]?.anim ?? "walk") == "walk"; double rel = on ? S.rel : 0, r = on ? 60 : 9;
        if (!on || !S.fin) S.spin = angDiff(S.spin, 0) * Math.exp(-14 * dt);
        to(ref S.body, lim(rel * 0.18, 0.35), r); to(ref S.twist, lim(rel * 0.3, 0.6), r); to(ref S.arm, lim(rel * 0.34, 0.75), r);
        // 손목은 나머지 각도를 채운다 (칼끝이 궤적과 맞게)
        if (on && !S.fist) S.hand = lim(rel - S.body - S.twist - S.arm, 1.3); else to(ref S.hand, 0, 9);
        to(ref S.step, on && walk ? (S.fin ? 0 : -S.dir * 0.9) : 0, on ? 22 : 7);
        to(ref S.crouch, on && walk ? (S.fin ? 0.15 : 0.4) : 0, on ? 22 : 7);
        S.hop = S.fin && walk ? bell : 0;
        to(ref S.tilt, on ? S.dir * (S.fin ? 0.2 * bell : -0.1) : 0, on ? 24 : 9);
        to(ref S.dip, on ? 0.16 : 0, on ? 24 : 9);
        to(ref S.reach, on ? (S.fist ? 0.55 : 0.34) : 0, on ? 34 : 9);
        // 1타는 위에서 아래로, 2타는 아래에서 위로 올려 벤다. 칼날은 비스듬한 면(tiltK, weapons.js animSwing)을 따라간다
        double sn = Math.sin(lim(rel, 1.57));
        to(ref S.lift, on ? S.fin ? 0.3 : 0.24 - sn * 0.28 : 0, on ? 40 : 8);
        to(ref S.pitch, on && !S.fist ? Math.asin(Math.sin(S.tiltK) * 1.4 * sn) : 0, on ? 60 : 9);
        string other = S.slot == "armL" ? "armR" : "armL"; bool free = loadout.modules["shield"] == 0 && mech.slotInfo[other] == null;
        S.arms = Math.abs(S.arm) + S.reach + S.lift < 0.004 ? null : new() { [S.slot] = new ArmPose { yaw = S.arm, reach = S.reach, lift = S.lift, flat = !S.fist }, [other] = free ? new ArmPose { yaw = -S.arm * 0.7, reach = -S.reach * 0.5, lift = S.lift * 0.7 } : null };
        return S;
    }

    public void animate(double dt, double moveK)
    {
        var m = mech; var g = game;
        if (g.state != "hangar") size += (sizeGoal - size) * Math.min(1, dt * 3); else size = 1;
        place();
        var S = swingPose(dt); double body = bodyYaw(dt, moveK) + S.body + S.spin;
        m.root.rotation.y = body;
        double c = Math.cos(body), s = Math.sin(body);
        double fwd = (vx * s + vz * c) / 10, side = (vx * c - vz * s) / 10;
        double since(string slot) { var w = g.weapons.list.find((q) => q.slot == slot); return w?.fireT is double ft ? g.time - ft : 9; }
        animateMech(m, anim, new MechPose { move = moveK, dt = dt, t = g.time, legs = loadout.legs, aimRel = waist + S.twist, dir = angDiff(yaw, body), step = S.step, arms = S.arms, since = since, lean = [fwd * 0.25, side * 0.25], tuck = Math.max(mk?.fly ?? 0, dashT > 0 ? 0.7 : 0, S.hop), crouch = Math.max(mk?.snipe ?? 0, S.crouch) });
        animateWeapons(m, g.time, dt, since);
        // 대시: 앞으로 확 숙였다가 복귀 / 사격 반동: 상체가 뒤로 젖혀짐
        dashLean = Math.max(0, dashLean - dt * 4);
        recoil = Math.max(0, recoil - dt * 5);
        m.body.rotation.x += dashLean * 0.55 + S.hop * 0.25; m.body.rotation.z += S.tilt; m.body.position.y += S.hop * 0.42;
        m.upper.rotation.x = -recoil * 0.5 + S.dip;
        m.upper.position.y = upperY;
        m.upper.position.z = -recoil * 0.12;
        applyModePose(dt);
        updateAimGuide();
        foreach (var w in g.weapons.list)
        {
            var si = m.slotInfo[w.slot];
            if (si == null) continue;
            if (w.id != "saber") si.inner.position.z = -w.kick * 0.5;
            if (w.id == "saber" || w.id == "rod") { si.inner.rotation.y = w.slot == S.slot ? S.hand : 0; si.inner.rotation.x = w.slot == S.slot ? S.pitch : 0; }
            // 어깨/등/허리 포는 목표 쪽으로 돌았다가 쉴 때 천천히 앞으로 돌아온다. 머리 쪽으로 돌 때는 살짝 들어 올려 넘긴다
            if (Weapons.SWIVEL.Contains(w.id) && !w.slot.startsWith("arm"))
            {
                bool busy = g.time - (w.trackT ?? -9) < 0.6; double goal = busy ? angDiff(w.trackYaw, aimYaw) : 0;
                w.sw = dampAngle(w.sw, goal, busy ? 18 : 4, dt);
                double rel = w.sw = angDiff(w.sw, 0), sd = w.slot.endsWith("L") ? -1 : w.slot.endsWith("R") ? 1 : 0;
                double y0 = si.y0 ??= si.inner.position[1];
                si.inner.rotation.y = rel;
                si.inner.position.y = y0 + (sd != 0 ? Math.max(0, -sd * Math.sin(rel)) * 0.24 : 0);
                double k = -w.kick * 0.5; si.inner.position.x = Math.sin(rel) * k; si.inner.position.z = Math.cos(rel) * k; // 반동도 포신 방향으로
            }
            // 쏜 순간: 그 무기의 발광 부분이 번쩍 + 살짝 커졌다 돌아온다 (어느 무기가 쐈는지 기체에서 보이게)
            double ft = g.time - (w.fireT ?? -9); bool fl = ft < 0.1;
            if (si.blade != null && w.id != "saber") si.blade.material.color = fl ? [2.2, 2.2, 2.2] : [1, 1, 1];
            if (w.id != "saber" && w.id != "rod" && w.swing == null && si.@base != 0) { double b = si.@base * (1 + Math.max(0, 0.12 - ft) * 1.6); si.inner.scale = [b, b, b]; }
        }
        // 무적 시간: 몸은 그대로 보이고 하늘색으로 은은하게 반짝인다 (투명하게 깜빡이면 내 기체를 놓친다)
        double inv = invuln > 0 && hitFlash <= 0 ? 0.5 + 0.5 * Math.sin(g.engine.time * 26) : 0;
        bool hf = hitFlash > 0, bf = buildFlash > 0;
        foreach (var mesh in m.meshes)
        {
            double od = odT > 0 ? 0.1 + 0.08 * Math.sin(g.engine.time * 12) : 0;
            bool hw = hitFlash > 0.11;
            mesh.material.color = hw ? [2.4, 2.4, 2.4] : hf ? [2.2, 0.45, 0.4] : bf ? [0.9 + buildFlash * 3, 1.2 + buildFlash * 3, 2 + buildFlash * 2] : od != 0 ? [1 + od * 2, 1 + od, 1 - od] : inv != 0 ? [1 + inv * 0.25, 1 + inv * 0.5, 1 + inv * 0.75] : [1, 1, 1];
            mesh.material.emissive = hf ? 1 : bf ? buildFlash * 1.5 : od != 0 ? od : inv * 0.22;
        }
        foreach (var gl in m.glows) gl.material.color = new V3(1, 1, 1).map((v) => v * (0.85 + Math.random() * 0.3));
        if (m.bubble != null)
        {
            m.bubble.visible = shieldReady;
            m.bubble.material.rim = 0.7 + Math.sin(g.engine.time * 4) * 0.2;
        }
        m.root.updateWorld();
    }

    void snapGhost()
    {
        var gh = ghosts[0]; for (int i = 1; i < ghosts.Count; i++) gh = gh.t > ghosts[i].t ? gh : ghosts[i];
        gh.t = 0;
        gh.meshes.forEach((m, i) => { m.matrix = gh.src[i].world; m.visible = gh.src[i].visible; });
    }
    void updateGhosts(double dt)
    {
        foreach (var gh in ghosts)
        {
            if (gh.t >= 1) continue;
            gh.t += dt / 0.28;
            bool vis = gh.t < 1;
            foreach (var m in gh.meshes) { if (!vis) m.visible = false; m.material.opacity = 0.55 * (1 - gh.t); }
        }
    }
}
