// 무기 정의 + 발사 로직 + 투사체 관리 (모든 탄은 InstancedMesh로 한 번에 그림). game/weapons.js 이식
//
//  새 무기 추가:
//   1) Parts.cs WEAPON_MODELS 에 외형 함수 추가
//   2) 아래 WEAPONS 에 { name, prefer, levels:[...] } 추가 + fire() 에 발사 분기
//   3) Upgrades.cs 는 WEAPONS 를 자동으로 읽어서 카드에 넣는다
//  starter: 격납고에서 고르는 시작 무기. 런 중 카드에는 내가 고른 시작 무기만 나온다 (강화/진화용)
//  prefer: arm(직접 조작) / shoulder / hip / back (자동 사격)
using static MechaScrap.MathUtil;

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

    // ---- 무기 이펙트 도형 ----
    public static Geometry rodGeo() => throw new NotImplementedException();
    public static Geometry beamGeo() => throw new NotImplementedException();
    public static Geometry sawGeo() => throw new NotImplementedException();
    public static Geometry mineGeo() => throw new NotImplementedException();
    public static Geometry discGeo() => throw new NotImplementedException();
    public static Geometry haloGeo() => throw new NotImplementedException();
    public static Geometry shellGeo() => throw new NotImplementedException();
    public static Geometry smearGeo(double span, V3 col, double thick) => throw new NotImplementedException();   // (span, col, thick) 별로 하나만 만든다 (캐시)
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

    public Shots(Game game) { this.game = game; update = _update; throw new NotImplementedException(); }
    // 네 가지 모두 src 가 null 이면 game.dmgSrc 를 넣고 목록 상한을 지킨다
    public void mine(Mine o) => throw new NotImplementedException();
    public void disc(Disc o) => throw new NotImplementedException();
    public void well(Well o) => throw new NotImplementedException();
    public void lob(Lob o) => throw new NotImplementedException();
    public void add(Shot o) => throw new NotImplementedException();
    public void enemyShot(double x, double y, double z, double vx, double vz, double dmg, string kind = "shell") => throw new NotImplementedException();
    public void beam(V3 from, double yaw, double len, double width, V3 color) => throw new NotImplementedException();
    public V3 toCam(V3 p, double d) => throw new NotImplementedException();
    void updateBeam(Beam b) => throw new NotImplementedException();
    void _update(double dt) => throw new NotImplementedException();
    void updateField(double dt) => throw new NotImplementedException();
    public void explodeAt(Shot s) => throw new NotImplementedException();
    public void iceBurst(Shot s) => throw new NotImplementedException();
    void updateHeavy(double dt) => throw new NotImplementedException();
    public void clear() => throw new NotImplementedException();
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
    public Dictionary<Enemy, Burn> burns = [];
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
        throw new NotImplementedException();
    }
    // own: 휘두르는 동안 같은 잔상 하나를 계속 늘린다. base: null = yaw
    public void smear(double x, double y, double z, double yaw, double radius, double span, double dir, V3 col, double thick, double life = 0.12, WeaponInst own = null, double? @base = null, double tilt = 0) => throw new NotImplementedException();
    public void updateSmears(double dt) => throw new NotImplementedException();
    public void reset() => throw new NotImplementedException();
    public void hideSwings() => throw new NotImplementedException();
    public WeaponInst get(string id) => list.find((w) => w.id == id);
    public void overclock() => throw new NotImplementedException();
    public bool isManualId(string id) => throw new NotImplementedException();
    public double vk(string id) => throw new NotImplementedException();
    public WeaponInst primary => list.find((w) => w.slot == "armR");
    public string primaryKind => primary?.id ?? "fist";
    public string specialName => Weapons.SPECIAL_NAMES[primaryKind] ?? "특수기";
    public void cancelCombo() { combo = 0; comboT = 0; }
    public void update(double dt, Ctl ctl) => throw new NotImplementedException();
    void manual(double dt, Ctl ctl) => throw new NotImplementedException();
    void _slash(WeaponInst w, int k) => throw new NotImplementedException();
    void _fire(WeaponInst w, double yaw, double mul = 1) => throw new NotImplementedException();
    void _flame(WeaponInst w, double yaw, WeaponStats L, double D, V3 mz) => throw new NotImplementedException();
    public void ignite(Enemy e, double dps) => throw new NotImplementedException();
    void _updateBurns(double dt) => throw new NotImplementedException();
    void _whip(WeaponInst w, double yaw, WeaponStats L, double D, double dir) => throw new NotImplementedException();
    public void zap(V3 from, Enemy start, WeaponStats L, double D) => throw new NotImplementedException();
    public void bolt(V3 a, V3 b, V3 col) => throw new NotImplementedException();
    public void quake(double r, double D) => throw new NotImplementedException();
    void _updateWaves(double dt) => throw new NotImplementedException();
    void updateSetFx(double dt) => throw new NotImplementedException();
    void casing(V3 mz, double yaw, double side = 1, bool big = false) => throw new NotImplementedException();
    public void beam(V3 mz, double yaw, double len, double width, double D, V3 color, double launch = 0, double critAdd = 0) => throw new NotImplementedException();
    void _special() => throw new NotImplementedException();
    void _updateBarrage(double dt) => throw new NotImplementedException();
    void animSwing(WeaponInst w, double dt) => throw new NotImplementedException();
    Enemy pickTarget(WeaponInst w, double R, ArcDef A, string arcId, double face) => throw new NotImplementedException();
    void auto(double dt) => throw new NotImplementedException();
    void _updateOrbitals(double dt, bool live = true) => throw new NotImplementedException();
    public void hideOrbitals() => throw new NotImplementedException();
    public void syncBits() => throw new NotImplementedException();
    void _updateBits(double dt) => throw new NotImplementedException();
}
