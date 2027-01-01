// Plays a CPU game with the real simulation and the real presentation code and films contact.
//   dotnet run -- list  <seed>                      the tackles in a game (tick, who, text)
//   dotnet run -- film  <seed> <tick> <out.rgb> [secs before] [secs after] [w] [h] [cam 0 side,1 broadcast,2 end,3 ahead and across]
//   dotnet run -- clip  <1-10> <play second> <out.rgb> [secs before] ...   the same for a snap of Phase2FilmTests
//   dotnet run -- stats <seed> <games>              how bodies move through contact, in numbers
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FootballGame.Game;
using FootballGame.Presentation.Players;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using UnityEngine;
using Pose = FootballGame.Presentation.Players.Pose;

public sealed class Stage
{
    const float Y = 0.9144f;
    public Match M; public MatchPlayerView[] Views; public Transform Ball = new GameObject("ball").transform;
    public ContactDirector Contacts = new ContactDirector();
    public static bool Hold; public static float HoldMoved, HoldWrap; public static int HoldOver; public static string HoldAt, HoldAny;
    public int Linger; float _crook = 1f; int _called; int _poss = -1; Phase _last; readonly bool[] _lying = new bool[14]; readonly float[] _lieYaw = new float[14];
    public List<(EvKind Kind, string Text, double Power)> Events = new List<(EvKind, string, double)>();

    public Stage(uint seed) : this(new Match(League.Build(0, seed), League.Build((int)(seed % 7) + 1, seed + 5), seed, human: -1)) { }

    Stage(Match m)
    {
        M = m;
        Views = Enumerable.Range(0, 14).Select(i => Make(i)).ToArray();
        Push(true);
    }

    static readonly (string Play, string Call)[] Clips = { ("power", "rush3"), ("zone", "cover1"), ("counter", "cover2"), ("toss", "firezone"), ("power", "blitz"), ("curl", "rush3"), ("curl", "cover1"), ("curl", "overload"), ("outs", "rush3"), ("toss", "zone") };
    int _clip = -1; bool _film;
    /// <summary>The ten fixed snaps of Phase2FilmTests, on the same dice.</summary>
    public static Stage Film()
    {
        const uint seed = 4242;
        return new Stage(new Match(League.Build(0, seed ^ 0x51u), League.Build(7, seed ^ 0xA7u), seed, new DrillMode { Kind = DrillKind.Run, Reps = 10 }, FootballGame.Sim.Players.Difficulty.Pro, -1)) { _film = true };
    }
    /// <summary>The snap on the field now, from 1 (0 before the first).</summary>
    public int Clip => _clip + 1;

    void Call()
    {
        if (++_clip >= Clips.Length) return;
        if (_clip == 8) M.QB.A.Ratings.Set(FootballGame.Sim.Players.Rating.SPD, 88);
        M.Rng.Seed((uint)(9100 + _clip * 37 + (_clip == 8 ? 1 : 0)));
        M.ChooseOffense(Clips[_clip].Play); M.ChooseDefense(Clips[_clip].Call);
    }

    static readonly PlayerBuild[] Builds = "LLLMMNNLLMMNNN".Select(c => c == 'L' ? PlayerBuild.Line : c == 'M' ? PlayerBuild.Middle : PlayerBuild.Lean).ToArray();   // C LG RG QB RB X Z, DL DT2 OLBL LB CBX CBZ S
    static MatchPlayerView Make(int i)
    {
        var a = PlayerMeshAsset.Get(Builds[i]); Vector3 J(string n) => a.Rest[a.Index(n)];
        Transform P(string n, Transform p, Vector3 at) { var t = new GameObject(n).transform; t.SetParent(p, false); t.localPosition = at; return t; }
        var go = new GameObject("p" + i); var r = go.AddComponent<PlayerRig>();
        Vector3 hips = J("Hips"), spine = J("Spine02"), neck = J("neck");
        r.HipHeight = hips.y; r.Root = P("Root", go.transform, Vector3.zero); r.Pelvis = P("Pelvis", r.Root, new Vector3(0, hips.y, 0)); r.Torso = P("Torso", r.Pelvis, new Vector3(0, spine.y - hips.y, 0));
        foreach (int s in new[] { -1, 1 })
        {
            string d = s < 0 ? "Left" : "Right"; Vector3 up = J(d + "UpLeg"), knee = J(d + "Leg"), arm = J(d + "Arm"), elbow = J(d + "ForeArm");
            var th = P("Thigh", r.Pelvis, new Vector3(up.x, up.y - hips.y, 0)); var sh = P("Shin", th, new Vector3(0, -(knee - up).magnitude, 0));
            var ar = P("Arm", r.Torso, new Vector3(arm.x, arm.y - spine.y, 0)); var fo = P("Fore", ar, new Vector3(0, -(elbow - arm).magnitude, 0));
            if (s < 0) { r.ThighL = th; r.ShinL = sh; r.ArmL = ar; r.ForearmL = fo; } else { r.ThighR = th; r.ShinR = sh; r.ArmR = ar; r.ForearmR = fo; }
        }
        r.Head = P("Head", r.Torso, new Vector3(0, neck.y - spine.y, 0));
        PlayerSkin.Build(go, r, a, new Material());
        var v = go.AddComponent<MatchPlayerView>(); v.Rig = r; v.Variation = (i * 0.37f) % 1f; v.StanceKind = i % 7 >= 4 && i < 7 || i >= 7 && i < 10 ? 0 : 1;
        return v;
    }

    public int Side(int k) => k < 7 ? _poss : 1 - _poss;
    bool Mir => _poss == 1;
    Vector3 World(double x, double z, double y = 0) => new Vector3((float)(Mir ? -x : x) * Y, (float)y * Y, (float)(Mir ? 100 - z : z) * Y);
    float Yaw(double f) => (float)(f * Mathf.Rad2Deg) + (Mir ? 180f : 0f);

    static Pose PoseOf(Match m, Player p, out float t, out int dir)
    {
        t = p.ActDur > 0 ? Mathf.Clamp01(1f - (float)(p.ActT / p.ActDur)) : 0f; dir = p.ActDir;
        if (p.B.Down) return Pose.Down;
        if (m.Phase == Phase.PreSnap) return Pose.Stance;
        if (p.ActT > 0) switch (p.Act)
        {
            case Act.Throw: return Pose.Throw; case Act.Catch: return Pose.Catch; case Act.Tackle: return Pose.Lunge; case Act.Dive: return Pose.Dive; case Act.Juke: return Pose.Juke;
            case Act.Spin: return Pose.Spin; case Act.Fake: return Pose.Fake; case Act.Pitch: return Pose.Pitch; case Act.Kick: return Pose.Kick; case Act.Slide: return Pose.Slide;
            case Act.CarrierDive: return Pose.Dive; case Act.Wrap: if (p.Wrapping != null) return Pose.Block; break;
        }
        if (p.Eng != null) return Pose.Block;
        var f = m.Ball.Fl;
        if (f != null && f.T - f.t < 0.4 && (p == f.Tgt || (p.B.X - f.Ex) * (p.B.X - f.Ex) + (p.B.Z - f.Ez) * (p.B.Z - f.Ez) < 4)) return Pose.Catch;
        return Pose.Normal;
    }

    void Push(bool snap)
    {
        if (_poss != M.Poss && (snap || M.Phase == Phase.Live || M.Phase == Phase.Dead || M.Phase == Phase.PreSnap)) { _poss = M.Poss; snap = true; }
        bool reset = M.Phase != _last && M.Phase == Phase.PreSnap; _last = M.Phase;
        var h = M.Ball.Holder; Vector3 look = h != null ? World(h.B.X, h.B.Z, 1.2) : World(M.Ball.X, M.Ball.Z, M.Ball.Y);
        for (int i = 0; i < 14; i++)
        {
            var p = M.All[i]; var b = p.B; var pose = PoseOf(M, p, out float pt, out int dir);
            bool passer = h == p && p == M.QB && M.Phase != Phase.Dead && !M.Thrown && !M.Handed && !M.Scramble && M.Play != null && M.Play.Type == PlayType.Pass;
            Views[i].SetContext(h == p, passer, h != p && M.Phase == Phase.Live ? look : (Vector3?)null);
            float yaw = Yaw(b.Face); if (b.Down) { if (!_lying[i]) { _lying[i] = true; _lieYaw[i] = yaw; } else yaw = _lieYaw[i]; } else _lying[i] = false;
            Views[i].Push(World(b.X, b.Z), yaw, new Vector3((float)(Mir ? -b.Vx : b.Vx), 0, (float)(Mir ? -b.Vz : b.Vz)) * Y, pose, pt, dir);
            if (snap || reset) Views[i].Snap();
        }
        Ball.position = h != null ? World(h.B.X, h.B.Z, 1.1) : World(M.Ball.X, M.Ball.Z, M.Ball.Y);
    }

    /// <summary>One 60 Hz tick of the match, then one drawn frame.</summary>
    public void Step(bool draw = true)
    {
        // a person takes a moment to call a play; the CPU does it at once
        if (M.Phase != Phase.PlayCall) _called = 0;
        if (_film && M.Phase == Phase.PlayCall) Call();
        if (M.Phase != Phase.PlayCall || _called++ >= Linger) M.Tick(default, 1.0 / 60);
        Events.Clear(); foreach (var e in M.Events) Events.Add((e.Kind, e.Text, e.Power)); M.Events.Clear();
        Push(false);
        Time.time += Time.deltaTime;
        if (!draw) return;
        foreach (var v in Views) v.Draw(1f);
        Contacts.Tick(M, Views, Ball, Time.deltaTime);
        if (Hold)
        {
            // the game can hold the picture still: drawn again with no time passing, nobody may move
            var before = new Vector3[14 * 15]; var one = new Vector3[15];
            for (int i = 0; i < 14; i++) { FallingBody.Read(Views[i].Rig, one); one.CopyTo(before, i * 15); }
            float dt = Time.deltaTime; Time.deltaTime = 0f;
            foreach (var v in Views) v.Draw(1f);
            Contacts.Tick(M, Views, Ball, 0f); Time.deltaTime = dt;
            for (int i = 0; i < 14; i++) { FallingBody.Read(Views[i].Rig, one); for (int k = 0; k < 15; k++) { float d = (one[k] - before[i * 15 + k]).magnitude; if (d > 0.05f && M.Phase == Phase.Live) HoldOver++; if (d > HoldMoved && M.Phase == Phase.Live) { HoldMoved = d; HoldAny = $"tick {M.TickNo} man {i} joint {k} down={M.All[i].B.Down} act={M.All[i].Act}"; } if ((M.All[i].WrapBy != null || M.All[i].Wrapping != null) && d > HoldWrap) { HoldWrap = d; HoldAt = $"tick {M.TickNo} man {i} joint {k}"; } } }
        }
        if (M.Ball.Holder != null) { _crook = M.Ball.Holder == M.QB && M.Phase == Phase.Live && !M.Thrown && !M.Handed && !M.Scramble ? 0f : Mathf.Min(1f, _crook + Time.deltaTime / 0.4f); var r = Views[M.All.IndexOf(M.Ball.Holder)].Rig; ContactIK.Tucked(r, _crook, out var at, out _); Ball.position = at; }
    }
}

public static class Preview
{
    public static int Main(string[] a)
    {
        string root = AppContext.BaseDirectory; var d = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (d != null && !Directory.Exists(Path.Combine(d.FullName, "Assets/_Project"))) d = d.Parent;
        Resources.Dir = Path.Combine(d.FullName, "Assets/_Project/Resources");
        uint seed = uint.Parse(a[1]);
        if (a[0] == "list") { List(seed); return 0; }
        if (a[0] == "drop") { DropTest.Run((int)seed); return 0; }
        if (a[0] == "trace") { if (a.Length > 4) Trace.Every = int.Parse(a[4]); Trace.Run(seed, int.Parse(a[2]), int.Parse(a[3])); return 0; }
        if (a[0] == "stats") { Stats.Run(seed, int.Parse(a[2])); return 0; }
        if (a[0] == "hold") { Stage.Hold = true; Wraps.Run(seed, int.Parse(a[2]), false); Console.WriteLine($"drawn again with no time passing: most any joint moved {Stage.HoldMoved:0.000} m ({Stage.HoldAny}), {Stage.HoldOver} joints over 0.05; in a wrap {Stage.HoldWrap:0.000} m ({Stage.HoldAt})"); return 0; }
        if (a[0] == "wraps") { Wraps.Run(seed, int.Parse(a[2]), a.Length > 3); return 0; }
        if (a[0] == "numbers") { Numbers.Run(seed, float.Parse(a[2])); return 0; }
        bool clip = a[0] == "clip"; int at;
        if (clip)
        {
            var q = Stage.Film(); double when = double.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture);
            while (q.Clip < seed || q.M.Phase != Phase.Live || q.M.PlayT < when)
            {
                q.Step(false);
                if (q.Clip > seed) { Console.Error.WriteLine("that play is over before then"); return 1; }
            }
            at = q.M.TickNo;
        }
        else at = int.Parse(a[2]);
        Func<Stage> begin = () => clip ? Stage.Film() : new Stage(seed);
        float pre = Arg(a, 4, 0.5f), post = Arg(a, 5, 1.8f); int w = (int)Arg(a, 6, 640), h = (int)Arg(a, 7, 360), cam = (int)Arg(a, 8, 0);
        var s = begin(); var r = new Raster(w, h, "/tmp/contact_preview/parts.raw");
        while (s.M.TickNo < at) { s.Step(s.M.TickNo > at - 900); }
        // where the contact is, from the first pass; then play it again and film
        int who = s.M.Ball.Holder != null ? s.M.All.IndexOf(s.M.Ball.Holder) : 0;
        if (s.M.Ball.Holder == null)   // in the air or loose: the man nearest the ball
            for (int k = 1; k < 14; k++) if ((s.Views[k].transform.position - s.Ball.position).magnitude < (s.Views[who].transform.position - s.Ball.position).magnitude) who = k;
        Vector3 c = s.Views[who].transform.position, fw = s.Views[who].Velocity; fw.y = 0;
        fw = fw.magnitude > 0.5f ? fw.normalized : Vector3.forward; Vector3 side = Vector3.Cross(Vector3.up, fw);
        s = begin(); if (!clip) s.Linger = 90;
        while (s.M.TickNo < at - pre * 60) s.Step(s.M.TickNo > at - 900);
        using var o = File.Create(a[3]);
        for (int i = 0; i < (pre + post) * 60; i++)
        {
            s.Step();
            Vector3 f = s.Views[who].transform.position; f = c + Vector3.ClampMagnitude(f - c, 2.5f); f.y = 0;
            if (cam == 1) r.Begin(f + new Vector3(0, 9f, s.M.Poss == 1 ? 13f : -13f) * 0.75f, f + Vector3.up, 45f);
            else r.Begin(f + (cam == 2 ? fw * 5f + side * 1.2f : cam == 3 ? fw * 4f - side * 3.4f : side * 5.2f + fw * 1.2f) + Vector3.up * 1.9f, f + Vector3.up * 0.75f + fw * 0.3f, 38f);
            for (int k = 0; k < 14; k++) if ((s.Views[k].transform.position - f).magnitude < (cam == 1 ? 14f : 4.2f)) r.Body(s.Views[k].Rig.gameObject.GetComponent<PlayerSkin>().Renderer(), s.Side(k) == 0, false);
            r.Ball(s.Ball.position); r.Write(o);
        }
        return 0;
    }
    static float Arg(string[] a, int i, float d) => a.Length > i ? float.Parse(a[i], System.Globalization.CultureInfo.InvariantCulture) : d;

    static void List(uint seed)
    {
        var s = new Stage(seed); var toasts = "";
        for (int i = 0; i < 60 * 1500 && s.M.Phase != Phase.Final; i++)
        {
            s.Step(false);
            toasts = string.Join(" | ", s.Events.Where(e => e.Text != "").Select(e => e.Text));
            foreach (var e in s.Events) if (e.Kind == EvKind.Hit) { var h = s.M.Ball.Holder; Console.WriteLine($"{s.M.TickNo} hit {e.Power:0.00} {(h == null ? "-" : h.Label)} {s.M.Phase} wrap={h?.WrapBy != null} {toasts}"); }
        }
    }
}

public static class SkinExt
{
    /// <summary>The skinned body under a player (the shim has no child search).</summary>
    public static SkinnedMeshRenderer Renderer(this PlayerSkin s) => _all[s.gameObject];
    static readonly Dictionary<GameObject, SkinnedMeshRenderer> _all = new Dictionary<GameObject, SkinnedMeshRenderer>();
    public static void Register(GameObject body, SkinnedMeshRenderer r) => _all[body] = r;
}
