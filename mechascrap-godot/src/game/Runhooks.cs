// 런 규칙(위협 등급, 파일럿)과 런 통계(무기별 피해, 중간 보스 처치)를 다른 모듈 위에 덧씌운다.
//  rooms / enemies / pickups / player 파일은 고치지 않고 인스턴스 메서드를 감싸기만 한다.
//
//  game.mods (startRun 에서 progress.runMods 로 만든다. 격납고에서는 파일럿만 반영):
//    enemyHp, enemyDmg, density  rooms.scale() 결과에 곱함 → enemies.k 로 모든 적 체력/피해/물량에 반영
//    bossHp                      중간 보스/수호자/타이탄은 자기 체력 공식을 써서 따로 곱함 (enemyHp × bossHp)
//    extraMids                   전투 방마다 중간 보스 추가 수 (planMids)
//    roomTime                    전투 방 제한 시간 배율
//    noKits, healMul             수리 키트 드롭 금지, 모든 회복량 배율
//    stats { mul, add }          플레이어 능력치에 곱하고 더하는 값 (파일럿, 취약 프레임)
//  rooms.js / enemies.js 가 나중에 game.mods 를 직접 읽게 되면 여기서 해당 감싸기를 지우면 된다.
//
//  game.dmgSrc: 지금 피해를 주는 무기 id. 무기 호출을 감싸서 정하고, 남아서 나중에 터지는 것
//  (탄, 지뢰, 원반, 폭발)은 weapons.js / 여기서 src 를 찍어 둔다 → game.stats.byWeapon
//  game/runhooks.js 이식
namespace MechaScrap;

public static class Runhooks
{
    public static readonly RunMods NO_MODS = new();
    // 능력치에 파일럿/위협 배율 덧씌우기 (격납고 능력치 막대도 같이 쓴다)
    public static Stats applyStatMods(Stats st, StatMods m)
    {
        foreach (var (k, v) in m.mul) st[k] *= v;
        foreach (var (k, v) in m.add) st[k] += v;
        st.maxHp = Math.max(1, Math.round(st.maxHp));
        return st;
    }
    public static void installRunHooks(Game game) => throw new NotImplementedException();
}
