// 무기 정의 + 발사 로직 + 투사체 관리 (모든 탄은 InstancedMesh로 한 번에 그림). game/weapons.js 이식
//
//  새 무기 추가:
//   1) Parts.cs WEAPON_MODELS 에 외형 함수 추가
//   2) 아래 WEAPONS 에 { name, prefer, levels:[...] } 추가 + fire() 에 발사 분기
//   3) Upgrades.cs 는 WEAPONS 를 자동으로 읽어서 카드에 넣는다
//  starter: 격납고에서 고르는 시작 무기. 런 중 카드에는 내가 고른 시작 무기만 나온다 (강화/진화용)
//  prefer: arm(직접 조작) / shoulder / hip / back (자동 사격)
using static MechaScrap.MathUtil;
using static MechaScrap.Vfxgeo;
using static MechaScrap.Weapons;

namespace MechaScrap;

/// 무기 레벨 하나의 수치. 원본에서 없던 항목(undefined)은 0 / false / null (원본도 전부 `|| 기본값` 이나 참/거짓으로만 본다)
public class WeaponStats
{
    public double dmg, cd, count, pierce, pellets, boom, aoe, width, fan, radius, arc, cone, burn, far, reach, stun, blades, spin, big, chains, jump, forks,
        size, waves, dur, pop, crit, beams, len, bomblets, shells, march, bounce, bits;
    public bool @double, wave, ring2, chain;
    public string up;               // 그 레벨로 올릴 때 카드 설명
    /// L[k] : chips.js weaponChips 가 이름으로 읽는다
    public double this[string k] => k switch
    {
        "dmg" => dmg, "cd" => cd, "count" => count, "pierce" => pierce, "pellets" => pellets, "boom" => boom, "aoe" => aoe, "width" => width, "fan" => fan, "radius" => radius, "arc" => arc,
        "cone" => cone, "burn" => burn, "far" => far, "reach" => reach, "stun" => stun, "blades" => blades, "spin" => spin, "big" => big, "chains" => chains, "jump" => jump, "forks" => forks,
        "size" => size, "waves" => waves, "dur" => dur, "pop" => pop, "crit" => crit, "beams" => beams, "len" => len, "bomblets" => bomblets, "shells" => shells, "march" => march,
        "bounce" => bounce, "bits" => bits, _ => 0,
    };
}
/// 무기 하나 (WEAPONS 표)
public class WeaponDef
{
    public V3 color; public string name, tag, prefer, desc; public bool starter, passive, salvage; public WeaponStats[] levels; public double range;
}
/// 무기 진화 (EVOLUTIONS 표)
public class EvolutionDef { public string need, name, tag, desc; public WeaponStats stats; }
/// 장착 위치별 사격 방향 (ARCS 표)
public class ArcDef { public string name; public double half, rangeMul, dmg; }

/// 장착한 무기의 전투 중 상태. 맨주먹 휘두르기(WeaponSystem.fistSwing)도 이 클래스를 쓴다
public partial class WeaponInst
{
    public double cd, kick, pump;           // 재장전, 반동, 펌프 동작
    public double? swing;                   // 휘두르는 중이면 지난 시간 (끝나면 null)
    public double swingYaw, swingArc, swingR, dir, T, thick; public bool fist, fin; public V3? col;
    public double again, againD;            // 이중 채찍의 되돌이
    public double trackYaw; public double? trackT, fireT, ocT; // 언제 조준/발사/가속했나 (game.time). null = 아직 없음 (원본 `?? -9`)
    public double sw;                       // 포신이 돌아간 각 (Player.cs swivel)
    public double ang;                      // 톱날, 포탑 각도
    public double echo, echoYaw; public bool echoing; // 레일건 두 번째 빔
    public Smear smear;                     // 지금 늘리고 있는 잔상
}

public static partial class Weapons
{
    // levels[i] = 레벨 i+1 의 수치. up = 그 레벨로 올릴 때 카드 설명
    public static readonly Obj<WeaponDef> WEAPONS = new() {
      ["mg"] = new() {
        color = [1, 0.85, 0.3], name = "머신건", tag = "MG", starter = true, prefer = "arm", desc = "누르고 있으면 연사. 특수기: 부채꼴 탄막.",
        levels = [
          new() { dmg = 10, cd = 0.16, count = 1, pierce = 0 },
          new() { dmg = 12, cd = 0.15, count = 1, pierce = 0, up = "피해 +30%" },
          new() { dmg = 11, cd = 0.14, count = 2, pierce = 0, up = "총열 2개 (탄 2발)" },
          new() { dmg = 13, cd = 0.12, count = 2, pierce = 0, up = "피해, 연사 증가" },
          new() { dmg = 13, cd = 0.1, count = 3, pierce = 1, up = "탄 3발 + 관통" },
        ],
        range = 13,
      },
      ["shotgun"] = new() {
        color = [1, 0.55, 0.2], name = "샷건", tag = "SG", starter = true, prefer = "arm", desc = "근거리 산탄, 강한 넉백. 특수기: 슬러그 폭발.",
        levels = [
          new() { dmg = 12, cd = 0.95, pellets = 6 },
          new() { dmg = 14, cd = 0.9, pellets = 7, up = "산탄 +1, 피해 증가" },
          new() { dmg = 16, cd = 0.82, pellets = 8, up = "산탄 +1, 재장전 단축" },
          new() { dmg = 18, cd = 0.72, pellets = 10, up = "산탄 +2" },
          new() { dmg = 21, cd = 0.62, pellets = 12, up = "이중 장전 (산탄 12)" },
        ],
        range = 7.5,
      },
      ["missile"] = new() {
        color = [1, 0.42, 0.25], name = "미사일 포드", tag = "MSL", starter = true, prefer = "shoulder", desc = "어깨에 달려 자동으로 유도 미사일 발사.",
        levels = [
          new() { dmg = 16, cd = 1.7, count = 2, aoe = 1.8 },
          new() { dmg = 20, cd = 1.55, count = 2, aoe = 2.0, up = "피해, 폭발 범위 증가" },
          new() { dmg = 21, cd = 1.5, count = 3, aoe = 2.1, up = "미사일 +1" },
          new() { dmg = 25, cd = 1.4, count = 4, aoe = 2.3, up = "미사일 +1, 피해 증가" },
          new() { dmg = 28, cd = 1.3, count = 6, aoe = 2.7, up = "일제 사격 (6발)" },
        ],
        range = 17,
      },
      ["laser"] = new() {
        color = [0.45, 1, 1], name = "빔 라이플", tag = "BEAM", starter = true, prefer = "arm", desc = "모든 적을 관통하는 빔. 특수기: 메가 빔.",
        levels = [
          new() { dmg = 58, cd = 2.2, width = 0.55 },
          new() { dmg = 72, cd = 2.0, width = 0.65, up = "피해 증가, 빔 굵기 +" },
          new() { dmg = 90, cd = 1.8, width = 0.75, up = "충전 시간 단축" },
          new() { dmg = 110, cd = 1.6, width = 0.9, up = "피해 증가, 빔 굵기 +" },
          new() { dmg = 135, cd = 1.35, width = 1.1, up = "메가 빔 (최대 출력)" },
        ],
        range = 18,
      },
      ["saber"] = new() {
        color = [0.5, 0.72, 1], name = "빔 블레이드", tag = "SABER", starter = true, prefer = "arm", desc = "3단 콤보 베기, 마지막 타격이 적을 띄운다. 특수기: 회전 베기.",
        levels = [
          new() { dmg = 24, cd = 1.1, radius = 2.7, arc = 2.6 },
          new() { dmg = 30, cd = 1.0, radius = 2.9, arc = 2.8, up = "피해 증가, 범위 +" },
          new() { dmg = 36, cd = 0.92, radius = 3.1, arc = 3.2, up = "휘두르는 각도 증가" },
          new() { dmg = 42, cd = 0.85, radius = 3.3, arc = 3.6, up = "피해, 범위 증가" },
          new() { dmg = 50, cd = 0.75, radius = 3.7, arc = 6.3, up = "회전 베기 (360°)" },
        ],
        range = 3.4,
      },
      ["flamer"] = new() {
        color = [1, 0.5, 0.12], name = "화염 방사기", tag = "FLAME", starter = true, prefer = "arm", desc = "누르고 있으면 부채꼴로 불길을 뿜는다. 불붙은 적은 계속 탄다. 특수기: 화염 폭풍.",
        levels = [
          new() { dmg = 5, cd = 0.1, cone = 0.75, burn = 6 },
          new() { dmg = 6, cd = 0.1, cone = 0.8, burn = 8, up = "피해, 화상 증가" },
          new() { dmg = 7, cd = 0.09, cone = 0.9, burn = 9, up = "불길 폭 +" },
          new() { dmg = 9, cd = 0.085, cone = 0.95, burn = 12, up = "피해, 화상 증가" },
          new() { dmg = 11, cd = 0.08, cone = 1.1, burn = 15, far = 1.2, up = "고압 노즐 (불길 폭, 사거리 +)" },
        ],
        range = 6,
      },
      ["rod"] = new() {
        color = [1, 0.65, 0.2], name = "전열 채찍", tag = "ROD", starter = true, prefer = "arm", desc = "중거리를 휩쓰는 채찍. 맞은 적을 끌어당긴다. 특수기: 회전 채찍.",
        levels = [
          new() { dmg = 17, cd = 0.7, reach = 6, arc = 1.3 },
          new() { dmg = 21, cd = 0.65, reach = 6.4, arc = 1.4, up = "피해 증가, 길이 +" },
          new() { dmg = 25, cd = 0.6, reach = 6.8, arc = 1.6, up = "휘두르는 각도 증가" },
          new() { dmg = 30, cd = 0.55, reach = 7.2, arc = 1.8, up = "피해, 길이 증가" },
          new() { dmg = 36, cd = 0.5, reach = 7.8, arc = 2.1, @double = true, up = "이중 채찍 (왕복 2회)" },
        ],
        range = 7,
      },
    
      // ===== 런 무기: 레벨업 카드로만 얻는다. 전부 자동 사격 =====
      //  passive: 쿨다운 없이 계속 도는 무기 (auto() 에서 건너뜀)
      ["saw"] = new() {
        color = [0.85, 0.9, 1], name = "회전 톱날", tag = "SAW", prefer = "hip", passive = true, desc = "톱날이 기체 주위를 돌며 닿는 적을 갈아버린다.",
        levels = [
          new() { dmg = 10, blades = 2, radius = 2.4, spin = 3.2 },
          new() { dmg = 13, blades = 2, radius = 2.6, spin = 3.4, up = "피해 증가, 회전 반경 +" },
          new() { dmg = 14, blades = 3, radius = 2.7, spin = 3.6, up = "톱날 +1" },
          new() { dmg = 18, blades = 4, radius = 2.9, spin = 3.9, up = "톱날 +1, 피해 증가" },
          new() { dmg = 22, blades = 5, radius = 3.2, spin = 4.3, up = "톱날 5개 (반경, 회전 증가)" },
        ],
        range = 4,
      },
      ["tesla"] = new() {
        color = [0.55, 0.85, 1], name = "테슬라 코일", tag = "TESLA", prefer = "shoulder", desc = "번개가 적에서 적으로 튀며 연쇄 감전시킨다.",
        levels = [
          new() { dmg = 26, cd = 1.4, chains = 3, jump = 4 },
          new() { dmg = 32, cd = 1.3, chains = 4, jump = 4.2, up = "피해 증가, 연쇄 +1" },
          new() { dmg = 38, cd = 1.2, chains = 5, jump = 4.5, up = "연쇄 +1, 충전 단축" },
          new() { dmg = 46, cd = 1.1, chains = 6, jump = 4.8, up = "피해 증가, 연쇄 +1" },
          new() { dmg = 55, cd = 0.9, chains = 8, jump = 5.2, up = "과부하 (연쇄 8회)" },
        ],
        range = 10,
      },
      ["mine"] = new() {
        color = [1, 0.72, 0.25], name = "지뢰 살포기", tag = "MINE", prefer = "hip", desc = "주위에 지뢰를 뿌린다. 적이 밟으면 폭발.",
        levels = [
          new() { dmg = 30, cd = 2.2, count = 1, aoe = 2.2 },
          new() { dmg = 36, cd = 2.0, count = 2, aoe = 2.3, up = "지뢰 +1" },
          new() { dmg = 44, cd = 1.9, count = 2, aoe = 2.6, up = "피해, 폭발 범위 증가" },
          new() { dmg = 50, cd = 1.7, count = 3, aoe = 2.8, up = "지뢰 +1" },
          new() { dmg = 62, cd = 1.5, count = 4, aoe = 3.2, up = "살포량 증가 (4개)" },
        ],
        range = 12,
      },
      ["disc"] = new() {
        color = [0.4, 1, 0.9], name = "부메랑 디스크", tag = "DISC", prefer = "shoulder", desc = "날아갔다 돌아오는 원반. 오가는 길의 적을 모두 벤다.",
        levels = [
          new() { dmg = 14, cd = 1.6, count = 1, size = 1 },
          new() { dmg = 18, cd = 1.5, count = 1, size = 1.15, up = "피해 증가, 크기 +" },
          new() { dmg = 20, cd = 1.4, count = 2, size = 1.15, up = "디스크 +1" },
          new() { dmg = 25, cd = 1.3, count = 2, size = 1.3, up = "피해 증가, 크기 +" },
          new() { dmg = 30, cd = 1.1, count = 3, size = 1.45, up = "디스크 3개" },
        ],
        range = 11,
      },
      ["stomp"] = new() {
        color = [1, 0.8, 0.45], name = "충격파 발생기", tag = "QUAKE", prefer = "hip", desc = "땅을 내려찍어 주위의 적을 날려 보낸다.",
        levels = [
          new() { dmg = 22, cd = 2.6, radius = 3.6, waves = 1 },
          new() { dmg = 28, cd = 2.4, radius = 3.9, waves = 1, up = "피해 증가, 범위 +" },
          new() { dmg = 34, cd = 2.2, radius = 4.3, waves = 1, up = "범위 +, 재충전 단축" },
          new() { dmg = 42, cd = 2.0, radius = 4.7, waves = 1, up = "피해, 범위 증가" },
          new() { dmg = 52, cd = 1.7, radius = 5.2, waves = 2, up = "이중 충격파" },
        ],
        range = 5,
      },
      ["gravity"] = new() {
        color = [0.75, 0.45, 1], name = "중력 우물", tag = "GRAV", prefer = "back", desc = "적이 몰린 곳에 중력장을 열어 빨아들이며 짓누른다.",
        levels = [
          new() { dmg = 14, cd = 5.5, radius = 3.2, dur = 2.5 },
          new() { dmg = 18, cd = 5.2, radius = 3.4, dur = 2.7, up = "피해 증가" },
          new() { dmg = 22, cd = 4.8, radius = 3.8, dur = 3.0, up = "범위, 지속 시간 증가" },
          new() { dmg = 27, cd = 4.4, radius = 4.1, dur = 3.2, up = "피해 증가, 재충전 단축" },
          new() { dmg = 34, cd = 3.8, radius = 4.6, dur = 3.6, pop = 4, up = "붕괴: 끝날 때 대폭발" },
        ],
        range = 13,
      },
      ["gauss"] = new() {
        color = [1, 0.88, 0.35], name = "가우스 캐논", tag = "GAUSS", prefer = "shoulder", desc = "가장 튼튼한 적을 노려 방 끝까지 꿰뚫는 탄을 쏜다.",
        levels = [
          new() { dmg = 67, cd = 3.2, width = 0.45 },
          new() { dmg = 83, cd = 3.0, width = 0.5, up = "피해 증가" },
          new() { dmg = 102, cd = 2.8, width = 0.55, up = "충전 단축, 피해 증가" },
          new() { dmg = 125, cd = 2.5, width = 0.65, up = "피해 증가, 탄 굵기 +" },
          new() { dmg = 160, cd = 2.2, width = 0.75, crit = 0.3, up = "치명타 확률 +30%" },
        ],
        range = 22,
      },
      ["turret"] = new() {
        color = [0.4, 1, 0.55], name = "회전 레이저 포탑", tag = "TURRET", prefer = "back", passive = true, desc = "등의 포탑이 빔을 켠 채 빙글빙글 돈다.",
        levels = [
          new() { dmg = 12, beams = 1, len = 5, spin = 3 },
          new() { dmg = 15, beams = 1, len = 5.5, spin = 3.2, up = "피해 증가, 길이 +" },
          new() { dmg = 16, beams = 2, len = 5.5, spin = 3.2, up = "빔 +1 (반대쪽)" },
          new() { dmg = 21, beams = 2, len = 6.2, spin = 3.4, up = "피해, 길이 증가" },
          new() { dmg = 26, beams = 3, len = 7, spin = 3.6, up = "빔 3줄" },
        ],
        range = 7,
      },
      ["cluster"] = new() {
        color = [1, 0.5, 0.3], name = "집속탄 박격포", tag = "CLUSTER", prefer = "shoulder", desc = "포탄을 높이 쏘아 올린다. 떨어지면 자탄이 흩어져 연달아 터진다.",
        levels = [
          new() { dmg = 18, cd = 2.6, bomblets = 4, aoe = 1.6, shells = 1 },
          new() { dmg = 21, cd = 2.4, bomblets = 5, aoe = 1.7, shells = 1, up = "피해 증가, 자탄 +1" },
          new() { dmg = 22, cd = 2.2, bomblets = 6, aoe = 1.9, shells = 1, up = "자탄 +1, 범위 증가" },
          new() { dmg = 25, cd = 2.0, bomblets = 8, aoe = 2.0, shells = 1, up = "자탄 +2" },
          new() { dmg = 27, cd = 1.7, bomblets = 9, aoe = 2.2, shells = 2, up = "이중 포격 (포탄 2발)" },
        ],
        range = 15,
      },
      ["ricochet"] = new() {
        color = [0.75, 1, 0.45], name = "도탄 리볼버", tag = "BOUNCE", prefer = "hip", desc = "맞으면 다음 적에게 튕겨 가는 탄. 튕길 때마다 강해진다.",
        levels = [
          new() { dmg = 12, cd = 0.9, count = 1, bounce = 3 },
          new() { dmg = 14, cd = 0.85, count = 1, bounce = 4, up = "피해 증가, 도탄 +1" },
          new() { dmg = 15, cd = 0.8, count = 2, bounce = 4, up = "탄 +1" },
          new() { dmg = 17, cd = 0.75, count = 2, bounce = 6, up = "도탄 +2, 피해 증가" },
          new() { dmg = 19, cd = 0.6, count = 3, bounce = 7, up = "탄 3발, 도탄 +1" },
        ],
        range = 11,
      },
      ["harpoon"] = new() {
        color = [1, 0.45, 0.6], name = "작살포", tag = "HARPOON", prefer = "shoulder", desc = "사슬 달린 작살. 줄지은 적을 꿰고, 한꺼번에 끌고 돌아온다.",
        levels = [
          new() { dmg = 30, cd = 2.2, count = 1, reach = 9 },
          new() { dmg = 38, cd = 2.0, count = 1, reach = 10, up = "피해 증가, 사슬 길이 +" },
          new() { dmg = 42, cd = 1.9, count = 2, reach = 10, up = "작살 +1" },
          new() { dmg = 52, cd = 1.7, count = 2, reach = 11.5, up = "피해, 사슬 길이 증가" },
          new() { dmg = 62, cd = 1.5, count = 3, reach = 12.5, up = "작살 3발" },
        ],
        range = 11,
      },
      ["frost"] = new() {
        color = [0.6, 0.9, 1], name = "빙결포", tag = "FROST", prefer = "back", desc = "터지면 주위를 얼린다. 언 적은 멈추고 피해를 40% 더 받는다.",
        levels = [
          new() { dmg = 16, cd = 2.8, count = 1, aoe = 2.2, dur = 1.2 },
          new() { dmg = 20, cd = 2.6, count = 1, aoe = 2.5, dur = 1.4, up = "범위, 빙결 시간 증가" },
          new() { dmg = 24, cd = 2.4, count = 2, aoe = 2.5, dur = 1.5, up = "얼음 포탄 +1" },
          new() { dmg = 30, cd = 2.2, count = 2, aoe = 2.8, dur = 1.8, up = "피해, 범위 증가" },
          new() { dmg = 38, cd = 1.9, count = 3, aoe = 3.1, dur = 2.0, up = "얼음 포탄 3발" },
        ],
        range = 12,
      },
      ["drill"] = new() {
        color = [1, 0.7, 0.3], name = "드릴 토피도", tag = "DRILL", prefer = "hip", desc = "땅을 파고 달리는 드릴. 적을 파고들며 계속 갈아 댄다.",
        levels = [
          new() { dmg = 9, cd = 3.4, count = 1, size = 1, dur = 2.2 },
          new() { dmg = 10, cd = 3.2, count = 1, size = 1.15, dur = 2.5, up = "피해, 크기 증가" },
          new() { dmg = 11, cd = 3.0, count = 2, size = 1.15, dur = 2.5, up = "드릴 +1" },
          new() { dmg = 13, cd = 2.7, count = 2, size = 1.3, dur = 2.9, up = "피해, 지속 시간 증가" },
          new() { dmg = 15, cd = 2.4, count = 3, size = 1.45, dur = 3.2, up = "드릴 3기" },
        ],
        range = 13,
      },
      // 노획 무기: 카드로는 안 나오고 적에게서 뜯어내야 얻는다
      ["cannon"] = new() {
        color = [1, 0.62, 0.25], name = "전차 포신", tag = "CANNON", prefer = "shoulder", salvage = true, desc = "경전차에서 뜯어낸 포. 어깨에서 자동으로 폭발탄을 쏜다.",
        levels = [
          new() { dmg = 38, cd = 1.7, aoe = 1.8 },
          new() { dmg = 46, cd = 1.55, aoe = 2.0, up = "피해, 폭발 범위 증가" },
          new() { dmg = 54, cd = 1.4, aoe = 2.2, up = "장전 단축" },
          new() { dmg = 64, cd = 1.25, aoe = 2.5, up = "피해, 폭발 범위 증가" },
          new() { dmg = 80, cd = 1.05, aoe = 2.9, up = "중포탄 (최대 출력)" },
        ],
        range = 15,
      },
      ["funnel"] = new() {
        color = [0.45, 1, 0.95], name = "호위 비트", tag = "BIT", prefer = "back", desc = "등에서 나온 비트가 주위를 돌며 자동 사격.",
        levels = [
          new() { dmg = 11, cd = 0.95, bits = 2 },
          new() { dmg = 13, cd = 0.9, bits = 3, up = "비트 +1" },
          new() { dmg = 15, cd = 0.85, bits = 3, up = "피해, 연사 증가" },
          new() { dmg = 17, cd = 0.8, bits = 4, up = "비트 +1" },
          new() { dmg = 21, cd = 0.7, bits = 6, up = "비트 6기 편대" },
        ],
        range = 12,
      },
    };
    public const int MAX_LEVEL = 5;

    // ---- 무기 진화: 최대 레벨 무기 + 특정 몸통 부품 → 상위 무기 ----
    public static readonly Obj<EvolutionDef> EVOLUTIONS = new() {
      ["mg"] =      new() { need = "reactor", name = "개틀링 포대", tag = "GATLING", desc = "총열 4개가 쉬지 않고 돈다. 관통 2.", stats = new() { dmg = 15, cd = 0.055, count = 4, pierce = 2 } },
      ["shotgun"] = new() { need = "armor", name = "드래곤 브레스", tag = "DRAGON", desc = "산탄 하나하나가 작은 폭발을 일으킨다.", stats = new() { dmg = 24, cd = 0.5, pellets = 14, boom = 1.1 } },
      ["missile"] = new() { need = "antenna", name = "스웜 미사일", tag = "SWARM", desc = "미사일 10발 일제 사격, 폭발 범위 대폭 증가.", stats = new() { dmg = 32, cd = 1.0, count = 10, aoe = 3.1 } },
      ["laser"] =   new() { need = "booster", name = "하이퍼 빔", tag = "HYPER", desc = "빔 3줄을 부채꼴로 쏜다.", stats = new() { dmg = 155, cd = 1.05, width = 1.5, fan = 3 } },
      ["saber"] =   new() { need = "shield", name = "광자 대검", tag = "PHOTON", desc = "거대한 칼날, 휘두를 때마다 참격파가 날아간다.", stats = new() { dmg = 66, cd = 0.6, radius = 5.0, arc = 6.3, wave = true } },
      ["funnel"] =  new() { need = "reactor", name = "비트 폭풍", tag = "STORM", desc = "비트 8기가 폭풍처럼 쏟아붓는다.", stats = new() { dmg = 25, cd = 0.32, bits = 8 } },
      ["flamer"] =  new() { need = "reactor", name = "지옥불", tag = "INFERNO", desc = "푸른 불길이 두 배 멀리 뻗고, 화상이 훨씬 오래 탄다.", stats = new() { dmg = 17, cd = 0.065, cone = 1.3, burn = 26, far = 1.7 } },
      ["rod"] =     new() { need = "antenna", name = "뇌룡 채찍", tag = "THUNDER", desc = "길이 10, 왕복 2회. 맞은 적을 감전시켜 멈춘다.", stats = new() { dmg = 60, cd = 0.42, reach = 10, arc = 2.5, @double = true, stun = 0.7 } },
      ["saw"] =     new() { need = "armor", name = "분쇄 톱니", tag = "GRINDER", desc = "거대한 톱날 8개가 두 겹으로 돈다.", stats = new() { dmg = 34, blades = 8, radius = 3.8, spin = 5, big = 1.5, ring2 = true } },
      ["tesla"] =   new() { need = "antenna", name = "뇌신 코일", tag = "ZEUS", desc = "번개 두 줄기가 14번씩 튀며 적을 굳힌다.", stats = new() { dmg = 72, cd = 0.7, chains = 14, jump = 6, forks = 2, stun = 0.6 } },
      ["mine"] =    new() { need = "booster", name = "연쇄 지뢰원", tag = "FIELD", desc = "지뢰 6개씩 살포. 하나가 터지면 주변 지뢰도 따라 터진다.", stats = new() { dmg = 85, cd = 1.1, count = 6, aoe = 3.4, chain = true } },
      ["disc"] =    new() { need = "shield", name = "광륜", tag = "HALO", desc = "빛나는 대형 원반 4개를 던진다.", stats = new() { dmg = 46, cd = 0.8, count = 4, size = 1.9 } },
      ["stomp"] =   new() { need = "armor", name = "지진 발생기", tag = "TREMOR", desc = "충격파 3겹이 연달아 퍼지며 적을 띄운다.", stats = new() { dmg = 80, cd = 1.4, radius = 6.2, waves = 3 } },
      ["gravity"] = new() { need = "reactor", name = "블랙홀", tag = "HOLE", desc = "거대한 블랙홀이 모든 걸 빨아들인 뒤 터진다.", stats = new() { dmg = 52, cd = 3.2, radius = 6.2, dur = 4, pop = 6 } },
      ["gauss"] =   new() { need = "antenna", name = "초전자포", tag = "RAILGUN", desc = "굵은 탄 3발을 부채꼴로. 치명타 확률 +40%.", stats = new() { dmg = 240, cd = 1.6, width = 1.2, crit = 0.4, fan = 3 } },
      ["turret"] =  new() { need = "shield", name = "광자 등대", tag = "LIGHTHOUSE", desc = "긴 빔 4줄이 빠르게 돈다.", stats = new() { dmg = 40, beams = 4, len = 9.5, spin = 4.2 } },
      ["cluster"] = new() { need = "booster", name = "융단 폭격", tag = "CARPET", desc = "포탄 3발, 자탄 14개가 방을 덮는다.", stats = new() { dmg = 30, cd = 1.3, bomblets = 14, aoe = 2.4, shells = 3 } },
      ["harpoon"] = new() { need = "booster", name = "포경 함대", tag = "WHALER", desc = "작살 5발이 부채꼴로 꿰어 끌어온다.", stats = new() { dmg = 98, cd = 1.2, count = 5, reach = 15 } },
      ["frost"] =   new() { need = "antenna", name = "절대영도", tag = "ZERO", desc = "방을 얼리는 눈보라 포탄 4발.", stats = new() { dmg = 60, cd = 1.5, count = 4, aoe = 3.8, dur = 2.6 } },
      ["drill"] =   new() { need = "armor", name = "지각 분쇄기", tag = "CORE", desc = "거대한 드릴 4기가 방을 헤집는다.", stats = new() { dmg = 19, cd = 2.0, count = 4, size = 2, dur = 4 } },
      ["cannon"] =  new() { need = "shield", name = "공성포", tag = "SIEGE", desc = "거대한 포탄이 터진 자리에서 폭발이 앞으로 행진한다.", stats = new() { dmg = 125, cd = 1.2, aoe = 3.3, march = 4 } },
      ["ricochet"] = new() { need = "reactor", name = "무한 도탄", tag = "PINBALL", desc = "탄 4발이 12번씩 튕겨 다닌다.", stats = new() { dmg = 21, cd = 0.45, count = 4, bounce = 12 } },
    };
    public static WeaponStats lvOf(WeaponInst w) => w.evo ? EVOLUTIONS[w.id].stats : WEAPONS[w.id].levels[w.level - 1];
    public static string weaponName(WeaponInst w) => w.evo ? EVOLUTIONS[w.id].name : WEAPONS[w.id].name;

    // ---- 플레이어 무기 운용 ----
    //  팔(armR/armL)에 단 무기 = 직접 조작 (공격 버튼), 어깨/등 무기 = 자동 사격
    //  팔에 무기가 없으면 주먹 콤보. 특수기(K)는 주무장(armR)에 따라 달라진다.
    public static readonly WeaponStats FIST = new() { radius = 1.9, arc = 1.9, dmg = 12 };
    public static readonly Obj<string> SPECIAL_NAMES = new() { ["mg"] = "탄막 사격", ["shotgun"] = "슬러그 폭발", ["laser"] = "메가 빔", ["saber"] = "회전 베기", ["flamer"] = "화염 폭풍", ["rod"] = "회전 채찍", ["fist"] = "로켓 펀치" };
    // 직접 조작 무기 = 팔에 단 arm 무기. 나머지는 팔에 달려도 자동 사격
    public static bool isManual(WeaponInst w) => w.slot.startsWith("arm") && WEAPONS[w.id].prefer == "arm";
    // ---- 장착 위치가 사격 방향을 정한다 (우리 게임의 핵심 규칙) ----
    //  어깨 = 바라보는 앞쪽만, 등 = 뒤쪽만, 허리 = 가까운 적만 (대신 피해 보너스), 팔 = 어디든
    //  어디에 다느냐가 선택이 되고, 기체를 돌리는 게 조작이 된다
    public static readonly Obj<ArcDef> ARCS = new()
    {
        ["fwd"] = new() { name = "전방", half = 1.15, rangeMul = 1, dmg = 1.2 },
        ["rear"] = new() { name = "후방", half = 1.75, rangeMul = 1, dmg = 1.2 },
        ["near"] = new() { name = "근접", half = Math.PI, rangeMul = 0.6, dmg = 1.3 },
        ["any"] = new() { name = "자동", half = Math.PI, rangeMul = 1, dmg = 1 },
    };
    // 장착 위치별 사격 방향 규칙은 플레이 피드백(재미없음)으로 꺼 둠: 모든 자리가 어디든 자동 조준
    public static string slotArc(string slot = null) => "any";
    // 방향 규칙이 안 맞는 무기 (제자리 범위, 흩뿌리기, 몰린 곳 자동 조준): 어디에 달든 자동
    public static readonly HashSet<string> ARC_FREE = ["stomp", "mine", "gravity", "saw", "turret", "funnel"];
    // 어깨/등/허리에 달렸을 때 목표 쪽으로 포신을 돌리는 무기
    public static readonly HashSet<string> SWIVEL = ["cannon", "gauss", "harpoon", "frost", "laser", "shotgun", "mg", "ricochet", "flamer", "disc", "cluster", "drill"];
    // 쏘기 직전 모으는 동작이 있는 무기 (초): 예고 → 발사 → 사라짐 순서가 보이게
    public static readonly Obj<double> CHARGE = new() { ["gauss"] = 0.4, ["cannon"] = 0.25, ["cluster"] = 0.3, ["tesla"] = 0.3, ["missile"] = 0.2, ["gravity"] = 0.35, ["frost"] = 0.3, ["harpoon"] = 0.2 };

    internal static double R() => Math.random();
    internal static double rr(double a, double b) => a + (b - a) * R();
    internal static double sq(double v) => v * v;                                    // (원본의 x ** 2)

    // ---- 무기 이펙트 도형 ----
    // 상자를 원점 중심 +Z 방향으로 늘린 단위 막대 (탄/빔에 사용)
    public static Geometry rodGeo()
    {
        var g = new Geometry();
        g.merge(Geometry.box(1, 1, 1), [0, -0.5, 0]);
        return g;
    }
    public static Geometry beamGeo()
    {
        // 팔각 기둥 (z 0~1, 지름 1): 시작은 살짝 좁고 끝은 뾰족하게
        var g = new Geometry(); const int N = 8; double[][] R = [[0, 0.3], [0.025, 0.5], [0.93, 0.5], [1, 0.04]];
        V3 P(int i, int k) { double a = ((i + 0.5) / N) * Math.PI * 2, z = R[k][0], q = R[k][1]; return [Math.cos(a) * q, Math.sin(a) * q, z]; }
        for (int k = 0; k < 3; k++) for (int i = 0; i < N; i++) g.quad(P(i, k), P(i + 1, k), P(i + 1, k + 1), P(i, k + 1), [1, 1, 1]);
        for (int i = 1; i < N - 1; i++) g.tri(P(0, 0), P(i + 1, 0), P(i, 0), [1, 1, 1]);
        return g;
    }
    // ---- 필드 오브젝트 외형 (톱날, 지뢰, 원반, 중력 우물, 박격포탄) ----
    static void ring(int n, double r, Action<double, double> fn) { for (int i = 0; i < n; i++) fn(((double)i / n) * Math.PI * 2, r); }
    public static Geometry sawGeo() { var g = new Geometry(); g.merge(Weaponmodels.sawBlade(0.5, 10, [0.6, 0.63, 0.7], [1, 1, 1], 0.08)); g.merge(Geometry.cylinder(0.13, 0.13, 0.14, 6, [0.95, 0.6, 0.2]), [0, -0.04, 0]); return g; }
    public static Geometry mineGeo()
    {
        var g = new Geometry();
        g.merge(Geometry.cylinder(0.3, 0.34, 0.12, 8, [0.32, 0.34, 0.3]));
        g.merge(Geometry.cylinder(0.18, 0.2, 0.06, 6, [0.5, 0.5, 0.45]), [0, 0.12, 0]);
        g.merge(Geometry.box(0.1, 0.06, 0.1, [1, 0.25, 0.2]), [0, 0.18, 0]);
        return g;
    }
    public static Geometry discGeo()
    {
        var g = new Geometry();
        g.merge(Geometry.cylinder(0.5, 0.5, 0.05, 10, [0.55, 0.95, 1]));
        ring(3, 0.5, (a, r) => g.merge(Geometry.box(0.12, 0.07, 0.36, [1, 1, 1]), [Math.sin(a) * r, -0.01, Math.cos(a) * r], [0, a + 1.2, 0]));
        g.merge(Geometry.cylinder(0.16, 0.16, 0.08, 6, [0.25, 0.3, 0.4]), [0, -0.015, 0]);
        return g;
    }
    // 광륜 (원반 진화): 가운데가 빈 금빛 고리 두 겹 + 바깥으로 뻗은 살
    public static Geometry haloGeo()
    {
        var g = new Geometry(); const int N = 16;
        void band(double r, double w, double h, V3 col) { for (int i = 0; i < N; i++) { double a = ((double)i / N) * Math.PI * 2; g.merge(Geometry.box((r * 2 * Math.PI) / N + 0.02, h, w, col), [Math.sin(a) * r, -h / 2, Math.cos(a) * r], [0, a, 0]); } }
        band(0.4, 0.07, 0.07, [0.95, 0.66, 0.2]);
        band(0.47, 0.025, 0.05, [1, 0.93, 0.7]);
        band(0.2, 0.035, 0.05, [0.8, 0.5, 0.16]);
        ring(8, 0.54, (a, r) => g.merge(Geometry.box(0.05, 0.05, a % 1.5 < 0.7 ? 0.2 : 0.13, [1, 0.8, 0.35]), [Math.sin(a) * r, -0.02, Math.cos(a) * r], [0, a + 0.5, 0]));
        ring(4, 0.3, (a, r) => g.merge(Geometry.box(0.03, 0.04, 0.18, [0.85, 0.6, 0.25]), [Math.sin(a) * r, -0.02, Math.cos(a) * r], [0, a, 0]));
        return g;
    }
    public static Geometry shellGeo()
    {
        var g = new Geometry();
        g.merge(Geometry.icosphere(0.22, 1, [0.35, 0.36, 0.32], squashY: 1.3));
        g.merge(Geometry.cylinder(0.23, 0.23, 0.08, 8, [1, 0.75, 0.25]), [0, -0.04, 0]);
        return g;
    }

    // ---- 베기 잔상 (초승달 모양 칼날 궤적) ----
    //  꼬리(뒤)는 가늘고 칼끝(앞)은 두꺼운 혜성 모양. 안쪽은 흰색, 바깥은 무기 색.
    //  휘두르는 동안 매 프레임 하나씩 찍고 빠르게 사라지게 해서 부드러운 궤적이 된다.
    static readonly Dictionary<(string, V3, double), Geometry> smearGeoCache = [];   // (span, col, thick) 별로 하나만 만든다
    public static Geometry smearGeo(double span, V3 col, double thick)
    {
        var key = (toFixed(span, 2), col, thick);
        if (smearGeoCache.TryGetValue(key, out var old)) return old;
        var g = new Geometry(); const int N = 14;
        static V3 pt(double a, double r, double y = 0) => [Math.sin(a) * r, y, Math.cos(a) * r];
        for (int i = 0; i < N; i++)
        {
            double t0 = (double)i / N, t1 = (double)(i + 1) / N;
            double a0 = -span * (1 - t0), a1 = -span * (1 - t1);
            double tw(double t) => Math.pow(t, 1.3) * Math.min(1, (1 - t) * 5 + 0.25) * thick; double w0 = tw(t0), w1 = tw(t1); // 꼬리도 칼끝도 뾰족한 초승달
            var c0 = col.map((v) => v * (0.6 + t0 * 0.4)); // 띠는 무기 색 그대로, 흰색은 날 끝 한 줄만
            // 바깥 띠 (무기 색) + 안쪽 심 (흰색)
            g.quad(pt(a0, 1 - w0), pt(a1, 1 - w1), pt(a1, 1 + w1 * 0.15), pt(a0, 1 + w0 * 0.15), c0, null, [0, 1, 0]);
            g.quad(pt(a0, 1 - w0 * 0.22, 0.01), pt(a1, 1 - w1 * 0.22, 0.01), pt(a1, 1, 0.01), pt(a0, 1, 0.01), [0.8 + col[0] * 0.2, 0.8 + col[1] * 0.2, 0.8 + col[2] * 0.2], null, [0, 1, 0]);
        }
        smearGeoCache[key] = g;
        return g;
    }
}

// ---- 날아다니는 것들 ----
// 플레이어 탄 (Shots.add 에 넘기는 물건 그대로). 기본값 = 원본 add 의 기본값
public class Shot
{
    public double x, y, z, vx, vz, dmg, life = 1, pierce, knock = 2, r = 0.25;
    public HashSet<Enemy> hit;                    // 이미 맞힌 적 (null = 아직)
    public string src;                            // 쏜 무기 id. null 이면 add 가 game.dmgSrc 로 채운다
    public bool crit, quiet, homing;
    public V3 color; public V3? scale;
    public string shape;                          // SHOT_GEO 이름. null = 기본(tracer)
    public double aoe, march, ice, bounce, age, maxSpeed, spin, trailK, vk; public bool small;
    public Enemy target;
}
// 적 탄 (Shots.enemyShot 이 만든다. enemies.track 의 움직임 함수가 vx, vz, stop, life 를 고친다)
public class EnemyShot { public double x, y, z, vx, vz, dmg, life = 4, t; public string kind; public bool stop; }
public class Beam { public Mesh m, core; public double t, life; public V3 from; public double yaw, len, width; }
public class Mine { public double t, life = 14, fuse = -1, x0, y0, z0, x, z, dmg, aoe, vk; public string src; public bool chain; }
public class Disc { public double t, x, z, vx, vz, dmg, size; public bool back, evo; public Dictionary<Enemy, double> hits = []; public string src; }   // hits: 적 → 마지막으로 맞은 시각
public class Well { public double t, tick, x, z, r, dps, dur, pop; public string src; }
public class Lob { public double t, x, y, z, tx, tz, T, dmg, aoe, bomblets, spread; public string src; }
public class Harpoon { public double x, y, z, yaw, reach, dmg, t; public string slot, src; public HashSet<Enemy> on = []; public bool back; public V3 color; }
public class Drill { public double x, z, yaw, dmg, size, dur, t, tick, hot; public V3 color; public string src; }

public class Shots
{
    public Game game;
    public List<Shot> list = [];
    public List<EnemyShot> enemyList = [];
    public Obj<InstancedMesh> shotMesh = new();   // 탄: 무기마다 모양이 다르다 (Vfxgeo.cs SHOT_GEO)
    public InstancedMesh harpoonMesh, linkMesh, drillMesh, missileMesh, enemyCore, enemyShell, enemyMesh, enemyShadow, mineMesh, haloMesh, discMesh, wellMesh, wellCore, lobMesh;
    public List<Beam> beams = [];
    public List<Mine> mines = []; public List<Disc> discs = []; public List<Well> wells = []; public List<Lob> lobs = []; public List<Harpoon> harpoons = []; public List<Drill> drills = [];
    public double danger;                         // 깊이 5 부터 1 (탄 색)

    // 갈아끼우는 메서드
    public Action<double> update;                 // runhooks

    public Shots(Game game)
    {
        this.game = game; update = _update;
        var sc = game.scene;
        // 탄: 무기마다 모양이 다르다 (Vfxgeo.cs SHOT_GEO)
        foreach (var (k, make) in SHOT_GEO) shotMesh[k] = sc.add(new InstancedMesh(make(), new Material { emissive = 1.4, castShadow = false }, k == "tracer" ? 500 : 160));
        harpoonMesh = sc.add(new InstancedMesh(harpoonGeo(), new Material { emissive = 0.25 }, 12));
        linkMesh = sc.add(new InstancedMesh(linkGeo(), new Material { emissive = 0.2, castShadow = false }, 480));
        drillMesh = sc.add(new InstancedMesh(drillGeo(), new Material { emissive = 0.15 }, 12));
        missileMesh = sc.add(new InstancedMesh(missileGeo(), new Material { castShadow = false, emissive = 0.3 }, 120));
        // 적 탄: 흰 심 + 디더링된 색 껍질 + 바닥 그림자 (어디로 오는지 잘 보이게)
        enemyCore = sc.add(new InstancedMesh(Geometry.icosphere(0.17, 1), new Material { emissive = 1, castShadow = false, outline = false }, 300));
        enemyShell = sc.add(new InstancedMesh(SHOT_GEO["slug"](), new Material { emissive = 1, castShadow = false }, 300)); // 포탄류: 나아가는 쪽으로 뾰족
        enemyMesh = sc.add(new InstancedMesh(Geometry.icosphere(0.32, 1), new Material { emissive = 1, castShadow = false }, 300));
        var disc = new Geometry();
        for (int i = 0; i < 10; i++) { double a0 = (i / 10.0) * Math.PI * 2, a1 = ((i + 1) / 10.0) * Math.PI * 2; disc.quad([0, 0, 0], [0, 0, 0], [Math.cos(a1) * 0.3, 0, Math.sin(a1) * 0.3], [Math.cos(a0) * 0.3, 0, Math.sin(a0) * 0.3], [0, 0, 0], null, [0, 1, 0]); }
        enemyShadow = sc.add(new InstancedMesh(disc, new Material { color = [0.05, 0.02, 0.06], castShadow = false, outline = false, opacity = 0.55 }, 300));
        // 빔 풀
        var bg = beamGeo();
        for (int i = 0; i < 6; i++)
        {
            var m = sc.add(new Mesh(bg, new Material { color = [0.5, 1, 1], emissive = 1, outline = false, castShadow = false }));
            var core = sc.add(new Mesh(bg, new Material { color = [1, 1, 1], emissive = 1, outline = false, castShadow = false }));
            m.visible = core.visible = false;
            beams.push(new Beam { m = m, core = core, t = 0, life = 0 });
        }
        // 필드 오브젝트: 지뢰 / 부메랑 원반 / 중력 우물 / 박격포탄 (방을 옮기면 clear 로 사라짐)
        mineMesh = sc.add(new InstancedMesh(mineGeo(), new Material(), 40));
        haloMesh = sc.add(new InstancedMesh(haloGeo(), new Material { emissive = 0.4, castShadow = false }, 16));
        discMesh = sc.add(new InstancedMesh(discGeo(), new Material { emissive = 0.35, castShadow = false }, 16));
        wellMesh = sc.add(new InstancedMesh(Geometry.icosphere(0.5, 1, [1, 1, 1]), new Material { emissive = 1, castShadow = false, rim = 0.8 }, 8));
        wellCore = sc.add(new InstancedMesh(Geometry.icosphere(0.32, 1, [0.04, 0.02, 0.08]), new Material { castShadow = false, outline = false }, 8));
        lobMesh = sc.add(new InstancedMesh(shellGeo(), new Material { castShadow = false }, 16));
    }
    // src: 쏜 무기 id (런 통계용, Runhooks.cs 의 game.dmgSrc). 나중에 맞힐 때 다시 dmgSrc 로 돌려놓는다
    // 모두 src 가 null 이면 game.dmgSrc 를 넣고 목록 상한을 지킨다 (나머지 기본값은 클래스 필드)
    public void mine(Mine o) { if (mines.length >= 36) mines.shift(); o.src ??= game.dmgSrc; mines.push(o); }
    public void disc(Disc o) { if (discs.length < 16) { o.src ??= game.dmgSrc; discs.push(o); } }
    public void well(Well o) { if (wells.length < 8) { o.src ??= game.dmgSrc; wells.push(o); } }
    public void lob(Lob o) { if (lobs.length < 16) { o.src ??= game.dmgSrc; lobs.push(o); } }

    // ---- 플레이어 탄 ----
    public void add(Shot o) { if (list.length < 480) { o.src ??= game.dmgSrc; list.push(o); } }

    public void enemyShot(double x, double y, double z, double vx, double vz, double dmg, string kind = "shell")
    {
        if (enemyList.length >= 290 || game.enemies.wreck != null || game.state == "victoryWait") return; // 최종 보스가 쓰러진 뒤에는 아무도 쏘지 않는다
        enemyList.push(new EnemyShot { x = x, y = y, z = z, vx = vx, vz = vz, dmg = dmg, kind = kind, life = 4, t = 0 });
        game.sfx.play("eshot");
    }

    // game.weapons?.vk(id) || 1
    double vkOf(string id) { double v = game.weapons?.vk(id) ?? 1; return v != 0 ? v : 1; }

    public void beam(V3 from, double yaw, double len, double width, V3 color)
    {
        var b = beams.find((q) => !q.m.visible) ?? beams[0];
        double vk = vkOf(game.dmgSrc);
        width *= Math.sqrt(vk);
        b.t = 0; b.life = 0.3; b.from = from; b.yaw = yaw; b.len = len; b.width = width;
        b.m.material.color = color.map((v) => v * 0.75);
        b.m.visible = b.core.visible = true;
        updateBeam(b);
        // 빔 줄기를 따라 점이 튄다 + 끝에 섬광
        var fx = game.fx; double dx = Math.sin(yaw), dz = Math.cos(yaw); V3[] ramp = [[1, 1, 1], color, color.map((v) => v * 0.55)];
        for (double d = 0.6; d < len; d += 0.45) { double sp = rr(1.5, 4) * vk, a = rr(-1, 1) > 0 ? 1 : -1; fx.pxr.emit(new() { position = [from[0] + dx * d, from[1] + rr(-0.15, 0.15) * width, from[2] + dz * d], velocity = [dz * sp * a, rr(-1, 2), -dx * sp * a], life = rr(0.12, 0.26), size = Math.round(rr(1, 3)), sizeEnd = 1, ramp = ramp, emissive = 0.7, hard = true }); }
        fx.starPx(from, 8, color, 0.9 * vk, 0.14, Math.random());
        fx.starPx([from[0] + dx * len, from[1], from[2] + dz * len], 4, color, 0.7 * vk, 0.14, Math.random());
    }
    // 화면에서 제자리인 채 카메라 쪽으로 d 만큼 앞에
    public V3 toCam(V3 p, double d) { var f = game.engine.camera.forward; return [p[0] - f[0] * d, p[1] - f[1] * d, p[2] - f[2] * d]; }
    void updateBeam(Beam b)
    {
        double k = b.t / b.life, w = b.width * (1 - k * k) + 0.02;
        b.m.position = b.from; b.core.position = toCam(b.from, w * 0.6); // 흰 심은 카메라 쪽으로 띄워야 겉 빔에 안 묻힌다
        b.m.rotation = b.core.rotation = [0, b.yaw, 0];
        b.m.scale = [w, w, b.len];
        b.core.scale = [w * 0.42, w * 0.42, b.len * 0.985];
    }

    void _update(double dt)
    {
        var g = game; var en = g.enemies; var fx = g.fx; var p = g.player;
        int nm = 0;
        var nb = new Obj<int>(); foreach (var (k, _) in shotMesh) nb[k] = 0;
        for (int i = list.length - 1; i >= 0; i--)
        {
            var s = list[i];
            g.dmgSrc = s.src;
            s.life -= dt;
            if (s.homing)
            {
                if (s.target == null || s.target.dead || s.target.hp <= 0) s.target = en.nearest(s.x, s.z, 14);
                if (s.target != null && s.age > 0.12)
                {
                    double dx = s.target.x - s.x, dz = s.target.z - s.z, a = Math.atan2(dx, dz), cur = Math.atan2(s.vx, s.vz);
                    double da = angDiff(a, cur);
                    double turn = Math.max(-1, Math.min(1, da)) * 7 * dt, na = cur + turn, sp = Math.min(s.maxSpeed, Math.hypot(s.vx, s.vz) + 30 * dt);
                    s.vx = Math.sin(na) * sp; s.vz = Math.cos(na) * sp;
                }
                s.age += dt;
                s.y += (1.0 - s.y) * Math.min(1, dt * 4);
                if (R() < 0.8) fx.trail.emit(new() { position = [s.x, s.y, s.z], velocity = [rr(-0.3, 0.3), rr(0, 0.4), rr(-0.3, 0.3)], life = rr(0.18, 0.32), size = 2, sizeEnd = 1, color = [1, 0.85, 0.5], colorEnd = [0.9, 0.3, 0.15], emissive = 1 });
                if (R() < 0.35) fx.smoke.emit(new() { position = [s.x, s.y, s.z], velocity = [0, 0.3, 0], life = 0.5, size = 2, sizeEnd = 3, color = [0.5, 0.48, 0.5], colorEnd = [0.25, 0.24, 0.27] });
            }
            s.x += s.vx * dt; s.z += s.vz * dt;
            var RM = g.rooms;
            bool dead = s.life <= 0 || Math.abs(s.x) > RM.hx + 1.2 || Math.abs(s.z) > RM.hz + 1.2;
            if (!dead)
            {
                bool bounced = false;
                en.each(s.x, s.z, s.r, (e) =>
                {
                    if (dead || bounced || (s.hit != null && s.hit.Contains(e))) return;
                    if (s.aoe != 0) { dead = true; return; }
                    double len = Math.hypot(s.vx, s.vz); if (len == 0) len = 1;
                    en.hit(e, s.dmg, s.vx / len, s.vz / len, s.knock, crit: s.crit, quiet: s.quiet);
                    fx.hitSpark([s.x, s.y, s.z], s.color, 3);
                    g.sfx.play("tink");
                    // 도탄: 아직 안 맞은 가장 가까운 적에게 튕겨 간다 (튕길 때마다 피해 +10%)
                    if (s.bounce > 0)
                    {
                        (s.hit ??= []).Add(e);
                        Enemy nx = null; double bd = 49;
                        en.each(e.x, e.z, 7, (o) => { if (s.hit.Contains(o)) return; double d = sq(o.x - e.x) + sq(o.z - e.z); if (d < bd) { bd = d; nx = o; } });
                        if (nx != null)
                        {
                            double dx = nx.x - s.x, dz = nx.z - s.z, d = Math.hypot(dx, dz); if (d == 0) d = 1;
                            s.vx = (dx / d) * len; s.vz = (dz / d) * len; s.life = 0.6; s.bounce--; s.dmg *= 1.1; bounced = true;
                            fx.sparks.emit(new() { position = [s.x, s.y, s.z], velocity = [rr(-2, 2), rr(1, 3), rr(-2, 2)], life = 0.2, size = 2, sizeEnd = 1, color = [1, 1, 0.8], colorEnd = s.color, emissive = 1, gravity = 0.3 });
                            return;
                        }
                    }
                    if (s.pierce-- > 0) { (s.hit ??= []).Add(e); } else dead = true;
                });
                if (dead && s.aoe != 0) explodeAt(s);
            }
            else if (s.aoe != 0) explodeAt(s);
            if (dead) { list.splice(i, 1); continue; }
            double yaw = Math.atan2(s.vx, s.vz);
            if (s.homing)
            {
                missileMesh.setAt(nm++, m4.fromTRS([s.x, s.y, s.z], [0, yaw, 0], [1.7, 1.7, 1.7]), [1, 1, 1], 0);
                if (dt > 0) { double bx = s.x - Math.sin(yaw) * 0.4, bz = s.z - Math.cos(yaw) * 0.4; g.fx.pxr.emit(new() { position = [bx, s.y, bz], velocity = [0, 0, 0], life = 0.08, size = 3, sizeEnd = 2, ramp = [[1, 1, 0.7], [1, 0.6, 0.2]], emissive = 0.8, hard = true }); if (Math.random() < 0.5) g.fx.px.emit(new() { position = [bx, s.y, bz], velocity = [0, 0.8, 0], life = 0.45, size = 3, sizeEnd = 1, ramp = [[0.55, 0.52, 0.55], [0.38, 0.36, 0.4], [0.25, 0.24, 0.28]], emissive = 0, gravity = -0.05, hard = true }); }
            }
            else
            {
                V3 sc = s.scale ?? new V3(0.16, 0.16, 0.8); double vk = s.vk != 0 ? s.vk : (s.vk = vkOf(s.src));
                string kind = string.IsNullOrEmpty(s.shape) ? "tracer" : s.shape; var M = shotMesh[kind]; double r = 1.9 * vk;
                if (nb[kind] < M.capacity) M.setAt(nb[kind]++, m4.fromTRS([s.x, s.y, s.z], [0, yaw, kind == "gem" ? (s.spin = s.spin + dt * 26) : kind == "shard" ? (s.spin = s.spin + dt * 9) : 0], [sc[0] * r, sc[1] * r, sc[2] * 1.3 * Math.sqrt(vk)]), s.color, 1);
                // 꼬리: 지나간 자리에 탄 색 점이 잠깐 남는다 (내 탄이 어디로 가는지 또렷하게)
                if (dt > 0 && (s.trailK = s.trailK + 1) % (list.length > 160 ? 3 : 1) == 0) g.fx.pxr.emit(new() { position = [s.x, s.y, s.z], velocity = [0, 0, 0], life = 0.08 + 0.03 * vk, size = Math.round((sc[0] > 0.22 ? 3 : 2) * Math.min(1.6, vk)), sizeEnd = 1, ramp = [s.color, s.color.map((v) => v * 0.55)], emissive = 0.5, hard = true });
            }
        }
        foreach (var (k, c) in nb) { shotMesh[k].count = c; shotMesh[k].dirty = true; }
        missileMesh.count = nm; missileMesh.dirty = true;

        // ---- 적 탄 ----
        int ne = 0, nsh = 0, nor = 0;
        for (int i = enemyList.length - 1; i >= 0; i--)
        {
            var s = enemyList[i];
            s.life -= dt; s.t += dt;
            s.x += s.vx * dt; s.z += s.vz * dt;
            double dx = p.x - s.x, dz = p.z - s.z;
            // 방 벽에 닿으면 사라진다 (밖에서 안으로 들어오는 탄은 그대로)
            bool dead = s.life <= 0 || (Math.abs(s.x) > g.rooms.hx + 0.6 && s.x * s.vx > 0) || (Math.abs(s.z) > g.rooms.hz + 0.6 && s.z * s.vz > 0);
            double d2 = dx * dx + dz * dz;
            if (d2 < 16) danger = Math.max(danger, 1 - Math.sqrt(d2) / 4); // 근처에 적 탄: 판정 코어 표시
            if (d2 < sq((p.hit != 0 ? p.hit : 0.3) + 0.22))
            {
                if (p.hurt(s.dmg, s.vx * 0.1, s.vz * 0.1)) { dead = true; fx.hitSpark([s.x, s.y, s.z], [1, 0.5, 0.3], 6); }
            }
            if (dead) { enemyList.splice(i, 1); continue; }
            // orb = 분홍 구슬(맥동), shell = 나아가는 쪽으로 뾰족한 붉은 포탄. 둘 다 흰 심
            bool orb = s.kind == "orb"; double pulse = 1 + Math.sin(s.t * 18) * (orb ? 0.18 : 0.06), sc = (orb ? 1.15 : 1) * pulse;
            if (orb) enemyMesh.setAt(nor++, m4.fromTRS([s.x, s.y, s.z], [0, s.t * 4, 0], [sc, sc, sc]), [1, 0.15, 0.6], 1);
            else enemyShell.setAt(nsh++, m4.fromTRS([s.x, s.y, s.z], [0, Math.atan2(s.vx, s.vz), s.t * 9], [0.6 * sc, 0.6 * sc, 1.05]), [1, 0.22, 0.16], 1);
            double ck = orb ? 1.05 : 0.8; // 심은 카메라 쪽으로 띄운다. 가운데 두면 껍질에 파묻혀 안 보인다
            enemyCore.setAt(ne, m4.fromTRS(toCam([s.x, s.y, s.z], 0.5), [0, 0, 0], [ck, ck, ck]), [1, 0.92, 0.95], 1);
            enemyShadow.setAt(ne, m4.fromTRS([s.x, 0.04, s.z], [0, 0, 0], [sc * 0.7, 1, sc * 0.7]), [1, 1, 1], 0);
            ne++;
        }
        enemyMesh.count = nor; enemyShell.count = nsh; enemyCore.count = enemyShadow.count = ne;
        enemyShell.dirty = enemyMesh.dirty = enemyCore.dirty = enemyShadow.dirty = true;

        foreach (var b in beams)
        {
            if (!b.m.visible) continue;
            b.t += dt;
            if (b.t >= b.life) { b.m.visible = b.core.visible = false; continue; }
            updateBeam(b);
        }
        updateField(dt);
        updateHeavy(dt);
    }

    // ---- 필드 오브젝트 ----
    void updateField(double dt)
    {
        var g = game; var en = g.enemies; var fx = g.fx; var p = g.player;
        // 지뢰: 던져져 날아가 박힌 뒤(0.5초) 적이 밟으면 폭발. chain 이면 주변 지뢰도 따라 터진다
        int n = 0;
        for (int i = mines.length - 1; i >= 0; i--)
        {
            var m = mines[i];
            g.dmgSrc = m.src;
            m.t += dt; m.life -= dt;
            double k = Math.min(1, m.t / 0.35), x = m.x0 + (m.x - m.x0) * k, z = m.z0 + (m.z - m.z0) * k, y = k < 1 ? m.y0 * (1 - k) + Math.sin(k * Math.PI) * 1.4 : 0.02;
            if (m.t > 0.5 && m.fuse < 0) en.each(m.x, m.z, 0.9, (_) => { m.fuse = 0.05; });
            if (m.fuse >= 0 && (m.fuse -= dt) < 0)
            {
                en.blast(m.x, m.z, m.aoe, m.dmg, false, 0);
                if (m.chain) foreach (var o in mines) if (o != m && o.fuse < 0 && o.t > 0.5 && sq(o.x - m.x) + sq(o.z - m.z) < 16) o.fuse = 0.12;
                mines.splice(i, 1); continue;
            }
            if (m.life <= 0) { fx.pop(m.x, 0.2, m.z, [0.6, 0.6, 0.55]); mines.splice(i, 1); continue; }
            bool armed = m.t > 0.5, blink = armed && Math.floor(m.t * (m.fuse >= 0 ? 30 : 3)) % 2 == 0;
            double mvk = m.vk != 0 ? m.vk : (m.vk = vkOf(m.src)), ms = 1.5 * Math.sqrt(mvk);
            mineMesh.setAt(n++, m4.fromTRS([x, y, z], [0, m.t * (k < 1 ? 14 : 0), 0], [ms, ms, ms]), blink ? [1.8, 0.6, 0.5] : [1.1, 1.1, 1.1], blink ? 0.8 : 0.1);
            // 깔린 지뢰: 붉은 점이 깜빡여 위치를 알린다
            if (k >= 1 && dt > 0 && (g.frame & 15) == 0) fx.pxr.emit(new() { position = [x, y + 0.35, z], velocity = [0, 0, 0], life = 0.12, size = 3, sizeEnd = 2, ramp = [[1, 0.8, 0.3]], emissive = 0.9, hard = true });
        }
        mineMesh.count = n; mineMesh.dirty = true;

        // 부메랑 원반: 감속하며 날아갔다가 기체로 돌아온다. 같은 적은 0.3초에 한 번만
        n = 0; int nh = 0;
        for (int i = discs.length - 1; i >= 0; i--)
        {
            var d = discs[i];
            g.dmgSrc = d.src;
            d.t += dt;
            if (!d.back) { double k = Math.exp(-2.6 * dt); d.vx *= k; d.vz *= k; if (d.t > 0.55) d.back = true; }
            else
            {
                double dx = p.x - d.x, dz = p.z - d.z, l = Math.hypot(dx, dz), sp = Math.min(24, Math.hypot(d.vx, d.vz) + 40 * dt); if (l == 0) l = 1;
                d.vx += ((dx / l) * sp - d.vx) * Math.min(1, dt * 8); d.vz += ((dz / l) * sp - d.vz) * Math.min(1, dt * 8);
                if (l < 1 || d.t > 3.5) { discs.splice(i, 1); continue; }
            }
            d.x += d.vx * dt; d.z += d.vz * dt;
            en.each(d.x, d.z, 0.5 * d.size, (e) =>
            {
                if (d.hits.GetValueOrDefault(e) > d.t) return;
                d.hits[e] = d.t + 0.3;
                bool c = Math.random() < p.stats.crit; double l = Math.hypot(d.vx, d.vz); if (l == 0) l = 1;
                en.hit(e, c ? d.dmg * 2 : d.dmg, d.vx / l, d.vz / l, 3, crit: c, quiet: !c);
                fx.hitSpark([e.x, 1, e.z], [0.6, 1, 1], 3);
                g.sfx.play("tink", pitch: 1.4);
            });
            if (Math.random() < 0.5) fx.trail.emit(new() { position = [d.x + rr(-0.3, 0.3) * d.size, 1, d.z + rr(-0.3, 0.3) * d.size], velocity = [0, 0, 0], life = 0.15, size = 2, sizeEnd = 1, color = [0.8, 1, 1], colorEnd = [0.3, 0.7, 1], emissive = 1, gravity = 0 });
            double ds = d.size * 1.3;
            var tm = m4.fromTRS([d.x, 1, d.z], [0, d.t * (d.evo ? 12 : 22), 0], [ds, 1, ds]);
            if (d.evo) haloMesh.setAt(nh++, tm, [1, 1, 1], 0.1); else discMesh.setAt(n++, tm, [0.95, 0.95, 1], 0.1);
            if (dt > 0) for (int s = -1; s <= 1; s += 2) fx.pxr.emit(new() { position = [d.x + Math.sin(d.t * 22) * 0.45 * ds * s, 1, d.z + Math.cos(d.t * 22) * 0.45 * ds * s], velocity = [0, 0, 0], life = 0.14, size = 2, sizeEnd = 1, ramp = d.evo ? [[1, 0.9, 0.5], [0.7, 0.5, 0.2]] : [[0.6, 1, 0.95], [0.25, 0.6, 0.55]], emissive = 0.6, hard = true });
        }
        discMesh.count = n; discMesh.dirty = true; haloMesh.count = nh; haloMesh.dirty = true;

        // 중력 우물: 반경 안의 적을 끌어당기고 0.25초마다 피해. pop 이 있으면 끝에 폭발
        n = 0;
        for (int i = wells.length - 1; i >= 0; i--)
        {
            var w = wells[i];
            g.dmgSrc = w.src;
            w.t += dt; w.tick -= dt;
            bool tick = w.tick <= 0;
            if (tick) w.tick = 0.25;
            en.each(w.x, w.z, w.r, (e) =>
            {
                double dx = w.x - e.x, dz = w.z - e.z, d = Math.hypot(dx, dz); if (d == 0) d = 1;
                if (!e.boss && !e.ctrl && e.guard == null && d > 0.4) { double f = 42 * (1 - (d / w.r) * 0.5) * dt; e.kx += (dx / d) * f; e.kz += (dz / d) * f; }
                if (tick) en.hit(e, w.dps * 0.25, 0, 0, 0, quiet: true);
            });
            for (int k = 0; k < 3; k++)
            {
                double a = Math.random() * Math.PI * 2, r = w.r * rr(0.6, 1);
                fx.pxr.emit(new() { position = [w.x + Math.cos(a) * r, rr(0.2, 1.2), w.z + Math.sin(a) * r], velocity = [-Math.cos(a) * r * 2.2 - Math.sin(a) * 3, 0.3, -Math.sin(a) * r * 2.2 + Math.cos(a) * 3], life = 0.4, size = 2, sizeEnd = 1, ramp = [[1, 0.85, 1], [0.8, 0.5, 1], [0.5, 0.25, 0.9], [0.3, 0.1, 0.6]], emissive = 1, hard = true });
            }
            if (w.t >= w.dur)
            {
                if (w.pop != 0) { en.blast(w.x, w.z, w.r * 0.85, w.dps * w.pop, false, 0); fx.light([w.x, 2, w.z], [0.8, 0.5, 1], w.r + 3, 2, 0.3); fx.addTrauma(0.2); }
                else fx.pop(w.x, 1, w.z, [0.7, 0.4, 1]);
                fx.ring(w.x, 0.12, w.z, w.r, [0.7, 0.45, 1], 0.3);
                wells.splice(i, 1); continue;
            }
            double grow = Math.min(1, w.t * 4) * (1 - Math.max(0, (w.t - w.dur + 0.2) * 5)), s = (0.7 + w.r * 0.14) * grow * (1 + Math.sin(w.t * 20) * 0.06);
            wellMesh.setAt(n, m4.fromTRS([w.x, 1, w.z], [0, w.t * 3, 0], [s, s, s]), [0.6, 0.3, 1], 1);
            wellCore.setAt(n++, m4.fromTRS([w.x, 1, w.z], [0, 0, 0], [s, s, s]), [1, 1, 1], 0);
            if (Math.random() < 0.15) fx.light([w.x, 1.4, w.z], [0.7, 0.4, 1], w.r + 1, 0.8, 0.2);
            // 범위 테두리: 보라 점이 원을 따라 돈다
            if (dt > 0) for (int k = 0; k < 4; k++) { double a = w.t * 2.5 + (k / 4.0) * Math.PI * 2 + R() * 0.3; fx.pxr.emit(new() { position = [w.x + Math.cos(a) * w.r, 0.15, w.z + Math.sin(a) * w.r], velocity = [0, 0, 0], life = 0.25, size = 2, sizeEnd = 1, ramp = [[0.9, 0.7, 1], [0.6, 0.35, 1], [0.35, 0.15, 0.6]], emissive = 0.7, hard = true }); }
        }
        wellMesh.count = wellCore.count = n; wellMesh.dirty = wellCore.dirty = true;

        // 박격포탄: 포물선으로 날아가 떨어지면 본탄 + 자탄이 흩어져 연달아 폭발
        n = 0;
        for (int i = lobs.length - 1; i >= 0; i--)
        {
            var L = lobs[i];
            g.dmgSrc = L.src;
            L.t += dt;
            double k = Math.min(1, L.t / L.T);
            double x = L.x + (L.tx - L.x) * k, z = L.z + (L.tz - L.z) * k, y = L.y + (0.3 - L.y) * k + Math.sin(k * Math.PI) * 5.5;
            if (k >= 1)
            {
                en.blast(L.tx, L.tz, L.aoe * 1.3, L.dmg * 1.4, false, 0);
                for (int j = 0; j < L.bomblets; j++)
                {
                    double a = Math.random() * Math.PI * 2, r = rr(1, 3.2) * L.spread;
                    en.blast(L.tx + Math.cos(a) * r, L.tz + Math.sin(a) * r, L.aoe, L.dmg, false, rr(0.15, 0.5));
                    fx.sparks.emit(new() { position = [L.tx, 0.6, L.tz], velocity = [Math.cos(a) * r * 2.5, rr(5, 8), Math.sin(a) * r * 2.5], life = 0.45, size = 2, sizeEnd = 1, color = [1, 0.9, 0.5], colorEnd = [1, 0.4, 0.15], emissive = 1, gravity = 1.4 });
                }
                fx.addTrauma(0.08);
                lobs.splice(i, 1); continue;
            }
            if (Math.random() < 0.6) fx.smoke.emit(new() { position = [x, y, z], velocity = [0, 0.2, 0], life = 0.4, size = 2, sizeEnd = 3, color = [0.6, 0.58, 0.6], colorEnd = [0.3, 0.3, 0.33] });
            lobMesh.setAt(n++, m4.fromTRS([x, y, z], [L.t * 7, L.t * 5, 0], [1.5, 1.5, 1.5]), [1.1, 1.1, 1.1], 0.2);
            if (dt > 0) { fx.pxr.emit(new() { position = [x, y, z], velocity = [0, 0, 0], life = 0.1, size = 3, sizeEnd = 2, ramp = [[1, 0.95, 0.6], [1, 0.55, 0.2]], emissive = 0.8, hard = true }); if (Math.random() < 0.6) fx.px.emit(new() { position = [x, y, z], velocity = [0, 0.4, 0], life = 0.5, size = 3, sizeEnd = 1, ramp = [[0.55, 0.52, 0.55], [0.38, 0.36, 0.4], [0.25, 0.24, 0.28]], emissive = 0, gravity = -0.03, hard = true }); }
        }
        lobMesh.count = n; lobMesh.dirty = true;
    }

    public void explodeAt(Shot s)
    {
        var g = game;
        if (s.ice != 0) { iceBurst(s); return; }
        int n = 0;
        g.enemies.each(s.x, s.z, s.aoe, (e) =>
        {
            double dx = e.x - s.x, dz = e.z - s.z, d = Math.hypot(dx, dz); if (d == 0) d = 1;
            g.enemies.hit(e, s.dmg, dx / d, dz / d, 7, noNum: true);
            n++;
        });
        // 폭발 하나당 숫자 하나만 (화면이 숫자로 덮이지 않게)
        if (s.small) { g.fx.pop(s.x, 0.5, s.z, [1, 0.45, 0.15]); g.sfx.play("pop"); return; }
        g.sfx.play("boom", vol: 0.8);
        if (n != 0) g.fx.number([s.x, 0.6, s.z], s.dmg, color: s.crit ? [1, 0.85, 0.2] : [1, 0.75, 0.5], big: s.crit);
        g.fx.explosion(s.x, 0.6, s.z, 0.75 * (s.aoe / 2), scorch: true);
        // 공성포: 날아가던 쪽으로 폭발이 한 걸음씩 나아간다
        if (s.march != 0)
        {
            double v = Math.hypot(s.vx, s.vz); if (v == 0) v = 1; double nx = s.vx / v, nz = s.vz / v, step = s.aoe * 0.72; var R = g.rooms;
            for (int k = 1; k <= s.march; k++)
            {
                double x = s.x + nx * step * k, z = s.z + nz * step * k;
                if (Math.abs(x) > R.hx || Math.abs(z) > R.hz) break;
                g.enemies.blast(x, z, s.aoe * 0.75, s.dmg * 0.6, false, k * 0.11);
                g.fx.ring(x, 0.1, z, s.aoe * 0.6, [1, 0.6, 0.25], k * 0.11 + 0.1);
            }
        }
    }

    // 얼음 폭발: 바닥에 서리 고리 + 솟는 얼음 조각, 맞은 적은 얼어붙는다
    public void iceBurst(Shot s)
    {
        var g = game; var fx = g.fx; V3 C = [0.6, 0.9, 1];
        g.enemies.each(s.x, s.z, s.aoe, (e) => { double dx = e.x - s.x, dz = e.z - s.z, d = Math.hypot(dx, dz); if (d == 0) d = 1; g.enemies.hit(e, s.dmg, dx / d, dz / d, 2, quiet: true, crit: s.crit); g.enemies.freeze(e, s.ice); });
        fx.shock(s.x, s.z, s.aoe, C, 0.3); fx.ring(s.x, 0.12, s.z, s.aoe, C, 0.3); fx.light([s.x, 1.4, s.z], C, s.aoe + 1.5, 1.2, 0.25);
        fx.shrapnel([s.x, 0.6, s.z], 16, [[1, 1, 1], [0.8, 0.95, 1], [0.5, 0.75, 1], [0.3, 0.5, 0.8]], speed: [3, 9], size: [2, 3.4], up: [3, 8], life: [0.3, 0.6]);
        for (int i = 0; i < 14; i++) { double a = R() * 6.28, r = Math.sqrt(R()) * s.aoe; fx.trail.emit(new() { position = [s.x + Math.sin(a) * r, 0.1, s.z + Math.cos(a) * r], velocity = [0, rr(0.6, 2), 0], life = rr(0.4, 0.8), size = 3, sizeEnd = 1, color = [0.95, 1, 1], colorEnd = [0.45, 0.7, 0.95], emissive = 0.6 }); }
        g.sfx.play("tink", pitch: 0.6); g.sfx.play("pop", pitch: 1.6);
    }

    // 작살: 끝까지 날아가며 꿰고, 돌아올 때 꿰인 적을 전부 끌고 온다. 드릴: 가까운 적을 쫓아 땅을 파며 지나간다
    void updateHeavy(double dt)
    {
        var g = game; var en = g.enemies; var fx = g.fx; var p = g.player;
        int n = 0, nl = 0;
        for (int i = harpoons.length - 1; i >= 0; i--)
        {
            var h = harpoons[i]; V3 mz = p.mech.muzzle(h.slot);
            g.dmgSrc = h.src; h.t += dt;
            double sx = Math.sin(h.yaw), sz = Math.cos(h.yaw);
            if (!h.back) { h.x += sx * 34 * dt; h.z += sz * 34 * dt; if (Math.hypot(h.x - mz[0], h.z - mz[2]) > h.reach || Math.abs(h.x) > g.rooms.hx + 1 || Math.abs(h.z) > g.rooms.hz + 1) { h.back = true; g.sfx.play("clank", pitch: 1.3, vol: 0.4); fx.starPx([h.x, h.y, h.z], 4, h.color, 0.8, 0.12, 0); } }
            else
            {
                double dx = mz[0] - h.x, dz = mz[2] - h.z, d = Math.hypot(dx, dz); if (d == 0) d = 1; double sp = Math.min(d, 24 * dt);
                h.x += (dx / d) * sp; h.z += (dz / d) * sp; h.yaw = Math.atan2(-dx, -dz);
                foreach (var e in h.on) if (!e.dead && !e.boss && e.guard == null && !e.ctrl && !e.T.anchor) { double ex = h.x - e.x, ez = h.z - e.z, k = Math.min(1, dt * 12 / Math.sqrt(e.mass != 0 ? e.mass : e.T.mass != 0 ? e.T.mass : 1)); e.x += ex * k; e.z += ez * k; e.stun = Math.max(e.stun, 0.25); }
                if (d < 1.4 || h.t > 2.5) { foreach (var e in h.on) if (!e.dead) en.hit(e, h.dmg * 0.5, 0, 0, 0, quiet: true, stun: 0.5); harpoons.splice(i, 1); continue; }
            }
            en.each(h.x, h.z, 0.6, (e) => { if (h.on.Contains(e)) return; h.on.Add(e); bool c = R() < p.stats.crit; en.hit(e, c ? h.dmg * 2 : h.dmg, sx, sz, 1, crit: c, stun: 0.4); fx.impact([e.x, 1, e.z], h.color, 0.7); });
            // 사슬: 총구에서 작살까지 고리를 늘어놓는다 (살짝 늘어지게)
            double L = Math.hypot(h.x - mz[0], h.z - mz[2]), m = Math.ceil(L / 0.27);
            for (int k = 1; k < m && nl < linkMesh.capacity; k++) { double q = k / m; linkMesh.setAt(nl++, m4.fromTRS([mz[0] + (h.x - mz[0]) * q, mz[1] + (h.y - mz[1]) * q - Math.sin(q * Math.PI) * (h.back ? 0.05 : 0.3), mz[2] + (h.z - mz[2]) * q], [0, h.yaw, k % 2 != 0 ? 1.57 : 0], [1, 1, 1]), [1, 1, 1], 0.1); }
            if (n < harpoonMesh.capacity) harpoonMesh.setAt(n++, m4.fromTRS([h.x, h.y, h.z], [0, h.yaw, h.t * 8], [1.5, 1.5, 1.5]), [1.1, 1.1, 1.1], 0.15);
        }
        harpoonMesh.count = n; harpoonMesh.dirty = true; linkMesh.count = nl; linkMesh.dirty = true;
        n = 0;
        for (int i = drills.length - 1; i >= 0; i--)
        {
            var d = drills[i];
            g.dmgSrc = d.src; d.t += dt; d.tick -= dt;
            if (d.t > d.dur) { fx.explosion(d.x, 0.4, d.z, 0.5 * d.size, scorch: false); en.blast(d.x, d.z, 1.4 * d.size, d.dmg * 2, false, 0); drills.splice(i, 1); continue; }
            var t = en.nearest(d.x, d.z, 12);
            if (t != null && d.t > 0.15) { double a = Math.atan2(t.x - d.x, t.z - d.z), da = angDiff(a, d.yaw); d.yaw += Math.max(-5 * dt, Math.min(5 * dt, da)); }
            bool hitting = d.hot > 0; double sp = hitting ? 3.6 : 10; d.hot -= dt;
            d.x = Math.max(-g.rooms.hx, Math.min(g.rooms.hx, d.x + Math.sin(d.yaw) * sp * dt)); d.z = Math.max(-g.rooms.hz, Math.min(g.rooms.hz, d.z + Math.cos(d.yaw) * sp * dt));
            if (d.tick <= 0) { d.tick = 0.12; en.each(d.x, d.z, 0.6 * d.size, (e) => { d.hot = 0.2; bool c = R() < p.stats.crit; en.hit(e, c ? d.dmg * 2 : d.dmg, Math.sin(d.yaw), Math.cos(d.yaw), 0.6, crit: c, quiet: !c); fx.streaks([d.x + Math.sin(d.yaw) * 0.5 * d.size, 0.6, d.z + Math.cos(d.yaw) * 0.5 * d.size], 2, d.color, speed: [5, 11], up: 0.8); }); if (d.hot > 0.1) g.sfx.play("tink", pitch: 0.6, vol: 0.3); }
            if (dt > 0) { fx.dust(d.x - Math.sin(d.yaw) * 0.4, d.z - Math.cos(d.yaw) * 0.4, 1); if (R() < 0.5) fx.px.emit(new() { position = [d.x + rr(-0.3, 0.3), 0.1, d.z + rr(-0.3, 0.3)], velocity = [rr(-2, 2) - Math.sin(d.yaw) * 2, rr(3, 5), rr(-2, 2) - Math.cos(d.yaw) * 2], life = 0.4, size = 2, sizeEnd = 1, ramp = [[0.6, 0.48, 0.38], [0.4, 0.32, 0.27]], emissive = 0, gravity = 1, hard = true }); }
            if (n < drillMesh.capacity) drillMesh.setAt(n++, m4.fromTRS([d.x, 0.35 * d.size + Math.sin(d.t * 40) * 0.03, d.z], [0, d.yaw, d.t * 22], [d.size, d.size, d.size]), [1.05, 1.05, 1.05], hitting ? 0.35 : 0.1);
        }
        drillMesh.count = n; drillMesh.dirty = true;
    }

    public void clear() { harpoons = []; drills = []; list = []; enemyList = []; mines = []; discs = []; wells = []; lobs = []; foreach (var b in beams) b.m.visible = b.core.visible = false; update(0); }
}

public class Smear { public Mesh m; public double t = 1, life = 0.1; public WeaponInst own; }     // 칼날 궤적
public class Bit { public Mesh mesh; public double cd, x, y, z; }                                    // 판넬 비트
public class TurretBeam { public Mesh m, core; }
public class Burn { public double t, dps, tick; }
public class QuakeWave { public double t, r, D; }

public delegate void FireFn(WeaponInst w, double yaw, double mul = 1);
public delegate void OrbitFn(double dt, bool live = true);

public class WeaponSystem
{
    public Game game;
    public List<WeaponInst> list = [];
    public List<Bit> bits = []; public double bitT;
    public int combo; public double comboT, swingLock, specialT, barrage, barrageYaw, barrageT;
    public List<Smear> smears = [];
    public InstancedMesh sawMesh;
    public List<TurretBeam> turretBeams = [];
    public OrderedDictionary<Enemy, Burn> burns = [];   // 넣은 순서로 돈다 (JS Map)
    public List<QuakeWave> waves = [];
    public WeaponInst fistSwing;                  // 주먹 휘두르기 (무기 없이 휘두름 필드만 쓰는 WeaponInst. 없으면 null)
    public double? artT, zapT;                    // 포격 / 초월 번개 간격
    public Enemy autoTarget;

    // 갈아끼우는 메서드
    public FireFn fire;                                                      // runhooks
    public Action<WeaponInst, int> slash;                                    // (w 또는 null, 콤보 1~3) runhooks
    public Action<WeaponInst, double, WeaponStats, double, V3> flame;        // (w, yaw, L, D, mz) runhooks
    public Action<WeaponInst, double, WeaponStats, double, double> whip;     // (w, yaw, L, D, dir) runhooks
    public Action special;                                                   // runhooks, tutorial
    public Action<double> updateBarrage, updateBits, updateBurns, updateWaves;   // runhooks
    public OrbitFn updateOrbitals;                                           // runhooks

    public WeaponSystem(Game game)
    {
        this.game = game;
        fire = _fire; slash = _slash; flame = _flame; whip = _whip; special = _special;
        updateBarrage = _updateBarrage; updateBits = _updateBits; updateBurns = _updateBurns; updateWaves = _updateWaves; updateOrbitals = _updateOrbitals;
        for (int i = 0; i < 14; i++) { var m = game.scene.add(new Mesh(smearGeo(1, [1, 1, 1], 0.4), new Material { emissive = 0.6, outline = false, castShadow = false })); m.visible = false; smears.push(new Smear { m = m, t = 1, life = 0.1 }); }
        // 회전 톱날 + 회전 포탑 빔 (기체를 따라다니는 무기)
        sawMesh = game.scene.add(new InstancedMesh(sawGeo(), new Material { emissive = 0.15 }, 16));
        var bg = beamGeo();
        for (int i = 0; i < 4; i++)
        {
            var m = game.scene.add(new Mesh(bg, new Material { color = [0.4, 1, 0.55], emissive = 1, outline = false, castShadow = false }));
            var core = game.scene.add(new Mesh(bg, new Material { color = [1, 1, 1], emissive = 1, outline = false, castShadow = false }));
            m.visible = core.visible = false;
            turretBeams.push(new TurretBeam { m = m, core = core });
        }
    }
    // 칼날 궤적 하나 찍기
    // own: 휘두르는 동안 같은 잔상 하나를 계속 늘린다 (프레임마다 새로 겹치면 하얗게 뭉친다). base: null = yaw
    //  tilt: 베는 면의 기울기. base(가운데 방향)를 축으로 기울인다 (Ry(base) Rz(-tilt) Ry(yaw - base) 를 오일러 각으로)
    public void smear(double x, double y, double z, double yaw, double radius, double span, double dir, V3 col, double thick, double life = 0.12, WeaponInst own = null, double? @base = null, double tilt = 0)
    {
        double bs = @base ?? yaw;
        var s = own?.smear != null && own.smear.own == own ? own.smear : smears.reduce((a, b) => a.t / a.life > b.t / b.life ? a : b, smears[0]);
        s.own = own; if (own != null) own.smear = s;
        s.m.geometry = smearGeo(span, col, thick);
        s.m.position = [x, y, z]; s.m.scale = [radius * dir, 1, radius];
        double a = yaw - bs, sn = -Math.sin(tilt), cs = Math.cos(tilt);
        s.m.rotation = tilt != 0 ? [Math.asin(-sn * Math.sin(a)), bs + Math.atan2(cs * Math.sin(a), Math.cos(a)), Math.atan2(sn * Math.cos(a), cs)] : [0, yaw, 0];
        s.m.visible = true; s.t = 0; s.life = life;
    }
    public void updateSmears(double dt)
    {
        foreach (var s in smears)
        {
            if (!s.m.visible) continue;
            s.t += dt;
            double k = s.t / s.life;
            if (k >= 1) { s.m.visible = false; continue; }
            // 반투명 디더 대신 또렷한 면 → 마지막에만 반쯤 끊긴다 (도트 게임식 잔상)
            s.m.material.opacity = k < 0.55 ? 1 : 0.5;
            s.m.scale = [s.m.scale[0] * (1 + dt * 0.8), 1, s.m.scale[2] * (1 + dt * 0.8)];
        }
    }

    public void reset() { list = []; combo = 0; comboT = 0; swingLock = 0; specialT = 0; barrage = 0; burns.Clear(); waves = []; hideSwings(); syncBits(); }
    // 화면을 옮길 때 허공에 남은 칼 궤적을 지운다
    public void hideSwings() { foreach (var s in smears) { s.t = s.life; s.m.visible = false; } }
    public WeaponInst get(string id) => list.find((w) => w.id == id);
    // 팔 무기(직접 조작)로 처치하면 자동 무기들의 재장전이 당겨진다: 손으로 싸우는 게 보상받게
    public void overclock()
    {
        foreach (var w in list) if (!isManual(w) && w.cd > 0) { w.cd = Math.max(0, w.cd - 0.12); w.ocT = game.time; }
    }
    public bool isManualId(string id) { var w = get(id); return w != null && isManual(w); }
    // 연출 배율: 레벨이 오를수록, 진화하면 더 크게 보인다 (Lv1 1.0 → Lv5 1.4, 진화 +0.3. 너무 커지면 화면을 덮어서 낮춤)
    public double vk(string id) { var w = string.IsNullOrEmpty(id) ? null : get(id); return w != null ? 1 + ((w.level != 0 ? w.level : 1) - 1) * 0.1 + (w.evo ? 0.3 : 0) : 1; }
    public WeaponInst primary => list.find((w) => w.slot == "armR");
    public string primaryKind => primary?.id ?? "fist";
    public string specialName => SPECIAL_NAMES[primaryKind] ?? "특수기";
    public void cancelCombo() { combo = 0; comboT = 0; }

    public void update(double dt, Ctl ctl)
    {
        var g = game; var p = g.player; var st = p.stats;
        var L = list;
        for (int i = 0; i < L.Count; i++)
        {
            var w = L[i];
            w.kick = Math.max(0, w.kick - dt * 3);
            if (w.pump > 0) { w.pump = Math.max(0, w.pump - dt); var si = game.player.mech.slotInfo[w.slot]; if (si != null) si.inner.rotation.x = -Math.sin((1 - w.pump / 0.35) * Math.PI) * 0.6; }
            w.cd -= dt * st.rateMul;
            if (w.swing != null) animSwing(w, dt);
            if (w.again > 0 && (w.again -= dt) <= 0) whip(w, w.swingYaw, lvOf(w), w.againD, -w.dir);
        }
        if (fistSwing != null) animSwing(fistSwing, dt);
        comboT -= dt;
        swingLock = Math.max(0, swingLock - dt * st.rateMul);
        specialT = Math.max(0, specialT - dt);

        updateSmears(dt);
        manual(dt, ctl);
        if (ctl.special && specialT <= 0 && p.dashT <= 0) special();
        if (barrage > 0) updateBarrage(dt);
        auto(dt);
        updateSetFx(dt);
        updateBurns(dt);
        updateWaves(dt);
        updateBits(dt);
        updateOrbitals(dt);
    }

    // ---------- 직접 조작 ----------
    void manual(double dt, Ctl ctl)
    {
        var g = game; var p = g.player;
        var arms = list.filter((w) => isManual(w));
        bool melee = arms.length == 0 || arms[0].id == "saber";
        // 섬멸 모드: 공격 버튼 없이도 근처에 적이 있으면 자동으로 쏘고 벤다
        //  폰의 자동 공격(Mobile.cs)도 같다. 누르지 않은 베기는 발이 느려지거나 앞으로 끌려가지 않는다 (slash)
        bool auto = (p.stats.autoFire || (g.autoAtk && !g.attract)) && g.enemies.nearest(p.x, p.z, 11) != null;
        bool firing = ctl.attack || ctl.attackPressed || auto;
        if (melee)
        {
            // 누르고 있으면 콤보가 이어진다 (버튼 연타도 OK)
            if (firing && swingLock <= 0 && p.dashT <= 0 && (!auto || ctl.attack || ctl.attackPressed || g.enemies.nearest(p.x, p.z, 4) != null))
            {
                var w = arms.length > 0 ? arms[0] : null;
                combo = comboT > 0 ? (combo % 3) + 1 : 1;
                slash(w, combo);
            }
        }
        // 원거리 팔 무기 (사벨이 아닌 것). 사벨+총 조합이면 총은 같이 쏜다
        foreach (var w in arms)
        {
            if (w.id == "saber" || w.cd > 0) continue;
            if (!firing) continue;
            if (p.dashT > 0) continue;
            var W = WEAPONS[w.id];
            double reach = W.range * p.stats.rangeMul, yaw = p.attackYaw(reach);
            // 총과 빔은 총구에서 조준한 자리로 모은다 (팔이 옆에 있어서 나란히 쏘면 노린 적을 비껴간다)
            fire(w, w.id == "mg" || w.id == "laser" || w.id == "shotgun" ? p.muzzleYaw(p.mech.muzzle(w.slot), yaw, reach) : yaw);
        }
    }

    // 베기 (사벨 또는 주먹). k = 콤보 단계 1~3
    void _slash(WeaponInst w, int k)
    {
        var g = game; var p = g.player; var en = g.enemies; var fx = g.fx; var st = p.stats;
        var L = w != null ? lvOf(w) : FIST;
        bool fin = k == 3;
        bool blade = st.sets != null && st.sets.Contains("blade");
        double radius = L.radius * st.areaMul * (fin ? 1.2 : 1) * (blade && w != null ? 1.3 : 1);
        double arc = Math.min(6.2, (w != null ? L.arc : FIST.arc) * (fin ? 1.35 : 1));
        double D = L.dmg * st.dmgMul * (fin ? 1.8 : 1) * (w != null ? 1 : 1 + (g.power - 1) * 0.08);
        double yaw = p.attackYaw(radius + 3);
        p.lookAt(yaw, 0.35);
        if (!g.autoAtk || g.ctl.attack || g.ctl.attackPressed) { p.lunge(yaw, fin ? 9 : 5); p.attackSlow = 0.18; }
        swingLock = fin ? 0.42 : 0.2;
        comboT = 0.55;
        int n = 0;
        en.each(p.x + Math.sin(yaw) * 0.6, p.z + Math.cos(yaw) * 0.6, radius, (e) =>
        {
            double a = Math.atan2(e.x - p.x, e.z - p.z);
            double da = Math.abs(angDiff(a, yaw));
            if (da > arc / 2 + 0.25 && Math.hypot(e.x - p.x, e.z - p.z) > e.r + 0.9) return;
            double d = Math.hypot(e.x - p.x, e.z - p.z); if (d == 0) d = 1; bool c = Math.random() < st.crit;
            en.hit(e, c ? D * 2 : D, (e.x - p.x) / d, (e.z - p.z) / d, fin ? 16 : 7, crit: c, launch: fin ? 9 : 0, stun: fin ? 0.5 : 0.25);
            fx.hitSpark([e.x, 1, e.z], w != null ? [0.5, 0.72, 1] : [1, 0.8, 0.4], 4);
            // 베인 자국: 칼이 지나가는 방향으로 흰 불꽃이 길게 튄다
            double tx = Math.sin(yaw + (k == 2 ? -1.57 : 1.57)), tz = Math.cos(yaw + (k == 2 ? -1.57 : 1.57));
            for (int j = 0; j < 5; j++) fx.sparks.emit(new() { position = [e.x, 1 + e.y, e.z], velocity = [tx * rr(6, 12) + rr(-1, 1), rr(0.5, 2.5), tz * rr(6, 12) + rr(-1, 1)], life = rr(0.12, 0.22), size = 2, sizeEnd = 1, color = [1, 1, 1], colorEnd = w != null ? [1, 0.4, 0.8] : [1, 0.7, 0.3], emissive = 1, gravity = 0.2 });
            n++;
        });
        if (blade && w != null && fin && !L.wave) for (int j = -1; j <= 1; j++) { double a = yaw + j * 0.3; g.shots.add(new Shot { x = p.x + Math.sin(a), y = 1, z = p.z + Math.cos(a), vx = Math.sin(a) * 18, vz = Math.cos(a) * 18, dmg = D * 0.5, life = 0.5, pierce = 99, r = 0.8, color = [1, 0.4, 0.9], scale = [0.9, 0.12, 0.25], knock = 6, quiet = true }); }
        if (L.wave) for (int j = -2; j <= 2; j++) { double a = yaw + j * 0.28; g.shots.add(new Shot { x = p.x + Math.sin(a), y = 1, z = p.z + Math.cos(a), vx = Math.sin(a) * 18, vz = Math.cos(a) * 18, dmg = D * 0.6, life = 0.55, pierce = 99, r = 0.8, color = [1, 0.5, 0.95], scale = [0.9, 0.12, 0.25], knock = 6, quiet = true }); }
        startSwing(w, yaw, arc, radius, k == 2 ? -1 : 1, fin, 0);
        g.sfx.play("swing", pitch: fin ? 0.85 : 1);
        if (n != 0) { g.hitStop(fin ? 0.07 : 0.035, true); fx.addTrauma(fin ? 0.18 : 0.04); g.sfx.play("hit", pitch: fin ? 0.8 : 1); }
        fx.light([p.x + Math.sin(yaw), 1.4, p.z + Math.cos(yaw)], w != null ? [0.5, 0.72, 1] : [1, 0.75, 0.4], radius + 1, fin ? 1 : 0.6, 0.15);
        if (fin) fx.ring(p.x + Math.sin(yaw) * 1.4, 0.12, p.z + Math.cos(yaw) * 1.4, radius, w != null ? [0.5, 0.72, 1] : [1, 0.8, 0.4], 0.25);
    }
    // 원본의 sw = { swing: 0, ... } 와 `if (w) Object.assign(w, sw); else this.fistSwing = sw;` (slash, special 공용)
    void startSwing(WeaponInst w, double swingYaw, double swingArc, double swingR, double dir, bool fin, double T, string slot = null)
    {
        slot ??= w != null ? w.slot : "armR";
        bool fist = w == null;
        var o = w ?? (fistSwing = new WeaponInst());
        o.swing = 0; o.swingYaw = swingYaw; o.swingArc = swingArc; o.swingR = swingR; o.dir = dir; o.slot = slot; o.fist = fist; o.fin = fin; o.T = T;
    }

    // 원거리 발사 (팔 무기 직접 사격, 자동 무기 공용)
    void _fire(WeaponInst w, double yaw, double mul = 1)
    {
        var g = game; var p = g.player; var en = g.enemies; var fx = g.fx; var st = p.stats;
        var W = WEAPONS[w.id]; var L = lvOf(w);
        V3 mz = p.mech.muzzle(w.slot);
        V3 dir = [Math.sin(yaw), 0, Math.cos(yaw)];
        w.trackYaw = yaw; w.trackT = g.time;
        w.fireT = g.time; // 발사 표시: 기체 무기 발광 + 무기 슬롯 HUD 번쩍
        bool crit() => Math.random() < st.crit;
        double D = L.dmg * st.dmgMul * mul;
        var SS = st.sets ?? []; bool art = SS.Contains("artillery") && (w.id == "cannon" || w.id == "missile");
        w.cd = L.cd * (art ? 0.6 : 1);
        w.kick = 0.25;
        if (isManual(w)) p.lookAt(yaw, 0.35);
        if (w.id == "mg")
        {
            for (int k = 0; k < L.count; k++)
            {
                double off = (k - (L.count - 1) / 2) * 0.3, a = yaw + rr(-0.04, 0.04) + (k - (L.count - 1) / 2) * 0.03; bool c = crit();
                g.shots.add(new Shot { x = mz[0] + Math.cos(yaw) * off, y = mz[1], z = mz[2] - Math.sin(yaw) * off, vx = Math.sin(a) * 32, vz = Math.cos(a) * 32, dmg = c ? D * 2 : D, crit = c, pierce = L.pierce + st.pierce + (SS.Contains("hive") ? 2 : 0), life = 0.5 * st.rangeMul, color = w.evo ? [1, 0.92, 0.4] : [1, 0.85, 0.3], scale = L.count > 2 ? [0.1, 0.1, 0.9] : [0.14, 0.14, 0.9], knock = 2.5, quiet = !c });
            }
            fx.flash(mz, yaw, "cross", w.evo ? [1, 0.95, 0.5] : [1, 0.8, 0.3], 0.75 + rr(0, 0.35), 0.05);
            g.sfx.play("mg", vol: w.slot.startsWith("arm") ? 1 : 0.6, pitch: w.evo ? 1.25 : 1);
            if (w.slot.startsWith("arm")) p.recoil = Math.max(p.recoil, 0.18);
            if (Math.random() < 0.35) casing(mz, yaw, w.slot == "armL" ? -1 : 1);
            fx.light(mz, [1, 0.8, 0.4], 2.5, 0.6, 0.05);
        }
        else if (w.id == "shotgun")
        {
            for (int k = 0; k < L.pellets; k++)
            {
                double a = yaw + rr(-0.38, 0.38), sp = rr(20, 27); bool c = crit();
                g.shots.add(new Shot { x = mz[0], y = mz[1], z = mz[2], vx = Math.sin(a) * sp, vz = Math.cos(a) * sp, dmg = c ? D * 2 : D, crit = c, pierce = 1 + st.pierce, life = 0.3 * st.rangeMul, color = L.boom != 0 ? [1, 0.4, 0.15] : [1, 0.6, 0.25], shape = "pellet", scale = L.boom != 0 ? [0.2, 0.2, 0.5] : [0.13, 0.13, 0.42], knock = 7, r = 0.3, quiet = !c, aoe = L.boom != 0 ? L.boom * st.areaMul : 0, small = L.boom != 0 });
            }
            fx.flash(mz, yaw, "fan", L.boom != 0 ? [1, 0.4, 0.15] : [1, 0.65, 0.25], 1.7, 0.09); fx.muzzle(mz, dir, [1, 0.6, 0.25], 1);
            g.sfx.play("shotgun", pitch: L.boom != 0 ? 0.8 : 1);
            p.recoil = Math.max(p.recoil, 0.9); w.pump = 0.35;
            casing(mz, yaw, 1, true);
            fx.light(mz, [1, 0.6, 0.25], 4, 1.2, 0.08);
            for (int k = 0; k < 6; k++) fx.smoke.emit(new() { position = mz, velocity = [Math.sin(yaw) * 2 + rr(-0.5, 0.5), rr(0.3, 1), Math.cos(yaw) * 2 + rr(-0.5, 0.5)], life = 0.6, size = 3, sizeEnd = 5, color = [0.55, 0.52, 0.5], colorEnd = [0.3, 0.3, 0.32] });
            fx.addTrauma(0.06);
            p.kick(-dir[0] * 2, -dir[2] * 2);
        }
        else if (w.id == "missile")
        {
            var target = en.nearest(p.x, p.z, 17);
            for (int k = 0; k < L.count; k++)
            {
                double a = yaw + (k - (L.count - 1) / 2) * 0.5 + rr(-0.1, 0.1) + Math.PI * (Math.random() < 0.5 ? 0.15 : -0.15); bool c = crit();
                g.shots.add(new Shot { x = mz[0], y = mz[1] + 0.2, z = mz[2], vx = Math.sin(a) * 6, vz = Math.cos(a) * 6, maxSpeed = 17, homing = true, age = 0, target = target, dmg = c ? D * 2 : D, crit = c, aoe = L.aoe * st.areaMul * (art ? 1.4 : 1), life = 2.6, r = 0.35, color = [1, 0.6, 0.3] });
                for (int j = 0; j < 3; j++) fx.smoke.emit(new() { position = mz, velocity = [rr(-1, 1), rr(1, 2), rr(-1, 1)], life = 0.5, size = 3, sizeEnd = 1, color = [0.6, 0.58, 0.6], colorEnd = [0.3, 0.3, 0.33] });
            }
            fx.flash(mz, yaw, "vent", [1, 0.6, 0.3], 0.9, 0.1);
            g.sfx.play("missile");
        }
        else if (w.id == "cannon")
        {
            bool c = crit();
            g.shots.add(new Shot { x = mz[0], y = mz[1], z = mz[2], vx = dir[0] * 19, vz = dir[2] * 19, dmg = c ? D * 2 : D, crit = c, aoe = L.aoe * st.areaMul * (art ? 1.4 : 1), life = 0.85 * st.rangeMul, r = 0.35, color = [1, 0.55, 0.2], shape = "slug", scale = w.evo ? [0.42, 0.42, 1] : [0.24, 0.24, 0.62], knock = 8, march = L.march });
            if (w.evo) { fx.addTrauma(0.12); p.recoil = Math.max(p.recoil, 0.6); }
            fx.flash(mz, yaw, "blast", [1, 0.6, 0.2], w.evo ? 2.8 : 1.9, 0.1); fx.shock(mz[0] + dir[0] * 0.4, mz[2] + dir[2] * 0.4, 1.3, [0.8, 0.7, 0.6], 0.2);
            fx.light(mz, [1, 0.6, 0.25], 4, 1.2, 0.1);
            for (int k = 0; k < 5; k++) fx.smoke.emit(new() { position = mz, velocity = [dir[0] * 2 + rr(-0.6, 0.6), rr(0.3, 1.2), dir[2] * 2 + rr(-0.6, 0.6)], life = 0.7, size = 3, sizeEnd = 5, color = [0.55, 0.52, 0.5], colorEnd = [0.3, 0.3, 0.32] });
            p.kick(-dir[0] * 2.5, -dir[2] * 2.5); w.kick = 0.6;
            g.sfx.play("shotgun", pitch: 0.6, vol: 0.8);
        }
        else if (w.id == "laser")
        {
            double fan = L.fan != 0 ? L.fan : 1;
            bool rail = SS.Contains("railgun");
            if (rail && !w.echoing) { w.echo = 0.14; w.echoYaw = yaw; }
            for (int k = 0; k < fan; k++) beam(mz, yaw + (k - (fan - 1) / 2) * 0.22, W.range * st.rangeMul, L.width * st.areaMul * (rail ? 1.5 : 1), D, fan > 1 ? [1, 0.55, 1] : [0.45, 1, 1]);
            p.kick(-dir[0] * 4, -dir[2] * 4);
            p.recoil = Math.max(p.recoil, 1);
        }
        else if (w.id == "flamer") flame(w, yaw, L, D, mz);
        else if (w.id == "rod") { whip(w, yaw, L, D, w.dir == 1 ? -1 : 1); if (L.@double) { w.again = 0.17; w.againD = D; } }
        else if (w.id == "tesla")
        {
            // 가까운 적부터 연쇄. forks 면 서로 다른 적에서 번개 여러 줄기
            var starts = new List<Enemy>(); double R0 = W.range * st.rangeMul;
            for (int k = 0; k < (L.forks != 0 ? L.forks : 1); k++) { var t = en.nearest(mz[0], mz[2], R0, starts.length > 0 ? starts[0] : null); if (t != null && !starts.includes(t)) starts.push(t); }
            foreach (var t in starts) zap(mz, t, L, D);
            fx.flash(mz, yaw, "star", [0.6, 0.85, 1], 1.1, 0.1); fx.light(mz, [0.6, 0.85, 1], 4, 1.2, 0.12);
            g.sfx.play("beam", vol: 0.4, pitch: 1.7);
        }
        else if (w.id == "mine")
        {
            for (int k = 0; k < L.count; k++)
            {
                double a = Math.random() * Math.PI * 2, d = rr(1.4, 3.8) * Math.sqrt(st.areaMul); bool c = crit();
                g.shots.mine(new Mine { x0 = mz[0], z0 = mz[2], y0 = mz[1], x = p.x + Math.cos(a) * d, z = p.z + Math.sin(a) * d, dmg = c ? D * 2 : D, aoe = L.aoe * st.areaMul, chain = L.chain });
            }
            g.sfx.play("clank", vol: 0.35, pitch: 1.5);
        }
        else if (w.id == "disc")
        {
            for (int k = 0; k < L.count; k++)
            {
                double a = yaw + (k - (L.count - 1) / 2) * 0.45;
                g.shots.disc(new Disc { x = mz[0], z = mz[2], vx = Math.sin(a) * 21 * st.rangeMul, vz = Math.cos(a) * 21 * st.rangeMul, dmg = D, size = L.size * st.areaMul, evo = w.evo });
            }
            g.sfx.play("swing", pitch: 1.4, vol: 0.6);
        }
        else if (w.id == "stomp")
        {
            quake(L.radius * st.areaMul, D);
            for (int k = 1; k < L.waves; k++) waves.push(new QuakeWave { t = k * 0.28, r = L.radius * st.areaMul * (1 + k * 0.3), D = D });
        }
        else if (w.id == "gravity")
        {
            // 적이 가장 많이 몰린 곳 (무작위 후보 10개 중)
            var best = autoTarget; int bn = 0;
            for (int k = 0; k < 10 && en.list.length > 0; k++)
            {
                var e = en.list[(int)(Math.random() * en.list.length)];
                if (e.dead || e.spawnT < 0.3 || Math.hypot(e.x - p.x, e.z - p.z) > W.range * st.rangeMul) continue;
                int c = 0; en.each(e.x, e.z, 3, (_) => c++);
                if (c > bn) { bn = c; best = e; }
            }
            if (best == null) return;
            g.shots.well(new Well { x = best.x, z = best.z, r = L.radius * st.areaMul, dps = D, dur = L.dur, pop = L.pop });
            fx.ring(best.x, 0.12, best.z, L.radius * st.areaMul, [0.7, 0.45, 1], 0.35);
            g.sfx.play("beam", vol: 0.5, pitch: 0.5);
        }
        else if (w.id == "gauss")
        {
            // 사거리 안에서 체력이 가장 많은 적 (정예, 수호자 우선)
            var t = autoTarget; double hp = 0;
            en.each(p.x, p.z, W.range * st.rangeMul, (e) => { if (e.hp > hp) { hp = e.hp; t = e; } });
            double a0 = t != null ? Math.atan2(t.x - mz[0], t.z - mz[2]) : yaw, fan = L.fan != 0 ? L.fan : 1;
            for (int k = 0; k < fan; k++) beam(mz, a0 + (k - (fan - 1) / 2) * 0.12, 30 * st.rangeMul, L.width * st.areaMul, D, w.evo ? [1, 0.5, 0.3] : [1, 0.85, 0.35], 2, L.crit);
            p.kick(-Math.sin(a0) * 3, -Math.cos(a0) * 3);
            w.kick = 0.8;
        }
        else if (w.id == "cluster")
        {
            var t = autoTarget;
            for (int k = 0; k < L.shells; k++)
            {
                double tx = (t != null ? t.x : p.x) + (k != 0 ? rr(-3, 3) : 0), tz = (t != null ? t.z : p.z) + (k != 0 ? rr(-3, 3) : 0);
                g.shots.lob(new Lob { x = mz[0], y = mz[1], z = mz[2], tx = tx, tz = tz, T = 0.75 + k * 0.12, dmg = D, aoe = L.aoe * st.areaMul, bomblets = L.bomblets, spread = Math.sqrt(st.areaMul) });
                fx.ring(tx, 0.1, tz, L.aoe * 1.3 * st.areaMul, [1, 0.45, 0.25], 0.75 + k * 0.12);
            }
            for (int k = 0; k < 4; k++) fx.smoke.emit(new() { position = mz, velocity = [rr(-1, 1), rr(2, 3), rr(-1, 1)], life = 0.6, size = 3, sizeEnd = 5, color = [0.6, 0.58, 0.6], colorEnd = [0.3, 0.3, 0.33] });
            fx.flash(mz, yaw, "vent", [1, 0.6, 0.25], 1.4, 0.1); fx.shock(p.x, p.z, 1.6, [0.7, 0.6, 0.5], 0.22);
            g.sfx.play("shotgun", pitch: 0.5, vol: 0.6);
        }
        else if (w.id == "ricochet")
        {
            for (int k = 0; k < L.count; k++)
            {
                double a = yaw + (k - (L.count - 1) / 2) * 0.14; bool c = crit();
                g.shots.add(new Shot { x = mz[0], y = mz[1], z = mz[2], vx = Math.sin(a) * 28, vz = Math.cos(a) * 28, dmg = c ? D * 2 : D, crit = c, bounce = L.bounce, life = 0.6 * st.rangeMul, color = w.evo ? [1, 0.5, 1] : [0.75, 1, 0.45], shape = "gem", scale = [0.2, 0.2, 0.42], knock = 2.5, quiet = !c });
            }
            fx.flash(mz, yaw, "star", [0.8, 1, 0.5], 0.8, 0.07);
            g.sfx.play("mg", pitch: 0.8, vol: 0.5);
        }
        else if (w.id == "harpoon")
        {
            for (int k = 0; k < L.count; k++) if (g.shots.harpoons.length < 12) g.shots.harpoons.push(new Harpoon { x = mz[0], y = Math.min(1.2, mz[1]), z = mz[2], yaw = yaw + (k - (L.count - 1) / 2) * 0.3, slot = w.slot, reach = L.reach * st.rangeMul, dmg = D, t = 0, back = false, color = W.color, src = g.dmgSrc });
            fx.flash(mz, yaw, "ring", W.color, 0.9, 0.09); w.kick = 0.6;
            g.sfx.play("clank", pitch: 0.7, vol: 0.6); g.sfx.play("swing", pitch: 1.6, vol: 0.4);
        }
        else if (w.id == "frost")
        {
            for (int k = 0; k < L.count; k++)
            {
                double a = yaw + (k - (L.count - 1) / 2) * 0.4; bool c = crit(); double d = autoTarget != null ? Math.hypot(autoTarget.x - mz[0], autoTarget.z - mz[2]) : 8;
                g.shots.add(new Shot { x = mz[0], y = Math.min(1.4, mz[1]), z = mz[2], vx = Math.sin(a) * 15, vz = Math.cos(a) * 15, dmg = c ? D * 2 : D, crit = c, aoe = L.aoe * st.areaMul, ice = L.dur, life = Math.min(1.1 * st.rangeMul, d / 15 + 0.05), r = 0.35, color = W.color, shape = "shard", scale = [0.3, 0.3, 0.75] });
            }
            fx.flash(mz, yaw, "star", W.color, 1.2, 0.1); fx.gather(mz, 0.8, W.color, 8, 0.1);
            g.sfx.play("beam", vol: 0.35, pitch: 1.9);
        }
        else if (w.id == "drill")
        {
            for (int k = 0; k < L.count; k++) if (g.shots.drills.length < 12) g.shots.drills.push(new Drill { x = mz[0], z = mz[2], yaw = yaw + (k - (L.count - 1) / 2) * 0.7, dmg = D, size = L.size * Math.sqrt(st.areaMul), dur = L.dur, t = 0, tick = 0, hot = 0, color = W.color, src = g.dmgSrc });
            fx.dust(mz[0], mz[2], 6); fx.shock(mz[0], mz[2], 1.2, W.color, 0.2); g.sfx.play("clank", pitch: 0.5, vol: 0.6);
        }
    }

    // ---- 새 무기 공용 동작 ----
    // 화염: 부채꼴 안의 적에게 짧은 피해 + 화상
    static readonly V3[] FLAME_BLUE = [[1, 1, 1], [0.8, 0.95, 1], [0.5, 0.75, 1], [0.3, 0.45, 1], [0.18, 0.22, 0.65], [0.24, 0.24, 0.3]];
    static readonly V3[] FLAME_RED = [[1, 1, 0.85], [1, 0.95, 0.5], [1, 0.75, 0.2], [1, 0.52, 0.1], [0.88, 0.28, 0.08], [0.5, 0.16, 0.1], [0.28, 0.22, 0.22]];
    void _flame(WeaponInst w, double yaw, WeaponStats L, double D, V3 mz)
    {
        var g = game; var p = g.player; var en = g.enemies; var fx = g.fx; var st = p.stats;
        double reach = WEAPONS["flamer"].range * st.rangeMul * (L.far != 0 ? L.far : 1), half = (L.cone * st.areaMul) / 2;
        en.each(p.x, p.z, reach, (e) =>
        {
            double dx = e.x - p.x, dz = e.z - p.z, d = Math.hypot(dx, dz); if (d == 0) d = 1;
            if (Math.abs(wrapA(Math.atan2(dx, dz) - yaw)) > half + e.r / d) return;
            bool c = Math.random() < st.crit;
            en.hit(e, c ? D * 2 : D, dx / d, dz / d, 1.2, crit: c, quiet: !c);
            ignite(e, L.burn * st.dmgMul);
        });
        // 불길: 굵은 도트 불꽃이 부채꼴로 쏟아져 사거리 끝까지 간다 (레벨이 오를수록 많고 굵게)
        bool blue = w.evo; double vk = this.vk("flamer");
        var ramp = blue ? FLAME_BLUE : FLAME_RED;
        double n = Math.round(24 * vk);
        for (int k = 0; k < n; k++)
        {
            double a = yaw + rr(-half, half) * Math.sqrt(R()), life = rr(0.1, 0.46), sp = (reach * rr(0.8, 1.08) * 2.6) / (1 - Math.exp(-2.6 * life));
            fx.px.emit(new() { position = [mz[0] + rr(-0.1, 0.1), mz[1] + rr(-0.1, 0.1), mz[2] + rr(-0.1, 0.1)], velocity = [Math.sin(a) * sp, rr(-0.5, 1.8), Math.cos(a) * sp], life = life, size = Math.round(rr(2, 3)), sizeEnd = Math.round(rr(4, 7) * Math.sqrt(vk)), ramp = ramp, emissive = 0.85, gravity = -0.08, hard = true });
        }
        fx.pxr.emit(new() { position = mz, velocity = [0, 0, 0], life = 0.05, size = Math.round(4 * vk), sizeEnd = 3, ramp = [ramp[0], ramp[1]], emissive = 0.8, hard = true });
        // 바닥 불씨 + 끝자락 연기
        for (int k = 0; k < 2; k++) { double a = yaw + rr(-half, half), d = reach * rr(0.4, 1); fx.px.emit(new() { position = [p.x + Math.sin(a) * d, 0.15, p.z + Math.cos(a) * d], velocity = [rr(-0.5, 0.5), rr(1, 2.5), rr(-0.5, 0.5)], life = rr(0.3, 0.6), size = Math.round(rr(1, 2)), sizeEnd = 1, ramp = ramp[2..6], emissive = 0.8, gravity = 0.15, hard = true }); }
        if (Math.random() < 0.5) { double d = reach * rr(0.8, 1.1); fx.px.emit(new() { position = [mz[0] + Math.sin(yaw) * d, 1.2, mz[2] + Math.cos(yaw) * d], velocity = [rr(-0.5, 0.5), 1.6, rr(-0.5, 0.5)], life = 0.8, size = 4, sizeEnd = 2, ramp = [[0.42, 0.38, 0.4], [0.3, 0.28, 0.31], [0.2, 0.19, 0.22]], emissive = 0, gravity = -0.05, hard = true }); }
        fx.light([mz[0] + Math.sin(yaw) * 2, 1, mz[2] + Math.cos(yaw) * 2], blue ? [0.5, 0.7, 1] : [1, 0.55, 0.2], 5, 0.9, 0.1);
        g.sfx.play("missile", vol: 0.3, pitch: 0.55);
    }
    public void ignite(Enemy e, double dps) { if (burns.TryGetValue(e, out var b)) { b.t = 2; b.dps = Math.max(b.dps, dps); } else burns.Add(e, new Burn { t = 2, dps = dps, tick = 0.3 }); }
    void _updateBurns(double dt)
    {
        var en = game.enemies; var fx = game.fx;
        for (int i = 0; i < burns.Count; i++)
        {
            var (e, b) = burns.GetAt(i);
            if (e.dead || (b.t -= dt) <= 0) { burns.RemoveAt(i--); continue; }
            if ((b.tick -= dt) <= 0) { b.tick = 0.3; en.hit(e, b.dps * 0.3, 0, 0, 0, quiet: true); }
            if (Math.random() < 0.3) fx.trail.emit(new() { position = [e.x + rr(-0.3, 0.3), 0.6 + e.y, e.z + rr(-0.3, 0.3)], velocity = [0, rr(1, 2), 0], life = 0.3, size = 2, sizeEnd = 3, color = [1, 0.8, 0.3], colorEnd = [1, 0.2, 0.05], emissive = 1, gravity = 0 });
        }
    }
    // 채찍: 중거리 부채꼴을 휩쓸고 맞은 적을 끌어당긴다
    void _whip(WeaponInst w, double yaw, WeaponStats L, double D, double dir)
    {
        var g = game; var p = g.player; var en = g.enemies; var fx = g.fx; var st = p.stats;
        double reach = L.reach * st.areaMul, arc = L.arc;
        int n = 0;
        en.each(p.x, p.z, reach, (e) =>
        {
            double dx = e.x - p.x, dz = e.z - p.z, d = Math.hypot(dx, dz); if (d == 0) d = 1;
            if (Math.abs(wrapA(Math.atan2(dx, dz) - yaw)) > arc / 2 + e.r / d) return;
            bool c = Math.random() < st.crit;
            en.hit(e, c ? D * 2 : D, -dx / d, -dz / d, Math.min(9, d * 1.5), crit: c, stun: L.stun != 0 ? L.stun : 0.2);
            fx.hitSpark([e.x, 1, e.z], w.evo ? [0.6, 0.8, 1] : [1, 0.6, 0.2], 4);
            n++;
        });
        p.lookAt(yaw, 0.35);
        w.swing = 0; w.swingYaw = yaw; w.swingArc = arc; w.swingR = reach; w.dir = dir; w.fist = false; w.fin = false; w.T = 0.13; w.col = w.evo ? [0.5, 0.75, 1] : [1, 0.5, 0.12]; w.thick = 0.13;
        g.sfx.play("swing", pitch: 1.25);
        if (n != 0) { g.sfx.play("hit", pitch: 1.15); fx.addTrauma(0.05); if (n >= 4) g.hitStop(0.03); }
    }
    // 번개 연쇄: 맞은 적에서 아직 안 맞은 가장 가까운 적으로 튄다 (튈 때마다 피해 -10%)
    public void zap(V3 from, Enemy start, WeaponStats L, double D)
    {
        var g = game; var en = g.enemies; var st = g.player.stats; var hit = new HashSet<Enemy>();
        Enemy cur = start; double dmg = D;
        for (int i = 0; i < L.chains && cur != null; i++)
        {
            hit.Add(cur);
            bool c = Math.random() < st.crit;
            en.hit(cur, c ? dmg * 2 : dmg, 0, 0, 2, crit: c, stun: L.stun != 0 ? L.stun : 0.25, quiet: !c && i > 0);
            V3 to = [cur.x, 1 + cur.y, cur.z];
            bolt(from, to, L.forks != 0 ? [0.85, 0.6, 1] : [0.55, 0.85, 1]);
            from = to; dmg *= 0.9;
            double J = L.jump * st.areaMul; var c0 = cur;
            double bd = J * J; cur = null;
            en.each(c0.x, c0.z, J, (e) => { if (hit.Contains(e)) return; double d = sq(e.x - c0.x) + sq(e.z - c0.z); if (d < bd) { bd = d; cur = e; } });
        }
    }
    // 번개: 꺾인 지그재그 선을 점으로 촘촘히 (흰 심 + 색 테두리), 끝에 작은 점 섬광
    public void bolt(V3 a, V3 b, V3 col)
    {
        var fx = game.fx; double L = Math.hypot(b[0] - a[0], b[1] - a[1], b[2] - a[2]); if (L == 0) L = 1; double segs = Math.max(2, Math.round(L / 0.7));
        var pts = new List<V3> { a };
        for (int i = 1; i < segs; i++) { double k = i / segs, j = 0.45; pts.push(new V3(a[0] + (b[0] - a[0]) * k + rr(-j, j), a[1] + (b[1] - a[1]) * k + rr(-j, j) * 0.6, a[2] + (b[2] - a[2]) * k + rr(-j, j))); }
        pts.push(b);
        V3[] core = [[1, 1, 1], [1, 1, 1], col], glow = [col, col.map((v) => v * 0.6)];
        for (int i = 0; i < pts.length - 1; i++)
        {
            V3 p = pts[i], q = pts[i + 1]; double n = Math.max(2, Math.ceil(Math.hypot(q[0] - p[0], q[1] - p[1], q[2] - p[2]) / 0.11));
            for (int k = 0; k < n; k++)
            {
                double t = k / n; V3 pos = [p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t, p[2] + (q[2] - p[2]) * t];
                double vk = this.vk(game.dmgSrc);
                fx.pxr.emit(new() { position = pos, velocity = [0, 0, 0], life = 0.22, size = Math.round(3 * Math.min(1.5, vk)), sizeEnd = 2, ramp = core, emissive = 1, hard = true });
                if (k % 2 == 0) fx.pxr.emit(new() { position = pos, velocity = [0, 0, 0], life = 0.16, size = Math.round(6 * Math.min(1.5, vk)), sizeEnd = 3, ramp = glow, emissive = 0.7, hard = true });
            }
        }
        fx.starPx(b, 4, col, 0.7, 0.12, Math.random());
        fx.shrapnel(b, 3, [[1, 1, 1], col], speed: [3, 7], life: [0.1, 0.2]);
        fx.light(b, col, 3, 0.8, 0.1);
    }
    // 충격파: 기체 주위를 쳐서 날려 보낸다
    public void quake(double r, double D)
    {
        var g = game; var p = g.player; var en = g.enemies; var fx = g.fx; var st = p.stats;
        en.each(p.x, p.z, r, (e) =>
        {
            double dx = e.x - p.x, dz = e.z - p.z, d = Math.hypot(dx, dz); if (d == 0) d = 1; bool c = Math.random() < st.crit;
            en.hit(e, c ? D * 2 : D, dx / d, dz / d, 13, crit: c, quiet: !c, launch: 5, stun: 0.4);
        });
        fx.shock(p.x, p.z, r, [1, 0.8, 0.45], 0.34); fx.after(0.07, () => fx.shock(p.x, p.z, r * 0.7, [1, 0.95, 0.8], 0.24)); fx.ring(p.x, 0.12, p.z, r, [1, 0.8, 0.45], 0.4);
        fx.ring(p.x, 0.14, p.z, r * 0.6, [1, 0.95, 0.8], 0.25);
        for (int k = 0; k < 14; k++) { double a = (k / 14.0) * Math.PI * 2; fx.dust(p.x + Math.cos(a) * r * 0.8, p.z + Math.sin(a) * r * 0.8, 1); }
        fx.addTrauma(0.14);
        p.recoil = Math.max(p.recoil, 0.5);
        g.sfx.play("bigboom", vol: 0.45, pitch: 1.3);
    }
    void _updateWaves(double dt)
    {
        for (int i = waves.length - 1; i >= 0; i--) { var q = waves[i]; if ((q.t -= dt) <= 0) { quake(q.r, q.D); waves.splice(i, 1); } }
    }

    // ---- 세트 각성 / 초월 효과 ----
    void updateSetFx(double dt)
    {
        var g = game; var p = g.player; var st = p.stats; var en = g.enemies; var fx = g.fx; var SS = st.sets ?? [];
        // 레일건: 빔 두 번째 발사
        var ws = list;
        for (int i = 0; i < ws.Count; i++) { var w = ws[i]; if (w.echo > 0 && (w.echo -= dt) <= 0) { w.echoing = true; fire(w, w.echoYaw); w.echoing = false; w.cd = lvOf(w).cd; } }
        // 요새 포격: 4초마다 주변에 포탄 6발
        if (SS.Contains("artillery") && (artT = (artT ?? 2) - dt) <= 0)
        {
            artT = 4;
            for (int i = 0; i < 6; i++)
            {
                var t = pickAny(en.list);
                double x = t != null ? t.x : p.x + rr(-8, 8), z = t != null ? t.z : p.z + rr(-8, 8);
                en.blast(x, z, 2.2 * st.areaMul, 45 * st.dmgMul, false, 0.25 + i * 0.12);
                fx.light([x, 3, z], [1, 0.6, 0.2], 3, 0.6, 0.25);
            }
            g.sfx.play("missile", pitch: 0.7);
        }
        // 검귀: 대시로 지나간 적을 벤다
        if (SS.Contains("blade") && p.dashT > 0) en.each(p.x, p.z, p.r + 1.4, (e) =>
        {
            if (e.bladeId == p.dashId) return;
            e.bladeId = p.dashId;
            en.hit(e, 40 * st.dmgMul, p.dashDir[0], p.dashDir[1], 6, stun: 0.3);
            fx.hitSpark([e.x, 1, e.z], [1, 0.4, 0.85], 6);
            g.sfx.play("hit");
        });
        // 초월: 0.5초마다 근처 적에게 번개
        if (st.transcend && (zapT = (zapT ?? 0.5) - dt) <= 0)
        {
            zapT = 0.5;
            var near = new List<Enemy>(); en.each(p.x, p.z, 11, (e) => near.push(e));
            var t = pickAny(near);
            if (t != null)
            {
                en.hit(t, 50 * st.dmgMul, 0, 0, 3, stun: 0.4);
                // 하늘에서 지그재그로 떨어지는 번개
                bolt([t.x + rr(-1.5, 1.5), 9, t.z + rr(-1.5, 1.5)], [t.x, 0.3, t.z], [0.55, 0.85, 1]);
                fx.light([t.x, 2, t.z], [0.6, 0.85, 1], 5, 1.4, 0.12);
                fx.ring(t.x, 0.12, t.z, 1.6, [0.6, 0.85, 1], 0.2);
                g.sfx.play("beam", vol: 0.35, pitch: 1.6);
            }
        }
    }
    // l[(Math.random() * l.length) | 0]. 빈 목록이면 null 이지만 난수는 똑같이 한 번 뽑는다
    static Enemy pickAny(List<Enemy> l) { int i = (int)(Math.random() * l.Count); return i < l.Count ? l[i] : null; }

    // 탄피: 옆으로 튀어 바닥에 떨어진다
    void casing(V3 mz, double yaw, double side = 1, bool big = false)
    {
        var fx = game.fx; double sx = Math.cos(yaw) * side, sz = -Math.sin(yaw) * side;
        fx.sparks.emit(new() { position = [mz[0] - Math.sin(yaw) * 0.4, mz[1] + 0.05, mz[2] - Math.cos(yaw) * 0.4], velocity = [sx * rr(2, 4) - Math.sin(yaw), rr(2.5, 4), sz * rr(2, 4) - Math.cos(yaw)], life = rr(0.35, 0.55), size = big ? 3 : 2, sizeEnd = big ? 2 : 1, color = big ? [0.9, 0.25, 0.2] : [0.8, 0.65, 0.35], colorEnd = big ? [0.6, 0.15, 0.1] : [0.5, 0.4, 0.2], emissive = 0, gravity = 2.2 });
    }

    public void beam(V3 mz, double yaw, double len, double width, double D, V3 color, double launch = 0, double critAdd = 0)
    {
        var g = game; var en = g.enemies; var fx = g.fx; var st = g.player.stats;
        V3 dir = [Math.sin(yaw), 0, Math.cos(yaw)];
        var hitList = new List<Enemy>();
        en.each(mz[0] + dir[0] * len / 2, mz[2] + dir[2] * len / 2, len / 2 + 1, (e) =>
        {
            double rx = e.x - mz[0], rz = e.z - mz[2], t = rx * dir[0] + rz * dir[2];
            if (t < -0.5 || t > len) return;
            if (Math.abs(rx * dir[2] - rz * dir[0]) < width / 2 + e.r) hitList.push(e);
        });
        foreach (var e in hitList) { bool c = Math.random() < st.crit + critAdd; en.hit(e, c ? D * 2 : D, dir[0], dir[2], 6 + launch, crit: c, launch: launch); }
        g.shots.beam(mz, yaw, len, Math.min(width, 1.0), color);
        g.sfx.play("beam", pitch: width > 2 ? 0.7 : 1);
        fx.flash(mz, yaw, "ring", color, 0.8 + Math.min(1.2, width), 0.12); fx.shock(mz[0], mz[2], 1.4 + width, color, 0.2);
        fx.light(mz, color, 3.5, 0.9, 0.14);
        fx.light([mz[0] + dir[0] * len * 0.5, 1, mz[2] + dir[2] * len * 0.5], color, 4, 0.6, 0.14);
        for (int k = 0; k < 18; k++)
        {
            double t = Math.random() * len;
            fx.sparks.emit(new() { position = [mz[0] + dir[0] * t, mz[1], mz[2] + dir[2] * t], velocity = [rr(-2, 2), rr(1, 4), rr(-2, 2)], life = rr(0.2, 0.45), size = 2, sizeEnd = 1, color = [0.9, 1, 1], colorEnd = [0.3, 0.7, 1], emissive = 1, gravity = 0.3 });
        }
        fx.addTrauma(0.15);
        if (hitList.length >= 3) g.hitStop(0.035);
    }

    // ---------- 특수기 ----------
    void _special()
    {
        var g = game; var p = g.player; var en = g.enemies; var fx = g.fx; var st = p.stats;
        string kind = primaryKind; var w = primary;
        specialT = st.specialCd;
        double yaw = p.attackYaw(14);
        p.lookAt(yaw, 0.6);
        V3 C = [p.x, 1.2, p.z]; (double x, double z) F = (Math.sin(yaw), Math.cos(yaw));
        // 공통 예비 동작: 몸 쪽으로 점이 빨려들며 번쩍 (짧게)
        fx.light([p.x, 1.6, p.z], [1, 0.9, 0.6], 3.2, 0.7, 0.1);
        if (kind == "mg")
        {
            // 탄막: 기체 발밑에 고정 고리, 이후 1.1초 동안 부채꼴 연사 (updateBarrage)
            fx.gather([p.x, 1.1, p.z], 1.6, [1, 0.85, 0.3], 14);
            fx.ring(p.x, 0.12, p.z, 1.8, [1, 0.85, 0.3], 0.2);
            barrage = 1.1; barrageYaw = yaw; barrageT = 0;
            g.sfx.play("clank", pitch: 1.3);
        }
        else if (kind == "shotgun")
        {
            // 슬러그 산탄: 부채꼴 한 방. 부채꼴 모양 그대로 점이 뻗는다
            var L = lvOf(w); double D = L.dmg * 4 * st.dmgMul, R = 4.2 * st.areaMul;
            V3 mz = p.mech.muzzle("armR");
            en.each(p.x + F.x * 3, p.z + F.z * 3, R, (e) =>
            {
                double a = Math.atan2(e.x - p.x, e.z - p.z);
                if (Math.abs(angDiff(a, yaw)) > 0.9) return;
                double d = Math.hypot(e.x - p.x, e.z - p.z); if (d == 0) d = 1;
                en.hit(e, D, (e.x - p.x) / d, (e.z - p.z) / d, 22, launch: 8, stun: 0.6);
            });
            fx.impact(mz, [1, 0.75, 0.3], 1.2);
            fx.streaks(mz, 30, [1, 0.8, 0.35], dir: F, spread: 1.7, speed: [18, 32], life: 0.22, up: 0.08);
            // 부채꼴 테두리: 두 가장자리와 끝 호
            fx.slashArc(mz[0], 0.5, mz[2], R + 1.5, yaw - 0.85, 1.7, [1, 0.7, 0.25], 0.16, 1, 2);
            fx.fireball([mz[0] + F.x * 1.2, 0.9, mz[2] + F.z * 1.2], 0.55);
            fx.after(0.05, () => fx.fireball([mz[0] + F.x * 2.6, 0.8, mz[2] + F.z * 2.6], 0.35));
            p.kick(-F.x * 12, -F.z * 12);
            fx.addTrauma(0.35); g.hitStop(0.07);
            g.sfx.play("bigboom", vol: 0.7);
        }
        else if (kind == "laser")
        {
            // 극대 빔: 판정은 넓게, 그림은 가는 흰 심 + 색 테두리. 길게 남지 않고 0.35초에 잦아든다
            var L = lvOf(w); V3 bm = p.mech.muzzle("armR");
            fx.gather(bm, 1.4, [1, 0.5, 1], 18, 0.1);
            beam(bm, p.muzzleYaw(bm, yaw, 20), 26, 2.4 * st.areaMul, L.dmg * 3 * st.dmgMul, [1, 0.5, 1], 5);
            fx.impact(bm, [1, 0.5, 1], 1.4);
            for (int k = 1; k <= 6; k++) { V3 q = [bm[0] + F.x * k * 4, bm[1], bm[2] + F.z * k * 4]; fx.after(k * 0.02, () => fx.shrapnel(q, 4, [[1, 1, 1], [1, 0.75, 1], [1, 0.5, 1], [0.6, 0.3, 0.6]], speed: [4, 9], life: [0.12, 0.26], up: [1, 4])); }
            p.kick(-F.x * 10, -F.z * 10);
            fx.addTrauma(0.45); g.hitStop(0.09);
        }
        else if (kind == "flamer")
        {
            // 화염 폭풍: 360° 로 불 점이 납작하게 퍼져 나간다 (화면을 덮는 덩어리 없이)
            var L = lvOf(w); double r = 5.2 * st.areaMul * (L.far != 0 ? L.far : 1), D = L.dmg * 9 * st.dmgMul;
            en.each(p.x, p.z, r, (e) =>
            {
                double d = Math.hypot(e.x - p.x, e.z - p.z); if (d == 0) d = 1;
                en.hit(e, D, (e.x - p.x) / d, (e.z - p.z) / d, 12, stun: 0.4);
                ignite(e, L.burn * 2 * st.dmgMul);
            });
            V3[] ramp = w.evo ? [[1, 1, 1], [0.75, 0.92, 1], [0.4, 0.65, 1], [0.2, 0.35, 0.9], [0.18, 0.2, 0.35]] : [[1, 1, 1], [1, 0.95, 0.55], [1, 0.72, 0.22], [1, 0.42, 0.12], [0.72, 0.18, 0.1], [0.3, 0.24, 0.24]];
            for (int k = 0; k < 90; k++)
            {
                double a = (k / 90.0) * 6.28 + rr(-0.04, 0.04), sp = r * rr(2.2, 3.1) / 0.32;
                fx.pxr.emit(new() { position = [p.x + Math.sin(a) * 0.6, rr(0.3, 1.1), p.z + Math.cos(a) * 0.6], velocity = [Math.sin(a) * sp * 0.32, rr(0, 1), Math.cos(a) * sp * 0.32], life = rr(0.24, 0.34), size = k % 4 != 0 ? 2 : 3, sizeEnd = 1, ramp = ramp, emissive = 0.75, hard = true });
            }
            fx.ring(p.x, 0.12, p.z, r, w.evo ? [0.5, 0.75, 1] : [1, 0.55, 0.2], 0.3);
            fx.fireball(C, 0.7, ramp);
            for (int k = 0; k < 8; k++) { double a = (k / 8.0) * 6.28; V3 q = [p.x + Math.sin(a) * r * 0.8, 0.6, p.z + Math.cos(a) * r * 0.8]; fx.after(0.12 + k * 0.012, () => fx.fireball(q, 0.3, ramp)); }
            fx.light([p.x, 1.5, p.z], [1, 0.55, 0.2], r + 1, 0.9, 0.2);
            g.sfx.play("bigboom", vol: 0.6); fx.addTrauma(0.3); g.hitStop(0.06);
        }
        else if (kind == "rod")
        {
            // 회전 채찍: 360° 로 휘둘러 주위 적을 끌어당기며 굳힌다
            var L = lvOf(w); double r = L.reach * 1.15 * st.areaMul, D = L.dmg * 2.4 * st.dmgMul;
            V3 col = w.evo ? [0.5, 0.75, 1] : [1, 0.55, 0.15];
            en.each(p.x, p.z, r, (e) =>
            {
                double d = Math.hypot(e.x - p.x, e.z - p.z); if (d == 0) d = 1;
                en.hit(e, D, -(e.x - p.x) / d, -(e.z - p.z) / d, Math.min(14, d * 2), stun: 0.8);
            });
            w.swing = 0; w.swingYaw = yaw + Math.PI; w.swingArc = 6.28; w.swingR = r; w.dir = 1; w.fist = false; w.fin = true; w.T = 0.3; w.col = col; w.thick = 0.16;
            for (int i = 0; i < 4; i++) { int k = i; fx.after(k * 0.06, () => fx.slashArc(p.x, 0.9, p.z, r * (1 - k * 0.04), yaw + k * 1.57, 1.6, col, 0.14, 1, 1)); }
            fx.after(0.22, () => fx.gather([p.x, 1, p.z], r * 0.8, col, 20, 0.12));
            g.sfx.play("swing", pitch: 0.8); g.sfx.play("hit", pitch: 0.8);
            fx.addTrauma(0.3); g.hitStop(0.07);
        }
        else
        {
            // 회전 베기 / 로켓 펀치: 주변 360° 를 크게 쓸어 띄운다
            var L = w != null ? lvOf(w) : FIST;
            double radius = (L.radius + 1.6) * st.areaMul, D = L.dmg * 2.6 * st.dmgMul;
            en.each(p.x, p.z, radius, (e) =>
            {
                double d = Math.hypot(e.x - p.x, e.z - p.z); if (d == 0) d = 1;
                en.hit(e, D, (e.x - p.x) / d, (e.z - p.z) / d, 18, launch: 10, stun: 0.7);
            });
            startSwing(w, yaw + Math.PI, 6.28, radius, 1, true, 0.3, "armR");
            V3 sc = w != null ? (w.evo ? [0.85, 0.75, 1] : [0.5, 0.72, 1]) : [1, 0.75, 0.35];
            // 칼바람 호 두 겹이 차례로 한 바퀴 돌고, 끝에서 고리가 퍼진다
            for (int i = 0; i < 4; i++) { int k = i; fx.after(k * 0.05, () => fx.slashArc(p.x, 1, p.z, radius * 0.92, yaw + Math.PI + k * 1.57, 1.57, sc, 0.16, 1, 2)); }
            fx.after(0.2, () => fx.ring(p.x, 0.12, p.z, radius, sc, 0.2));
            g.sfx.play("swing", pitch: 0.7); g.sfx.play("hit", pitch: 0.7);
            fx.addTrauma(0.35); g.hitStop(0.08);
        }
    }
    void _updateBarrage(double dt)
    {
        var g = game; var p = g.player; var w = primary;
        barrage -= dt; barrageT -= dt;
        if (w == null) { barrage = 0; return; }
        p.attackSlow = 0.1;
        if (barrageT <= 0)
        {
            barrageT = 0.05;
            var L = lvOf(w);
            V3 mz = p.mech.muzzle("armR");
            for (int k = -2; k <= 2; k++)
            {
                double a = barrageYaw + k * 0.16 + rr(-0.05, 0.05);
                g.shots.add(new Shot { x = mz[0], y = mz[1], z = mz[2], vx = Math.sin(a) * 30, vz = Math.cos(a) * 30, dmg = L.dmg * 1.2 * p.stats.dmgMul, life = 0.6, pierce = 1, color = [1, 0.9, 0.4], scale = [0.09, 0.09, 0.6], knock = 3, quiet = true });
            }
            g.fx.muzzle(mz, [Math.sin(barrageYaw), 0, Math.cos(barrageYaw)], [1, 0.8, 0.3], 2);
            // 탄피: 옆으로 튀는 금색 점
            g.fx.shrapnel(mz, 2, [[1, 0.9, 0.5], [0.8, 0.6, 0.25]], dir: (Math.cos(barrageYaw), -Math.sin(barrageYaw)), spread: 0.8, speed: [3, 5], up: [3, 5], life: [0.3, 0.5]);
            p.lookAt(barrageYaw, 0.2);
        }
    }

    // 베기 연출: 칼 각도를 정해 궤적을 그리고, 몸 자세는 player.swingPose 에 맡긴다
    //  1, 2타와 채찍 = 좌우로 베기, 3타와 특수 = 몸 전체가 한 바퀴 도는 회전 베기
    void animSwing(WeaponInst w, double dt)
    {
        var g = game; var p = g.player; var fx = g.fx;
        bool turn = w.fin; double T = (turn ? 0.4 : w.T != 0 ? w.T : 0.14) / Math.max(1, p.stats.rateMul != 0 ? p.stats.rateMul : 1);
        double k0 = w.swing.Value / T;
        w.swing += dt;
        double k1 = Math.min(1, w.swing.Value / T);
        var si = p.mech.slotInfo[w.slot];
        if (k0 >= 1) { if (si != null) { double b = si.@base != 0 ? si.@base : w.evo ? 1.45 : 1; si.inner.scale = [b, b, b]; } w.swing = null; if (w.smear != null) { w.smear.own = null; w.smear = null; } if (w.fist) fistSwing = null; return; }
        // 처음엔 빠르게, 끝에서 감속 (휘두르는 손맛)
        double ease(double k) => 1 - Math.pow(1 - k, 3);
        // 회전 베기: 칼을 뒤로 뺀 채 몸이 먼저 돌고 칼이 따라와 앞지른다
        double lag(double k) => 0.3 * Math.sin(Math.PI * k) - 1.15 * (1 - k) * (1 - k); double circ(double k) => 6.283 * (1 - Math.pow(1 - k, 2.2));
        double @base = turn && w.T != 0 ? w.swingYaw - Math.PI : w.swingYaw, half = w.swingArc / 2;
        double at(double k) => turn ? circ(k) + lag(k) : w.swingArc * ease(k) - half;
        double aNow = @base + w.dir * at(k1), moved = Math.abs(at(k1) - at(Math.max(0, k0)));
        bool seen = !turn || w.swingArc > 5 || Math.abs(wrapA(aNow - @base)) < half + 0.25;   // 실제로 베는 범위에서만 궤적이 보인다
        double sz = p.size != 0 ? p.size : 1;
        double tilt = turn || w.swingArc > 5 ? 0 : Math.min(0.2, 0.7 / w.swingR), tipY = 1.05 * sz - Math.sin(tilt) * Math.sin(aNow - @base) * w.swingR; // 비스듬히 벤다 (칼끝이 바닥에 묻히지 않는 만큼만)
        p.setSwing(tiltK: tilt, rel: w.dir * (turn ? lag(k1) : Math.max(-1.9, Math.min(1.9, at(k1)))), spin: turn ? w.dir * circ(k1) : p.sw.spin, k: k1, dir: w.dir, fin: turn, fist: w.fist, slot: w.fist && w.dir < 0 ? "armL" : w.slot);
        // 칼날 궤적: 현재 칼끝까지의 꼬리 (최대 1.7rad)
        double span = Math.min(at(k1) - at(0), w.fist ? 1.1 : 1.7) + 0.05;
        V3 col = w.col ?? (w.fist ? new V3(1, 0.6, 0.2) : w.evo ? new V3(0.85, 0.75, 1) : new V3(0.45, 0.68, 1));
        if (seen && (moved > (turn ? 0.06 : 0.01) || k0 <= 0)) smear(p.x, 1.05 * sz, p.z, aNow, w.swingR * (w.fist ? 0.85 : 1), span, w.dir, col, w.thick != 0 ? w.thick : w.fin ? 0.3 : 0.24, w.fin ? 0.14 : 0.1, w, @base, tilt);
        // 칼끝 불꽃 몇 개
        if (!w.fist && seen && moved > 0.03 && Math.random() < 0.7) fx.sparks.emit(new() { position = [p.x + Math.sin(aNow) * w.swingR, tipY, p.z + Math.cos(aNow) * w.swingR], velocity = [Math.sin(aNow + w.dir * 1.57) * 4, 1.5, Math.cos(aNow + w.dir * 1.57) * 4], life = 0.2, size = 2, sizeEnd = 1, color = [1, 1, 1], colorEnd = col, emissive = 1, gravity = 0.5 });
        p.aimGoal = @base; p.aimHold = 0.12;
        if (si != null && !w.fist) { double b = si.@base != 0 ? si.@base : w.evo ? 1.45 : 1; si.inner.scale = [b, b, w.id == "saber" ? b * 1.6 : b]; }
    }

    // 자동 무기가 노릴 적: 가우스는 가장 튼튼한 적, 박격포는 가장 몰린 곳, 나머지는 가장 가까운 적
    Enemy pickTarget(WeaponInst w, double R, ArcDef A, string arcId, double face)
    {
        var p = game.player; var en = game.enemies;
        Enemy best = null; double score = -1e9;
        en.each(p.x, p.z, R, (e) =>
        {
            if (e.dead || e.spawnT < 0.2 || e.under || e.T.mine) return;
            double dx = e.x - p.x, dz = e.z - p.z, d = Math.hypot(dx, dz);
            if (A.half < Math.PI) { double da = Math.abs(wrapA(Math.atan2(dx, dz) - face)); if (arcId == "rear" ? Math.PI - da > A.half : da > A.half) return; }
            double s = -d;
            if (w.id == "gauss") s = e.hp;
            else if (w.id == "cluster") { int c = 0; en.each(e.x, e.z, 2.5, (_) => c++); s = c * 10 - d; }
            if (s > score) { score = s; best = e; }
        });
        return best;
    }

    // ---------- 자동 무기 (어깨/등) ----------
    void auto(double dt)
    {
        var g = game; var p = g.player; var en = g.enemies;
        var ws = list;
        for (int wi = 0; wi < ws.Count; wi++)
        {
            var w = ws[wi];
            var W = WEAPONS[w.id];
            double ch = CHARGE[w.id];
            if (ch != 0 && w.cd > 0 && w.cd < ch && !isManual(w) && (g.frame & 1) != 0 && en.nearest(p.x, p.z, W.range * p.stats.rangeMul) != null)
            {
                V3 mz0 = p.mech.muzzle(w.slot), c = W.color; double k = 1 - w.cd / ch;
                for (int i = 0; i < 2; i++) { double a = Math.random() * 6.28, b = rr(-1, 1), r = 0.9 - k * 0.4; g.fx.pxr.emit(new() { position = [mz0[0] + Math.cos(a) * r, mz0[1] + b * r * 0.6, mz0[2] + Math.sin(a) * r], velocity = [-Math.cos(a) * r / 0.12, -b * r * 0.6 / 0.12, -Math.sin(a) * r / 0.12], life = 0.12, size = 2, sizeEnd = 1, ramp = [c, [1, 1, 1]], emissive = 0.8, hard = true }); }
                if (k > 0.6) g.fx.pxr.emit(new() { position = mz0, velocity = [0, 0, 0], life = 0.04, size = Math.round(2 + k * 3), sizeEnd = 2, ramp = [[1, 1, 1], c], emissive = 0.8, hard = true });
            }
            // 쏘기 조금 전부터 포신이 목표 쪽으로 돈다 (모양만. 도는 건 Player.cs animate)
            if (SWIVEL.Contains(w.id) && w.cd > 0 && w.cd < 0.4 && !isManual(w) && (g.frame + list.indexOf(w)) % 4 == 0)
            {
                var t = pickTarget(w, W.range * p.stats.rangeMul, ARCS["any"], "any", 0);
                if (t != null) { w.trackYaw = Math.atan2(t.x - p.x, t.z - p.z); w.trackT = g.time; }
            }
            if (isManual(w) || w.id == "funnel" || W.passive || w.cd > 0) continue;
            V3 mz = p.mech.muzzle(w.slot);
            var target = en.nearest(p.x, p.z, W.range * p.stats.rangeMul);
            if (target == null) continue;
            if (w.id == "saber" || w.id == "rod") { w.cd = 0.5; continue; }
            // 장착 위치의 사격 방향 안에서 대상 고르기 (가우스는 가장 튼튼한 적, 박격포는 가장 몰린 곳)
            string arcId = ARC_FREE.Contains(w.id) ? "any" : slotArc(w.slot); var A = ARCS[arcId];
            double R = W.range * p.stats.rangeMul * A.rangeMul, face = p.yaw;
            var best = pickTarget(w, R, A, arcId, face);
            if (best == null) continue;
            // 팔 무기를 어깨에 달면 85% 위력, 방향이 좁을수록 피해 보너스
            autoTarget = best;
            fire(w, Math.atan2(best.x - mz[0], best.z - mz[2]), (W.prefer == "arm" ? 0.85 : 1) * A.dmg);
        }
        autoTarget = null;
    }

    // ---- 기체를 따라다니는 무기: 회전 톱날, 회전 포탑 ----
    //  update 와 장착 연출 중에 매 프레임, 격납고에선 syncBits 로 한 번 (가진 무기가 없으면 숨김)
    void _updateOrbitals(double dt, bool live = true)
    {
        var g = game; var p = g.player; var en = g.enemies; var fx = g.fx; var st = p.stats; double now = g.time;
        if (p.mech == null) return;
        var saw = get("saw"); var tur = get("turret");
        int n = 0;
        if (saw != null && p.mech.root.visible)
        {
            g.dmgSrc = "saw";
            var L = lvOf(saw); double R0 = L.radius * st.areaMul, big = L.big != 0 ? L.big : 1;
            saw.ang = saw.ang + L.spin * Math.sqrt(st.rateMul) * dt;
            (double cnt, double r, double sp)[] rings = L.ring2 ? [(L.blades / 2, R0, 1), (L.blades / 2, R0 * 0.55, -1.4)] : [(L.blades, R0, 1)];
            foreach (var (cnt, r, sp) in rings) for (int i = 0; i < cnt; i++)
            {
                double a = saw.ang * sp + (i / cnt) * Math.PI * 2, x = p.x + Math.sin(a) * r, z = p.z + Math.cos(a) * r;
                if (live) en.each(x, z, 0.45 * big, (e) =>
                {
                    if (e._saw > now) return;
                    e._saw = now + 0.3; saw.fireT = now;
                    bool c = Math.random() < st.crit; double D = L.dmg * st.dmgMul;
                    en.hit(e, c ? D * 2 : D, Math.sin(a + 1.57 * sp), Math.cos(a + 1.57 * sp), 4, crit: c, quiet: !c);
                    fx.shrapnel([x, 1, z], 5, [[1, 1, 0.8], [1, 0.8, 0.3], [1, 0.5, 0.15]], dir: (Math.sin(a + 1.57 * sp), Math.cos(a + 1.57 * sp)), spread: 1.2, speed: [4, 9], life: [0.12, 0.25], up: [1, 3]);
                    g.sfx.play("tink", pitch: 0.7);
                });
                double vk = this.vk("saw"), bs = (big > 1 ? 0.85 : 1.1) * vk;
                if (n < sawMesh.capacity) sawMesh.setAt(n++, m4.fromTRS([x, 1, z], [0, now * 18 * sp, 0], [bs, 1, bs]), saw.evo ? [1.1, 0.88, 0.55] : [1.05, 1.05, 1.1], 0.2);
                if (live && dt > 0) fx.pxr.emit(new() { position = [x, 1, z], velocity = [0, 0, 0], life = 0.12, size = Math.round(2 * Math.min(1.6, vk)), sizeEnd = 1, ramp = saw.evo ? [[1, 0.9, 0.5], [0.8, 0.5, 0.2]] : [[0.85, 0.92, 1], [0.45, 0.5, 0.65]], emissive = 0.5, hard = true });
            }
        }
        sawMesh.count = n; sawMesh.dirty = true;

        double nb = tur != null && p.mech.root.visible ? lvOf(tur).beams : 0;
        if (nb != 0)
        {
            g.dmgSrc = "turret";
            var L = lvOf(tur); double len = L.len * st.rangeMul, vk = this.vk("turret"); V3 mz = [p.x, 1.0 * (p.size != 0 ? p.size : 1), p.z];
            tur.ang = tur.ang + L.spin * Math.sqrt(st.rateMul) * dt;
            var tsi = p.mech.slotInfo[tur.slot];
            if (tsi != null) tsi.inner.rotation.y = tur.ang - p.mech.root.rotation.y - (p.mech.upper?.rotation.y ?? 0);
            if (live) en.each(p.x, p.z, len, (e) =>
            {
                if (e._tur > now) return;
                double dx = e.x - p.x, dz = e.z - p.z, d = Math.hypot(dx, dz), ea = Math.atan2(dx, dz); if (d == 0) d = 1;
                for (int i = 0; i < nb; i++)
                {
                    if (Math.abs(wrapA(ea - tur.ang - (i / nb) * Math.PI * 2)) * d > 0.35 + e.r) continue;
                    e._tur = now + 0.22; tur.fireT = now;
                    bool c = Math.random() < st.crit; double D = L.dmg * st.dmgMul;
                    en.hit(e, c ? D * 2 : D, dx / d, dz / d, 2, crit: c, quiet: !c);
                    fx.hitSpark([e.x, 1, e.z], [1, 0.4, 0.55], 3);
                    break;
                }
            });
            if (live && Math.random() < 0.15) g.sfx.play("beam", vol: 0.12, pitch: 2);
            for (int i = 0; i < turretBeams.length; i++)
            {
                var b = turretBeams[i];
                bool on = i < nb;
                b.m.visible = b.core.visible = on;
                if (!on) continue;
                double a = tur.ang + (i / nb) * Math.PI * 2, w = (0.2 + Math.sin(now * 40 + i) * 0.03) * Math.sqrt(vk), sa = Math.sin(a), ca = Math.cos(a); V3 col = tur.evo ? [0.3, 1, 0.85] : [0.4, 1, 0.55];
                V3 o = [mz[0] + sa * 0.6, mz[1], mz[2] + ca * 0.6];
                b.m.position = o; b.core.position = game.shots.toCam(o, w * 0.6);
                b.m.rotation = b.core.rotation = [0, a, 0];
                b.m.scale = [w, w, len]; b.core.scale = [w * 0.42, w * 0.42, len * 0.985];
                b.m.material.color = col.map((v) => v * 0.75);
                if (live && dt > 0)
                {
                    // 빔이 지나간 바닥에 그을린 불씨, 끝에서 튀는 불꽃, 줄기를 따라 반짝이는 점
                    V3[] ramp = [[1, 1, 1], col, col.map((v) => v * 0.55), [0.3, 0.12, 0.18]];
                    for (int k = 0; k < 2; k++) { double d0 = rr(1, len); fx.px.emit(new() { position = [o[0] + sa * d0, 0.1, o[2] + ca * d0], velocity = [rr(-0.6, 0.6), rr(0.5, 2), rr(-0.6, 0.6)], life = rr(0.25, 0.5), size = Math.round(rr(1, 2.5)), sizeEnd = 1, ramp = ramp[1..], emissive = 0.7, gravity = 0.2, hard = true }); }
                    fx.shrapnel([o[0] + sa * len, o[1], o[2] + ca * len], 2, ramp, speed: [3, 7], life: [0.12, 0.25], up: [1, 4]);
                    double d = rr(0.5, len); fx.pxr.emit(new() { position = [o[0] + sa * d, o[1] + rr(-0.2, 0.2) * w, o[2] + ca * d], velocity = [0, rr(0.5, 1.5), 0], life = 0.15, size = 2, sizeEnd = 1, ramp = ramp, emissive = 0.8, hard = true });
                }
            }
            if (live && Math.random() < 0.3) fx.light([mz[0], 1.5, mz[2]], tur.evo ? [0.3, 1, 0.85] : [0.4, 1, 0.55], 3, 0.4, 0.1);
        }
        else foreach (var b in turretBeams) b.m.visible = b.core.visible = false;
    }
    public void hideOrbitals() { sawMesh.count = 0; sawMesh.dirty = true; foreach (var b in turretBeams) b.m.visible = b.core.visible = false; }

    // 호위 비트
    public void syncBits()
    {
        var g = game; var w = get("funnel");
        double n = w != null ? lvOf(w).bits + (g.player.stats?.sets != null && g.player.stats.sets.Contains("hive") ? 4 : 0) : 0;
        while (bits.length > n) g.scene.remove(bits.pop().mesh);
        var P = g.player.mech?.paint;
        while (bits.length < n && P != null)
        {
            var mesh = g.scene.add(new Mesh(Parts.funnelBitGeo(P), new Material()));
            bits.push(new Bit { mesh = mesh, cd = R(), x = g.player.x, y = 2, z = g.player.z });
        }
        updateOrbitals(0, false);
    }
    void _updateBits(double dt)
    {
        var g = game; var p = g.player; var fx = g.fx; var w = get("funnel");
        if (w == null || bits.length == 0) return;
        var L = lvOf(w);
        bitT += dt;
        for (int i = 0; i < bits.length; i++)
        {
            var b = bits[i];
            double a = bitT * 1.6 + ((double)i / bits.length) * Math.PI * 2;
            double tx = p.x + Math.sin(a) * 1.9, tz = p.z + Math.cos(a) * 1.9, ty = 2.3 + Math.sin(bitT * 3 + i) * 0.2;
            double k = 1 - Math.exp(-14 * dt);
            b.x += (tx - b.x) * k; b.y += (ty - b.y) * k; b.z += (tz - b.z) * k;
            b.cd -= dt * p.stats.rateMul;
            double yaw = a + Math.PI / 2;
            var t = g.enemies.nearest(b.x, b.z, WEAPONS["funnel"].range);
            if (t != null) yaw = Math.atan2(t.x - b.x, t.z - b.z);
            if (t != null && b.cd <= 0)
            {
                b.cd = L.cd * rr(0.9, 1.1) * (p.stats.sets != null && p.stats.sets.Contains("hive") ? 0.67 : 1);
                w.fireT = g.time;
                bool c = R() < p.stats.crit; double D = L.dmg * p.stats.dmgMul;
                double dx = t.x - b.x, dz = t.z - b.z, d = Math.hypot(dx, dz); if (d == 0) d = 1;
                g.shots.add(new Shot { x = b.x, y = b.y - 0.5, z = b.z, vx = (dx / d) * 34, vz = (dz / d) * 34, dmg = c ? D * 2 : D, crit = c, life = 0.5, color = [0.45, 1, 0.95], scale = [0.15, 0.15, 0.9], knock = 1.5, quiet = !c, src = "funnel" });
                fx.muzzle([b.x, b.y, b.z], [dx / d, 0, dz / d], [0.5, 1, 0.9], 1);
                g.sfx.play("mg", vol: 0.35, pitch: 1.5);
            }
            b.mesh.position = [b.x, b.y, b.z];
            b.mesh.rotation = [0.5, yaw, 0];
            double vk = this.vk("funnel"); b.mesh.scale = [1.4 * vk, 1.4 * vk, 1.4 * vk];
            if (dt > 0) fx.pxr.emit(new() { position = [b.x, b.y, b.z], velocity = [0, 0, 0], life = 0.12, size = 2, sizeEnd = 1, ramp = [[0.6, 1, 0.95], [0.3, 0.6, 0.6]], emissive = 0.6, hard = true });
        }
    }
}
