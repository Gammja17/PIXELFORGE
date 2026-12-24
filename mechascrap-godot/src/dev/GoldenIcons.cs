namespace MechaScrap;
static class GoldenIcons { [GoldenDump] static Obj<string> icons() { Progress.register(); Archetypes.register(); var o = new Obj<string>(); foreach (var (k, v) in Icons.PIX) o[k] = v.join("/"); return o; } }
