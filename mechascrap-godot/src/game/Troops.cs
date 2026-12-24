// 역할이 있는 적들: 저격 / 방패 / 암살 / 분열 / 수리 / 지뢰 부설 / 돌격 / 견인 / 흡착 / 증폭 ... (enemies.js 와 합쳐져 같은 목록에서 돈다)
//  ai(en, e, c): 매 프레임 이동/공격. c = { dx, dz, d, mx, mz, sp, dt, depth, p, g } 를 고쳐서 이동을 정한다.
//  true 를 돌려주면 그 적의 이번 프레임은 끝 (스스로 죽었다)
//  game/troops.js 이식
using static MechaScrap.MathUtil;

namespace MechaScrap;

public static class Troops
{
    static double R() => Math.random();
    // ---- 도우미 ----
    public static double turnTo(double yaw, double want, double k) => yaw + Math.max(-k, Math.min(k, angDiff(want, yaw)));
    static void orbit(AiCtx c, Enemy e, double near, double far, double side = 0.6) => throw new NotImplementedException();
    static void puff(Fx fx, double x, double y, double z, V3 col) => throw new NotImplementedException();

    public static readonly Obj<EnemyType> TROOP_TYPES = new() {
      // 톱날 바퀴: 경로를 예고한 뒤 벽에서 세 번 튕기며 질주한다. 튕긴 다음 방향도 선으로 보여 준다
      ["buzzer"] = new() {
        name = "톱날 바퀴", hp = 34, speed = 3.2, r = 0.5, dmg = 13, xp = 3, mass = 1.6, fly = 0, cap = 14, boom = 0.8,
        ai = buzzer_ai,
      },
      // 방사포차: 멀리서 로켓 다섯 발을 하늘로 쏜다. 플레이어가 가는 길을 따라 표식이 줄지어 떨어진다
      ["rocketeer"] = new() {
        name = "방사포차", hp = 52, speed = 2.4, r = 0.8, dmg = 13, xp = 5, mass = 3, fly = 0, cap = 8, boom = 1.1, calm = true,
        ai = rocketeer_ai,
      },
      // 갑주충: 등껍질이 단단하다. 몸을 말고 굴러와 들이받은 뒤 뒤집혀 속살을 드러낸다
      ["roller"] = new() {
        name = "갑주충", hp = 70, speed = 2.5, r = 0.7, dmg = 15, xp = 4, mass = 3, fly = 0, cap = 10, boom = 1.0,
        ai = roller_ai,
      },
      ["sniper"] = new() {
        name = "저격 기체", hp = 30, speed = 2.7, r = 0.55, dmg = 20, xp = 3, mass = 1.4, fly = 0, cap = 6, boom = 0.8, shoots = true, calm = true,
        ai = sniper_ai,
      },
      ["shield"] = new() {
        name = "방패 기체", hp = 70, speed = 2.1, r = 0.75, dmg = 12, xp = 4, mass = 4, fly = 0, cap = 24, boom = 1.0, shield = true,
        ai = shield_ai,
      },
      ["assassin"] = new() {
        name = "그림자 암살기", hp = 40, speed = 4.6, r = 0.5, dmg = 16, xp = 4, mass = 1.2, fly = 0, cap = 8, boom = 0.8,
        ai = assassin_ai,
      },
      ["splitter"] = new() {
        name = "분열 기체", hp = 60, speed = 2.5, r = 0.8, dmg = 10, xp = 2, mass = 2.4, fly = 0, cap = 30, boom = 0.9, split = "splitling",
        ai = splitter_ai,
      },
      ["splitling"] = new() {
        name = "분열 조각", hp = 12, speed = 4.3, r = 0.4, dmg = 6, xp = 1, mass = 0.7, fly = 0, cap = 140, boom = 0.4, swarm = true,
      },
      ["medic"] = new() {
        name = "수리 드론", hp = 38, speed = 3.4, r = 0.5, dmg = 5, xp = 4, mass = 1, fly = 1.1, cap = 6, boom = 0.7, calm = true,
        ai = medic_ai,
      },
      ["miner"] = new() {
        name = "지뢰 부설기", hp = 50, speed = 2.9, r = 0.65, dmg = 8, xp = 3, mass = 2, fly = 0, cap = 8, boom = 0.9,
        ai = miner_ai,
      },
      ["mine"] = new() {
        name = "지뢰", hp = 6, speed = 0, r = 0.35, dmg = 24, xp = 0, mass = 99, fly = 0, cap = 48, boom = 0.5, mine = true,
        ai = mine_ai,
      },
      ["charger"] = new() {
        name = "돌격 기체", hp = 55, speed = 2.7, r = 0.7, dmg = 16, xp = 4, mass = 3, fly = 0, cap = 14, boom = 1.0,
        ai = charger_ai,
      },
      // 견인 기체: 조준선을 긋고 갈고리를 쏜다. 맞으면 끌려간다 (대시로 피하면 헛친다)
      ["grappler"] = new() {
        name = "견인 기체", hp = 58, speed = 2.6, r = 0.62, dmg = 8, xp = 4, mass = 2.2, fly = 0, cap = 6, boom = 0.9, calm = true,
        ai = grappler_ai,
      },
      // 흡착 드론: 빠르게 날아와 달라붙어 기동을 떨어뜨린다. 대시하면 떨어져 나간다
      ["leech"] = new() {
        name = "흡착 드론", hp = 12, speed = 6.2, r = 0.38, dmg = 0, xp = 1, mass = 0.6, fly = 0.9, cap = 12, boom = 0.5, noTouch = true,
        ai = leech_ai,
      },
      // 증폭 탑: 거의 안 움직이고 주변 아군을 빠르고 단단하게 만든다 (먼저 부술 것)
      ["amp"] = new() {
        name = "증폭 탑", hp = 90, speed = 1.1, r = 0.7, dmg = 6, xp = 5, mass = 4, fly = 0, cap = 4, boom = 1.0, calm = true,
        ai = amp_ai,
      },
    };

    static bool buzzer_ai(Enemies en, Enemy e, AiCtx c) => throw new NotImplementedException();
    static bool rocketeer_ai(Enemies en, Enemy e, AiCtx c) => throw new NotImplementedException();
    static bool roller_ai(Enemies en, Enemy e, AiCtx c) => throw new NotImplementedException();
    static bool sniper_ai(Enemies en, Enemy e, AiCtx c) => throw new NotImplementedException();
    static bool shield_ai(Enemies en, Enemy e, AiCtx c) => throw new NotImplementedException();
    static bool assassin_ai(Enemies en, Enemy e, AiCtx c) => throw new NotImplementedException();
    static bool splitter_ai(Enemies en, Enemy e, AiCtx c) => throw new NotImplementedException();
    static bool medic_ai(Enemies en, Enemy e, AiCtx c) => throw new NotImplementedException();
    static bool miner_ai(Enemies en, Enemy e, AiCtx c) => throw new NotImplementedException();
    static bool mine_ai(Enemies en, Enemy e, AiCtx c) => throw new NotImplementedException();
    static bool charger_ai(Enemies en, Enemy e, AiCtx c) => throw new NotImplementedException();
    static bool grappler_ai(Enemies en, Enemy e, AiCtx c) => throw new NotImplementedException();
    static bool leech_ai(Enemies en, Enemy e, AiCtx c) => throw new NotImplementedException();
    static bool amp_ai(Enemies en, Enemy e, AiCtx c) => throw new NotImplementedException();
}
