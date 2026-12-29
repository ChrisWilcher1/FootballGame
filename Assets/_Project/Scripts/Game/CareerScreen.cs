using System;
using System.Collections.Generic;
using FootballGame.Game.Art;
using FootballGame.Game.Menu;
using FootballGame.Sim.Career;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// Career mode: create your player (CareerScreen.Create.cs), then the season's home page and the pages behind it
    /// (CareerScreen.Hub.cs, CareerScreen.Season.cs), and the story (CareerScreen.Story.cs). This file moves between them
    /// and holds what they share. PLAY GAME reloads into the real game as your club with you in the lineup; the result
    /// comes back here (<see cref="CareerSession"/>).
    /// </summary>
    public sealed partial class CareerScreen : MonoBehaviour
    {
        static readonly string[] Firsts = { "Jordan", "Marcus", "Tyler", "Devin", "Chris", "Andre", "Cole", "Isaiah", "Nate", "Darius", "Jalen", "Luke", "Mason", "Trey", "Caleb", "Miles" };
        static readonly string[] Lasts = { "Carter", "Brooks", "Hayes", "Reed", "Walker", "Foster", "Graham", "Price", "Ellis", "Mercer", "Holloway", "Dawson", "Pryor", "Lyons", "Whitaker", "Sloan" };

        /// <summary>Called when the player backs out to the title screen.</summary>
        public Action OnClose;

        MenuPages _pages;
        MenuStyle Style => _pages.Style;
        CreatedPlayer _draft;
        int _firstI, _lastI, _proTeam;
        bool _confirmDelete, _posChosen;

        void Start()
        {
            _pages = MenuPages.Open(transform, "CareerCanvas", 95);
            if (CareerSession.Load() != null) ShowHub(); else ShowCreate();
        }

        /// <summary>Turns to a page. The same page again changes in place; what is on it is built before this returns.</summary>
        void Go(string name, int depth, Action<MenuSheet> build, Action back, int dir = 0)
        {
            if (_preview != null) _preview.Rest();   // a page that shows him wakes him up
            _needle = null;
            _pages.Go(new MenuSheet(name, depth, build, back), dir);
        }

        // ------------------------------------------------------------------ words

        static readonly string[] PosNames = { "QUARTERBACK", "RUNNING BACK", "WIDE RECEIVER", "TIGHT END", "LINEBACKER", "CORNERBACK", "SAFETY", "DEFENSIVE LINE" };
        static readonly string[] PosText =
        {
            "Runs the offense. Reads the defense and puts the ball on time.",
            "Takes the handoff, finds the hole and runs through contact.",
            "Beats coverage with routes and speed, then makes the catch.",
            "Big target over the middle who also blocks in the run game.",
            "Plays the middle: stops the run, blitzes, covers short zones.",
            "Shadows their best receiver and fights for every ball.",
            "Last line of defense. Reads the QB and breaks on deep throws.",
            "Wins at the snap, chases the quarterback, stuffs the run.",
        };

        /// <summary>"Wide receiver".</summary>
        static string JobName(CareerPos p) => MenuWords.Plain(PosNames[(int)p]);
        static string Plain(string caps) => MenuWords.Plain(caps);
        /// <summary>A list the rules wrote with dots between its parts, with commas.</summary>
        static string Listed(string caps) => MenuWords.Plain(caps.Replace("  ·  ", ", "));
        static string Named(Rating r) => MenuWords.Plain(RatingName(r));
        static string FullName(TeamStyle t) => t.City + " " + t.Name;
        static string Signed(int n) => (n > 0 ? "+" : n < 0 ? "−" : "") + Math.Abs(n);
        static string Many(int n, string one, string more) => n + " " + (n == 1 ? one : more);

        void EnsureDraft()
        {
            if (_draft != null) return;
            _firstI = UnityEngine.Random.Range(0, Firsts.Length); _lastI = UnityEngine.Random.Range(0, Lasts.Length);
            _townI = UnityEngine.Random.Range(0, Towns.Length);
            _draft = new CreatedPlayer { First = Firsts[_firstI], Last = Lasts[_lastI], Number = 12, Pos = CareerPos.QB, Skin = 1, Hometown = Towns[_townI] };
            _posChosen = false; _posPick = -1; _bodyFor = -1; _spend.Clear();
        }

        public static string StatName(string key)
        {
            switch (key)
            {
                case "att": return "PASS ATTEMPTS"; case "comp": return "COMPLETIONS"; case "pyd": return "PASSING YARDS"; case "ptd": return "TD PASSES";
                case "int": return "INTERCEPTIONS THROWN"; case "car": return "CARRIES"; case "ryd": return "RUSHING YARDS"; case "rtd": return "RUSHING TDS";
                case "tgt": return "TARGETS"; case "rec": return "CATCHES"; case "recyd": return "RECEIVING YARDS"; case "rectd": return "RECEIVING TDS";
                case "drop": return "DROPS"; case "fum": return "FUMBLES"; case "tkl": return "TACKLES"; case "sack": return "SACKS"; case "tfl": return "TACKLES FOR LOSS";
                case "pbu": return "PASSES BROKEN UP"; case "dint": return "INTERCEPTIONS"; case "ff": return "FORCED FUMBLES"; case "dtd": return "DEFENSIVE TDS";
                default: return key.ToUpperInvariant();
            }
        }

        /// <summary>The stats that matter for a position, most important first.</summary>
        public static string[] KeysFor(CareerPos p)
        {
            switch (p)
            {
                case CareerPos.QB: return new[] { "comp", "att", "pyd", "ptd", "int", "car", "ryd", "rtd" };
                case CareerPos.RB: return new[] { "car", "ryd", "rtd", "rec", "recyd", "rectd", "fum" };
                case CareerPos.WR: case CareerPos.TE: return new[] { "tgt", "rec", "recyd", "rectd", "drop", "car", "ryd" };
                default: return new[] { "tkl", "sack", "tfl", "pbu", "dint", "ff", "dtd" };
            }
        }

        static string Short(string key)
        {
            switch (key)
            {
                case "comp": return "CMP"; case "att": return "ATT"; case "pyd": return "PASS YDS"; case "ptd": return "PASS TD"; case "int": return "INT";
                case "car": return "CAR"; case "ryd": return "RUSH YDS"; case "rtd": return "RUSH TD"; case "rec": return "REC"; case "recyd": return "REC YDS";
                case "rectd": return "REC TD"; case "tgt": return "TGT"; case "drop": return "DROPS"; case "fum": return "FUM"; case "tkl": return "TKL";
                case "sack": return "SACKS"; case "tfl": return "TFL"; case "pbu": return "PBU"; case "dint": return "INT"; case "ff": return "FF"; case "dtd": return "DEF TD";
                default: return key.ToUpperInvariant();
            }
        }

        // ------------------------------------------------------------------ pieces

        /// <summary>A rating to put points on: its name, a note, a bar with the planned points on its end, the number, and - and +.</summary>
        void RatingRow(RectTransform box, float y, float h, Rating k, int from, int add, float low, float high, string note, MenuTone noteTone, bool canSub, bool canAdd, Action sub, Action plus)
        {
            float w = box.sizeDelta.x, bar = note != null ? 330 : 240, tap = Mathf.Min(h - 6, 62);
            Style.Words(box, 30, y, 210, h, Named(k), 28);
            if (note != null) Style.Words(box, 236, y, 90, h, note, 22, noteTone);
            Style.Bar(box, bar, y + h * 0.5f - 6, w - bar - 300, 12, Mathf.InverseLerp(low, high, from), Mathf.InverseLerp(low, high, from + add));
            Style.Name(box, w - 288, y + (h - 38) * 0.5f, 90, (from + add).ToString(), 42, TextAnchor.MiddleCenter, add > 0 ? MenuTone.Star : MenuTone.Plain);
            Style.Button(box, w - 190, y + (h - tap) * 0.5f, 78, tap, "–", canSub ? MenuTone.Plain : MenuTone.Dim, sub, 38);
            Style.Button(box, w - 104, y + (h - tap) * 0.5f, 78, tap, "+", canAdd ? MenuTone.Plain : MenuTone.Dim, plus, 38);
        }

        /// <summary>A small heading and lines under it, one to a row.</summary>
        void Lines(RectTransform box, float x, float y, float w, string head, List<string> lines, int most, string none, float rowH = 34)
        {
            Style.Words(box, x, y, w, 32, head, 25, MenuTone.Soft);
            if (lines.Count == 0) Style.Words(box, x, y + 38, w, rowH, none, 24, MenuTone.Dim);
            for (int i = 0; i < lines.Count && i < most; i++) Style.Words(box, x, y + 38 + i * rowH, w, rowH, lines[i], 25);
        }

        // ------------------------------------------------------------------ into a game, and out

        /// <summary>This week's practice drill on the real field (five reps); good reps become development points.</summary>
        public void PlayDrill()
        {
            GameSetup.Career = true;
            GameSetup.Drill = true;
            GameSetup.Started = true;
            LoadingScreen.Load(gameObject.scene.name);
        }

        /// <summary>True when the app closed in the middle of this week's game (O2): PLAY GAME picks it back up.</summary>
        static bool ResumeDue()
        {
            var i = ResumeStore.Has ? ResumeStore.Peek() : null;
            var save = CareerSession.Save;
            return i != null && i.Career && save != null && i.Games == save.Games && i.Season == save.Season && i.TierNo == save.TierNo && i.Squad != null && i.Squad.Seed == save.Seed;
        }

        /// <summary>KICK OFF: the doors shut on the two clubs and open on the field.</summary>
        void KickOff()
        {
            var L = CareerSession.Save.League; var ng = CareerRules.Next(CareerSession.Save);
            TeamStyle us = CareerTeams.StyleFor(L, 0), them = CareerTeams.StyleFor(L, ng.Opp);
            _pages.FinishMove(); _pages.Block();
            KickoffDoors.Run(Style, "KICK OFF", ng.Home ? us : them, ng.Home ? them : us, gameObject.scene.name, () => { SetUpGame(); return true; }, null);
        }

        static void SetUpGame() { GameSetup.Drill = false; GameSetup.Career = true; GameSetup.Started = true; }

        public void PlayGame()
        {
            if (ResumeDue() && ResumeStore.Arm()) { LoadingScreen.Load(gameObject.scene.name); return; }
            SetUpGame();
            LoadingScreen.Load(gameObject.scene.name);
        }

        void Close()
        {
            _confirmDelete = false;
            DropPreview();
            OnClose?.Invoke();
            Destroy(_pages.gameObject);
            Destroy(this);
        }

        /// <summary>What an ability does in a game, in plain words: "+4 ACCURACY IN GAMES".</summary>
        public static string Perk(Ability a)
        {
            string b = ""; foreach (var k in a.Boosts) b += (b == "" ? "" : " AND ") + RatingName(k);
            return "+" + a.By + " " + b + " IN GAMES";
        }

        public static string RatingName(Rating r)
        {
            switch (r)
            {
                case Rating.SPD: return "SPEED";
                case Rating.ACL: return "ACCELERATION";
                case Rating.AGI: return "AGILITY";
                case Rating.STR: return "STRENGTH";
                case Rating.STA: return "STAMINA";
                case Rating.AWR: return "AWARENESS";
                case Rating.ACC: return "ACCURACY";
                case Rating.SAC: return "SHORT ACCURACY"; case Rating.MAC: return "MEDIUM ACCURACY"; case Rating.DAC: return "DEEP ACCURACY";
                case Rating.TOR: return "THROW ON THE RUN"; case Rating.CIT: return "CATCH IN TRAFFIC";
                case Rating.PWR: return "ARM POWER";
                case Rating.CAR: return "BALL SECURITY";
                case Rating.BTK: return "BREAK TACKLE";
                case Rating.VIS: return "VISION";
                case Rating.CTH: return "CATCHING";
                case Rating.RTE: return "ROUTE RUNNING";
                case Rating.REL: return "RELEASE";
                case Rating.JMP: return "JUMPING";
                case Rating.RBK: return "RUN BLOCK";
                case Rating.PBK: return "PASS BLOCK";
                case Rating.TAK: return "TACKLE";
                case Rating.PRS: return "PASS RUSH";
                case Rating.BSH: return "BLOCK SHED";
                case Rating.MCV: return "MAN COVERAGE";
                case Rating.ZCV: return "ZONE COVERAGE";
                default: return r.ToString();
            }
        }
    }
}
