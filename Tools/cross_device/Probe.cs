using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Threading.Tasks;
using FootballGame.Sim.Core; using FootballGame.Sim.Matches; using FootballGame.Sim.Net; using FootballGame.Sim.Players; using FootballGame.Sim.Teams;
/// <summary>Plays the same games on different machines and compares them bit by bit. How to run it: README.md</summary>
static class Cross {
  static readonly System.Globalization.CultureInfo C = System.Globalization.CultureInfo.InvariantCulture;
  static ulong H(ulong h, ulong v) { unchecked { return (h ^ v) * 1099511628211UL; } }
  const ulong H0 = 14695981039346656037UL;
  static void Bot(MatchSession s, int side, SimRandom r, ref MatchInput stick) {
    var m = s.Match; bool off = side == m.Poss;
    if (off && m.NeedConvChoice) s.Apply(new NetCommand { Side=(byte)side, Kind=CmdKind.Conv, Id=r.Next()<0.6?"1":"2" });
    else if (off && m.NeedOffenseCall) { string id = m.Down==4&&m.CanFieldGoal&&r.Next()<0.7?"fg":m.Down==4&&m.CanPunt&&r.Next()<0.5?"punt":Playbook.Plays[(int)(r.Next()*Playbook.Plays.Length)].Id; s.Apply(new NetCommand{Side=(byte)side,Kind=CmdKind.Offense,Id=id}); }
    if (!off && m.NeedDefenseCall) s.Apply(new NetCommand{Side=(byte)side,Kind=CmdKind.Defense,Id=DefenseCalls.Calls[(int)(r.Next()*DefenseCalls.Calls.Length)].Id});
    if (m.CanTimeout(side)&&r.Next()<0.002) s.Apply(new NetCommand{Side=(byte)side,Kind=CmdKind.Timeout});
    if (m.TickNo%20==0) { stick.MoveX=r.Range(-1,1); stick.MoveZ=r.Range(-0.3,1); stick.Turbo=r.Next()<0.4; }
    var inp=stick; bool kicker = m.Kick==KickKind.Kickoff?!off:off;
    if (m.Phase==Phase.PreSnap&&kicker&&m.PhaseT>1.0&&r.Next()<0.04) { if(m.Kick!=KickKind.None&&r.Next()<0.6){inp.KickGo=true;inp.KickPower=r.Next();inp.KickAim=r.Range(-12,12);} else inp.Snap=true; }
    if (m.Phase==Phase.Live&&off) { double x=r.Next(); if(x<0.02){ if(x<0.012)inp.PassX=true; else inp.PassZ=true; if(r.Next()<0.5){inp.PassBullet=true;inp.BulletPower=(int)(r.Next()*101);} if(r.Next()<0.5){inp.AimX=r.Range(-4,4);inp.AimZ=r.Range(-4,4);} } else if(x<0.025)inp.Action=true; else if(x<0.03)inp.Spin=true; else if(x<0.035)inp.StiffArm=true; }
    if (m.Phase==Phase.Live&&!off) { double x=r.Next(); if(x<0.03)inp.Action=true; else if(x<0.035)inp.Dive=true; else if(x<0.045)inp.Switch=true; else if(x<0.055)inp.Pick=true; else if(x<0.075){ inp.Flick=true; if(x<0.06)inp.Dive=true; else { inp.Pick=true; inp.JukeDir=r.Next()<0.5?-1:1; } } }
    s.Apply(new NetCommand{Kind=CmdKind.Input,Side=(byte)side,Input=inp});
  }
  static MatchLog Play(uint seed, List<ulong> ticks) {
    bool vs = seed%2==0; int h=(int)(seed%10), a=(int)((seed*7+3)%10); if(a==h)a=(a+1)%10;
    var s=new MatchSession(new MatchSetup{Seed=seed*977u+5,Home=h,Away=a,HomeSeed=seed+11,AwaySeed=seed+500,Difficulty=(Difficulty)(seed%3),Human=vs?0:-1,Versus=vs});
    var r=new[]{new SimRandom(seed*3+1),new SimRandom(seed*7+5)}; var st=new MatchInput[2];
    while(s.Match.Phase!=Phase.Final&&s.Match.TickNo<60*60*40){ if(vs)for(int k=0;k<2;k++)Bot(s,k,r[k],ref st[k]); s.Step(); ticks.Add(s.Match.StateHash()); s.Match.Events.Clear(); }
    s.Finish(); return s.Log; }
  static readonly (string n, Func<double,double> sys, Func<double,double> det, double lo, double hi)[] F = {
    ("sin",Math.Sin,DetMath.Sin,-7,7),("cos",Math.Cos,DetMath.Cos,-7,7),("tan",Math.Tan,DetMath.Tan,-1.5,1.5),
    ("exp",Math.Exp,DetMath.Exp,-20,5),("pow2",x=>Math.Pow(2,x),DetMath.Exp2,-5,5),("log2",x=>Math.Log(x,2),DetMath.Log2,0.3,3),("sqrt",Math.Sqrt,Math.Sqrt,0,10000)};
  static int Main(string[] v) {
    string dir=v[1]; Directory.CreateDirectory(dir);
    if (v[0]=="funcs") { int n=int.Parse(v[2]);
      void Do(string name, Func<SimRandom,(double s,double d)> f){ var r=new SimRandom(77); ulong hs=H0,hd=H0; using var w=new BinaryWriter(File.Create(Path.Combine(dir,name+".bin")));
        for(int i=0;i<n;i++){var (s,d)=f(r); hs=H(hs,(ulong)BitConverter.DoubleToInt64Bits(s)); hd=H(hd,(ulong)BitConverter.DoubleToInt64Bits(d)); w.Write(s); w.Write(d);} Console.WriteLine($"{name,-6} system {hs:x16}  own {hd:x16}"); }
      foreach(var f in F) Do(f.n,r=>{double x=r.Range(f.lo,f.hi); return (f.sys(x),f.det(x));});
      Do("atan2",r=>{double y=r.Range(-40,40),x=r.Range(-40,40); return (Math.Atan2(y,x),DetMath.Atan2(y,x));});
      return 0; }
    if (v[0]=="speed") { const int n=4000000; double acc=0; foreach(var f in F){ double T(Func<double,double> g){var sw=Stopwatch.StartNew(); double x=f.lo,d=(f.hi-f.lo)/n; for(int i=0;i<n;i++){acc+=g(x);x+=d;} return sw.Elapsed.TotalMilliseconds*1e6/n;} T(f.sys);T(f.det); Console.WriteLine($"{f.n,-6} system {T(f.sys).ToString("0.0",C)} ns  own {T(f.det).ToString("0.0",C)} ns"); } Console.Error.WriteLine(acc); return 0; }
    int from=int.Parse(v[2]), to=int.Parse(v[3]);
    if (v[0]=="play") { var lines=new string[to]; var sw=Stopwatch.StartNew(); long tt=0;
      Parallel.For(from,to,i=>{ var t=new List<ulong>(); var log=Play((uint)i,t); File.WriteAllBytes(Path.Combine(dir,$"{i}.log"),log.ToBytes()); using(var w=new BinaryWriter(File.Create(Path.Combine(dir,$"{i}.ticks")))) foreach(var x in t) w.Write(x);
        ulong h=H0; foreach(var x in t)h=H(h,x); var m=MatchSession.Replay(log); lines[i]=$"{i} {h:x16} ticks {t.Count} {m.match.Score.H}-{m.match.Score.A} selfreplay {m.firstBadTick}"; System.Threading.Interlocked.Add(ref tt,t.Count); });
      ulong all=H0; for(int i=from;i<to;i++) { Console.WriteLine(lines[i]); foreach(char c in lines[i]) all=H(all,c);} Console.WriteLine($"ALL {all:x16}"); Console.Error.WriteLine($"{sw.Elapsed.TotalSeconds:0.0} s, {tt} ticks"); return 0; }
    if (v[0]=="check") { int bad=0; var ts=new List<int>(); for(int i=from;i<to;i++){ var log=MatchLog.FromBytes(File.ReadAllBytes(Path.Combine(dir,$"{i}.log"))); var (m,b)=MatchSession.Replay(log); if(b>=0){bad++;ts.Add(b);} } ts.Sort(); Console.WriteLine($"replayed {to-from}, fell apart {bad}"+(bad>0?$", first at tick {ts[0]}, middle {ts[ts.Count/2]}, last {ts[ts.Count - 1]}":"")); return 0; }
    return 1; } }
