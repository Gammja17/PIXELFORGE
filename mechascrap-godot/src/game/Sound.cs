// 사운드: CC0 에셋(assets/CREDITS.md)을 Godot 오디오로 재생
//  play(name, vol, pitch, jitter)  같은 소리가 너무 겹치지 않게 이름별 최소 간격/동시 재생 수를 제한
//  music(track)  구역별 배경음 (교차 페이드)
//  버스: 효과음 'Sfx'(음량) → 'SfxComp'(컴프레서) → Master(음소거),  음악 'Music'(음량) → Master
//  원본의 setTargetAtTime(목표, 시각, 시간 상수)은 Fader 가 매 프레임 흉내 낸다 (게임 시간과 무관한 실제 시간)
//  game/sound.js 이식
using Godot;

namespace MechaScrap;

public class SfxDef(string[] files, double vol, double gap, int max) { public string[] files = files; public double vol = vol, gap = gap; public int max = max; }
public class Vols { public double sfx = 5, music = 5; public double this[string k] { get => k == "sfx" ? sfx : music; set { if (k == "sfx") sfx = value; else music = value; } } }
public delegate void PlayFn(string name, double vol = 1, double pitch = 1, double jitter = 0.06);

public class Sound
{
    // 이름 → [파일 후보들, 기본 볼륨, 최소 간격(초), 최대 동시 재생]
    public static readonly Obj<SfxDef> DEF = new()
    {
        ["mg"] = new(["mg1", "mg2", "mg3"], 0.32, 0.05, 4),
        ["shotgun"] = new(["shotgun", "shotgun2"], 0.6, 0.08, 2),
        ["missile"] = new(["missile"], 0.35, 0.12, 3),
        ["beam"] = new(["beam", "beam2"], 0.55, 0.08, 3),
        ["swing"] = new(["swing1", "swing2", "swing3"], 0.55, 0.05, 3),
        ["hit"] = new(["hit1", "hit2", "hit3"], 0.45, 0.04, 4),
        ["tink"] = new(["tink1", "tink2"], 0.18, 0.05, 3),
        ["boom"] = new(["boom1", "boom2", "boom3", "boom4"], 0.42, 0.05, 5),
        ["pop"] = new(["pop"], 0.22, 0.03, 6),
        ["bigboom"] = new(["bigboom", "bigboom2", "boom5"], 0.8, 0.15, 2),
        ["hurt"] = new(["hurt"], 0.7, 0.1, 1),
        ["shield"] = new(["shield"], 0.6, 0.2, 1),
        ["dash"] = new(["dash"], 0.45, 0.08, 2),
        ["gem"] = new(["gem"], 0.12, 0.045, 3),
        ["levelup"] = new(["levelup"], 0.6, 0.2, 1),
        ["evolve"] = new(["evolve"], 0.8, 0.3, 1),
        ["clank"] = new(["clank", "clank2"], 0.75, 0.1, 2),
        ["weld"] = new(["weld"], 0.35, 0.3, 1),
        ["tune"] = new(["tune"], 0.45, 0.3, 1),
        ["drone"] = new(["drone"], 0.4, 0.3, 1),
        ["door"] = new(["door"], 0.6, 0.3, 1),
        ["alarm"] = new(["alarm"], 0.45, 1, 1),
        ["overdrive"] = new(["overdrive"], 0.8, 0.5, 1),
        ["ready"] = new(["ready"], 0.6, 0.5, 1),
        ["eshot"] = new(["eshot"], 0.14, 0.08, 3),
        ["click"] = new(["click"], 0.5, 0.03, 2),
        ["hover"] = new(["hover"], 0.25, 0.03, 2),
        ["select"] = new(["select"], 0.55, 0.05, 2),
        ["crate"] = new(["crate"], 0.6, 0.2, 1),
        ["win"] = new(["win"], 0.7, 1, 1),
        ["lose"] = new(["lose"], 0.7, 1, 1),
        ["clear"] = new(["clear"], 0.6, 1, 1),
    };
    public const double MUSIC_VOL = 0.32;

    // 오디오 파라미터 하나: 목표값으로 지수적으로 다가간다
    class Fader(double v, Action<double> apply)
    {
        public double v = v; double to = v, tau;
        public void start() => apply(v);
        public void target(double t, double tc) { to = t; tau = tc; }
        public void tick(double dt) { if (v == to) return; v += (to - v) * (1 - Math.exp(-dt / tau)); if (Math.abs(to - v) < 1e-4) v = to; apply(v); }
    }
    class Track { public string name; public AudioStreamPlayer src; public Fader g; public double? stopAt; }
    class Voice { public AudioStreamPlayer src; public string name; public bool busy; }

    public bool muted;
    public Vols vols = new();                               // 음량 0~5 칸 (기본 5 = 원래 크기)
    public PlayFn play;                                     // 갈아끼우는 메서드 (prologue)
    public string wantTrack;

    readonly Obj<AudioStream> buffers = new();
    readonly Obj<double> last = new();
    readonly Obj<int> voices = new();
    readonly List<Voice> pool = [];
    readonly List<Track> fading = [];
    Track track;
    Godot.Node root;                                        // 소리 노드들의 부모. null 이면 아직 켜지지 않음 (원본의 ctx)
    double currentTime;                                     // 소리 시계 (잠자는 동안 멈춘다)
    ulong lastTick; bool asleep;
    Fader master, sfxBus, musicBus;

    public Sound()
    {
        play = _play;
        try { muted = localStorage.getItem("mf-mute") == "1"; } catch { /* 저장 불가 환경 */ }
        foreach (var k in (string[])["sfx", "music"]) try { if (int.TryParse(localStorage.getItem($"mf-vol-{k}"), out int v) && v >= 0 && v <= 5) vols[k] = v; } catch { /* 저장 불가 환경 */ }
        unlock();                                           // 브라우저의 '첫 입력 뒤에 소리' 규칙은 Godot 웹 판이 알아서 처리한다
    }

    static int bus(string name, string send)
    {
        int i = AudioServer.GetBusIndex(name);
        if (i < 0) { AudioServer.AddBus(); i = AudioServer.BusCount - 1; AudioServer.SetBusName(i, name); }
        AudioServer.SetBusSend(i, send);
        return i;
    }
    static float db(double v) => v <= 1e-4 ? -80 : Mathf.LinearToDb((float)v);

    public void unlock()
    {
        if (root != null || Godot.Engine.GetMainLoop() is not SceneTree tree) return;
        bus("SfxComp", "Master"); bus("Sfx", "SfxComp"); bus("Music", "Master");
        // 폭발이 겹쳐도 귀가 아프지 않게 컴프레서.
        //  원본(WebAudio: 문턱 -14dB, 비율 6, 무릎 30dB, 자동 보정 +0.74dB)은 무릎이 넓어 실제로는 0dB 에서 1.2, +6 에서 3, +12 에서 6dB 만 누른다.
        //  Godot 컴프레서는 무릎이 없어서 같은 곡선에 가까운 문턱 -1dB, 비율 2 를 쓴다 (0 ~ +12dB 에서 오차 0.7dB 이내)
        int c = AudioServer.GetBusIndex("SfxComp");
        while (AudioServer.GetBusEffectCount(c) > 0) AudioServer.RemoveBusEffect(c, 0);
        AudioServer.AddBusEffect(c, new AudioEffectCompressor { Threshold = -1, Ratio = 2, AttackUs = 2000, ReleaseMs = 150, Gain = 0.74f });
        master = new(muted ? 0 : 1, (v) => AudioServer.SetBusVolumeDb(0, db(v)));
        sfxBus = new(vols.sfx / 5, (v) => AudioServer.SetBusVolumeDb(AudioServer.GetBusIndex("Sfx"), db(v)));
        musicBus = new(musicVol, (v) => AudioServer.SetBusVolumeDb(AudioServer.GetBusIndex("Music"), db(v)));
        master.start(); sfxBus.start(); musicBus.start();
        root = new Godot.Node { Name = "Sound", ProcessMode = Godot.Node.ProcessModeEnum.Always };
        tree.Root.CallDeferred(Godot.Node.MethodName.AddChild, root);
        // 효과음 먼저, 음악은 필요할 때 읽는다
        foreach (var D in DEF.values) foreach (var k in D.files) if (!buffers.has(k)) buffers[k] = load($"res://assets/sfx/{k}.mp3");
        lastTick = Time.GetTicksUsec();
        tree.ProcessFrame += tick;
        if (wantTrack != null) music(wantTrack);
    }
    static AudioStream load(string path) => ResourceLoader.Exists(path) ? GD.Load<AudioStream>(path) : null;

    /// 게임을 버리고 다시 만들 때 (저장 불러오기): 매 프레임 갈고리와 재생기를 치운다
    public void dispose() { if (root == null) return; if (Godot.Engine.GetMainLoop() is SceneTree tree) tree.ProcessFrame -= tick; root.QueueFree(); root = null; }

    void tick()
    {
        ulong t = Time.GetTicksUsec(); double dt = Math.min(0.25, (t - lastTick) / 1e6); lastTick = t;
        if (asleep) return;
        currentTime += dt;
        master.tick(dt); sfxBus.tick(dt); musicBus.tick(dt); track?.g.tick(dt);
        for (int i = fading.length - 1; i >= 0; i--)
        {
            var f = fading[i]; f.g.tick(dt);
            if (currentTime >= f.stopAt) { f.src.Stop(); f.src.QueueFree(); fading.RemoveAt(i); }
        }
    }
    void start(AudioStreamPlayer p)
    {
        if (p.IsInsideTree()) p.Play(); else p.Ready += () => p.Play();   // 켜진 첫 프레임에는 root 가 아직 나무에 없다
        p.StreamPaused = asleep;
    }

    public double musicVol => MUSIC_VOL * vols.music / 5;
    public void setVol(string k, double v)
    {
        vols[k] = v = Math.max(0, Math.min(5, v));
        try { localStorage.setItem($"mf-vol-{k}", str(v)); } catch { /* 무시 */ }
        if (root != null) (k == "sfx" ? sfxBus : musicBus).target(k == "sfx" ? v / 5 : musicVol, 0.05);
    }
    // 앱이 뒤로 가면 통째로 멈춘다 (배터리, 다른 앱 소리)
    public void sleep(bool v)
    {
        if (root == null || asleep == v) return;
        asleep = v;
        foreach (var q in pool) if (q.busy) q.src.StreamPaused = v;
        foreach (var f in fading) f.src.StreamPaused = v;
        if (track != null) track.src.StreamPaused = v;
    }

    public void setMuted(bool m)
    {
        muted = m;
        try { localStorage.setItem("mf-mute", m ? "1" : "0"); } catch { /* 무시 */ }
        master?.target(m ? 0 : 1, 0.05);
    }

    void _play(string name, double vol = 1, double pitch = 1, double jitter = 0.06)
    {
        var D = DEF[name];
        if (root == null || D == null || muted) return;
        double now = currentTime;
        if (now - (last[name] != 0 ? last[name] : -1) < D.gap) return;
        if (voices[name] >= D.max) return;
        var key = D.files[(int)(Math.random() * D.files.Length)]; var buf = buffers[key];
        if (buf == null) return;
        last[name] = now;
        var q = pool.find((o) => !o.busy);
        if (q == null)
        {
            q = new Voice { src = new AudioStreamPlayer { Bus = "Sfx" } };
            var me = q;
            q.src.Finished += () => { if (me.busy) { me.busy = false; voices[me.name]--; } };
            root.AddChild(q.src); pool.push(q);
        }
        q.name = name; q.busy = true;
        q.src.Stream = buf;
        q.src.PitchScale = (float)Math.max(0.01, pitch * (1 + (Math.random() * 2 - 1) * jitter));
        q.src.VolumeDb = db(D.vol * vol);
        voices[name]++;
        start(q.src);
    }

    // 배경음: 같은 곡이면 그대로, 다르면 교차 페이드
    public void music(string name, double rate = 1)
    {
        wantTrack = name;
        if (root == null) return;
        if (track != null && track.name == name) { track.src.PitchScale = (float)rate; return; }
        var buf = buffers["m:" + name] ??= load($"res://assets/music/{name}.mp3");
        fadeOut();
        if (buf == null) return;
        if (buf is AudioStreamMP3 mp3) mp3.Loop = name != "ending";
        var src = new AudioStreamPlayer { Bus = "Music", Stream = buf, PitchScale = (float)rate };
        var g = new Fader(0, (v) => src.VolumeDb = db(v)); g.start(); g.target(1, 0.4);
        root.AddChild(src);
        start(src);
        track = new() { name = name, src = src, g = g };
    }
    void fadeOut()
    {
        if (track == null) return;
        track.g.target(0, 0.3); track.stopAt = currentTime + 1.5; fading.push(track);
        track = null;
    }
    public void stopMusic() { wantTrack = null; fadeOut(); }
    // 레벨업 카드 같은 순간에 음악을 살짝 줄임
    public void duck(bool on) => musicBus?.target(musicVol * (on ? 0.35 : 1), 0.15);
}
