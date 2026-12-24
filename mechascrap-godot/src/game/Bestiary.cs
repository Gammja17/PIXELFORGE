// 적 도감: 적마다 컨셉 한 줄, 공략 한 줄, 대표 색, 뜯어낼 수 있는 부품. game/bestiary.js 이식
//  처음 만나면 오른쪽에 소개 카드가 뜨고 (ui.enemyIntro), 정예/보스를 잡으면 그 부품이 떨어진다 (노획)
//  tint: 몸 색 배율 (역할이 한눈에 구분되게). drop: (종류, id) 그 적의 컨셉 무기
namespace MechaScrap;

/// BESTIARY 항목. drop / tint 는 없을 수 있다 (null)
public class BestiaryDef { public string name, role, what, how; public (string kind, string id)? drop; public V3? tint; }

public static class Bestiary
{
    public static readonly Obj<BestiaryDef> BESTIARY = new()
    {
        // ---- 일반 적 ----
        ["bomber"] =   new() { name = "자폭 드론", role = "자폭", what = "붙으면 깜빡이다 터진다. 주변 적도 같이 날린다", how = "떼 한가운데로 끌어들여 터뜨려라", drop = ("weapon", "missile"), tint = [1.5, 0.9, 0.7] },
        ["tank"] =     new() { name = "경전차", role = "포격", what = "거리를 두고 포탄을 쏜다. 주황 조준선이 예고", how = "조준선 옆으로 비켜서 다가가라", drop = ("weapon", "cannon") },
        ["spinner"] =  new() { name = "회전 포대 드론", role = "탄막", what = "맴돌며 회전하는 고리탄을 뿌린다", how = "고리 사이 틈으로 파고들어라", drop = ("weapon", "turret"), tint = [1.4, 0.9, 1.3] },
        ["brute"] =    new() { name = "중장 메카", role = "돌진", what = "느리지만 붉은 길을 따라 들이받는다", how = "돌진 길에서 옆으로 빠져라", drop = ("weapon", "stomp"), tint = [1.2, 1.05, 1.35] },
        ["sniper"] =   new() { name = "저격 기체", role = "저격", what = "멀리서 조준선이 고정되면 관통 레이저", how = "선이 고정되는 순간 옆으로", drop = ("weapon", "gauss"), tint = [0.85, 1.15, 1.5] },
        ["shield"] =   new() { name = "방패 기체", role = "방패", what = "정면 공격을 거의 다 막는다", how = "옆이나 뒤로 돌아가서 쳐라", drop = ("module", "shield"), tint = [1.5, 1.3, 0.7] },
        ["assassin"] = new() { name = "그림자 암살기", role = "암살", what = "사라졌다가 등 뒤에 표식, 곧 베기", how = "표식이 뜨면 대시로 빠져라", drop = ("weapon", "saw"), tint = [0.75, 0.65, 1.05] },
        ["splitter"] = new() { name = "분열 기체", role = "분열", what = "부서지면 작은 조각 3개로 갈라진다", how = "범위 공격으로 한꺼번에", drop = ("weapon", "cluster"), tint = [1.5, 1.05, 0.6] },
        ["medic"] =    new() { name = "수리 드론", role = "수리", what = "다친 적을 수리 빔으로 고친다", how = "이놈부터 잡아라", drop = ("module", "reactor"), tint = [0.8, 1.5, 0.9] },
        ["miner"] =    new() { name = "지뢰 부설기", role = "지뢰", what = "맴돌며 지뢰를 깐다", how = "지뢰는 쏘면 터진다. 적 근처에서 터뜨려라", drop = ("weapon", "mine"), tint = [1.5, 1.4, 0.55] },
        ["charger"] =  new() { name = "돌격 기체", role = "돌격", what = "바닥에 경로를 그리고 직진 돌격", how = "옆으로 피하면 벽에 박혀 기절", drop = ("module", "booster"), tint = [1.55, 0.75, 0.65] },
        ["grappler"] = new() { name = "견인 기체", role = "견인", what = "노란 조준선 뒤 갈고리. 맞으면 끌려간다", how = "선이 깜빡이면 대시로 피하라", drop = ("weapon", "harpoon"), tint = [1.1, 1.3, 0.9] },
        ["leech"] =    new() { name = "흡착 드론", role = "흡착", what = "달라붙어 기동을 크게 떨어뜨린다", how = "대시하면 떨어져 나가 기절한다", drop = ("module", "booster"), tint = [1.4, 0.8, 1.2] },
        ["amp"] =      new() { name = "증폭 탑", role = "증폭", what = "보라 고리 안의 적이 빨라지고 단단해진다", how = "탑부터 부숴라", drop = ("module", "reactor"), tint = [1.4, 0.85, 0.85] },
        ["buzzer"] =   new() { name = "톱날 바퀴", role = "도탄", what = "벽에서 세 번 튕기며 질주한다", how = "튕김이 끝나면 기절한다", drop = ("weapon", "saw"), tint = [1.2, 1.1, 1] },
        ["rocketeer"] = new() { name = "방사포차", role = "포격", what = "앞길에 로켓을 줄지어 떨어뜨린다", how = "방향을 바꿔 표식을 벗어나라", drop = ("weapon", "missile"), tint = [1.1, 1.15, 1.25] },
        ["roller"] =   new() { name = "갑주충", role = "장갑", what = "몸을 말면 공격이 튕긴다. 굴러와 들이받는다", how = "뒤집혔을 때 때려라", drop = ("weapon", "drill"), tint = [1.1, 1.2, 1.25] },
        ["drone"] =    new() { name = "정찰 드론", role = "기본", what = "무리 지어 날아와 몸으로 부딪친다", how = "모아서 한 번에", drop = ("weapon", "funnel") },
        // ---- 중간 보스 ----
        ["warden"] = new() { name = "나선 포대", role = "중간 보스", what = "회전 나선과 고리 연사", how = "나선의 빈 줄을 타고 접근", drop = ("weapon", "ricochet") },
        ["lancer"] = new() { name = "레이저 랜서", role = "중간 보스", what = "경고선을 긋고 레이저로 휩쓴다", how = "선이 그어지면 선 밖으로", drop = ("weapon", "laser") },
        ["hive"] =   new() { name = "하이브 캐리어", role = "중간 보스", what = "자폭 드론을 계속 사출한다", how = "드론부터 정리하고 본체를", drop = ("weapon", "funnel") },
        ["mortar"] = new() { name = "박격 포대", role = "중간 보스", what = "바닥 표식에 포탄이 떨어진다", how = "표식에서 벗어나 계속 움직여라", drop = ("weapon", "cluster") },
        ["prism"] =  new() { name = "분광 수정체", role = "중간 보스", what = "멈췄다 터지는 탄, 휘는 나선", how = "멈춘 탄 근처에 있지 마라", drop = ("weapon", "tesla") },
        ["reaper"] = new() { name = "추적 돌격기", role = "중간 보스", what = "돌진하며 탄을 깔고 지나간다", how = "돌진 경로 옆으로 피하고 뒤를 쳐라", drop = ("weapon", "disc") },
        // ---- 최종 보스 ----
        ["titan"] = new() { name = "타이탄", role = "최종 보스", what = "내려찍기, 탄막, 돌진을 번갈아 쓴다. 쓰러뜨리면 MK-II 로 다시 일어난다", how = "붉은 원과 예고선을 보고 움직이고, 오버드라이브는 MK-II 에 아껴라" },
        ["bastion"] = new() { name = "요새 바스티온", role = "최종 보스", what = "느리지만 포격 비와 조여 오는 고리로 길을 막는다. 무너지면 떠다니는 포탑 코어가 된다", how = "표식 사이를 계속 움직이고, 고리가 닫히기 전에 틈으로 빠져라" },
        ["ren"] =     new() { name = "그림자 렌", role = "최종 보스", what = "빠른 돌진 베기를 연달아 쓰고, 지나간 자리에 탄을 깐다. 각성하면 더 빨라진다", how = "붉은 선이 그어지면 선 옆으로. 돌진이 끝난 직후가 반격 기회" },
        // ---- 구역 수호자 ----
        ["worm"] =   new() { name = "샌드웜", role = "수호자", what = "땅속으로 파고들었다가 발밑에서 솟구친다", how = "마디를 부술수록 머리가 약해진다", drop = ("module", "armor") },
        ["crane"] =  new() { name = "크레인 워커", role = "수호자", what = "미사일 팔과 집게 팔이 붙어 있으면 몸통이 단단하다", how = "팔부터 뜯어라. 뜯은 팔은 내 것", drop = ("weapon", "missile") },
        ["spider"] = new() { name = "거미 전차", role = "수호자", what = "다리 4개로 걷다가 위로 도약해 내려찍는다", how = "다리를 부수면 주저앉아 도약을 못 한다", drop = ("weapon", "stomp") },
        ["hydra"] =  new() { name = "히드라 포대", role = "수호자", what = "레이저, 산탄, 박격 머리 3개", how = "머리를 하나씩 끊어야 몸통이 드러난다. 끊은 머리는 내 것", drop = ("weapon", "laser") },
    };

    // 소개 카드용 그림 힌트: (대응 아이콘, 아주 짧은 문구). 글을 읽을 틈이 없으니 아이콘만 봐도 알게
    public static readonly Obj<(string icon, string text)?> HINTS = new()
    {
        ["bomber"] = ("i_bomb", "떼로 유인"), ["tank"] = ("i_side", "옆으로 피하기"), ["spinner"] = ("i_dash", "틈으로 파고들기"), ["brute"] = ("i_side", "옆으로 피하기"),
        ["sniper"] = ("i_side", "선이 멈추면 옆으로"), ["shield"] = ("i_flank", "뒤를 노리기"), ["assassin"] = ("i_dash", "표식 뜨면 대시"), ["splitter"] = ("i_area", "범위로 한번에"),
        ["buzzer"] = ("i_break", "튕긴 뒤 반격"), ["rocketeer"] = ("i_side", "방향 틀기"), ["roller"] = ("i_break", "뒤집히면 공격"),
        ["medic"] = ("focus", "먼저 처치"), ["miner"] = ("i_bomb", "지뢰를 쏴서 폭파"), ["charger"] = ("i_side", "벽에 박게 하기"), ["grappler"] = ("i_dash", "깜빡이면 대시"),
        ["leech"] = ("i_dash", "대시로 떼기"), ["amp"] = ("focus", "탑부터 파괴"), ["drone"] = ("i_area", "모아서 한번에"),
        ["warden"] = ("i_dash", "빈 줄로 접근"), ["lancer"] = ("i_side", "선 밖으로"), ["hive"] = ("i_bomb", "드론부터 정리"), ["mortar"] = ("i_speed", "계속 움직이기"),
        ["prism"] = ("i_side", "멈춘 탄 피하기"), ["reaper"] = ("i_flank", "돌진 뒤 반격"),
        ["titan"] = ("i_side", "예고선 피하기"), ["bastion"] = ("i_speed", "계속 움직이기"), ["ren"] = ("i_side", "돌진 뒤 반격"),
        ["worm"] = ("i_break", "마디부터 파괴"), ["crane"] = ("i_break", "팔부터 파괴"), ["spider"] = ("i_break", "다리부터 파괴"), ["hydra"] = ("i_break", "머리부터 파괴"),
    };
}
