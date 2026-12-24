// 메카 부품 표와 조립 결과의 자료형. 원본 game/parts.js 에서는 즉석 객체였던 것들 (parts.js / mechgeo.js 이식의 일부)
namespace MechaScrap;

/// 능력치 보정 { hp, armor, speedMul, ... }. 없는 값은 0 (원본의 `F.hp || 0`, `F.speedMul || 1` 자리는 x != 0 ? x : 1)
public class Mods { public double hp, armor, speedMul, dashCdMul, dmgMul, crit, magnetMul; }

/// 다리/프레임/머리 표의 공통 부분 (격납고 표시용)
public class PartDef { public string name, tag, desc; }

public class LegStats { public double maxHp, speed, accel; public int dashCharges; public double dashCd, armor, dashSpeed, ram, knockResist; }
/// LEGS 항목. anim: walk / roll / wheel / hover / jet / rotor, upperY 가 없으면 0.1
public class LegDef : PartDef { public double hip; public string anim; public double step, swing, bob; public double? upperY; public LegStats stats; }
/// FRAMES 항목. slots: 무기 장착 위치, hatch: 머리 자리와 크기 [y, z, 배율], off: 모듈별 위치 보정, fist: null / pylon / sponson / pod
public class FrameDef : PartDef { public Mods mods = new(); public double headY; public double? chestZ; public string fist; public double sink; public V3? hatch; public Obj<V3> off; public Obj<V3> slots; }
public class HeadDef : PartDef { public Mods mods = new(); }
/// MODULES 항목. fx(n, l) → [[아이콘, 짧은 값], ...], desc(l) → 설명
public class ModuleDef { public string name, tag; public int max; public bool salvage; public Func<int, int, List<string[]>> fx; public Func<int, string> desc; }

/// { geo, glow, glowColor, gun } : moduleGeo / headGeo / frameExtra 의 결과
public class PartGeo : GeoPair { public V3? glowColor; public Geometry gun; }

/// 다리 관절 치수 (mechgeo.js LEG_RIG)
public class LegRigDef { public double L1, L2, ankleY, z, stride, lift; public bool radial; }
/// 팔 치수 (mechgeo.js ARM_RIG)
public class ArmRigDef { public double y, w; public bool ball, blade; }
/// 관절 다리 하나 (Node.rig): 마디 노드 + LEG_RIG 값
public class LegRig { public Node thigh, shin, foot; public V3 rest; public double side; public double L1, L2, ankleY, z, stride, lift; public bool radial; }
/// legNodes 의 원소. 바퀴는 rig 가 null
public class LegNode(string name = "") : Node(name) { public LegRig rig; }

/// 쿼드로터 날개 { node, dir }
public class MechRotor { public Node node; public double dir; }
/// 궤도 미끄럼판 [메시, 간격]
public class MechCleats { public Mesh mesh; public double gap; }
/// 팔 하나
public class MechArm { public string slot; public double side; public Node node, up, fore; public double L1, L2; public V3 home; public double y; }
/// 무기의 움직이는 부분: 원본 { ...part, node, gl, v, a }
public class MovingPart { public WeaponPart part; public Node node; public Mesh gl; public double v, a; }
/// slotInfo 의 원소. y0 은 player.js 가 처음 쓸 때 채운다
public class SlotInfo { public Node node, inner; public V3 muzzle; public Mesh blade; public double @base; public List<MovingPart> moving = []; public double? y0; }

/// buildMech 의 결과
public class Mech
{
    public List<(Mesh node, V3 p0)> shield = [];   // 왼팔 방패 메시와 쉬는 자리
    public Node root, body, upper, head, hips;     // hips 는 2족만
    public List<LegNode> legNodes = [];
    public MechCleats cleats;                      // 궤도 다리만 (없으면 null)
    public List<MechRotor> rotors = [];
    public Mesh gun;                               // 전차 쌍포신 (없으면 null)
    public double gunK;                            // 포신 반동 0~1 (animateWeapons)
    public List<MechArm> arms = [];
    public Obj<Node> slotNodes = new();
    public Obj<SlotInfo> slotInfo = new();         // 무기가 달린 슬롯만. 없으면 null
    public List<Mesh> meshes = [], glows = [];
    public Mesh bubble;                            // 실드 모듈의 방울 (없으면 null)
    public double hip;
    public Paint paint;
    public string legs;
    /// 총구의 월드 위치 (root.updateWorld 뒤에)
    public V3 muzzle(string slot)
    {
        var si = slotInfo[slot];
        if (si == null) return upper.worldPosition();
        var m = si.inner.world; var p = si.muzzle;
        return [m.m0 * p.x + m.m4 * p.y + m.m8 * p.z + m.m12, m.m1 * p.x + m.m5 * p.y + m.m9 * p.z + m.m13, m.m2 * p.x + m.m6 * p.y + m.m10 * p.z + m.m14];
    }
}

/// 기체별 애니메이션 상태 { phase, k, ... } (animateMech 의 st). 새로 만들면 원본의 { phase: 0 } 과 같다
public class MechAnim
{
    public double phase, lx, lz, sv, sx, roll, av;
    public double? k, pm, ah;
    public Obj<double?> r = new();                 // 원본의 st['r' + slot]: 겨누는 정도 0~1
}
/// 팔 자세 { yaw 어깨 돌림, reach 뻗기, lift 들기, flat 칼 각도는 따로 정함 }
public class ArmPose { public double yaw, reach, lift; public bool flat; }
/// animateMech 의 o
public class MechPose
{
    public double move, dt, t; public string legs; public double aimRel;
    public double[] lean;                          // [앞, 옆]. null 이면 [0, 0]
    public double tuck, crouch, dir, step;
    public Obj<ArmPose> arms;                      // 슬롯 → 자세 (없거나 null 이면 평소 자세)
    public Func<string, double> since;             // 마지막으로 쏜 뒤 초
}
