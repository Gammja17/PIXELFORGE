// 장착 연출: 정비 드론이 새 부품을 물고 날아와 붙인다 (part) / 용접으로 강화 (weld) / 시스템 조율 (tune)
//  game/install.js 이식
namespace MechaScrap;

public class Installer
{
    static double ease(double t) => t * t * (3 - 2 * t);
    static double rr(double a, double b) => a + (b - a) * Math.random();

    public Game game; public Node drone; public Mesh body, eye, beamMesh; public List<Node> arms;
    public Node carry; public List<Mesh> carryMeshes, parts;
    public bool active, snapped; public string kind, key, label; public double t, dur;
    public V3? salvage; public V3 target, from, hover;            // salvage: 노획 부품이 떨어져 있던 위치

    static Geometry droneGeo() => throw new NotImplementedException();
    static Geometry armGeo() => throw new NotImplementedException();
    static V3 centerOf(List<Mesh> meshes) => throw new NotImplementedException();

    public Installer(Game game) { this.game = game; throw new NotImplementedException(); }
    // kind: part | weld | tune, key: 새 부품의 partKey ("w:armL", "m:booster"). from 이 있으면 드론 없이 부품이 거기서 날아와 붙는다
    public void start(string kind, string key, string label = "", V3? from = null) => throw new NotImplementedException();
    public void skip() => throw new NotImplementedException();
    void updateSalvage(double dt) => throw new NotImplementedException();
    public void update(double dt) => throw new NotImplementedException();
    void snap() => throw new NotImplementedException();
    void finish() => throw new NotImplementedException();
}
