using System;
using FootballGame.Game.Art;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using UnityEngine;

namespace FootballGame.Game.Menu
{
    /// <summary>The teams a roster page can turn to, and which one is open.</summary>
    public sealed class RosterBook
    {
        /// <summary>Builds team i (0..Count-1).</summary>
        public Func<int, TeamInfo> Build;
        public int Count, Index;
        public bool Defense;
        /// <summary>Optional: a row to point out (your career player).</summary>
        public Func<RosterSpot, bool> Highlight;
        TeamInfo[] _cache;

        public TeamInfo Team => (_cache ??= new TeamInfo[Mathf.Max(1, Count)])[Index] ??= Build(Index);
        /// <summary>The seven starters, and on offense the tight end who comes in for a receiver.</summary>
        public RosterSpot[] Unit
        {
            get
            {
                if (Defense) return Team.Defense;
                if (Team.TightEnd == null || Array.IndexOf(Team.Offense, Team.TightEnd) >= 0) return Team.Offense;
                var all = new RosterSpot[Team.Offense.Length + 1]; Team.Offense.CopyTo(all, 0); all[all.Length - 1] = Team.TightEnd;
                return all;
            }
        }
        public string Job(int slot) => slot >= Roles.Count ? "TE" : Defense ? Roles.ShortName((DefRole)slot) : Roles.ShortName((OffRole)slot);

        /// <summary>All fourteen players averaged, the way the matchup page's grades are (League.Grades).</summary>
        public int Overall { get { double s = 0; foreach (var p in Team.Offense) s += p.Overall; foreach (var p in Team.Defense) s += p.Overall; return (int)Math.Round(s / 14); } }
        public static int UnitOverall(RosterSpot[] u) { double s = 0; foreach (var p in u) s += p.Overall; return (int)Math.Round(s / u.Length); }
    }

    /// <summary>A team's seven players on one side of the ball with the ratings most people look for; a tap on a player shows the rest.</summary>
    public sealed class RosterPage : MenuPage
    {
        public override string Name => "Roster";
        public override int Depth => _depth;

        static readonly (Rating, string)[]
            Offense = { (Rating.SPD, "Speed"), (Rating.STR, "Strength"), (Rating.AWR, "Awareness"), (Rating.ACC, "Accuracy"), (Rating.CTH, "Catching"), (Rating.RTE, "Routes"), (Rating.PBK, "Pass block"), (Rating.RBK, "Run block") },
            Defense = { (Rating.SPD, "Speed"), (Rating.STR, "Strength"), (Rating.AWR, "Awareness"), (Rating.TAK, "Tackling"), (Rating.PRS, "Pass rush"), (Rating.BSH, "Shed block"), (Rating.MCV, "Man cover"), (Rating.ZCV, "Zone cover") };

        readonly RosterBook _book;
        readonly MenuPages _pages;
        readonly Action _close;
        readonly int _depth;

        public RosterPage(RosterBook book, MenuPages pages, Action close, int depth = 1) { _book = book; _pages = pages; _close = close; _depth = depth; }
        protected override void GoBack() => _close();

        void Again(Action change) { change(); _pages.Go(new RosterPage(_book, _pages, _close, _depth)); }

        protected override void Build()
        {
            Behind();
            var t = _book.Team;
            Piece(Style.Arrow(Stage, 0, 24, 80, -1, () => Again(() => _book.Index = (_book.Index + _book.Count - 1) % _book.Count)));
            if (t.Style != null) Piece(Style.Image(Stage, 92, 14, 98, 98, LogoPainter.Sprite(t.Style, 256)));
            Piece(Style.Name(Stage, 204, 22, 392, t.Name, 54));
            Piece(Style.Words(Stage, 205, 76, 392, 30, $"Overall {_book.Overall}, offense {RosterBook.UnitOverall(t.Offense)}, defense {RosterBook.UnitOverall(t.Defense)}", 24, MenuTone.Soft));
            Piece(Style.Arrow(Stage, 604, 24, 80, 1, () => Again(() => _book.Index = (_book.Index + 1) % _book.Count)));
            Piece(Style.Button(Stage, 780, 24, 184, 84, "OFFENSE", _book.Defense ? MenuTone.Plain : MenuTone.Chosen, () => Again(() => _book.Defense = false)));
            Piece(Style.Button(Stage, 974, 24, 184, 84, "DEFENSE", _book.Defense ? MenuTone.Chosen : MenuTone.Plain, () => Again(() => _book.Defense = true)));
            Piece(Style.Button(Stage, Width - 150, 24, 150, 84, "BACK", MenuTone.Plain, GoBack));

            var box = Piece(Style.Panel(Stage, 0, 124, Width, 548));
            const float head = 14, first = 56, each = 104, from = 458;
            var columns = _book.Defense ? Defense : Offense;
            Style.Words(box, 40, head, 60, 36, "Pos", 23, MenuTone.Soft);
            Style.Words(box, 118, head, 230, 36, "Name", 23, MenuTone.Soft);
            Style.Words(box, 364, head, 90, 36, "Overall", 23, MenuTone.Soft, TextAnchor.MiddleCenter);
            for (int c = 0; c < columns.Length; c++) Style.Words(box, from + c * each, head, each, 36, columns[c].Item2, 23, MenuTone.Soft, TextAnchor.MiddleCenter);
            var unit = _book.Unit;
            float rowH = unit.Length > 7 ? 60 : 69;
            for (int r = 0; r < unit.Length; r++)
            {
                var p = unit[r]; int slot = r;
                bool me = _book.Highlight != null && _book.Highlight(p);
                var row = Style.Band(box, 20, first + r * rowH, Width - 40, rowH - 4, me ? 0.2f : r % 2 == 0 ? 0.055f : 0f, () => _pages.Go(new RosterPlayerPage(_book, slot, _pages, _close, _depth)));
                float h = rowH - 4;
                Style.Words(row, 20, 0, 70, h, _book.Job(r), 26, MenuTone.Soft);
                Style.Words(row, 98, 0, 250, h, p.Name, 29, me ? MenuTone.Star : MenuTone.Plain, TextAnchor.MiddleLeft, true);
                Style.Name(row, 344, (h - 34) * 0.5f, 90, p.Overall.ToString(), 38, TextAnchor.MiddleCenter);
                for (int c = 0; c < columns.Length; c++)
                {
                    double? v = p.Athlete.Ratings.Get(columns[c].Item1);
                    int n = v.HasValue ? (int)Math.Round(v.Value) : 0;
                    Style.Words(row, from - 20 + c * each, 0, each, h, v.HasValue ? n.ToString() : "–", 28, !v.HasValue ? MenuTone.Dim : n >= 90 ? MenuTone.Star : MenuTone.Plain, TextAnchor.MiddleCenter, n >= 90);
                }
            }
        }
    }

    /// <summary>Every rating of one player: what his overall is made of, then the rest, and his estimated 40-yard dash.</summary>
    public sealed class RosterPlayerPage : MenuPage
    {
        public override string Name => "Roster player";
        public override int Depth => _depth + 1;

        static readonly Rating[]
            Offense = { Rating.SPD, Rating.ACL, Rating.AGI, Rating.STA, Rating.STR, Rating.AWR, Rating.ACC, Rating.PWR, Rating.CTH, Rating.RTE, Rating.CAR, Rating.BTK, Rating.PBK, Rating.RBK },
            Defense = { Rating.SPD, Rating.ACL, Rating.AGI, Rating.STA, Rating.STR, Rating.AWR, Rating.TAK, Rating.PRS, Rating.BSH, Rating.MCV, Rating.ZCV, Rating.CTH, Rating.JMP };

        readonly RosterBook _book;
        readonly int _slot, _depth;
        readonly MenuPages _pages;
        readonly Action _close;

        public RosterPlayerPage(RosterBook book, int slot, MenuPages pages, Action close, int depth) { _book = book; _slot = slot; _pages = pages; _close = close; _depth = depth; }
        protected override void GoBack() => _pages.Go(new RosterPage(_book, _pages, _close, _depth));

        void Step(int by) => _pages.Go(new RosterPlayerPage(_book, (_slot + by + _book.Unit.Length) % _book.Unit.Length, _pages, _close, _depth));

        protected override void Build()
        {
            Behind();
            var team = _book.Team; var p = _book.Unit[_slot];
            Head(p.Name, team.City + " " + team.Name);
            var side = Piece(Style.Panel(Stage, 0, 124, 400, 548), PieceKind.Card);
            if (team.Style != null)
            {
                Style.Paint(side, LogoPainter.C(team.Style.Primary), LogoPainter.C(team.Style.Secondary));
                Style.Image(side, 80, 26, 240, 240, LogoPainter.Sprite(team.Style, 256));
            }
            Style.Name(side, 20, 288, 360, p.Overall.ToString(), 110, TextAnchor.MiddleCenter);
            Style.Words(side, 20, 388, 360, 34, "Overall", 26, MenuTone.Plain, TextAnchor.MiddleCenter);
            Style.Words(side, 20, 436, 360, 36, $"{_book.Job(_slot)}, number {p.Number}", 30, MenuTone.Plain, TextAnchor.MiddleCenter, true);
            double? speed = p.Athlete.Ratings.Get(Rating.SPD);
            if (speed.HasValue) Style.Words(side, 20, 478, 360, 34, $"40 yards in about {RosterFactory.FortyTime(speed.Value):0.00} seconds", 24, MenuTone.Plain, TextAnchor.MiddleCenter);

            var keys = RosterFactory.KeyRatings(p.Group);
            var rest = Array.FindAll(_book.Defense ? Defense : Offense, k => Array.IndexOf(keys, k) < 0 && p.Athlete.Ratings.Get(k).HasValue);
            var box = Piece(Style.Panel(Stage, 424, 124, 916, 452));
            Column(box, 32, "What his overall is made of", p, keys);
            Column(box, 480, "Everything else", p, rest);
            Piece(Style.Button(Stage, 424, 592, 300, 80, "PREVIOUS", MenuTone.Plain, () => Step(-1)));
            Piece(Style.Button(Stage, 1040, 592, 300, 80, "NEXT", MenuTone.Plain, () => Step(1)));
        }

        void Column(RectTransform box, float x, string title, RosterSpot p, Rating[] ratings)
        {
            Style.Words(box, x, 18, 400, 34, title, 26, MenuTone.Soft);
            float h = Mathf.Min(54f, 380f / Mathf.Max(1, ratings.Length));
            for (int i = 0; i < ratings.Length; i++)
            {
                double v = p.Athlete.Ratings.Get(ratings[i]) ?? 0;
                float y = 60 + i * h;
                Style.Words(box, x, y, 190, h, MenuWords.Plain(CareerScreen.RatingName(ratings[i])), 26);
                Style.Bar(box, x + 200, y + h * 0.5f - 5, 140, 10, Mathf.InverseLerp(40f, 99f, (float)v));
                Style.Name(box, x + 350, y + (h - 29) * 0.5f, 54, ((int)Math.Round(v)).ToString(), 32, TextAnchor.MiddleRight, v >= 90 ? MenuTone.Star : MenuTone.Plain);
            }
        }
    }
}
