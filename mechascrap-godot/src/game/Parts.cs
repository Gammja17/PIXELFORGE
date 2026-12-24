// 메카 부품 정의 + 조립 (엔진 기본 도형을 merge 해서 부품 하나 = 메시 하나). game/parts.js 이식
//
//  좌표 규칙: 메카의 앞 = 로컬 +Z, 위 = +Y. 부품 원점은 장착 지점.
//  격납고 부품: HEADS(머리) / FRAMES(상체 프레임) / LEGS(다리) / PAINTS(도색)
//  레벨업 부품: MODULES(몸통 모듈), 무기 외형은 WEAPON_MODELS
//  새 부품은 표에 항목 + build 함수만 추가하면 격납고/썸네일에 자동으로 나온다.
using static MechaScrap.Evomodels;
using static MechaScrap.Mechgeo;
using static MechaScrap.Sets;
using static MechaScrap.Shapes;
using static MechaScrap.Weaponmodels;

namespace MechaScrap;

public static class Parts
{
    static readonly double[] S2 = [-1, 1];

    // ---- 도색 ----
    public static readonly Obj<Paint> PAINTS = new()
    {
        ["rx"] = new() { name = "상아와 주황", main = [0.88, 0.86, 0.8], sub = [0.2, 0.22, 0.29], trim = [0.95, 0.42, 0.12], acc = [0.95, 0.42, 0.12], eye = [1, 0.6, 0.2] },
        ["crimson"] = new() { name = "진홍", main = [0.86, 0.3, 0.32], sub = [0.27, 0.13, 0.19], trim = [0.25, 0.22, 0.26], acc = [1, 0.75, 0.3], eye = [1, 0.35, 0.6] },
        ["olive"] = new() { name = "양산형 그린", main = [0.42, 0.55, 0.36], sub = [0.24, 0.33, 0.24], trim = [0.68, 0.5, 0.3], acc = [0.85, 0.85, 0.75], eye = [1, 0.3, 0.45] },
        ["midnight"] = new() { name = "미드나이트", main = [0.2, 0.2, 0.27], sub = [0.36, 0.33, 0.48], trim = [0.92, 0.7, 0.25], acc = [0.98, 0.82, 0.35], eye = [0.4, 0.9, 1] },
        ["sakura"] = new() { name = "사쿠라", main = [0.96, 0.87, 0.9], sub = [0.9, 0.42, 0.6], trim = [0.36, 0.3, 0.46], acc = [1, 0.95, 0.6], eye = [0.5, 1, 0.8] },
        ["transcend"] = new() { name = "초월", main = [0.95, 0.94, 0.9], sub = [0.85, 0.7, 0.3], trim = [0.3, 0.32, 0.5], acc = [1, 0.9, 0.5], eye = [0.6, 1, 1] },
        ["desert"] = new() { name = "사막 위장", main = [0.8, 0.7, 0.5], sub = [0.56, 0.46, 0.3], trim = [0.34, 0.31, 0.26], acc = [0.92, 0.42, 0.2], eye = [1, 0.6, 0.2] },
        ["ace"] = new() { name = "에이스 블루", main = [0.36, 0.56, 0.86], sub = [0.9, 0.92, 0.95], trim = [0.16, 0.2, 0.34], acc = [1, 0.84, 0.2], eye = [0.5, 1, 1] },
        ["stealth"] = new() { name = "스텔스", main = [0.17, 0.18, 0.21], sub = [0.31, 0.33, 0.37], trim = [0.1, 0.1, 0.12], acc = [0.86, 0.16, 0.2], eye = [1, 0.2, 0.25] },
        ["toxic"] = new() { name = "독성 네온", main = [0.26, 0.28, 0.26], sub = [0.56, 0.95, 0.2], trim = [0.68, 0.22, 0.84], acc = [0.95, 1, 0.3], eye = [0.7, 1, 0.2] },
        ["gold"] = new() { name = "황금", main = [0.96, 0.76, 0.3], sub = [0.38, 0.26, 0.15], trim = [0.26, 0.21, 0.18], acc = [1, 0.95, 0.7], eye = [0.4, 1, 0.9] },
        ["boss"] = new() { name = "타이탄", main = [0.3, 0.27, 0.36], sub = [0.55, 0.12, 0.2], trim = [0.16, 0.15, 0.19], acc = [0.95, 0.6, 0.2], eye = [1, 0.2, 0.3] },
        // 특수 도색: 주색 자리에 무늬, 3번부터는 움직인다 (engine/shaders.js paintPattern). 능력치는 없다
        ["tiger"] = new() { name = "호랑이", main = [0.95, 0.56, 0.16], sub = [0.17, 0.15, 0.18], trim = [0.94, 0.9, 0.82], acc = [0.94, 0.9, 0.82], eye = [0.6, 1, 0.4], fx = new() { id = 1, a = [0.13, 0.11, 0.14], b = [0, 0, 0] } },
        ["camo"] = new() { name = "숲 위장", main = [0.5, 0.56, 0.36], sub = [0.24, 0.27, 0.22], trim = [0.8, 0.72, 0.52], acc = [0.95, 0.5, 0.2], eye = [1, 0.7, 0.25], fx = new() { id = 2, a = [0.22, 0.3, 0.2], b = [0.72, 0.65, 0.46] } },
        ["circuit"] = new() { name = "회로", main = [0.13, 0.17, 0.24], sub = [0.24, 0.29, 0.38], trim = [0.1, 0.12, 0.17], acc = [0.3, 0.95, 0.85], eye = [0.4, 1, 0.9], fx = new() { id = 3, a = [0.2, 0.95, 0.8], b = [0, 0, 0] } },
        ["magma"] = new() { name = "용암", main = [0.2, 0.15, 0.16], sub = [0.32, 0.24, 0.25], trim = [0.13, 0.1, 0.11], acc = [1, 0.6, 0.2], eye = [1, 0.75, 0.3], fx = new() { id = 4, a = [1, 0.32, 0.08], b = [1, 0.82, 0.3] } },
        ["holo"] = new() { name = "홀로그램", main = [0.8, 0.84, 0.95], sub = [0.3, 0.3, 0.44], trim = [0.94, 0.94, 0.98], acc = [1, 0.95, 0.75], eye = [1, 1, 1], fx = new() { id = 5, a = [0, 0, 0], b = [0, 0, 0] } },
        ["galaxy"] = new() { name = "은하", main = [0.15, 0.13, 0.32], sub = [0.3, 0.24, 0.5], trim = [0.1, 0.09, 0.2], acc = [0.95, 0.75, 1], eye = [1, 0.8, 1], fx = new() { id = 6, a = [0.62, 0.26, 0.78], b = [1, 0.97, 0.85] } },
    };
    public static readonly string[] SPECIAL_PAINTS = ["tiger", "camo", "circuit", "magma", "holo", "galaxy"];
    // 도색 P 로 칠한 부품의 무늬 재질 값 (무늬가 없으면 null)
    static Pattern patternOf(Paint P) => P.fx != null ? P.fx.mat ??= new Pattern { id = P.fx.id, @base = P.main, a = P.fx.a, b = P.fx.b } : null;
    public static readonly string[] HANGAR_PAINTS = ["rx", "crimson", "olive", "midnight", "sakura", "desert", "ace", "stealth", "toxic", "gold"];

    // ---- 다리 (이동 방식) ----  anim: 애니메이션 종류(walk 걷기 / roll 궤도 / wheel 바퀴 / hover / jet), upperY: 허리 위 상체 높이
    //  walk 는 step(걸음 속도), swing(다리 흔들림), bob(몸 들썩임)
    public static readonly Obj<LegDef> LEGS = new()
    {
        ["walker"] = new() { name = "2족 보행", tag = "BIPED", desc = "균형형. 대시 2회.", hip = 1.13, anim = "walk", step = 6, swing = 0.65, bob = 0.07, stats = new() { maxHp = 100, speed = 6.6, accel = 22, dashCharges = 2, dashCd = 1.1, armor = 0 } },
        ["reverse"] = new() { name = "역관절", tag = "RAPTOR", desc = "민첩. 대시 거리가 길다.", hip = 1.12, anim = "walk", step = 8, swing = 0.65, bob = 0.07, stats = new() { maxHp = 85, speed = 7.4, accel = 26, dashCharges = 2, dashCd = 0.9, armor = 0, dashSpeed = 31 } },
        ["treads"] = new() { name = "무한궤도", tag = "TANK", desc = "튼튼. 대시로 들이받아 피해.", hip = 0.78, anim = "roll", stats = new() { maxHp = 150, speed = 5.1, accel = 16, dashCharges = 1, dashCd = 1.3, armor = 2, ram = 30, dashSpeed = 19 } },
        ["quad"] = new() { name = "4족 보행", tag = "QUAD", desc = "안정적. 넉백을 덜 받는다.", hip = 0.85, anim = "walk", step = 6, swing = 0.4, bob = 0.03, upperY = 0.18, stats = new() { maxHp = 130, speed = 5.9, accel = 20, dashCharges = 2, dashCd = 1.2, armor = 1, knockResist = 0.5 } },
        ["hover"] = new() { name = "호버", tag = "HOVER", desc = "빠르고 미끄러진다. 대시 3회.", hip = 0.82, anim = "hover", stats = new() { maxHp = 75, speed = 8.2, accel = 7, dashCharges = 3, dashCd = 0.85, armor = 0 } },
        ["wheels"] = new() { name = "바이크", tag = "BIKE", desc = "빠르게 질주. 대시로 들이받아 피해.", hip = 0.86, anim = "wheel", stats = new() { maxHp = 90, speed = 8.0, accel = 15, dashCharges = 2, dashCd = 1.0, armor = 0, ram = 18, dashSpeed = 30 } },
        ["stomper"] = new() { name = "중역관절", tag = "STOMP", desc = "육중한 새 다리. 들이받기, 넉백 저항.", hip = 1.2, anim = "walk", step = 4.5, swing = 0.5, bob = 0.1, stats = new() { maxHp = 140, speed = 5.6, accel = 18, dashCharges = 2, dashCd = 1.25, armor = 2, ram = 20, knockResist = 0.4, dashSpeed = 22 } },
        ["spider"] = new() { name = "6족 거미", tag = "SPIDER", desc = "방향 전환이 빠르다. 대시 3회.", hip = 0.78, anim = "walk", step = 10, swing = 0.35, bob = 0.02, upperY = 0.2, stats = new() { maxHp = 115, speed = 6.3, accel = 32, dashCharges = 3, dashCd = 1.15, armor = 1, knockResist = 0.3 } },
        ["tankbase"] = new() { name = "중전차", tag = "MBT", desc = "최고 내구. 넉백을 거의 안 받는다.", hip = 0.9, anim = "roll", stats = new() { maxHp = 175, speed = 4.7, accel = 14, dashCharges = 1, dashCd = 1.4, armor = 3, ram = 45, dashSpeed = 18, knockResist = 0.7 } },
        ["jet"] = new() { name = "제트 추진", tag = "JET", desc = "가장 빠르다. 대시 3회, 멀리 돌진.", hip = 0.6, anim = "jet", stats = new() { maxHp = 70, speed = 8.8, accel = 11, dashCharges = 3, dashCd = 0.8, armor = 0, dashSpeed = 34 } },
        ["rotor"] = new() { name = "쿼드로터", tag = "ROTOR", desc = "날렵하게 떠다닌다. 급선회, 대시 3회.", hip = 0.94, anim = "rotor", upperY = 0.08, stats = new() { maxHp = 72, speed = 7.8, accel = 18, dashCharges = 3, dashCd = 0.9, armor = 0, dashSpeed = 28 } },
    };

    // ---- 상체 프레임 ----  mods: 능력치 보정, slots: 무기 장착 위치, headY: 목 높이
    public static readonly Obj<FrameDef> FRAMES = new()
    {
        ["standard"] = new() { name = "스탠다드", tag = "STD", desc = "기본형.", mods = new(), headY = 0.92, chestZ = 0.05,
            slots = new() { ["armR"] = [0.62, 0.2, 0.08], ["armL"] = [-0.62, 0.2, 0.08], ["shR"] = [0.6, 0.98, -0.04], ["shL"] = [-0.6, 0.98, -0.04], ["back"] = [0, 0.75, -0.4] } },
        ["light"] = new() { name = "경량", tag = "LIGHT", desc = "속도 +10%, 대시 재충전 -10%, 체력 -15", mods = new() { hp = -15, speedMul = 1.1, dashCdMul = 0.9 }, headY = 0.86,
            slots = new() { ["armR"] = [0.5, 0.24, 0.08], ["armL"] = [-0.5, 0.24, 0.08], ["shR"] = [0.48, 0.9, -0.04], ["shL"] = [-0.48, 0.9, -0.04], ["back"] = [0, 0.7, -0.34] } },
        ["heavy"] = new() { name = "중장갑", tag = "HEAVY", desc = "체력 +40, 방어 +1, 속도 -10%", mods = new() { hp = 40, armor = 1, speedMul = 0.9 }, headY = 1.0, chestZ = 0.15,
            slots = new() { ["armR"] = [0.8, 0.16, 0.08], ["armL"] = [-0.8, 0.16, 0.08], ["shR"] = [0.78, 1.06, -0.04], ["shL"] = [-0.78, 1.06, -0.04], ["back"] = [0, 0.8, -0.48] } },
        ["sniper"] = new() { name = "저격형", tag = "SNIPE", desc = "피해 +8%, 치명타 +8%, 체력 -10", mods = new() { hp = -10, dmgMul = 0.08, crit = 0.08 }, headY = 0.94,
            slots = new() { ["armR"] = [0.58, 0.2, 0.08], ["armL"] = [-0.58, 0.2, 0.08], ["shR"] = [0.56, 0.98, -0.04], ["shL"] = [-0.56, 0.98, -0.04], ["back"] = [0, 0.75, -0.38] } },
        // fist: 빈 팔 슬롯에 붙는 모양 (기본 주먹 / pylon 날개 아래 미사일 / sponson 측면 기관총)
        ["egg"] = new() { name = "에그", tag = "EGG", desc = "체력 +20, 대시 재충전 -5%", mods = new() { hp = 20, dashCdMul = 0.95 }, headY = 1.06, chestZ = 0.1,
            slots = new() { ["armR"] = [0.6, 0.24, 0.08], ["armL"] = [-0.6, 0.24, 0.08], ["shR"] = [0.54, 1.02, -0.04], ["shL"] = [-0.54, 1.02, -0.04], ["back"] = [0, 0.7, -0.46] } },
        ["ninja"] = new() { name = "닌자", tag = "NINJA", desc = "속도 +15%, 치명타 +6%, 체력 -25", mods = new() { hp = -25, speedMul = 1.15, crit = 0.06 }, headY = 0.86, chestZ = -0.04,
            slots = new() { ["armR"] = [0.44, 0.26, 0.08], ["armL"] = [-0.44, 0.26, 0.08], ["shR"] = [0.42, 0.9, -0.04], ["shL"] = [-0.42, 0.9, -0.04], ["back"] = [0, 0.72, -0.3] } },
        ["tank"] = new() { name = "전차 포탑", tag = "TURRET", desc = "체력 +30, 방어 +1, 피해 +5%, 속도 -8%", mods = new() { hp = 30, armor = 1, dmgMul = 0.05, speedMul = 0.92 }, headY = 0.82, chestZ = 0.22, fist = "sponson",
            slots = new() { ["armR"] = [0.66, 0.34, 0.1], ["armL"] = [-0.66, 0.34, 0.1], ["shR"] = [0.36, 0.84, -0.14], ["shL"] = [-0.36, 0.84, -0.14], ["back"] = [0, 0.62, -0.84] } },
        ["fighter"] = new() { name = "전투기", tag = "JET", desc = "속도 +12%, 대시 재충전 -15%, 체력 -20", mods = new() { hp = -20, speedMul = 1.12, dashCdMul = 0.85 }, headY = 0.68, fist = "pylon",
            slots = new() { ["armR"] = [0.62, 0.3, 0.0], ["armL"] = [-0.62, 0.3, 0.0], ["shR"] = [0.82, 0.5, -0.3], ["shL"] = [-0.82, 0.5, -0.3], ["back"] = [0, 0.74, -0.55] } },
        // 진짜 전차 / 무인기. hatch: 머리 자리와 크기 [y, z, 배율] (배율 0 = 머리가 안 보임), off: 그 모듈을 몸통 모양에 맞춰 옮긴다
        ["fortress"] = new() { name = "쌍포 전차", tag = "TWIN", desc = "체력 +70, 방어 +2, 속도 -20%", mods = new() { hp = 70, armor = 2, speedMul = 0.8 }, headY = 0.68, fist = "sponson", sink = 0.1, hatch = [0.77, -0.2, 0.6], off = new() { ["reactor"] = [0, -0.02, -0.12], ["booster"] = [0, -0.3, -0.5] },
            slots = new() { ["armR"] = [0.84, 0.3, 0.14], ["armL"] = [-0.84, 0.3, 0.14], ["shR"] = [0.46, 0.76, -0.16], ["shL"] = [-0.46, 0.76, -0.16], ["back"] = [0, 0.6, -0.86], ["hpR"] = [0.72, 0.12, -0.5], ["hpL"] = [-0.72, 0.12, -0.5] } },
        ["drone"] = new() { name = "드론", tag = "DRONE", desc = "속도 +10%, 회수 범위 +40%, 체력 -20", mods = new() { hp = -20, speedMul = 1.1, magnetMul = 1.4 }, headY = 0.56, fist = "pod", hatch = [0.3, 0.3, 0], off = new() { ["reactor"] = [0, -0.1, -0.52], ["booster"] = [0, -0.34, -0.12] },
            slots = new() { ["armR"] = [0.36, -0.1, 0.1], ["armL"] = [-0.36, -0.1, 0.1], ["shR"] = [0.28, 0.56, -0.06], ["shL"] = [-0.28, 0.56, -0.06], ["back"] = [0, 0.56, -0.4], ["hpR"] = [0.3, 0.0, -0.36], ["hpL"] = [-0.3, 0.0, -0.36] } },
    };

    // ---- 머리 ----
    public static readonly Obj<HeadDef> HEADS = new()
    {
        ["vfin"] = new() { name = "쐐기 투구", tag = "WEDGE", desc = "대시 재충전 -10%", mods = new() { dashCdMul = 0.9 } },
        ["mono"] = new() { name = "모노아이", tag = "MONO", desc = "치명타 +5%", mods = new() { crit = 0.05 } },
        ["visor"] = new() { name = "고글 바이저", tag = "VISOR", desc = "회수 범위 +30%", mods = new() { magnetMul = 1.3 } },
        ["horned"] = new() { name = "뿔", tag = "HORN", desc = "피해 +8%", mods = new() { dmgMul = 0.08 } },
        ["dome"] = new() { name = "돔 센서", tag = "DOME", desc = "회수 범위 +50%", mods = new() { magnetMul = 1.5 } },
        ["periscope"] = new() { name = "잠망경", tag = "SCOPE", desc = "치명타 +8%", mods = new() { crit = 0.08 } },
        ["canopy"] = new() { name = "캐노피", tag = "CANOPY", desc = "치명타 +3%, 대시 재충전 -6%", mods = new() { crit = 0.03, dashCdMul = 0.94 } },
        ["samurai"] = new() { name = "투구", tag = "KABUTO", desc = "피해 +5%, 치명타 +3%", mods = new() { dmgMul = 0.05, crit = 0.03 } },
        ["skull"] = new() { name = "해골", tag = "SKULL", desc = "피해 +10%", mods = new() { dmgMul = 0.1 } },
    };

    // ---- 몸통 모듈 (레벨업으로 장착) ----
    public static readonly Obj<ModuleDef> MODULES = new()
    {
        ["armor"] = new() { name = "복합 장갑판", tag = "ARMOR", max = 3, fx = (n, l) => [["i_hp", $"+{n * 25}"], ["i_shield", $"+{n}"]], desc = (l) => "최대 체력 +25, 방어 +1" },
        ["booster"] = new() { name = "백팩 부스터", tag = "BOOST", max = 3, fx = (n, l) => [["i_speed", $"+{n * 10}%"], ["i_dash", $"-{n * 15}%"]], desc = (l) => "이동 속도 +10%, 대시 재충전 -15%" },
        ["reactor"] = new() { name = "리액터 코어", tag = "CORE", max = 3, fx = (n, l) => [["i_rate", $"+{n * 12}%"], ["i_burst", $"-{n * 12}%"]], desc = (l) => "모든 무기 발사 속도 +12%, 특수기 재충전 -12%" },
        ["antenna"] = new() { name = "레이더 안테나", tag = "RADAR", max = 3, fx = (n, l) => [["i_magnet", $"+{n * 45}%"], ["xp", $"+{n * 10}%"]], desc = (l) => "회수 범위 +45%, 경험치 +10%" },
        ["shield"] = new() { name = "실드 발생기", tag = "SHIELD", max = 3, fx = (n, l) => [["i_shield", $"{SHIELD_CD[l - 1]}초마다"]], desc = (l) => $"피격 1회 무효 (재충전 {(l >= 1 && l <= 3 ? SHIELD_CD[l - 1] : 6)}초)" },
        ["spike"] = new() { name = "스파이크 견갑", tag = "SPIKE", max = 3, fx = (n, l) => [["i_shield", $"+{n}"], ["i_dash", $"피해 {l * 30}"]], salvage = true, desc = (l) => $"중장 메카에서 뜯어낸 어깨 장갑. 방어 +{l}, 대시로 들이받으면 피해 {l * 30}" },
    };
    static readonly int[] SHIELD_CD = [12, 9, 6];

    static readonly Dictionary<string, object> cache = new();
    static T cached<T>(string key, Func<T> fn) { if (!cache.TryGetValue(key, out var v)) cache[key] = v = fn(); return (T)v; }

    public static Geometry funnelBitGeo(Paint P) => cached("bit" + P.name, () => {
        Geometry g = new();
        zloft(g, [[-0.24, 0.1, 0.08], [-0.1, 0.2, 0.12], [0.1, 0.14, 0.1], [0.38, 0.03, 0.04]], P.main);
        foreach (var s in new double[] { -1, 1 }) fin(g, 0.26, 0.2, 0.04, P.sub, [s * 0.08, 0, -0.08], [-0.6, 0, -s * 1.35], 0.2, -0.1);
        cbox(g, 0.08, 0.05, 0.14, [0.45, 1, 0.95], [0, 0.07, 0.02]);
        return g;
    });

    // ===== 모듈 외형 (상체 기준, 프레임 크기에 맞춰 sx 배율) =====
    public static PartGeo moduleGeo(string id, int level, Paint P, FrameDef F = null)
    {
        F ??= FRAMES["standard"];
        Geometry g = new(); Geometry glow = null; V3? glowColor = null;
        double sx = F.slots["shR"][0], top = F.headY;
        double cz = F.chestZ ?? 0; // cz: 프레임마다 다른 가슴 두께만큼 앞으로
        if (id == "armor") {
            // 가슴/허리에 덧댄 두꺼운 장갑판 + 어깨 덮개
            foreach (var s in S2) {
                put(g, [[-0.05, 0.38, 0.5], [0.02, 0.48, 0.6], [0.1, 0.4, 0.5]], P.trim, [s * sx, top + 0.06, 0], [0, 0, -s * 0.14]);
                put(g, [[-0.24, 0.06, 0.34], [0, 0.1, 0.46], [0.2, 0.06, 0.38]], P.main, [s * sx * 0.72, 0.16, 0.02], [0, 0, s * 0.2]);
                if (level >= 2) foreach (var z in new double[] { -0.14, 0.12 }) add(g, Geometry.cone(0.07, 0.24, 4, P.acc), [s * (sx + 0.04), top + 0.13, z], [0, 0, -s * 0.35]);
                if (level >= 2) put(g, [[0, 0.24, 0.05], [0.3, 0.3, 0.09]], P.sub, [s * sx * 0.38, 0.4, 0.4 + cz], [-0.08, s * 0.12, 0]);
            }
            if (level >= 3) { put(g, [[0, 0.24, 0.06], [0.12, 0.42, 0.12], [0.34, 0.36, 0.1]], P.trim, [0, 0.5, 0.42 + cz]); cbox(g, 0.2, 0.06, 0.06, P.acc, [0, 0.68, 0.5 + cz]); }
        } else if (id == "booster") {
            glow = new Geometry(); glowColor = [1, 0.6, 0.2];
            int n = level >= 2 ? 4 : 2;
            put(g, [[0, 0.44, 0.2], [0.1, 0.62, 0.3], [0.44, 0.6, 0.3], [0.56, 0.36, 0.18]], STEEL, [0, 0.44, -0.44]);
            cbox(g, 0.4, 0.06, 0.1, P.acc, [0, 0.86, -0.58]);
            for (int i = 0; i < n; i++) {
                double x = n == 2 ? (i != 0 ? 0.19 : -0.19) : -0.27 + i * 0.18, @out = Math.sign(x) * 0.12;
                add(g, Geometry.cylinder(0.07, 0.12, 0.26, 8, DARK), [x, 0.26, -0.5], [0.2, 0, @out]); add(g, ring(0.125, 0.03, 0.04, 8, GREY), [x, 0.26, -0.5], [0.2, 0, @out]);
                add(glow, Geometry.cone(0.09, 0.4, 6, [1, 0.62, 0.22]), [x, 0.3, -0.5], [Math.PI + 0.2, 0, @out]); add(glow, Geometry.cone(0.045, 0.24, 5, [1, 0.95, 0.75]), [x, 0.29, -0.5], [Math.PI + 0.2, 0, @out]);
            }
            if (level >= 3) foreach (var s in S2) { fin(g, 0.74, 0.34, 0.06, P.main, [s * 0.3, 0.7, -0.52], [-0.45, 0, -s * 0.95], 0.3, -0.16); fin(g, 0.5, 0.18, 0.06, P.sub, [s * 0.3, 0.58, -0.54], [-0.5, 0, -s * 1.35], 0.25, -0.1); }
        } else if (id == "reactor") {
            glow = new Geometry(); glowColor = [0.4, 0.95, 1];
            double r = 0.13 + level * 0.02;
            add(glow, Geometry.cylinder(r * 0.72, r * 0.72, 0.05, 12, [0.2, 0.7, 0.9]), [0, 0.66, 0.4 + cz], [Math.PI / 2, 0, 0]);
            add(g, ring(r + 0.04, 0.05, 0.08, 12, GREY), [0, 0.66, 0.37 + cz], [Math.PI / 2, 0, 0]);
            for (int i = 0; i < 3; i++) { double a = ((double)i / 3) * Math.PI * 2; cbox(g, 0.05, r, 0.05, P.acc, [Math.sin(a) * r * 0.75, 0.66 + Math.cos(a) * r * 0.75, 0.45 + cz], [0, 0, -a]); }
            if (level >= 2) foreach (var s in S2) { add(g, Geometry.cylinder(0.06, 0.06, 0.14, 8, STEEL), [s * sx, top - 0.02, 0.1]); add(glow, Geometry.cylinder(0.045, 0.045, 0.05, 8, [0.5, 1, 1]), [s * sx, top + 0.1, 0.1]); }
            if (level >= 3) foreach (var s in S2) cbox(glow, 0.04, 0.24, 0.04, [0.5, 1, 1], [s * 0.3, 0.6, 0.38 + cz], [0, 0, s * 0.3]);
        } else if (id == "antenna") {
            add(g, Geometry.cylinder(0.02, 0.04, 0.7 + level * 0.15, 5, GREY), [0.16, top + 0.04, -0.1]); for (int i = 0; i <= level; i++) cbox(g, 0.16 - i * 0.03, 0.03, 0.03, P.acc, [0.16, top + 0.34 + i * 0.13, -0.1]);
            add(g, Geometry.cylinder(0.035, 0.04, 0.24, 6, STEEL), [-0.24, top, -0.12]);
            add(g, Geometry.cylinder(0.24, 0.05, 0.11, 10, P.main), [-0.24, top + 0.26, -0.08], [0.9, 0, 0.2]); add(g, Geometry.cylinder(0.015, 0.015, 0.2, 4, DARK), [-0.25, top + 0.3, -0.04], [0.9, 0, 0.2]);
            glow = new Geometry(); glowColor = [1, 0.3, 0.3];
            add(glow, box(0.07, 0.07, 0.07, [1, 0.3, 0.3]), [0.16, top + 0.72 + level * 0.15, -0.1]);
        } else if (id == "spike") {
            // 중장 메카의 보라색 어깨 장갑 + 가시
            V3 V = [0.42, 0.32, 0.54];
            foreach (var s in S2) {
                put(g, [[-0.14, 0.4, 0.44], [0, 0.54, 0.62], [0.16, 0.46, 0.54], [0.26, 0.26, 0.32]], V, [s * (sx + 0.06), top + 0.1, 0], [0, 0, -s * 0.2]);
                put(g, [[-0.16, 0.46, 0.5], [-0.1, 0.5, 0.56]], P.acc, [s * (sx + 0.06), top + 0.1, 0], [0, 0, -s * 0.2]);
                for (int i = 0; i < Math.min(3, level + 1); i++) add(g, loft([[0, 0.15, 0.15, 0.5], [0.2, 0.09, 0.09, 0.5], [0.44, 0.01, 0.01, 0.5]], [0.86, 0.8, 0.72]), [s * (sx + 0.14), top + 0.26, -0.17 + i * 0.17], [(i - 1) * 0.25, 0, -s * 0.55]);
            }
        } else if (id == "shield") {
            // 왼팔의 연 모양 방패
            double x = F.slots["armL"][0] - 0.24; Geometry q = new();
            put(q, [[-0.62, 0.05, 0.06], [-0.2, 0.09, 0.46], [0.28, 0.1, 0.56], [0.46, 0.07, 0.3]], P.main);
            put(q, [[-0.44, 0.05, 0.08], [-0.16, 0.12, 0.28], [0.22, 0.13, 0.34], [0.34, 0.09, 0.18]], P.trim, [-0.02, 0, 0]);
            cbox(q, 0.05, 0.42, 0.06, P.acc, [-0.09, 0.02, 0]); cbox(q, 0.05, 0.06, 0.24, P.acc, [-0.09, 0.12, 0]);
            add(g, q, [x, 0.3, 0.12], [0, 0, 0.1]);
        }
        return new() { geo = g, glow = glow, glowColor = glowColor };
    }

    public static readonly string[] SLOT_IDS = ["armR", "armL", "shR", "shL", "back", "hpR", "hpL"];
    public static readonly Obj<string> SLOT_KIND = new() { ["armR"] = "arm", ["armL"] = "arm", ["shR"] = "shoulder", ["shL"] = "shoulder", ["back"] = "back", ["hpR"] = "hip", ["hpL"] = "hip" };
    // 허리 무기 자리: 프레임 표에 없으면 팔 위치에서 계산 (허리 옆, 약간 뒤)
    static V3 slotPos(FrameDef F, string s) => F.slots.has(s) ? F.slots[s] : s == "hpR" || s == "hpL" ? new V3((s == "hpR" ? 1 : -1) * F.slots["armR"][0] * 0.78, 0.16, -0.32) : new V3(0, 0, 0);

    /**
     * 로드아웃으로 메카를 조립한다.
     * loadout: { legs, frame, head, paint, weapons:[{id, slot}], modules:{id: level} }
     * 메시마다 partKey('w:슬롯', 'm:모듈') 를 달아 둔다 → 장착 연출에서 새 부품만 숨겼다가 날려 보냄
     */
    public static Mech buildMech(Loadout loadout)
    {
        var P = PAINTS[loadout.transcend ? "transcend" : loadout.paint] ?? PAINTS["rx"];
        var L = LEGS[loadout.legs] ?? LEGS["walker"];
        var F = FRAMES[loadout.frame] ?? FRAMES["standard"];
        string headId = HEADS[loadout.head] != null ? loadout.head : "vfin";
        string key(string k) => $"{k}|{(loadout.transcend ? "transcend" : loadout.paint)}";
        var root = new Node("mech");
        var body = root.add(new Node("body"));
        List<Mesh> meshes = [], glows = [];
        Mesh mk(Node parent, Geometry geo, double emissive = 0, string partKey = null)
        {
            var m = parent.add(new Mesh(geo, new Material { emissive = emissive, gloss = emissive != 0 ? 0 : 0.5, pattern = emissive != 0 ? null : patternOf(P) }));
            m.partKey = partKey;
            (emissive > 0 ? glows : meshes).push(m);
            return m;
        }

        // 다리: 마디(허벅지/정강이/발)를 관절 노드로 잇는다. 자세는 animateMech 가 발 위치에서 거꾸로 푼다(ik2)
        //  바퀴는 legNodes 하나가 통째로 구른다
        List<LegNode> legNodes = []; MechCleats cleats = null; List<MechRotor> rotors = [];
        double hip = L.hip; string lid = LEGS[loadout.legs] != null ? loadout.legs : "walker";
        void leg(V3 pos, string k, Func<Geometry> fn) { var n = body.add(new LegNode("leg")); n.position = pos; mk(n, cached(key(k), fn)); legNodes.push(n); }
        var R = LEG_RIG[lid];
        void jointed(V3 pos, V3 rest, double side)
        {
            LegNode n = body.add(new LegNode("leg")); Node thigh = n.add(new Node("thigh")), shin = thigh.add(new Node("shin")), foot = shin.add(new Node("foot"));
            n.position = pos; shin.position = [0, -R.L1, 0]; foot.position = [0, -R.L2, 0];
            foreach (var (node, part) in new[] { (thigh, "thigh"), (shin, "shin"), (foot, "foot") }) mk(node, cached(key($"{lid}-{part}"), () => legGeo(lid, part, P)));
            n.rig = new() { thigh = thigh, shin = shin, foot = foot, rest = rest, side = side, L1 = R.L1, L2 = R.L2, ankleY = R.ankleY, z = R.z, stride = R.stride, lift = R.lift, radial = R.radial };
            legNodes.push(n);
        }
        Node hips = null;
        if (R != null && !R.radial)
        {
            bool big = lid == "stomper";
            foreach (var s in S2) jointed([s * (big ? 0.34 : 0.24), hip, 0], [0, -hip + R.ankleY, R.z], s);
            hips = body.add(new Node("hips")); hips.position = [0, hip, 0];
            mk(hips, cached(key(big ? "hips-big" : "hips"), () => hipsGeo(P, big)));
        }
        else if (lid == "quad")
        {
            foreach (var (sx, sz) in new (double, double)[] { (-1, 1), (1, 1), (-1, -1), (1, -1) }) jointed([sx * 0.34, hip, sz * 0.32], [sx * 0.52, -hip + R.ankleY, sz * 0.46], sx);
            mk(body, cached(key("quadbody"), () => quadBodyGeo(P))).position = [0, hip, 0];
        }
        else if (lid == "spider")
        {
            foreach (var (sx, sz) in new (double, double)[] { (-1, 1), (1, 1), (-1, 0), (1, 0), (-1, -1), (1, -1) }) jointed([sx * 0.28, hip, sz * 0.28], [sx * (sz != 0 ? 0.78 : 0.95), -hip + R.ankleY, sz * 0.62], sx);
            mk(body, cached(key("spiderbody"), () => spiderBodyGeo(P))).position = [0, hip, 0];
        }
        else if (lid == "wheels")
        {
            foreach (var z in new double[] { 0.62, -0.6 }) leg([0, 0.34, z], "wheel" + (z > 0 ? "F" : "R"), () => wheelGeo(P, z < 0));
            mk(body, cached(key("bike"), () => bikeGeo(P)));
        }
        else if (lid == "treads")
        {
            mk(body, cached(key("treads"), () => treadGeo(P)));
            cleats = new() { mesh = mk(body, cached("cleat-s", () => cleatGeo(0.5, 0.36, 1.1, 0.53, 0.16))), gap = 0.16 };
        }
        else if (lid == "tankbase")
        {
            mk(body, cached(key("tankbase"), () => tankBaseGeo(P)));
            cleats = new() { mesh = mk(body, cached("cleat-b", () => cleatGeo(0.62, 0.42, 1.5, 0.67, 0.2))), gap = 0.2 };
        }
        else if (lid == "rotor")
        {
            mk(body, cached(key("rotor"), () => rotorGeo(P))); mk(body, cached("rotorglow", rotorGlowGeo), 0.95);
            foreach (var (x, z, dir) in ROTORS)
            {
                var n = body.add(new Node("rotor")); n.position = [x, ROTOR_Y + 0.05, z]; rotors.push(new MechRotor { node = n, dir = dir });
                mk(n, cached(key("blade"), () => rotorBladeGeo(P)));
            }
        }
        else if (lid == "jet")
        {
            mk(body, cached(key("jet"), () => jetGeo(P)));
            mk(body, cached("jetglow", jetGlowGeo), 0.95);
        }
        else
        {
            mk(body, cached(key("hover"), () => hoverGeo(P)));
            mk(body, cached("hoverglow", () => { var g = new Geometry(); add(g, Geometry.cylinder(0.5, 0.5, 0.05, 8, [0.5, 0.9, 1]), [0, 0.12, 0]); return g; }), 0.9);
        }

        // 상체 (조준 방향으로 따로 회전)
        var upper = body.add(new Node("upper"));
        upper.position = [0, hip + (L.upperY ?? 0.1) - F.sink, 0];   // sink: 포탑은 차체에 붙여 앉힌다
        mk(upper, cached(key("frame-" + (string.IsNullOrEmpty(loadout.frame) ? "standard" : loadout.frame)), () => frameGeo(loadout.frame, P)));
        var head = upper.add(new Node("head"));
        V3 H = F.hatch ?? new V3(F.headY, 0, 1);   // 전차는 해치 위로 작게, 드론은 머리 없음
        head.position = [0, H[0], H[1]];
        var FX = cached(key("fx-" + loadout.frame), () => frameExtra(loadout.frame, P));
        if (FX.glow != null) mk(upper, FX.glow, 0.95);
        var gun = FX.gun != null ? mk(upper, FX.gun) : null;
        var hg = cached(key("head-" + headId), () => headGeo(headId, P));
        if (H[2] != 0) { head.scale = [H[2], H[2], H[2]]; mk(head, hg.geo); mk(head, hg.glow, 1); }

        // 모듈
        foreach (var (id, lv) in loadout.modules ?? new())
        {
            if (lv == 0) continue;
            var m = cached(key($"mod-{id}-{lv}-{loadout.frame}"), () => moduleGeo(id, lv, P, F));
            if (m.geo.vertexCount != 0) mk(upper, m.geo, 0, "m:" + id);
            if (m.glow != null) mk(upper, m.glow, 0.95, "m:" + id);
        }

        // 무기 슬롯
        //  팔 달린 프레임은 손을 허벅지까지 내린다. 다리가 넓은 하체(궤도, 네발 등)는 부딪히지 않게 덜 내린다
        var A = ARM_RIG[FRAMES[loadout.frame] != null ? loadout.frame : "standard"]; double drop = A != null ? (R == null ? 0.14 : R.radial ? 0.07 : 0.38) : 0;
        var slotNodes = new Obj<Node>(); var slotInfo = new Obj<SlotInfo>();
        foreach (var s in SLOT_IDS) { var n = upper.add(new Node(s)); var q = slotPos(F, s); n.position = SLOT_KIND[s] == "arm" ? new V3(q[0], q[1] - drop, q[2] + drop * 0.3) : q; slotNodes[s] = n; }
        foreach (var q in meshes) if (q.partKey == "m:shield") q.position = [0, -drop, drop * 0.3];   // 방패는 왼팔을 따라간다
        if (F.off != null) foreach (var q in meshes.concat(glows)) { if (q.partKey != null && q.partKey[0] == 'm' && F.off.has(q.partKey.slice(2))) q.position = F.off[q.partKey.slice(2)]; }
        var used = new HashSet<string>();
        foreach (var w in loadout.weapons ?? [])
        {
            var model = cached(key((w.evo ? "e-" : "w-") + w.id), () => w.evo ? evoModel(w.id, P) : WEAPON_MODELS[w.id](P));
            var n = slotNodes[w.slot];
            if (n == null) continue;
            used.Add(w.slot);
            var inner = n.add(new Node("weapon"));
            if (w.slot.startsWith("sh") && w.id != "missile") inner.position = [0, 0.16, 0];
            // 무기는 기체보다 눈에 띄게 크게 (팔 1.15, 어깨/등/허리 1.3, 진화하면 더)
            double @base = (w.evo ? (w.id == "missile" || w.id == "cannon" ? 1 : 1.25) : 1) * (w.slot.startsWith("arm") ? 1.15 : 1.3);
            inner.scale = [@base, @base, @base];
            mk(inner, model.geo, 0, "w:" + w.slot);
            var blade = model.glow != null ? mk(inner, model.glow, 0.9, "w:" + w.slot) : null;
            var moving = (model.parts ?? []).map((q) =>
            {
                var node = inner.add(new Node("moving"));
                node.position = q.pos; if (q.rot is V3 rot) node.rotation = rot;
                if (q.geo != null) mk(node, q.geo, 0, "w:" + w.slot);
                var gl = q.glow != null ? mk(node, q.glow, 0.9, "w:" + w.slot) : null;
                return new MovingPart { part = q, node = node, gl = gl, v = q.idle, a = 0 };
            });
            slotInfo[w.slot] = new() { node = n, inner = inner, muzzle = model.muzzle, blade = blade ?? moving.find((q) => q.gl != null)?.gl, @base = @base, moving = moving };
        }
        // 팔: 어깨에서 손(무기 자리)까지 위팔 + 아래팔. 팔꿈치는 뒤로 굽는다
        var arms = new List<MechArm>();
        if (A != null) foreach (var s in new[] { "armR", "armL" })
        {
            var S = slotNodes[s]; V3 home = S.position, hand = [home[0], home[1] + 0.02, home[2] - 0.04];
            double d = Math.hypot(A.y - hand[1], hand[2]), L1 = d * 0.55, L2 = d * 0.59;
            Node n = upper.add(new Node("arm")), up = n.add(new Node("upperArm")), fore = up.add(new Node("foreArm"));
            n.position = [home[0], A.y, 0]; fore.position = [0, -L1, 0];
            mk(up, cached(key($"arm-u-{loadout.frame}-{str(drop)}"), () => armGeo("upper", P, A, L1))); mk(fore, cached(key($"arm-f-{loadout.frame}-{str(drop)}"), () => armGeo("fore", P, A, L2)));
            arms.push(new MechArm { slot = s, side = s == "armR" ? 1 : -1, node = n, up = up, fore = fore, L1 = L1, L2 = L2, home = home, y = A.y });
        }
        foreach (var s in new[] { "armR", "armL" }) if (!used.Contains(s)) mk(slotNodes[s], cached(key("fist-" + (F.fist ?? "")), () => fistGeo(P, F.fist)));

        // 세트 각성 / 초월 장식
        foreach (var sid in loadout.sets ?? [])
        {
            var s = cached(key($"set-{sid}-{loadout.frame}"), () => setGeo(sid, P, F.headY));
            if (s.geo.vertexCount != 0) mk(upper, s.geo, 0, "set:" + sid);
            if (s.glow.vertexCount != 0) mk(upper, s.glow, 0.95, "set:" + sid);
        }
        if (loadout.transcend)
        {
            var t = cached($"transcend-{loadout.frame}", () => transcendGeo(F.headY));
            mk(upper, t.geo, 0, "transcend"); mk(upper, t.glow, 1, "transcend");
        }

        Mesh bubble = null;
        if (loadout.modules != null && loadout.modules["shield"] != 0)
        {
            bubble = root.add(new Mesh(cached("bubble", () => Geometry.icosphere(1.5, 1, [0.5, 0.9, 1])), new Material { emissive = 0.8, rim = 0.9, castShadow = false, outline = false }));
            bubble.position = [0, 1.1, 0];
        }

        return new Mech
        {
            shield = meshes.concat(glows).filter((q) => q.partKey == "m:shield").map((q) => (q, q.position)),
            root = root, body = body, upper = upper, head = head, hips = hips, legNodes = legNodes, cleats = cleats, rotors = rotors, gun = gun, arms = arms, slotNodes = slotNodes, slotInfo = slotInfo, meshes = meshes, glows = glows, bubble = bubble, hip = hip, paint = P, legs = loadout.legs,
        };   // muzzle(slot) 은 Mech 의 메서드
    }

    // 격납고/카드 썸네일용: 부품 하나만 담은 노드
    // 카드와 정비소 그림: 기체에 붙은 모습은 작은 칸에서 다 똑같은 몸통으로 보여서, 그 부품만 크게 만든다
    static readonly Obj<Action<Geometry, Geometry, Paint>> MODULE_ICON = new()
    {
        // 세 겹으로 어긋나게 겹친 두꺼운 장갑판
        ["armor"] = (g, w, P) => {
            foreach (var (c, z, k) in new (V3, double, double)[] { (STEEL, -0.34, 0.22), (P.sub, 0, 0), (P.main, 0.34, -0.22) }) {
                put(g, [[-0.62, 0.62, 0.1], [-0.36, 0.98, 0.17], [0.4, 0.98, 0.17], [0.58, 0.7, 0.1]], c, [-k * 1.1, k * 0.7, z]);
            }
            foreach (var (x, y) in new (double, double)[] { (-0.34, 0.3), (0.34, 0.3), (-0.34, -0.3), (0.34, -0.3) }) add(g, Geometry.cylinder(0.075, 0.075, 0.07, 6, DARK), [0.24 + x, -0.15 + y, 0.4], [Math.PI / 2, 0, 0]);
            cbox(g, 0.94, 0.17, 0.06, P.trim, [0.24, -0.14, 0.43]);
        },
        // 고리에 갇힌 빛나는 노심
        ["reactor"] = (g, w, P) => {
            add(w, Geometry.icosphere(0.36, 1, [0.6, 1, 1]));
            add(g, ring(0.62, 0.13, 0.2, 14, STEEL), [0, 0, -0.1], [Math.PI / 2, 0, 0]);
            for (int i = 0; i < 6; i++) { double a = ((double)i / 6) * Math.PI * 2; cbox(g, 0.2, 0.28, 0.32, i % 2 != 0 ? P.main : P.acc, [Math.sin(a) * 0.58, Math.cos(a) * 0.58, 0], [0, 0, -a]); }
            foreach (var z in new double[] { -0.26, 0.26 }) add(w, ring(0.44, 0.05, 0.05, 14, [0.3, 0.8, 1]), [0, 0, z], [Math.PI / 2, 0, 0]);
            put(g, [[-0.1, 0.8, 0.5], [0.08, 0.6, 0.4]], DARK, [0, -0.76, 0]);
        },
        // 접시 안테나
        ["antenna"] = (g, w, P) => {
            put(g, [[-0.12, 0.62, 0.62], [0.04, 0.56, 0.56], [0.12, 0.34, 0.34]], P.sub, [0, -0.6, 0]);
            add(g, Geometry.cylinder(0.07, 0.1, 0.5, 6, STEEL), [0, -0.5, 0]);
            V3 R = [0.75, 0, 0.12], at = [0, 0.12, 0.04];
            Geometry dish = new();
            foreach (var (r0, y0, r1, y1, k) in new (double, double, double, double, double)[] { (0.08, 0, 0.36, 0.07, 0.8), (0.36, 0.07, 0.62, 0.24, 1) }) for (int i = 0; i < 12; i++) {
                double a = ((double)i / 12) * Math.PI * 2, b = ((double)(i + 1) / 12) * Math.PI * 2; V3 q(double r, double y, double t) => [Math.cos(t) * r, y, Math.sin(t) * r]; V3 c = (i % 3 != 0 ? P.main : GREY).map((v) => v * k);
                dish.quad(q(r0, y0, b), q(r0, y0, a), q(r1, y1, a), q(r1, y1, b), c); dish.quad(q(r0, y0 - 0.04, a), q(r0, y0 - 0.04, b), q(r1, y1 - 0.04, b), q(r1, y1 - 0.04, a), STEEL);
            }
            add(dish, ring(0.66, 0.05, 0.05, 12, P.trim), [0, 0.22, 0]); add(dish, Geometry.cylinder(0.03, 0.03, 0.5, 4, DARK));
            add(g, dish, at, R);
            Geometry tip = new(); add(tip, Geometry.icosphere(0.1, 1, [1, 0.35, 0.3]), [0, 0.55, 0]); add(w, tip, at, R);
        },
        // 가시 견갑 한 짝
        ["spike"] = (g, w, P) => {
            V3 V = [0.42, 0.32, 0.54];
            put(g, [[-0.32, 0.9, 0.9], [0, 1.1, 1.1], [0.3, 0.9, 0.9], [0.48, 0.5, 0.5]], V);
            put(g, [[-0.44, 0.86, 0.86], [-0.3, 1.02, 1.02]], P.acc);
            foreach (var (x, z, h, r) in new (double, double, double, double)[] { (0, 0, 0.8, 0), (0.34, 0.1, 0.6, -0.5), (-0.34, 0.1, 0.6, 0.5), (0, 0.4, 0.55, 0) }) add(g, loft([[0, 0.24, 0.24, 0.5], [h * 0.45, 0.15, 0.15, 0.5], [h, 0.01, 0.01, 0.5]], [0.9, 0.85, 0.76]), [x, 0.3, z], [z > 0.3 ? 0.7 : 0, 0, r]);
        },
    };

    // 납작한 칼날은 넓은 면이 보이게 돌리고, 긴 무기는 비스듬히 들어 그림 칸을 채운다
    static readonly Obj<V3?> LONG = new() { ["saber"] = [-0.75, 0, 1.45], ["rod"] = [-0.6, 0, 0], ["laser"] = [-0.35, 0, 0], ["gauss"] = [-0.35, 0, 0], ["harpoon"] = [-0.35, 0, 0], ["mg"] = [-0.25, 0, 0] };
    public static Node partPreview(string kind, string id, string paint = "rx")
    {
        var P = PAINTS[paint] ?? PAINTS["rx"];
        var root = new Node("preview");
        void show(Geometry geo, double emissive = 0) { if (geo != null && geo.vertexCount != 0) root.add(new Mesh(geo, new Material { emissive = emissive, gloss = emissive != 0 ? 0 : 0.5, pattern = emissive != 0 ? null : patternOf(P) })); }
        if (kind == "head") { var h = headGeo(id, P); show(h.geo); show(h.glow, 1); }
        else if (kind == "frame") { var x = frameExtra(id, P); show(frameGeo(id, P)); show(x.gun); show(x.glow, 0.95); }
        else if (kind == "legs")
        {
            var m = buildMech(new() { legs = id, paint = paint, frame = "standard", weapons = [], modules = new() });
            m.upper.visible = false; animateMech(m, new(), new() { move = 0, dt = 1e-4, t = 0, legs = id }); m.root.previewYaw = 0.7;
            return m.root;
        }
        else if (kind == "weapon" || kind == "evolve")
        {
            var w = kind == "evolve" ? evoModel(id, P) : WEAPON_MODELS[id](P); show(w.geo); show(w.glow, 0.9);
            foreach (var q in w.parts ?? []) foreach (var (geo, e) in new[] { (q.geo, 0.0), (q.glow, 0.9) }) if (geo != null) { var m = root.add(new Mesh(geo, new Material { emissive = e, gloss = e != 0 ? 0 : 0.5 })); m.position = q.pos; if (q.rot is V3 rot) m.rotation = rot; }
        }
        else if (kind == "module" && MODULE_ICON.has(id)) { Geometry g = new(), w = new(); MODULE_ICON[id](g, w, P); show(g); show(w, 0.95); }
        else if (kind == "module") { var m = moduleGeo(id, Math.min(2, MODULES[id].max), P); show(m.geo); show(m.glow, 0.95); }
        if ((kind == "weapon" || kind == "evolve") && LONG[id] is V3 lr) { var tilt = new Node("tilt"); foreach (var c in root.children.slice()) { root.remove(c); tilt.add(c); } tilt.rotation = lr; root.add(tilt); }
        root.previewYaw = kind == "weapon" || kind == "evolve" ? null : id == "booster" ? 2.5 : id == "shield" ? -0.9 : 0.6;
        return root;
    }

    /**
     * 메카 애니메이션 (플레이어/보스 공용)
     * st: 기체별 상태 { phase, k, ... }
     * o: { move(0~1), dt, t, legs, aimRel, lean:[앞, 옆], tuck(다리 접기 0~1), crouch(자세 낮추기 0~1), dir(몸 기준 이동 방향, 라디안),
     *      step(앞뒤로 벌려 딛기 -1~1), arms:{ armR: { yaw(어깨 돌림), reach(뻗기), lift(들기), flat(칼 각도는 따로 정함) } }, since(slot) }
     *  걷기: 발이 땅을 짚는 동안 몸 밑에서 뒤로 밀리고, 떼면 호를 그리며 앞으로 간다. 무릎은 ik2 가 푼다
     */
    public static void animateMech(Mech m, MechAnim st, MechPose o)
    {
        var L = LEGS[o.legs] ?? LEGS["walker"]; double[] ln = o.lean ?? [0, 0]; const double TAU = Math.PI * 2;
        static double lim(double v, double a) => Math.max(-a, Math.min(a, v));
        double ease(double a, double b, double r) => a + (b - a) * (1 - Math.exp(-r * o.dt));
        // 급출발/급정거에도 걸음과 기울기가 부드럽게 이어지도록 따라가는 값
        st.k = ease(st.k ?? 0, o.move, o.move > (st.k ?? 0) ? 14 : 9);
        st.lx = ease(st.lx, ln[0], 9); st.lz = ease(st.lz, ln[1], 9);
        // 가속도: 속도가 바뀌는 순간 몸이 뒤로 눌렸다 돌아온다 (용수철)
        double jerk = (o.move - (st.pm ?? o.move)) / Math.max(o.dt, 1e-3); st.pm = o.move;
        st.sv = st.sv + (-st.sx * 160 - st.sv * 14 + lim(jerk, 12) * 1.6) * Math.min(o.dt, 0.033); st.sx = lim(st.sx + st.sv * Math.min(o.dt, 0.033), 0.3);
        double k = st.k.Value, F = o.tuck, C = o.crouch, mz = Math.cos(o.dir), mx = Math.sin(o.dir) * 0.65, W = o.step;
        double H = m.body.position[1]; // 지난 프레임의 몸 높이 (점프, 비행 포함): 팔이 뒤늦게 따라온다
        m.body.rotation[0] = m.body.rotation[2] = 0;
        double swing = 0, bodyY = 0;
        if (L.anim == "walk")
        {
            st.phase = st.phase + o.dt * (4 + L.step * k) * (k > 0.04 ? 1.25 : 0);
            double u = st.phase / TAU; var n = m.legNodes; bool two = n.length == 2;
            // 2족: 좌우 번갈아 / 4족: 대각선 짝 / 6족: 삼각 보행
            double[] off = two ? [0, 0.5] : n.length == 4 ? [0, 0.5, 0.5, 0] : [0, 0.5, 0.5, 0, 0, 0.5];
            swing = Math.sin(st.phase);
            // 두 발이 엇갈리는 순간 몸이 가장 높고, 발을 딛는 순간 내려앉는다
            bodyY = -Math.cos(st.phase * 2) * L.bob * k - L.bob * 0.6 * k + (1 - k) * Math.sin(o.t * 2.2) * 0.012 - C * 0.16 - Math.abs(W) * 0.07;
            n.forEach((l, i) =>
            {
                var r = l.rig;
                double c = (((u + off[i]) % 1) + 1) % 1, D = two ? 0.52 : 0.6;
                double z, up = 0, toe = 0;
                if (c < D) z = 1 - (c / D) * 2;                                         // 딛는 동안: 앞 → 뒤
                else { double q = (c - D) / (1 - D), e = q * q * (3 - 2 * q); z = -1 + e * 2; up = Math.sin(q * Math.PI); toe = Math.sin(q * Math.PI * 1.15 + 0.2) * (1 - q * 0.6); }
                double amp = r.stride * k * mz, side = z * r.stride * k * mx;   // 발은 몸이 보는 쪽이 아니라 실제로 가는 쪽으로 딛는다 (게걸음, 뒷걸음)
                double tx = r.rest[0] + (two ? r.side * (0.03 + C * 0.16) : r.rest[0] * C * 0.15) + side, ty = r.rest[1] + up * r.lift * k - bodyY, tz = r.rest[2] + z * amp + (two ? C * r.side * -0.2 + W * r.side * 0.34 : 0);
                if (F > 0) { V3 g = two ? new V3(r.side * 0.04, -0.5 - r.side * 0.05, -0.5) : new V3(r.rest[0] * 0.75, -0.22, r.rest[2] * 0.8 - 0.16); tx += (g[0] - tx) * F; ty += (g[1] - ty) * F; tz += (g[2] - tz) * F; toe += F * 0.9; }
                if (r.radial)
                {
                    l.rotation = [0, Math.atan2(tx, tz), 0];
                    V3 q = ik2(ty, Math.hypot(tx, tz), r.L1, r.L2, 1);   // [윗마디, 아랫마디, 아랫마디 절대 각도]
                    r.thigh.rotation[0] = q[0]; r.shin.rotation[0] = q[1]; r.foot.rotation[0] = -q[2];
                }
                else
                {
                    l.rotation = [0, two ? r.side * (0.1 + C * 0.25) : 0, Math.atan2(tx, -ty)];
                    V3 q = ik2(ty, tz, r.L1, r.L2, 1);
                    r.thigh.rotation[0] = q[0]; r.shin.rotation[0] = q[1]; r.foot.rotation[0] = -q[2] + toe * 0.7 * Math.max(k, F);
                }
            });
            m.body.position[1] = bodyY;
            if (two) { m.body.rotation[2] = swing * 0.035 * k; m.body.rotation[0] = st.lx * 0.5 - st.sx * 0.5; if (m.hips != null) { m.hips.rotation[1] = -swing * 0.16 * k; m.hips.rotation[2] = -swing * 0.05 * k; } }
        }
        else if (L.anim == "roll")
        {
            st.roll = st.roll + o.dt * k * 5 * (mz < 0 ? -1 : 1);
            if (m.cleats != null) m.cleats.mesh.position[2] = (((st.roll % m.cleats.gap) + m.cleats.gap) % m.cleats.gap) - m.cleats.gap / 2;
            m.body.position[1] = Math.sin(o.t * 34) * 0.012 * k + Math.sin(o.t * 26) * 0.004;
            m.body.rotation[0] = -st.sx * 0.5;                                          // 출발하면 코가 들리고 서면 숙는다
        }
        else if (L.anim == "wheel")
        {
            st.roll = (st.roll + o.dt * k * 22) % TAU;
            foreach (var l in m.legNodes) l.rotation[0] = st.roll;
            m.body.position[1] = Math.sin(o.t * 24) * 0.01 * k;
            m.body.rotation[2] = lim(st.lz * 1.8, 0.35); m.body.rotation[0] = -Math.max(0, st.sx) * 0.9;
        }
        else if (L.anim == "rotor")
        {
            // 가는 쪽으로 기체째 기울고, 날개는 속도에 맞춰 돈다
            m.body.position[1] = 0.2 + Math.sin(o.t * 2.6) * 0.05 + Math.sin(o.t * 7.3) * 0.012;
            m.body.rotation[0] = lim(st.lx * 1.7 - st.sx * 0.4, 0.42); m.body.rotation[2] = lim(st.lz * 2, 0.45);
            foreach (var q in m.rotors) q.node.rotation[1] = (q.node.rotation[1] + o.dt * q.dir * (24 + k * 12)) % TAU;
        }
        else if (L.anim == "jet")
        {
            // 떠서 기수를 숙이고 옆으로 뱅크
            m.body.position[1] = 0.24 + Math.sin(o.t * 4) * 0.05;
            m.body.rotation[0] = lim(st.lx * 1.2, 0.4); m.body.rotation[2] = lim(st.lz * 2.4, 0.6);
        }
        else
        {
            m.body.position[1] = 0.12 + Math.sin(o.t * 3) * 0.06;
            m.body.rotation[0] = st.lx * 1.2; m.body.rotation[2] = st.lz * 1.2;
        }
        // 상체: 조준 방향 + 걸음에 맞춘 비틀림. 머리는 몸이 흔들려도 조준 방향을 본다
        double tw = L.anim == "walk" && m.legNodes.length == 2 ? swing * 0.14 * k : 0;
        m.upper.rotation[1] = o.aimRel + tw; m.upper.rotation[2] = tw * 0.9; // 어깨도 걸음마다 한쪽씩 들썩인다
        m.head.rotation[1] = -tw + (1 - k) * Math.sin(o.t * 0.7) * 0.1; m.head.rotation[0] = (1 - k) * Math.sin(o.t * 1.1) * 0.03 + st.sx * 0.3;
        poseArms(m, st, o, swing, k, F, H, L.anim);
    }

    /**
     * 팔: 손이 갈 자리를 정하면 어깨와 팔꿈치는 ik2 가 푼다
     *  걸음: 앞으로 나온 손은 올라가고 뒤로 간 손은 내려간다. 바퀴, 궤도, 비행 다리는 걸음이 없어서 떨림과 흔들림으로 대신한다
     *  출렁임: 몸이 오르내리면 팔은 용수철처럼 한 박자 늦게 따라온다
     *  쉴 때는 무기를 늘어뜨리고, o.since(slot)(마지막으로 쏜 뒤 초)이 짧거나 o.arms 가 있으면 들어 올려 겨눈다
     */
    static void poseArms(Mech m, MechAnim st, MechPose o, double swing, double k, double F, double H, string anim)
    {
        if (m.arms.length == 0) return;
        static double lim(double v, double a) => Math.max(-a, Math.min(a, v)); double dt = Math.min(o.dt, 0.033), t = o.t;
        if (st.ah == null || Math.abs(H - st.ah.Value) > 0.6) { st.ah = H; st.av = 0; }
        st.av += ((H - st.ah.Value) * 190 - st.av * 11) * dt; st.ah += st.av * dt;
        double off = lim(st.ah.Value - H, 0.13); bool walk = anim == "walk"; double rate = anim == "roll" ? 6.5 : anim == "wheel" ? 7.5 : 3.1;
        foreach (var a in m.arms)
        {
            Node S = m.slotNodes[a.slot]; var si = m.slotInfo[a.slot]; var q = o.arms?[a.slot]; double yw = q?.yaw ?? 0; string rk = a.slot;
            double hot = q != null || (o.since != null && o.since(a.slot) < 0.7) ? 1 : 0;
            double r = (st.r[rk] ?? hot) + (hot - (st.r[rk] ?? hot)) * (1 - Math.exp(-(hot != 0 ? 22 : 4) * o.dt)); st.r[rk] = r;
            double calm = 1 - r * 0.65, rest = 1 - r;                                  // 겨누는 동안은 덜 흔들린다
            double g = walk ? swing * a.side * k * (m.legNodes.length == 2 ? 1 : 0.7) : Math.sin(t * rate + a.side * 1.3) * (0.22 + 0.4 * k);
            double breath = Math.sin(t * 2.1 + a.side * 0.5) * (1 - k * 0.7) * calm;
            double kick = si != null ? si.inner.position[2] : 0, up = si != null ? Math.min(0.45, Math.max(0, -kick)) : 0;
            double py = a.home[1] + off * (0.5 + 0.5 * calm) + breath * 0.04 + F * 0.05 + (q?.lift ?? 0), pz = a.home[2] + (q?.reach ?? 0) - st.sx * 0.3 - F * 0.12, pitch;
            if (si != null)
            {
                py += (g * 0.16 + Math.abs(g) * 0.05) * calm + r * 0.07 + up * 0.3; pz += g * 0.3 * calm + r * 0.05;
                pitch = -g * 0.42 * calm - off * 1.6 * calm - breath * 0.07 + rest * 0.2 - up * 0.8;
                if (q?.flat == true) pitch *= 1 - r; else if (q != null) pitch -= q.lift * 1.1;
            }
            else
            {
                py += Math.max(0, g) * 0.32 + Math.abs(g) * 0.04; pz += g * 0.44;
                pitch = -g * 0.95 + 0.1 - off * 2 - (q?.lift ?? 0);
            }
            // 어깨에서 손까지: 팔 길이를 넘으면 당겨서 손이 팔에서 떨어지지 않게
            double y = py + 0.02 - a.y, z = pz - 0.04;
            double d = Math.hypot(y, z), max = (a.L1 + a.L2) * 0.99;
            if (d > max) { y *= max / d; z *= max / d; py = y - 0.02 + a.y; pz = z + 0.04; }
            double ab = a.side * (0.02 + Math.abs(g) * 0.05 + Math.abs(off) * 0.5 + breath * 0.02);   // 겨드랑이가 살짝 벌어진다
            S.position[0] = a.home[0] + Math.sin(yw) * pz - Math.sin(ab) * y; S.position[1] = py; S.position[2] = Math.cos(yw) * pz;
            S.rotation[1] = a.node.rotation[1] = yw; S.rotation[0] = pitch;
            V3 xe = ik2(y, z + kick * 0.8, a.L1, a.L2, -1);
            a.up.rotation[0] = xe[0]; a.fore.rotation[0] = xe[1]; a.node.rotation[2] = a.side * 0.05 + ab;
            if (a.slot == "armL" && m.shield != null) foreach (var (n, p0) in m.shield) n.position = [p0[0] + S.position[0] - a.home[0], p0[1] + py - a.home[1], p0[2] + S.position[2] - a.home[2]];
        }
    }

    /** 무기의 움직이는 부분: firing(slot) = 마지막으로 쏜 뒤 지난 시간(초) */
    public static void animateWeapons(Mech m, double t, double dt, Func<string, double> since)
    {
        // 전차 포신: 팔 무기를 쏠 때 뒤로 밀렸다 천천히 돌아온다 (연사 무기는 0.4초마다)
        if (m.gun != null)
        {
            m.gunK = Math.max(0, m.gunK - dt * 2.5);
            if (m.gunK == 0 && new[] { "armR", "armL" }.some((s) => m.slotInfo[s] != null && since(s) < 0.08)) m.gunK = 1;
            m.gun.position[2] = -m.gunK * m.gunK * 0.26;
        }
        foreach (var (slot, si) in m.slotInfo)
        {
            if (si.moving == null || si.moving.length == 0) continue;
            double s = since(slot); bool hot = s < 0.22; double rec = Math.max(0, 1 - s / 0.28), rr = rec * rec;
            foreach (var mv in si.moving)
            {
                var q = mv.part; var n = mv.node;
                if (!string.IsNullOrEmpty(q.spin)) { double goal = hot ? q.fire : q.idle; mv.v += (goal - mv.v) * (1 - Math.exp(-(hot ? 18 : 2.6) * dt)); n.rotation[q.spin == "x" ? 0 : q.spin == "y" ? 1 : 2] = mv.a = (mv.a + mv.v * dt) % (Math.PI * 2); }
                if (q.slide != 0) n.position[2] = q.pos[2] - rr * q.slide;
                if (q.recoilY != 0) n.position[1] = q.pos[1] - rr * q.recoilY;
                if (q.bob != 0) n.position[1] = q.pos[1] + Math.sin(t * 3) * q.bob - (q.drop != 0 ? rr * q.drop : 0);
                if (q.scan != 0) n.rotation[1] = hot ? 0 : Math.sin(t * 1.3) * q.scan;
            }
        }
    }
}
