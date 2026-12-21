using System;
using System.Collections.Generic;
using FootballGame.Sim.Players;

namespace FootballGame.Sim.Career
{
    /// <summary>One body type a career position can pick: its look (height, weight) and how it shifts the ratings.</summary>
    public sealed class BodyType
    {
        public string Id, Name, Blurb;
        public int Height, Weight;              // inches, pounds: where the sliders start
        public (Rating R, int By)[] Mods;       // only ratings the position carries
    }

    /// <summary>
    /// Dec 21 (Chris): creating your career player in steps: a few basics, then body type, then stats.
    /// Body types and starting points live here (pure C#). A body type moves a few ratings up and others down
    /// (it never adds up to more than it takes away); height and weight fine-tune it a little (heavier: stronger
    /// but slower; taller: jumps higher but less agile). Then the player spends <see cref="CreatePoints"/> starting
    /// points, at most <see cref="CreateMax"/> on one rating. All of it goes into the save's rating points, so a new
    /// rating is 70 + body + starting points, and development carries on from there as before.
    /// </summary>
    public static class CareerBody
    {
        public const int CreatePoints = 10;
        public const int CreateMax = 5;

        static (Rating, int) M(Rating r, int by) => (r, by);

        static readonly BodyType[][] All =
        {
            // QB
            new[]
            {
                new BodyType { Id = "POCKET", Name = "POCKET PASSER", Blurb = "Tall, big arm. Wins from the pocket.", Height = 77, Weight = 228, Mods = new[] { M(Rating.PWR, 3), M(Rating.ACC, 2), M(Rating.SPD, -3), M(Rating.AGI, -2) } },
                new BodyType { Id = "GENERAL", Name = "FIELD GENERAL", Blurb = "Reads it fast and puts it on time.", Height = 75, Weight = 218, Mods = new[] { M(Rating.AWR, 3), M(Rating.ACC, 1), M(Rating.PWR, -2), M(Rating.SPD, -2) } },
                new BodyType { Id = "DUAL", Name = "DUAL THREAT", Blurb = "Beats you with his legs when it breaks down.", Height = 74, Weight = 212, Mods = new[] { M(Rating.SPD, 3), M(Rating.AGI, 2), M(Rating.PWR, -2), M(Rating.AWR, -3) } },
            },
            // RB
            new[]
            {
                new BodyType { Id = "SPEED", Name = "SPEED BACK", Blurb = "One cut and gone. Lives on the edge.", Height = 70, Weight = 196, Mods = new[] { M(Rating.SPD, 3), M(Rating.ACL, 2), M(Rating.AGI, 1), M(Rating.STR, -3), M(Rating.BTK, -3) } },
                new BodyType { Id = "ALL", Name = "ALL-PURPOSE", Blurb = "Patient, sees the hole, catches out of the backfield.", Height = 71, Weight = 210, Mods = new[] { M(Rating.VIS, 3), M(Rating.AWR, 1), M(Rating.STR, -2), M(Rating.SPD, -2) } },
                new BodyType { Id = "POWER", Name = "POWER BACK", Blurb = "Falls forward and runs through arm tackles.", Height = 72, Weight = 228, Mods = new[] { M(Rating.STR, 3), M(Rating.BTK, 3), M(Rating.CAR, 1), M(Rating.SPD, -3), M(Rating.AGI, -2), M(Rating.ACL, -2) } },
            },
            // WR
            new[]
            {
                new BodyType { Id = "SLOT", Name = "SLOT QUICK", Blurb = "Shifty inside, open in a phone booth.", Height = 70, Weight = 182, Mods = new[] { M(Rating.AGI, 3), M(Rating.ACL, 2), M(Rating.RTE, 1), M(Rating.JMP, -3), M(Rating.REL, -3) } },
                new BodyType { Id = "DEEP", Name = "DEEP THREAT", Blurb = "Takes the top off the defense.", Height = 73, Weight = 192, Mods = new[] { M(Rating.SPD, 3), M(Rating.ACL, 1), M(Rating.RTE, -2), M(Rating.CTH, -2) } },
                new BodyType { Id = "BIG", Name = "BIG TARGET", Blurb = "Wins the 50-50 ball and the red zone.", Height = 76, Weight = 215, Mods = new[] { M(Rating.JMP, 3), M(Rating.CTH, 2), M(Rating.REL, 1), M(Rating.SPD, -3), M(Rating.AGI, -3) } },
            },
            // TE
            new[]
            {
                new BodyType { Id = "RECV", Name = "RECEIVING TE", Blurb = "A big slot receiver who stretches the seam.", Height = 76, Weight = 240, Mods = new[] { M(Rating.SPD, 2), M(Rating.CTH, 2), M(Rating.RTE, 1), M(Rating.RBK, -3), M(Rating.STR, -2) } },
                new BodyType { Id = "HYBRID", Name = "HYBRID", Blurb = "Blocks on first down, runs routes on third.", Height = 77, Weight = 250, Mods = new[] { M(Rating.CTH, 1), M(Rating.RBK, 1), M(Rating.SPD, -1), M(Rating.JMP, -1) } },
                new BodyType { Id = "BLOCK", Name = "BLOCKING TE", Blurb = "An extra lineman with soft hands.", Height = 78, Weight = 262, Mods = new[] { M(Rating.RBK, 3), M(Rating.STR, 3), M(Rating.SPD, -3), M(Rating.RTE, -2), M(Rating.JMP, -1) } },
            },
            // LB
            new[]
            {
                new BodyType { Id = "COVER", Name = "COVERAGE BACKER", Blurb = "Runs with backs and tight ends.", Height = 73, Weight = 226, Mods = new[] { M(Rating.SPD, 3), M(Rating.ZCV, 2), M(Rating.STR, -3), M(Rating.BSH, -2) } },
                new BodyType { Id = "MIKE", Name = "SIGNAL CALLER", Blurb = "Quarterback of the defense. Always around the ball.", Height = 74, Weight = 238, Mods = new[] { M(Rating.AWR, 3), M(Rating.TAK, 1), M(Rating.SPD, -2), M(Rating.PRS, -2) } },
                new BodyType { Id = "THUMP", Name = "RUN STUFFER", Blurb = "Takes on blocks and finishes in the hole.", Height = 75, Weight = 250, Mods = new[] { M(Rating.STR, 3), M(Rating.BSH, 2), M(Rating.TAK, 1), M(Rating.SPD, -3), M(Rating.ZCV, -3) } },
            },
            // CB
            new[]
            {
                new BodyType { Id = "SPEED", Name = "SPEED CORNER", Blurb = "Mirror and recover. Nobody runs past him.", Height = 70, Weight = 180, Mods = new[] { M(Rating.SPD, 3), M(Rating.ACL, 2), M(Rating.TAK, -3), M(Rating.JMP, -2) } },
                new BodyType { Id = "ZONE", Name = "BALL HAWK", Blurb = "Reads the quarterback and jumps the route.", Height = 72, Weight = 188, Mods = new[] { M(Rating.ZCV, 3), M(Rating.JMP, 1), M(Rating.MCV, -2), M(Rating.ACL, -2) } },
                new BodyType { Id = "PRESS", Name = "PRESS CORNER", Blurb = "Long arms. Jams at the line, wins at the catch.", Height = 74, Weight = 200, Mods = new[] { M(Rating.MCV, 2), M(Rating.JMP, 2), M(Rating.TAK, 1), M(Rating.SPD, -2), M(Rating.AGI, -3) } },
            },
            // S
            new[]
            {
                new BodyType { Id = "CENTER", Name = "CENTER FIELDER", Blurb = "Rangy deep safety. Covers sideline to sideline.", Height = 72, Weight = 198, Mods = new[] { M(Rating.ZCV, 3), M(Rating.SPD, 2), M(Rating.TAK, -3), M(Rating.AWR, -2) } },
                new BodyType { Id = "HYBRID", Name = "HYBRID SAFETY", Blurb = "Covers the slot, fills against the run.", Height = 73, Weight = 205, Mods = new[] { M(Rating.MCV, 2), M(Rating.AWR, 1), M(Rating.JMP, -2), M(Rating.ZCV, -1) } },
                new BodyType { Id = "ENFORCER", Name = "ENFORCER", Blurb = "Comes downhill and lays the wood.", Height = 74, Weight = 215, Mods = new[] { M(Rating.TAK, 3), M(Rating.AWR, 2), M(Rating.SPD, -2), M(Rating.ZCV, -3) } },
            },
            // DL
            new[]
            {
                new BodyType { Id = "EDGE", Name = "SPEED RUSHER", Blurb = "Gets off the ball and bends the edge.", Height = 75, Weight = 255, Mods = new[] { M(Rating.ACL, 3), M(Rating.PRS, 2), M(Rating.SPD, 1), M(Rating.STR, -3), M(Rating.BSH, -3) } },
                new BodyType { Id = "THREE", Name = "INTERIOR DISRUPTOR", Blurb = "Quick hands, lives in the backfield.", Height = 76, Weight = 280, Mods = new[] { M(Rating.PRS, 2), M(Rating.BSH, 1), M(Rating.SPD, -2), M(Rating.TAK, -1) } },
                new BodyType { Id = "NOSE", Name = "RUN STOPPER", Blurb = "Eats double teams and clogs the middle.", Height = 77, Weight = 305, Mods = new[] { M(Rating.STR, 3), M(Rating.BSH, 3), M(Rating.SPD, -3), M(Rating.ACL, -3) } },
            },
        };

        // inches, pounds the sliders allow at each position
        static readonly int[] HMin = { 71, 67, 68, 74, 71, 68, 69, 73 };
        static readonly int[] HMax = { 79, 75, 79, 80, 77, 76, 76, 80 };
        static readonly int[] WMin = { 195, 180, 165, 225, 210, 170, 185, 240 };
        static readonly int[] WMax = { 250, 245, 235, 275, 260, 210, 225, 330 };
        // the in-game weight a position starts from (the roster's own scale: 1 = an average running back)
        static readonly double[] BaseMass = { 1.03, 1.0, 0.9, 1.1, 1.15, 0.9, 0.97, 1.4 };

        public static BodyType[] Types(CareerPos p) => All[(int)p];
        public static (int Min, int Max) HeightRange(CareerPos p) => (HMin[(int)p], HMax[(int)p]);
        public static (int Min, int Max) WeightRange(CareerPos p) => (WMin[(int)p], WMax[(int)p]);

        /// <summary>The player's body type (the middle one when none is set, as in older saves).</summary>
        public static BodyType TypeOf(CreatedPlayer p)
        {
            var t = Types(p.Pos);
            foreach (var x in t) if (x.Id == p.Build) return x;
            return t[1];
        }

        /// <summary>Pick a body type: its height and weight become the player's.</summary>
        public static void Pick(CreatedPlayer p, string id)
        {
            p.Build = id;
            var t = TypeOf(p);
            p.Build = t.Id; p.Height = t.Height; p.Weight = t.Weight;
        }

        /// <summary>Fill in a body for a player who has none yet (new draft, or a save from before body types).</summary>
        public static void Ensure(CreatedPlayer p)
        {
            bool known = false; foreach (var x in Types(p.Pos)) if (x.Id == p.Build) known = true;
            if (!known) Pick(p, Types(p.Pos)[1].Id);
            var (h0, h1) = HeightRange(p.Pos); var (w0, w1) = WeightRange(p.Pos);
            if (p.Height <= 0) p.Height = TypeOf(p).Height;
            if (p.Weight <= 0) p.Weight = TypeOf(p).Weight;
            p.Height = Math.Max(h0, Math.Min(h1, p.Height));
            p.Weight = Math.Max(w0, Math.Min(w1, p.Weight));
        }

        public static void SetHeight(CreatedPlayer p, int inches) { var (a, b) = HeightRange(p.Pos); p.Height = Math.Max(a, Math.Min(b, inches)); }
        public static void SetWeight(CreatedPlayer p, int lbs) { var (a, b) = WeightRange(p.Pos); p.Weight = Math.Max(a, Math.Min(b, lbs)); }

        /// <summary>6'2" from 74.</summary>
        public static string HeightText(int inches) => inches <= 0 ? "-" : (inches / 12) + "'" + (inches % 12) + "\"";

        static bool Carries(CareerPos p, Rating r) { foreach (var k in CareerRules.KeyRatings(p)) if (k == r) return true; return false; }

        static Rating? First(CareerPos p, params Rating[] rs) { foreach (var r in rs) if (Carries(p, r)) return r; return null; }

        /// <summary>
        /// What the body does to the ratings: the body type's own shifts, then height and weight against the
        /// type's starting build (every 8 lb heavier: +1 strength-type, -1 speed-type; every 2 in taller: +1 jumping
        /// or awareness, -1 agility), at most 2 each way from the fine-tuning.
        /// </summary>
        public static Dictionary<Rating, int> Mods(CreatedPlayer p)
        {
            var d = new Dictionary<Rating, int>();
            void Add(Rating? r, int by) { if (r == null || by == 0) return; d.TryGetValue(r.Value, out var v); d[r.Value] = v + by; }
            var t = TypeOf(p);
            foreach (var (r, by) in t.Mods) if (Carries(p.Pos, r)) Add(r, by);
            int w = p.Weight > 0 ? p.Weight : t.Weight, h = p.Height > 0 ? p.Height : t.Height;
            int dw = Math.Max(-2, Math.Min(2, (int)Math.Round((w - t.Weight) / 8.0, MidpointRounding.AwayFromZero)));
            int dh = Math.Max(-2, Math.Min(2, (int)Math.Round((h - t.Height) / 2.0, MidpointRounding.AwayFromZero)));
            Add(First(p.Pos, Rating.STR, Rating.BTK, Rating.TAK, Rating.BSH, Rating.PWR), dw);
            Add(First(p.Pos, Rating.SPD, Rating.ACL), -dw);
            Add(First(p.Pos, Rating.JMP, Rating.AWR, Rating.BSH), dh);
            Add(First(p.Pos, Rating.AGI, Rating.ACL, Rating.SPD), -dh);
            var keys = new List<Rating>(d.Keys);
            foreach (var k in keys) if (d[k] == 0) d.Remove(k);
            return d;
        }

        public static int Mod(CreatedPlayer p, Rating r) => Mods(p).TryGetValue(r, out var v) ? v : 0;

        /// <summary>The save's starting rating points: body plus the points spent on the stats screen (clamped to the rules).</summary>
        public static Dictionary<Rating, int> StartPts(CreatedPlayer p, IDictionary<Rating, int> spent)
        {
            var mods = Mods(p);
            var d = new Dictionary<Rating, int>();
            int left = CreatePoints;
            foreach (var k in CareerRules.KeyRatings(p.Pos))
            {
                int s = 0;
                if (spent != null && spent.TryGetValue(k, out var v)) s = Math.Max(0, Math.Min(Math.Min(CreateMax, left), v));
                left -= s;
                d[k] = (mods.TryGetValue(k, out var m) ? m : 0) + s;
            }
            return d;
        }

        /// <summary>A sensible spread of the starting points for the body type (its strengths first).</summary>
        public static Dictionary<Rating, int> AutoSpend(CreatedPlayer p)
        {
            var d = new Dictionary<Rating, int>();
            var keys = CareerRules.KeyRatings(p.Pos);
            var mods = Mods(p);
            var order = new List<Rating>(keys);
            // strengths of the build first, then the position's most important ratings (KeyRatings order)
            order.Sort((a, b) =>
            {
                int ma = mods.TryGetValue(a, out var x) ? x : 0, mb = mods.TryGetValue(b, out var y) ? y : 0;
                if (ma != mb) return mb.CompareTo(ma);
                return Array.IndexOf(keys, a).CompareTo(Array.IndexOf(keys, b));
            });
            int left = CreatePoints;
            int[] plan = { 3, 3, 2, 2, 1, 1, 1, 1 };
            for (int i = 0; i < order.Count && left > 0; i++)
            {
                int n = Math.Min(left, i < plan.Length ? plan[i] : 1);
                d[order[i]] = n; left -= n;
            }
            for (int i = 0; left > 0 && i < 64; i++) { var k = order[i % order.Count]; d.TryGetValue(k, out var v); if (v < CreateMax) { d[k] = v + 1; left--; } }
            return d;
        }

        /// <summary>Overall from the position's ratings (the same simple mean the hub shows).</summary>
        public static int Overall(CreatedPlayer p, IDictionary<Rating, int> spent)
        {
            var pts = StartPts(p, spent);
            double s = 0; foreach (var v in pts.Values) s += 70 + v;
            return pts.Count == 0 ? 70 : (int)Math.Round(s / pts.Count);
        }

        /// <summary>Body weight in the game's own units for your roster spot (heavier hits harder and falls forward).</summary>
        public static double Mass(CreatedPlayer p)
        {
            var t = TypeOf(p);
            double typical = Types(p.Pos)[1].Weight;
            double w = p.Weight > 0 ? p.Weight : t.Weight;
            return BaseMass[(int)p.Pos] * Math.Max(0.85, Math.Min(1.18, w / typical));
        }

        /// <summary>How much taller and wider than the position's usual build the model is drawn (about ±6%).</summary>
        public static (double Tall, double Wide) Scale(CreatedPlayer p)
        {
            var mid = Types(p.Pos)[1];
            double h = p.Height > 0 ? p.Height : mid.Height, w = p.Weight > 0 ? p.Weight : mid.Weight;
            double tall = Math.Max(0.93, Math.Min(1.07, h / mid.Height));
            double wide = Math.Max(0.92, Math.Min(1.1, Math.Sqrt(w / mid.Weight) / Math.Sqrt(tall)));
            return (tall, wide);
        }
    }
}
