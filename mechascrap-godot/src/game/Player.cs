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

    public void reset(Loadout loadout) => throw new NotImplementedException();
    public void rebuild(bool flash = false, string hideKey = null) => throw new NotImplementedException();
    public void revealHidden() => throw new NotImplementedException();
    void _refreshStats() => throw new NotImplementedException();                                   // 주의: 원본은 stats 가 이미 있다고 본다
    public void place() => throw new NotImplementedException();
    public double baseSize => 1 + Math.min(0.85, (game.power - 1) * 0.04) + (loadout?.transcend == true ? 0.3 : 0);
    public double sizeGoal => baseSize + (odT > 0 ? 0.55 : 0);
    public string mode => throw new NotImplementedException();
    public void switchMode(string next = null) => throw new NotImplementedException();
    void applyModePose(double dt) => throw new NotImplementedException();
    void updateAimGuide() => throw new NotImplementedException();
    void _addOd(double v) => throw new NotImplementedException();
    bool _overdrive() => throw new NotImplementedException();
    void updateOverdrive(double dt) => throw new NotImplementedException();
    public void lookAt(double yaw, double hold = 0.45) => throw new NotImplementedException();
    public void kick(double x, double z) => throw new NotImplementedException();
    public void lunge(double yaw, double power) => throw new NotImplementedException();
    void _heal(double v) => throw new NotImplementedException();
    public double muzzleYaw(V3 mz, double yaw, double range = 12) => throw new NotImplementedException();
    public double attackYaw(double range = 12) => throw new NotImplementedException();
    bool _hurt(double dmg, double dx, double dz) => throw new NotImplementedException();
    public void update(double dt, Input input, Ctl ctl) => throw new NotImplementedException();
    double bodyYaw(double dt, double moveK) => throw new NotImplementedException();
    public void setSwing(double tiltK, double rel, double spin, double k, double dir, bool fin, bool fist, string slot)
    {
        sw.tiltK = tiltK; sw.rel = rel; sw.spin = spin; sw.k = k; sw.dir = dir; sw.fin = fin; sw.fist = fist; sw.slot = slot; sw.t = 0.13;
    }
    SwingPose swingPose(double dt) => throw new NotImplementedException();
    public void animate(double dt, double moveK) => throw new NotImplementedException();
    void snapGhost() => throw new NotImplementedException();
    void updateGhosts(double dt) => throw new NotImplementedException();
}
