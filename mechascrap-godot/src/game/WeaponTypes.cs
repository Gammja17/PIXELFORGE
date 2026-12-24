// 무기 외형 자료형 (weaponmodels.js / evomodels.js 의 즉석 객체). parts.js 가 붙이고 animateWeapons 가 움직인다
namespace MechaScrap;

/// { geo, glow, muzzle, parts, blade }. 원점 = 손/어깨 장착점, 앞 = +Z
public class WeaponModel
{
    public Geometry geo, glow;            // glow 는 없을 수 있다 (null)
    public V3 muzzle;
    public List<WeaponPart> parts = [];   // 원본에 parts 가 없는 모델은 빈 목록
    public bool blade;                    // 세이버: 광인이 달렸다
}

/// 따로 움직이는 부분. 원본에 없는(undefined) 숫자 칸은 0, spin 은 null (원본도 참/거짓으로만 본다)
public class WeaponPart
{
    public Geometry geo, glow;            // 둘 중 하나는 null 일 수 있다
    public V3 pos;
    public V3? rot;
    public string spin;                   // 도는 축 'x' | 'y' | 'z'
    public double idle, fire;             // 평소/쏠 때 회전 속도 (rad/s)
    public double slide;                  // 쏠 때 뒤로(-Z) 밀리는 거리
    public double recoilY;                // 쏠 때 아래로 밀리는 거리
    public double bob, drop;              // 떠서 흔들림, 쏠 때 내려찍는 거리
    public double scan;                   // 평소에 좌우로 두리번거리는 각도

    // ---- 기체에 붙인 뒤 (parts.js buildMech 의 moving: { ...q, node, gl, v: q.idle || 0, a: 0 }) ----
    public Node node; public Mesh gl;
    public double v, a;
    /// { ...this }
    public WeaponPart copy() => (WeaponPart)MemberwiseClone();
}
