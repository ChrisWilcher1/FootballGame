using FootballGame.Franchise;
using FootballGame.FranchiseMatch;
using FootballGame.Game.Art;
using FootballGame.Game.Menu;
using UnityEngine;

namespace FootballGame.FranchiseUI
{
    /// <summary>The team was changed here and on another device: the owner picks the one to go on with.</summary>
    sealed class WhichTeamPage : TeamPage
    {
        public override string Name => "WhichTeam";
        public override int Depth => 3;
        public WhichTeamPage(MyTeamScreen screen) : base(screen) { }

        protected override void Build()
        {
            Behind();
            Head("Which team do you want?", "Your team was changed here and on another device. The one you don't pick is replaced.");
            var theirs = Screen.TheirTeam;
            if (theirs == null) return;   // it was settled while this page turned
            Side(0, "On this device", Team.Saved(), Team.Power, true);
            Side(680, "Saved online", theirs, Screen.TheirOvr, false);
        }

        void Side(float x, string where, FranchiseState t, double ovr, bool mine)
        {
            const float w = 660;
            var s = SnapshotToTeam.StyleOf(t.Identity);
            var p = Piece(Style.Panel(Stage, x, 124, w, 548), PieceKind.Card); p.name = mine ? "Mine" : "Theirs";
            Style.Paint(p, LogoPainter.C(s.Primary), LogoPainter.C(s.Secondary));
            Style.Words(p, 20, 20, w - 40, 38, where, 30, MenuTone.Plain, TextAnchor.MiddleCenter, true);
            Style.Image(p, (w - 200) / 2, 66, 200, 200, LogoPainter.Sprite(s, 256));
            Style.Name(p, 20, 274, w - 40, t.Identity.FullName, 56, TextAnchor.MiddleCenter);
            Style.Words(p, 20, 342, w - 40, 38, $"Team OVR {ovr:0.0}", 30, MenuTone.Plain, TextAnchor.MiddleCenter, true);
            Style.Words(p, 20, 382, w - 40, 36, SeasonLine(t.Season), 27, MenuTone.Plain, TextAnchor.MiddleCenter);
            Style.Button(p, (w - 420) / 2, 438, 420, 90, mine ? "KEEP THIS TEAM" : "USE THIS TEAM", MenuTone.Main, () => Screen.KeepTeam(mine), 40);
        }

        static string SeasonLine(SeasonState s)
        {
            if (s.Number == 0) return "No season yet";
            var me = SeasonRules.Table(s).Find(t => t.Team == 0);
            string record = me.Tied > 0 ? $"{me.Won}-{me.Lost}-{me.Tied}" : $"{me.Won}-{me.Lost}";
            return $"Season {s.Number}, {record}";
        }
    }
}
