// 여러 모듈이 함께 쓰는 자료형. 원본에서는 즉석 객체였던 것들
namespace MechaScrap;

/// 도색 (parts.js PAINTS)
public class Paint { public string name; public V3 main, sub, trim, acc, eye; public PaintFx fx; }
/// 특수 도색의 무늬. mat 은 patternOf 가 한 번 만들어 두는 재질 값
public class PaintFx { public int id; public V3 a, b; public Pattern mat; }

/// 장착한 무기 { id, slot, level, evo }
public partial class WeaponInst { public string id, slot; public int level = 1; public bool evo; }

/// 기체 구성 { legs, frame, head, paint, weapons, modules, sets, transcend }
public class Loadout
{
    public string legs, frame, head, paint;
    public List<WeaponInst> weapons = [];
    public Obj<int> modules = new();
    public List<string> sets = [];
    public bool transcend;
}

/// 모양 + 발광 모양
public class GeoPair { public Geometry geo, glow; }
