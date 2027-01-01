using FootballGame.Sim.Matches;
using UnityEngine;

namespace FootballGame.Game.Menu
{
    /// <summary>
    /// Lessons (the tutorial, one at a time, ticked when done) and practice drills (ten reps with nothing on the line, best
    /// score kept), played with the teams picked for the last matchup.
    /// </summary>
    public sealed class TrainingPage : MenuPage
    {
        public override string Name => "Training";
        public override int Depth => 2;

        /// <summary>The first lesson not yet done, or -1 when all are.</summary>
        public static int NextLesson()
        {
            for (int i = 0; i < Tutorial.Lessons.Length; i++) if (!Tutorial.IsDone(i)) return i;
            return -1;
        }

        protected override void Build()
        {
            Behind();
            Head("TRAINING", $"Learn the moves, or run {Practice.Reps} reps with nothing on the line");

            Piece(Style.Name(Stage, 2, 126, 600, "LESSONS", 34));
            int next = NextLesson(), n = Tutorial.Lessons.Length;
            float w = (Width - 12 * (n - 1)) / n;
            for (int i = 0; i < n; i++)
            {
                int k = i; bool done = Tutorial.IsDone(i);
                var p = Piece(Style.Panel(Stage, i * (w + 12), 168, w, 208), PieceKind.Card);
                Style.Name(p, 24, 20, w - 48, Tutorial.Lessons[i].Name, 44);
                if (done) Style.Tick(p, 22, 68, 30);
                Style.Words(p, done ? 60 : 24, 66, w - 84, 32, done ? "Completed" : "About 2 minutes", 24, done ? MenuTone.Good : MenuTone.Soft, TextAnchor.MiddleLeft, done);
                Style.Button(p, 20, 110, w - 40, 82, done ? "AGAIN" : "START", i == next ? MenuTone.Main : MenuTone.Plain, () => Tutorial.Begin(k, GameSetup.Home, GameSetup.Away)).name = "Lesson" + i;
            }

            Piece(Style.Name(Stage, 2, 402, 600, "PRACTICE DRILLS", 34));
            w = (Width - 12 * (Practice.Drills.Length - 1)) / Practice.Drills.Length;
            for (int i = 0; i < Practice.Drills.Length; i++)
            {
                var kind = Practice.Drills[i]; var d = new DrillMode { Kind = kind };
                int best = Practice.Best(kind);
                var p = Piece(Style.Panel(Stage, i * (w + 12), 444, w, 208), PieceKind.Card);
                Style.Name(p, 24, 20, w - 48, d.Name, 44);
                Style.Words(p, 24, 66, w - 48, 32, d.Goal, 24, MenuTone.Soft);
                Style.Words(p, 24, 134, w - 220, 34, best < 0 ? "Not run yet" : $"Best {best} of {Practice.Reps}", 26, best < 0 ? MenuTone.Soft : MenuTone.Plain, TextAnchor.MiddleLeft, true);
                Style.Button(p, w - 184, 110, 164, 82, "START", MenuTone.Plain, () => Practice.Begin(kind)).name = "Drill" + i;
            }
        }
    }
}
