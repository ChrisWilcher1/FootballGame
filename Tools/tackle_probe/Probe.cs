using FootballGame.Sim.Players; using System; using System.Collections.Generic; using System.Linq; using System.Threading.Tasks; using FootballGame.Sim.Matches; using FootballGame.Sim.Teams; using FootballGame.Sim.Core;
// a person's hands: defense = chase and press TACKLE (or DIVE) near him; offense = run upfield and press a move as a tackler closes
class Res { public int plays, reached, stopPlays; public int[] tries=new int[3], made=new int[3]; public SortedDictionary<string,(int n,int m)> B=new(); public int cN,cBroke,runs; public double yds; public int runsBroke, near, nearNo, mate, away, score; public List<double> md=new(); }
static class P {
 static void Add(Res r,string k,bool m){ r.B.TryGetValue(k,out var v); r.B[k]=(v.n+1,v.m+(m?1:0)); }
 static Res Game(uint seed,string off,string def,Difficulty df){
  var r=new Res(); var m=new Match(League.Build((int)(seed%8),seed),League.Build((int)((seed+3)%8),seed+5),seed,df,human:0);
  bool pressed=false; Player carr=null; double z0=0; bool broke=false; var rng=new Random((int)seed);
  Player lastTk=null; double react=0, md=99; Player lastH=null; bool first=true; bool reached=false,wasLive=false;
  m.OnTackleTry=t=>{ var h=m.Ball.Holder; if(t.Human){ int k=t.Diving?1:0; r.tries[k]++; if(t.Made)r.made[k]++; Add(r,(t.Diving?"dive":"wrap")+" vs BTK "+(t.Btk<70?"<70":t.Btk<80?"70s":t.Btk<90?"80s":"90+"),t.Made); reached=true; }
    else if(m.OffHuman&&h==m.CtrlOf(m.Human)&&h!=m.QB){ r.cN++; if(!t.Made){r.cBroke++;broke=true;} Add(r,"you carry, BTK "+(t.Btk<70?"<70":t.Btk<80?"70s":t.Btk<90?"80s":"90+")+" (tackled)",t.Made);} };
  for(int i=0;i<60*60*40&&m.Phase!=Phase.Final;i++){
   if(m.Phase==Phase.PlayCall){ if(m.NeedConvChoice)m.ChooseConversion(false); var pl=new[]{"curl","dive","sweep","slants","verts"}; if(m.NeedOffenseCall)m.ChooseOffense(pl[rng.Next(2)]); if(m.NeedDefenseCall)m.ChooseDefense(DefenseCalls.Calls[rng.Next(DefenseCalls.Calls.Length)].Id); }
   var me=m.CtrlOf(m.Human); var h=m.Ball.Holder; var inp=new MatchInput{Snap=true,Auto=true}; bool live=m.Phase==Phase.Live&&m.Kick==KickKind.None;
   if(live&&m.DefHuman&&!m.OffHuman&&me!=null&&h!=null&&!h.B.Down&&(h!=m.QB||m.Scramble||m.PlayT>1.5)){
     if(!wasLive){r.plays++;wasLive=true;}
     double dx=h.B.X-me.B.X,dz=h.B.Z-me.B.Z,d=Math.Sqrt(dx*dx+dz*dz),L=Math.Min(.7,d/12); dx+=h.B.Vx*L;dz+=h.B.Vz*L; double q=Math.Sqrt(dx*dx+dz*dz)+1e-6;
     inp=new MatchInput{MoveX=dx/q,MoveZ=dz/q,Turbo=d>3}; react-=1/60.0;
     md=Math.Min(md,d); lastH=h; double at=def=="dive"?3.2:2.0; if(d<at&&react<=0&&!me.B.Down){ if(def=="dive")inp.Dive=true; else if(def=="hit")inp.HitStick=inp.Action=true; else if(def!="none")inp.Action=true; react=.7; }
   }
   else if(live&&m.OffHuman&&me!=null&&h==me&&h!=m.QB&&!h.B.Down){
     if(carr!=h){carr=h;z0=h.B.Z;broke=false;r.runs++;}
     Player near=null;double nd=99; foreach(var p in m.All)if(!p.Offense&&!p.B.Down&&p.Eng==null){double dx=p.B.X-h.B.X,dz=p.B.Z-h.B.Z,d=Math.Sqrt(dx*dx+dz*dz);if(d<nd){nd=d;near=p;}}
     inp=new MatchInput{MoveZ=1,Turbo=true}; react-=1/60.0;
     if(near!=null&&nd<5&&near.B.Z>h.B.Z-0.5)inp.MoveX=near.B.X>h.B.X?-.5:.5;
     if(near!=null&&nd<2.6&&react<=0&&off!="none"){ react=.8; bool front=near.B.Z>h.B.Z; string mv=off=="best"?(front?(rng.Next(2)==0?"juke":"stiff"):"spin"):off; if(mv=="juke"){inp.Action=true;inp.JukeDir=near.B.X>h.B.X?-1:1;} if(mv=="spin")inp.Spin=true; if(mv=="stiff")inp.StiffArm=true; }
   }
   m.Tick(inp,1/60.0); m.Events.Clear();
   if(m.Phase!=Phase.Live){ if(carr!=null){r.yds+=carr.B.Z-z0; if(broke)r.runsBroke++; carr=null;} if(wasLive){ r.md.Add(md); if(md<2.5){r.near++; if(!reached){ r.nearNo++; } } if(!reached){ if(lastH!=null&&lastH.B.Down&&md<99)r.mate++; else r.away++; } md=99; if(reached)r.reached++; wasLive=false; reached=false;} }
  }
  return r; }
 static void Main(string[] a){ int n=int.Parse(a[0]); foreach(var df in new[]{Difficulty.Pro}) foreach(var (o,d) in new[]{("none","tap"),("best","dive")}){
   var R=new Res[n]; Parallel.For(0,n,i=>R[i]=Game((uint)(100+i*37),o,d,df)); int S(Func<Res,int>f)=>R.Sum(f);
   Console.WriteLine($"== {df} offense:{o} defense:{d}\n defense: wrap {S(x=>x.made[0])}/{S(x=>x.tries[0])}={100.0*S(x=>x.made[0])/Math.Max(1,S(x=>x.tries[0])):0}%  dive {S(x=>x.made[1])}/{S(x=>x.tries[1])}={100.0*S(x=>x.made[1])/Math.Max(1,S(x=>x.tries[1])):0}%  got a hand on him {S(x=>x.reached)}/{S(x=>x.plays)} plays");
   Console.WriteLine($" offense: {S(x=>x.runs)} carries, broke {S(x=>x.cBroke)}/{S(x=>x.cN)}={100.0*S(x=>x.cBroke)/Math.Max(1,S(x=>x.cN)):0}% of tackle tries, {100.0*S(x=>x.runsBroke)/Math.Max(1,S(x=>x.runs)):0}% of carries broke one, {R.Sum(x=>x.yds)/Math.Max(1,S(x=>x.runs)):0.0} yd after getting it");
   var M=R.SelectMany(x=>x.md).OrderBy(x=>x).ToList(); Console.WriteLine($" closest you got: p25 {M[M.Count/4]:0.0} median {M[M.Count/2]:0.0} p75 {M[M.Count*3/4]:0.0} yd; within 2.5 yd on {S(x=>x.near)} plays, {S(x=>x.nearNo)} of those ended before your try; without your try: teammate made it {S(x=>x.mate)}, other {S(x=>x.away)}");
   foreach(var k in R.SelectMany(x=>x.B.Keys).Distinct().OrderBy(x=>x)){int nn=S(x=>x.B.TryGetValue(k,out var v)?v.n:0),mm=S(x=>x.B.TryGetValue(k,out var v)?v.m:0);Console.WriteLine($"   {k}: {100.0*mm/nn:0}% of {nn}");} } }
}
