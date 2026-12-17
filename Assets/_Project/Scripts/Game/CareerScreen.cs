using System;
using System.Collections.Generic;
using FootballGame.Game.Art;
using FootballGame.Sim.Career;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game
{
    /// <summary>
    /// Career mode's screens, drawn over the attract game like the title: create your player (position, name,
    /// number, skin tone, the pro team you hope to join), then the season hub (your club, the standings, your
    /// ratings with development points to spend, the next game and its challenge). PLAY GAME reloads into the
    /// real game as your club with you in the lineup; the result comes back here (<see cref="CareerSession"/>).
    /// </summary>
    public sealed partial class CareerScreen : MonoBehaviour
    {
        static readonly Color Gold = new Color(1f, 0.8f, 0.18f);
        static readonly Color Ink = new Color(0.035f, 0.045f, 0.075f, 0.94f);
        static readonly Color Panel = new Color(0.06f, 0.075f, 0.12f, 0.93f);
        static readonly Color Btn = new Color(0.12f, 0.15f, 0.22f, 0.95f);
        static readonly Color Sel = new Color(0.25f, 0.5f, 1f, 0.98f);
        static readonly Color Soft = new Color(0.78f, 0.84f, 0.95f);

        static readonly string[] Firsts = { "Jordan", "Marcus", "Tyler", "Devin", "Chris", "Andre", "Cole", "Isaiah", "Nate", "Darius", "Jalen", "Luke", "Mason", "Trey", "Caleb", "Miles" };
        static readonly string[] Lasts = { "Carter", "Brooks", "Hayes", "Reed", "Walker", "Foster", "Graham", "Price", "Ellis", "Mercer", "Holloway", "Dawson", "Pryor", "Lyons", "Whitaker", "Sloan" };

        /// <summary>Called when the player backs out to the title screen.</summary>
        public Action OnClose;

        Canvas _canvas;
        RectTransform _root, _page;
        Sprite _round, _slant, _fade, _circle;
        CreatedPlayer _draft;
        int _firstI, _lastI, _proTeam;
        bool _confirmDelete;

        void Start()
        {
            var go = new GameObject("CareerCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 95;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            _round = UiKit.RoundRect(64, 16); _slant = UiKit.Slant(512, 96, 0.35f); _fade = UiKit.Fade(64, false); _circle = UiKit.Circle(64);
            _root = go.GetComponent<RectTransform>();
            UiKit.Fill(Img(_root, "Dim", _fade, new Color(0.01f, 0.02f, 0.04f, 0.95f)));
            UiKit.Fill(Img(_root, "Dim2", null, new Color(0.01f, 0.02f, 0.04f, 0.6f)));
            if (CareerSession.Load() != null) ShowHub(); else ShowCreate();
        }

        RectTransform NewPage()
        {
            if (_page != null) Destroy(_page.gameObject);
            _page = new GameObject("Page", typeof(RectTransform)).GetComponent<RectTransform>();
            _page.SetParent(_root, false);
            UiKit.Fill(_page);
            return _page;
        }

        // ------------------------------------------------------------------ choose a position, then build the player

        bool _posChosen;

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

        void EnsureDraft()
        {
            if (_draft != null) return;
            _firstI = UnityEngine.Random.Range(0, Firsts.Length); _lastI = UnityEngine.Random.Range(0, Lasts.Length);
            _draft = new CreatedPlayer { First = Firsts[_firstI], Last = Lasts[_lastI], Number = 12, Pos = CareerPos.QB, Skin = 1 };
            _posChosen = false; _posPick = -1;
        }

        int _posPick = -1;

        /// <summary>Pick a position and go on to the player builder (tests and captures).</summary>
        public void PickPosition(CareerPos pos) { EnsureDraft(); _posPick = (int)pos; _draft.Pos = pos; _posChosen = true; ShowCreate(); }

        void ShowPosition()
        {
            EnsureDraft();
            var p = NewPage();
            Title(p, "CHOOSE YOUR POSITION", "IT SHAPES YOUR WHOLE CAREER");
            var all = (CareerPos[])Enum.GetValues(typeof(CareerPos));
            Label(p, new Vector2(0.5f, 1f), new Vector2(-660, -250), new Vector2(400, 34), 26, "OFFENSE", Gold, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            Label(p, new Vector2(0.5f, 1f), new Vector2(-660, -540), new Vector2(400, 34), 26, "DEFENSE", Gold, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            for (int i = 0; i < all.Length; i++)
            {
                var pos = all[i];
                bool def = CareerRules.IsDefense(pos);
                int col = 0; for (int j = 0; j < i; j++) if (CareerRules.IsDefense(all[j]) == def) col++;
                bool on = _posPick == (int)pos;
                var card = Img(p, "Pos" + pos, _round, on ? Sel : Panel);
                UiKit.Place(card, new Vector2(0.5f, 1f), new Vector2(-660 + col * 440, def ? -680 : -390), new Vector2(410, 230));
                if (on)
                {
                    card.localScale = Vector3.one * 1.04f;
                    var edge = Img(card, "Edge", _round, Gold); UiKit.Place(edge, new Vector2(0.5f, 1f), new Vector2(0, -3), new Vector2(410, 6));
                }
                Label(card, new Vector2(0f, 1f), new Vector2(30 + 70, -50), new Vector2(140, 70), 60, pos.ToString(), Color.white, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
                Label(card, new Vector2(0f, 1f), new Vector2(180 + 105, -52), new Vector2(210, 30), 22, PosNames[i], on ? Color.white : Gold, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
                Label(card, new Vector2(0f, 1f), new Vector2(30 + 175, -128), new Vector2(350, 64), 21, PosText[i], on ? Color.white : Soft, TextAnchor.MiddleLeft, FontStyle.Normal);
                var keys = CareerRules.KeyRatings(pos);
                var top = new List<string>(); for (int k = 0; k < keys.Length && k < 3; k++) top.Add(RatingName(keys[k]));
                Label(card, new Vector2(0f, 1f), new Vector2(30 + 175, -196), new Vector2(350, 28), 18, "KEY: " + string.Join("  ·  ", top), Color.white, TextAnchor.MiddleLeft);
                Clickable(card, () => { _posPick = (int)pos; _draft.Pos = pos; ShowPosition(); });
            }
            if (_posPick >= 0)
            {
                var keys = CareerRules.KeyRatings(_draft.Pos);
                var names = new List<string>(); foreach (var k in keys) names.Add(RatingName(k));
                Label(p, new Vector2(0.5f, 0f), new Vector2(0, 190), new Vector2(1700, 32), 24, "YOU DEVELOP: " + string.Join("  ·  ", names), Soft);
                Button(p, new Vector2(0.5f, 0f), new Vector2(0, 80), new Vector2(520, 100), "CONTINUE", 52, Gold, () => { _posChosen = true; ShowCreate(); }, Ink);
            }
            else
            {
                var off = Img(p, "Continue", _slant, new Color(Btn.r, Btn.g, Btn.b, 0.5f)); UiKit.Place(off, new Vector2(0.5f, 0f), new Vector2(0, 80), new Vector2(520, 100));
                Label(off, new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(480, 80), 40, "PICK A POSITION", new Color(Soft.r, Soft.g, Soft.b, 0.5f), TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            }
            Button(p, new Vector2(0f, 0f), new Vector2(240, 80), new Vector2(300, 96), "BACK", 40, Btn, Close);
        }

        void ShowCreate()
        {
            EnsureDraft();
            if (!_posChosen) { ShowPosition(); return; }
            var p = NewPage();
            Title(p, "BUILD YOUR PLAYER", _draft.Pos + "  ·  " + PosNames[(int)_draft.Pos]);
            Button(p, new Vector2(0f, 1f), new Vector2(260, -95), new Vector2(360, 88), "CHANGE POSITION", 28, Btn, () => { _posChosen = false; ShowPosition(); });

            // name, number
            Stepper(p, new Vector2(-470, -470), "FIRST NAME", _draft.First, d => { _firstI = (_firstI + d + Firsts.Length) % Firsts.Length; _draft.First = Firsts[_firstI]; ShowCreate(); });
            Stepper(p, new Vector2(0, -470), "LAST NAME", _draft.Last, d => { _lastI = (_lastI + d + Lasts.Length) % Lasts.Length; _draft.Last = Lasts[_lastI]; ShowCreate(); });
            Stepper(p, new Vector2(470, -470), "NUMBER", "#" + _draft.Number, d => { _draft.Number = (_draft.Number - 1 + d + 99) % 99 + 1; ShowCreate(); });

            // skin tone
            Label(p, new Vector2(0.5f, 1f), new Vector2(-470, -580), new Vector2(400, 32), 24, "SKIN TONE", Gold);
            int n = PlayerModelBuilder_ToneCount();
            for (int i = 0; i < n; i++)
            {
                int k = i;
                var ring = Img(p, "Tone" + i, _circle, _draft.Skin == i ? Gold : new Color(1, 1, 1, 0.15f));
                UiKit.Place(ring, new Vector2(0.5f, 1f), new Vector2(-470 + (i - (n - 1) * 0.5f) * 62, -635), new Vector2(56, 56));
                var sw = Img(ring, "Swatch", _circle, Uniform.ToneColor(i)); UiKit.Place(sw, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44, 44));
                Clickable(ring, () => { _draft.Skin = k; ShowCreate(); });
            }

            // dream pro team
            var s = League.Teams[_proTeam];
            Stepper(p, new Vector2(300, -620), "PRO TEAM YOU'RE AIMING FOR", (s.City + " " + s.Name).ToUpperInvariant(),
                d => { _proTeam = (_proTeam + d + League.Teams.Length) % League.Teams.Length; ShowCreate(); }, 620);

            Button(p, new Vector2(0.5f, 0f), new Vector2(-300, 120), new Vector2(380, 96), "BACK", 44, Btn, () => { _posChosen = false; ShowPosition(); });
            Button(p, new Vector2(0.5f, 0f), new Vector2(160, 120), new Vector2(520, 110), "START CAREER", 56, Gold, StartCareer, Ink);
        }

        static int PlayerModelBuilder_ToneCount() => Uniform.ToneCount;

        public void StartCareer()
        {
            var save = CareerRules.NewCareer(_draft, null, (uint)Environment.TickCount | 1u, _proTeam);
            CareerSession.Save = save;
            CareerSession.LastOutcome = null; CareerSession.LastScore = null;
            CareerSession.Write();
            ShowHub();
        }

        // ------------------------------------------------------------------ season hub

        void ShowHub()
        {
            var save = CareerSession.Save;
            var L = save.League;
            var T = CareerRules.Tiers[save.TierNo];
            var me = CareerTeams.StyleFor(L, 0);
            var p = NewPage();

            // header: tier, season, your club
            var head = Img(p, "Header", _slant, new Color(0.08f, 0.1f, 0.16f, 0.97f));
            UiKit.Place(head, new Vector2(0.5f, 1f), new Vector2(0, -70), new Vector2(1700, 96));
            var edge = Img(head, "Edge", _slant, Gold); UiKit.Place(edge, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1620, 6), new Vector2(0.5f, 0f));
            var logo = Img(head, "Logo", LogoPainter.Sprite(me, 128), Color.white); UiKit.Place(logo, new Vector2(0f, 0.5f), new Vector2(120, 4), new Vector2(84, 84));
            logo.GetComponent<Image>().preserveAspect = true;
            Label(head, new Vector2(0f, 0.5f), new Vector2(520, 16), new Vector2(700, 50), 42, (me.City + " " + me.Name).ToUpperInvariant(), Color.white, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            Label(head, new Vector2(0f, 0.5f), new Vector2(565, -22), new Vector2(760, 28), 21, CareerTeams.Tag(save.Player) + "  ·  " + save.Player.Pos + "  ·  " + CareerRise.Role(save.Trust) + "  ·  COACH TRUST " + save.Trust + "  ·  FANS " + save.Fans, Soft, TextAnchor.MiddleLeft);
            Label(head, new Vector2(1f, 0.5f), new Vector2(-330, 14), new Vector2(560, 44), 34, T.Name.ToUpperInvariant() + "  ·  SEASON " + save.Season, Gold, TextAnchor.MiddleRight, FontStyle.BoldAndItalic);
            Label(head, new Vector2(1f, 0.5f), new Vector2(-330, -22), new Vector2(560, 28), 22, StatusLine(save), Soft, TextAnchor.MiddleRight);

            // last game
            if (CareerSession.LastOutcome != null)
            {
                var o = CareerSession.LastOutcome;
                var bar = Img(p, "Last", _round, o.Win ? new Color(0.1f, 0.35f, 0.2f, 0.92f) : new Color(0.38f, 0.1f, 0.12f, 0.92f));
                UiKit.Place(bar, new Vector2(0.5f, 1f), new Vector2(0, -158), new Vector2(1700, 52));
                string ch = (o.Challenge != null && o.Met ? "  ·  COACH'S ASK DELIVERED" : "") + (o.GoalMet ? "  ·  STATEMENT MADE" : "");
                Label(bar, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1660, 44), 26,
                    $"LAST GAME: {CareerSession.LastScore?.ToUpperInvariant()}  ·  GRADE {o.Letter}{ch}  ·  +{o.DevPoints} DEVELOPMENT  ·  TRUST {(o.TrustDelta >= 0 ? "+" : "")}{o.TrustDelta}" + (o.RoleUp ? "  ·  NOW " + o.Role + "!" : ""), Color.white);
            }

            if (CareerSession.LastDrill != null)
                Label(p, new Vector2(0.5f, 1f), new Vector2(0, CareerSession.LastOutcome != null ? -205 : -158), new Vector2(1600, 32), 24,
                    "THIS WEEK'S DRILL: " + CareerSession.LastDrill.ToUpperInvariant(), Gold);

            PlayerPanel(p, save);
            if (CareerRules.Next(save) != null)
            {
                var drill = CareerRules.DrillFor(save.Player.Pos);
                if (CareerRules.CanTrain(save))
                    Button(p, new Vector2(0.5f, 0f), new Vector2(0, 60), new Vector2(820, 76), "BONUS DRILL: " + CareerRules.DrillName(drill).ToUpperInvariant() + "  ·  UP TO +2 DEVELOPMENT", 28, Btn, PlayDrill);
                else
                    Label(p, new Vector2(0.5f, 0f), new Vector2(0, 60), new Vector2(640, 40), 24, "BONUS DRILL DONE  ·  NEXT ONE AFTER THE GAME", Soft);
                int today = CareerSession.Today;
                var daily = CareerRise.DailyFor(today, save.Player.Pos);
                Label(p, new Vector2(0.5f, 0f), new Vector2(0, 122), new Vector2(820, 36), 24, CareerRise.DailyDoneToday(save, today)
                    ? "DAILY REP DONE  ·  NEW ONE TOMORROW"
                    : "DAILY REP: " + daily.Text.ToUpperInvariant() + "  ·  +1 DEVELOPMENT", Gold);
            }
            StandingsPanel(p, save);
            NextPanel(p, save);

            Button(p, new Vector2(0f, 0f), new Vector2(190, 60), new Vector2(300, 70), "MAIN MENU", 32, Btn, Close);
            Button(p, new Vector2(1f, 0f), new Vector2(-230, 60), new Vector2(380, 70), _confirmDelete ? "TAP AGAIN TO DELETE" : "DELETE CAREER", 26,
                _confirmDelete ? new Color(0.6f, 0.12f, 0.12f, 0.95f) : Btn, () =>
                {
                    if (!_confirmDelete) { _confirmDelete = true; ShowHub(); return; }
                    _confirmDelete = false; CareerSession.Delete(); _draft = null; _posChosen = false; ShowCreate();
                });
            if (save.HasStory) StoryMoment(p, save);
            PostGameReveal(save);
        }

        /// <summary>Answer the waiting story moment (0 or 1, -1 skips) and redraw the hub; the buttons call this too.</summary>
        public void AnswerStory(int choice)
        {
            CareerRise.ApplyStory(CareerSession.Save, choice); CareerSession.Write(); ShowHub();
        }

        /// <summary>Redraw the hub (after the save changed underneath it).</summary>
        public void Refresh() => ShowHub();

        /// <summary>The post-game story moment: one line, two choices with their effect shown, or skip.</summary>
        void StoryMoment(RectTransform p, CareerSave save)
        {
            var b = save.Story;
            var shade = Img(p, "StoryShade", null, new Color(0, 0, 0, 0.72f)); UiKit.Fill(shade);
            shade.GetComponent<Image>().raycastTarget = true;
            var box = Img(p, "Story", _round, new Color(0.05f, 0.065f, 0.105f, 1f));
            UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(1180, 520));
            var edge = Img(box, "Edge", _round, Gold); UiKit.Place(edge, new Vector2(0.5f, 1f), new Vector2(0, -3), new Vector2(1180, 6));
            bool who = !string.IsNullOrEmpty(b.Who) && CareerStory.Get(save, b.Who) != null;
            if (who) Speaker(box, save, b.Who);
            string head = b.Id != null && b.Id.StartsWith("arc_") ? "CHAPTER " + (save.TierNo + 1) + "  ·  " + CareerStory.ArcName(save.TierNo) : "POSTGAME";
            Label(box, who ? new Vector2(1f, 1f) : new Vector2(0.5f, 1f), who ? new Vector2(-260, -60) : new Vector2(0, -60), new Vector2(480, 40), 28, head, Gold,
                who ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            Label(box, new Vector2(0.5f, 1f), new Vector2(0, who ? -205 : -140), new Vector2(1080, 110), 38, b.Text, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            for (int i = 0; i < 2; i++)
            {
                int choice = i;
                string label = i == 0 ? b.ALabel : b.BLabel, effect = i == 0 ? b.AEffect : b.BEffect;
                var btn = Button(box, new Vector2(0.5f, 0f), new Vector2(i == 0 ? -280 : 280, 190), new Vector2(520, 110), label.ToUpperInvariant(), 30, i == 0 ? Sel : Btn,
                    () => AnswerStory(choice));
                Label(box, new Vector2(0.5f, 0f), new Vector2(i == 0 ? -280 : 280, 112), new Vector2(520, 34), 24, effect, Gold);
            }
            Button(box, new Vector2(0.5f, 0f), new Vector2(0, 48), new Vector2(240, 56), "SKIP", 26, Btn,
                () => AnswerStory(-1));
        }

        // ------------------------------------------------------------------ stats and records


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

        public void ShowStats()
        {
            var save = CareerSession.Save;
            var p = NewPage();
            Title(p, "STATS & RECORDS", CareerTeams.Tag(save.Player) + "  ·  " + save.Player.Pos + "  ·  " + save.Games + (save.Games == 1 ? " CAREER GAME" : " CAREER GAMES")
                + "  ·  HALL OF FAME " + CareerRise.Legacy(save) + "/" + CareerRise.HallOfFame);
            // the Hall of Fame meter
            int legacy = CareerRise.Legacy(save);
            var meter = Img(p, "HofTrack", _round, new Color(1, 1, 1, 0.1f)); UiKit.Place(meter, new Vector2(0.5f, 1f), new Vector2(0, -238), new Vector2(900, 16));
            var fill = Img(meter, "HofFill", _round, Gold); UiKit.Place(fill, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(Mathf.Max(16, 900f * legacy / CareerRise.HallOfFame), 16), new Vector2(0f, 0.5f));

            // season and career totals for your position
            var box = Img(p, "Totals", _round, Panel);
            UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(-470, -60), new Vector2(760, 620));
            Label(box, new Vector2(1f, 1f), new Vector2(-250, -34), new Vector2(160, 36), 26, "SEASON " + save.Season, Gold);
            Label(box, new Vector2(1f, 1f), new Vector2(-90, -34), new Vector2(160, 36), 26, "CAREER", Gold);
            var keys = KeysFor(save.Player.Pos);
            for (int i = 0; i < keys.Length; i++)
            {
                float y = -90 - i * 58;
                if (i % 2 == 0) { var band = Img(box, "Band", _round, new Color(1, 1, 1, 0.04f)); UiKit.Place(band, new Vector2(0.5f, 1f), new Vector2(0, y), new Vector2(730, 52)); }
                Label(box, new Vector2(0f, 1f), new Vector2(230, y), new Vector2(420, 44), 26, StatName(keys[i]), Color.white, TextAnchor.MiddleLeft);
                Label(box, new Vector2(1f, 1f), new Vector2(-250, y), new Vector2(160, 44), 30, save.SeasonStats.Get(keys[i]).ToString(), Color.white);
                Label(box, new Vector2(1f, 1f), new Vector2(-90, y), new Vector2(160, 44), 30, save.CareerStats.Get(keys[i]).ToString(), Soft);
            }
            int sum = 0; foreach (var g in save.Grades) sum += g;
            if (save.Grades.Count > 0)
                Label(box, new Vector2(0.5f, 0f), new Vector2(0, 40), new Vector2(700, 36), 26,
                    $"SEASON GRADE SO FAR: {CareerRules.Letter(Mathf.RoundToInt(sum / (float)save.Grades.Count))}  ({save.Grades.Count} {(save.Grades.Count == 1 ? "GAME" : "GAMES")})", Gold);

            // best games, achievements, past seasons
            var side = Img(p, "Records", _round, Panel);
            UiKit.Place(side, new Vector2(0.5f, 0.5f), new Vector2(430, -60), new Vector2(980, 620));
            Label(side, new Vector2(0f, 1f), new Vector2(250, -34), new Vector2(460, 36), 26, "BEST GAMES", Gold);
            int row = 0;
            foreach (var r in save.Records)
            {
                if (row >= 6) break;
                float y = -80 - row++ * 44;
                Label(side, new Vector2(0f, 1f), new Vector2(250, y), new Vector2(460, 40), 24, StatName(r.Key) + ": " + r.Value, Color.white, TextAnchor.MiddleLeft);
            }
            if (row == 0) Label(side, new Vector2(0f, 1f), new Vector2(250, -80), new Vector2(460, 40), 24, "PLAY A GAME TO SET YOUR FIRST MARKS", Soft, TextAnchor.MiddleLeft);
            Label(side, new Vector2(1f, 1f), new Vector2(-250, -34), new Vector2(460, 36), 26, "TROPHY ROOM", Gold);
            row = 0;
            foreach (var line in TrophyLines(save))
            {
                if (row >= 6) break;
                Label(side, new Vector2(1f, 1f), new Vector2(-250, -80 - row++ * 44), new Vector2(460, 40), 22, line, line.Contains("AWARD") || line.Contains("MVP") || line.Contains("ALL-") || line.Contains("PLAYER OF THE WEEK") ? Gold : Color.white, TextAnchor.MiddleLeft);
            }
            if (row == 0) Label(side, new Vector2(1f, 1f), new Vector2(-250, -80), new Vector2(460, 40), 24, "NONE YET", Soft, TextAnchor.MiddleLeft);
            Label(side, new Vector2(0.5f, 1f), new Vector2(0, -370), new Vector2(940, 36), 26, "SEASONS", Gold);
            if (save.History.Count == 0) Label(side, new Vector2(0.5f, 1f), new Vector2(0, -416), new Vector2(940, 40), 24, "YOUR FIRST SEASON IS UNDER WAY", Soft);
            for (int i = 0; i < save.History.Count && i < 5; i++)
            {
                var h = save.History[save.History.Count - 1 - i];
                string tier = h.Tier; foreach (var t in CareerRules.Tiers) if (t.Id == h.Tier) tier = t.Name;
                string tag = h.Champion ? "CHAMPIONS" : h.Promoted ? "PROMOTED" : h.Playoffs ? "PLAYOFFS" : "";
                Label(side, new Vector2(0.5f, 1f), new Vector2(0, -416 - i * 40), new Vector2(940, 38), 24,
                    $"SEASON {h.Season}  ·  {tier.ToUpperInvariant()}  ·  {h.W}-{h.L}  ·  GRADE {CareerRules.Letter(h.Grade)}" + (tag != "" ? "  ·  " + tag : ""), Color.white);
            }

            Button(p, new Vector2(0.5f, 0f), new Vector2(0, 70), new Vector2(380, 90), "BACK", 46, Gold, ShowHub, Ink);
        }

        static string StatusLine(CareerSave save)
        {
            var L = save.League;
            Standing mine = null; foreach (var st in CareerRules.Standings(L)) if (st.Id == 0) mine = st;
            string rec = mine != null ? $"{mine.W}-{mine.L}" : "0-0";
            if (L.Over) return "SEASON OVER  ·  " + rec;
            if (L.HasPlayoff) return (L.Playoff.Round == 1 ? "PLAYOFFS: SEMIFINAL" : "PLAYOFFS: FINAL") + "  ·  " + rec;
            return $"WEEK {L.WeekNo + 1} OF {L.Weeks.Count}  ·  {rec}";
        }

        void PlayerPanel(RectTransform p, CareerSave save)
        {
            var box = Img(p, "You", _round, Panel);
            UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(-560, -40), new Vector2(560, 600));
            Label(box, new Vector2(0f, 1f), new Vector2(130, -34), new Vector2(220, 40), 28, "YOUR RATINGS", Gold, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            Button(box, new Vector2(1f, 1f), new Vector2(-235, -34), new Vector2(150, 46), "PEOPLE", 24, Btn, ShowPeople);
            Button(box, new Vector2(1f, 1f), new Vector2(-80, -34), new Vector2(150, 46), "STATS", 24, Btn, ShowStats);
            var sig = CareerStory.Active(save); var nxt = CareerStory.NextUnlock(save);
            // Dec 17: say what the ability does, not just its name ("ACCURACY 80 UNLOCKS DIMES" meant nothing)
            Button(box, new Vector2(0.5f, 0f), new Vector2(0, 26), new Vector2(520, 40), sig != null ? "ABILITY ON: " + sig.Name + "  ·  " + Perk(sig) : nxt != null ? "AT " + nxt.At + " " + RatingName(nxt.Needs) + ": " + nxt.Name + " (" + Perk(nxt) + ")" : "SIGNATURE ABILITIES", 18,
                new Color(0.16f, 0.3f, 0.6f, 0.9f), ShowAbilities);
            Label(box, new Vector2(0.5f, 1f), new Vector2(0, -70), new Vector2(520, 28), 22,
                $"DEVELOPMENT POINTS: {save.Dev.Bank}   ·   MAX RATING FOR NOW {CareerRules.Cap(save)}", save.Dev.Bank > 0 ? Color.white : Soft);
            var keys = CareerRules.KeyRatings(save.Player.Pos);
            float rowH = Mathf.Min(56, 470f / keys.Length);
            for (int i = 0; i < keys.Length; i++)
            {
                var k = keys[i];
                int v = CareerRules.RatingOf(save, k) ?? 70;
                float y = -120 - i * rowH;
                Label(box, new Vector2(0f, 1f), new Vector2(150, y), new Vector2(240, rowH - 6), 24, RatingName(k), Color.white, TextAnchor.MiddleLeft);
                var track = Img(box, "Track", _round, new Color(1, 1, 1, 0.08f)); UiKit.Place(track, new Vector2(0f, 1f), new Vector2(355, y), new Vector2(150, 14));
                float f = Mathf.InverseLerp(60, 99, v);
                var fill = Img(track, "Fill", _round, Color.Lerp(new Color(0.9f, 0.55f, 0.2f), new Color(0.3f, 0.85f, 0.45f), f));
                fill.anchorMin = new Vector2(0, 0); fill.anchorMax = new Vector2(f, 1); fill.offsetMin = fill.offsetMax = Vector2.zero;
                Label(box, new Vector2(0f, 1f), new Vector2(460, y), new Vector2(60, rowH - 6), 28, v.ToString(), Color.white);
                if (CareerRules.CanRaise(save, k))
                    Button(box, new Vector2(0f, 1f), new Vector2(522, y), new Vector2(54, 44), "+", 34, Sel, () => RaiseAndReveal(save, k));
            }
        }

        void StandingsPanel(RectTransform p, CareerSave save)
        {
            var L = save.League;
            var box = Img(p, "Standings", _round, Panel);
            UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(40, -40), new Vector2(600, 600));
            Label(box, new Vector2(0.5f, 1f), new Vector2(0, -34), new Vector2(560, 40), 30, "STANDINGS", Gold, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            var st = CareerRules.Standings(L);
            for (int i = 0; i < st.Count; i++)
            {
                var s = st[i];
                var c = L.Teams[s.Id];
                float y = -95 - i * 60;
                if (c.Me) { var hl = Img(box, "Me", _round, new Color(0.25f, 0.5f, 1f, 0.35f)); UiKit.Place(hl, new Vector2(0.5f, 1f), new Vector2(0, y), new Vector2(570, 54)); }
                if (i == 3) { var cut = Img(box, "Cut", null, new Color(1, 0.8f, 0.18f, 0.5f)); UiKit.Place(cut, new Vector2(0.5f, 1f), new Vector2(0, y - 30), new Vector2(560, 2)); }
                var lg = Img(box, "Logo", LogoPainter.Sprite(CareerTeams.StyleFor(L, s.Id), 64), Color.white); UiKit.Place(lg, new Vector2(0f, 1f), new Vector2(70, y), new Vector2(44, 44));
                lg.GetComponent<Image>().preserveAspect = true;
                Label(box, new Vector2(0f, 1f), new Vector2(30, y), new Vector2(30, 40), 24, (i + 1).ToString(), Soft);
                Label(box, new Vector2(0f, 1f), new Vector2(255, y), new Vector2(300, 44), 26, c.Name.ToUpperInvariant(), Color.white, TextAnchor.MiddleLeft);
                Label(box, new Vector2(1f, 1f), new Vector2(-170, y), new Vector2(90, 44), 28, $"{s.W}-{s.L}", Color.white);
                Label(box, new Vector2(1f, 1f), new Vector2(-65, y), new Vector2(110, 44), 20, $"{s.Pf}-{s.Pa}", Soft);
            }
            Label(box, new Vector2(0.5f, 0f), new Vector2(0, 26), new Vector2(560, 26), 18, "TOP FOUR MAKE THE PLAYOFFS", Soft);
        }

        void NextPanel(RectTransform p, CareerSave save)
        {
            var L = save.League;
            var box = Img(p, "Next", _round, Panel);
            UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(620, -40), new Vector2(520, 600));
            var ng = CareerRules.Next(save);
            if (ng != null)
            {
                var opp = CareerTeams.StyleFor(L, ng.Opp);
                var venue = CareerTeams.VenueFor(L, ng.Home ? 0 : ng.Opp);
                string kind = ng.Kind == "semi" ? "PLAYOFF SEMIFINAL" : ng.Kind == "final" ? "CHAMPIONSHIP" : "WEEK " + ng.Week;
                Label(box, new Vector2(0.5f, 1f), new Vector2(0, -34), new Vector2(480, 40), 30, "NEXT: " + kind, Gold, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
                var lg = Img(box, "OppLogo", LogoPainter.Sprite(opp, 256), Color.white); UiKit.Place(lg, new Vector2(0.5f, 1f), new Vector2(0, -150), new Vector2(150, 150));
                lg.GetComponent<Image>().preserveAspect = true;
                Label(box, new Vector2(0.5f, 1f), new Vector2(0, -250), new Vector2(480, 30), 24, (ng.Home ? "VS  " : "AT  ") + opp.City.ToUpperInvariant(), Soft);
                Label(box, new Vector2(0.5f, 1f), new Vector2(0, -288), new Vector2(480, 50), 44, opp.Name.ToUpperInvariant(), Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
                Label(box, new Vector2(0.5f, 1f), new Vector2(0, -328), new Vector2(480, 26), 20, venue.Name.ToUpperInvariant() + "  ·  TEAM OVR " + L.Teams[ng.Opp].Str, Soft);
                var ch = CareerRules.ChallengeFor(save.Player.Pos, save.Games);
                var cb = Img(box, "Challenge", _round, new Color(1, 0.8f, 0.18f, 0.12f)); UiKit.Place(cb, new Vector2(0.5f, 1f), new Vector2(0, -390), new Vector2(470, 70));
                Label(cb, new Vector2(0.5f, 0.5f), new Vector2(0, 14), new Vector2(450, 26), 20, "COACH'S ASK  ·  +2 DEVELOPMENT", Gold);
                Label(cb, new Vector2(0.5f, 0.5f), new Vector2(0, -14), new Vector2(450, 30), 24, ch.Text.ToUpperInvariant(), Color.white);
                string[] diffs = { "ROOKIE", "PRO", "ALL-PRO" };
                Button(box, new Vector2(0.5f, 0f), new Vector2(0, 142), new Vector2(300, 48), "DIFFICULTY: " + diffs[(int)GameSetup.Difficulty], 22, Btn,
                    () => { GameSetup.Difficulty = (Difficulty)(((int)GameSetup.Difficulty + 1) % 3); ShowHub(); });
                Button(box, new Vector2(0.5f, 0f), new Vector2(0, 62), new Vector2(420, 96), ResumeDue() ? "RESUME GAME" : "PLAY GAME", ResumeDue() ? 48 : 54, Gold, () => { if (ResumeDue()) PlayGame(); else ShowWeek(); }, Ink);
                return;
            }
            // season over
            var last = save.History.Count > 0 ? save.History[save.History.Count - 1] : null;
            Label(box, new Vector2(0.5f, 1f), new Vector2(0, -34), new Vector2(480, 40), 30, "SEASON " + save.Season + " COMPLETE", Gold, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            if (last != null)
            {
                var T = CareerRules.Tiers[save.TierNo];
                string champ = L.Playoff.Champion >= 0 ? L.Teams[L.Playoff.Champion].Name.ToUpperInvariant() : "-";
                if (last.Promoted && (save.CombineDue || save.Draft != null && save.Draft.Done && CareerRules.Tiers[Mathf.Min(save.TierNo + 1, CareerRules.Tiers.Length - 1)].Clubs == null))
                {
                    // the road to the pros: the combine, then draft night (C4)
                    Label(box, new Vector2(0.5f, 1f), new Vector2(0, -95), new Vector2(480, 36), 26, $"{last.W}-{last.L}  ·  GRADE {CareerRules.Letter(last.Grade)}" + (last.Champion ? "  ·  CHAMPIONS!" : ""), Color.white);
                    Label(box, new Vector2(0.5f, 1f), new Vector2(0, -150), new Vector2(480, 44), 34, "INVITED TO THE", Gold, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
                    Label(box, new Vector2(0.5f, 1f), new Vector2(0, -196), new Vector2(480, 44), 40, "PRO COMBINE", Gold, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
                    Label(box, new Vector2(0.5f, 1f), new Vector2(0, -250), new Vector2(480, 60), 22, "THREE EVENTS, THEN DRAFT NIGHT.\nYOUR COMBINE, YOUR SEASON AND YOUR FANS SET YOUR PICK.", Soft);
                    if (save.Combine != null && save.Combine.Done)
                        Label(box, new Vector2(0.5f, 1f), new Vector2(0, -320), new Vector2(480, 30), 24, $"40: {save.Combine.Forty:0.00}  ·  COMBINE GRADE {save.Combine.Grade}", Color.white);
                    if (save.Draft != null && save.Draft.Done)
                    {
                        var dt = League.Teams[save.Draft.Team];
                        Label(box, new Vector2(0.5f, 1f), new Vector2(0, -370), new Vector2(480, 30), 24, $"DRAFTED: ROUND {save.Draft.Round}, PICK {save.Draft.Pick}", Gold);
                        Label(box, new Vector2(0.5f, 1f), new Vector2(0, -405), new Vector2(480, 30), 24, (dt.City + " " + dt.Name).ToUpperInvariant(), Color.white);
                    }
                    bool combined = save.Combine != null && save.Combine.Done, drafted = save.Draft != null && save.Draft.Done;
                    Button(box, new Vector2(0.5f, 0f), new Vector2(0, 70), new Vector2(420, 100), drafted ? "START PRO CAREER" : combined ? "DRAFT NIGHT" : "GO TO THE COMBINE", drafted || !combined ? 34 : 40, Gold, () =>
                    {
                        if (drafted) { CareerRules.NextSeason(save); CareerSession.LastOutcome = null; CareerSession.LastDrill = null; CareerSession.Write(); ShowHub(); }
                        else if (combined) ShowDraft(); else ShowCombine();
                    }, Ink);
                    return;
                }
                if (last.Promoted && save.Offers.Count > 0)
                {
                    // promotion: clubs a tier up saw you play; pick where you sign
                    var upName = CareerRules.Tiers[Mathf.Min(save.TierNo + 1, CareerRules.Tiers.Length - 1)].Name.ToUpperInvariant();
                    Label(box, new Vector2(0.5f, 1f), new Vector2(0, -95), new Vector2(480, 36), 26, $"{last.W}-{last.L}  ·  GRADE {CareerRules.Letter(last.Grade)}" + (last.Champion ? "  ·  CHAMPIONS!" : ""), Color.white);
                    Label(box, new Vector2(0.5f, 1f), new Vector2(0, -145), new Vector2(480, 40), 32, "PROMOTED!", Gold, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
                    Label(box, new Vector2(0.5f, 1f), new Vector2(0, -190), new Vector2(480, 30), 22, (save.Offers.Count == 1 ? "AN OFFER" : save.Offers.Count + " OFFERS") + " FROM THE " + upName, Soft);
                    Label(box, new Vector2(0.5f, 1f), new Vector2(0, -228), new Vector2(480, 30), 22, "PICK WHERE YOU SIGN", Soft);
                    for (int i = 0; i < save.Offers.Count; i++)
                    {
                        int offer = save.Offers[i];
                        var (name, _) = CareerRise.OfferClub(save, offer);
                        bool chosen = i == 0;
                        Button(box, new Vector2(0.5f, 1f), new Vector2(0, -290 - i * 62), new Vector2(460, 54), (chosen ? "SIGNING: " : "") + name.ToUpperInvariant(), 24, chosen ? Gold : Btn,
                            () => { CareerRise.ChooseOffer(save, offer); CareerSession.Write(); ShowHub(); }, chosen ? Ink : (Color?)null);
                    }
                    Button(box, new Vector2(0.5f, 0f), new Vector2(0, 70), new Vector2(420, 100), "SIGN & START", 46, Gold, () =>
                    {
                        CareerRules.NextSeason(save); CareerSession.LastOutcome = null; CareerSession.LastDrill = null; CareerSession.Write(); ShowHub();
                    }, Ink);
                    return;
                }
                var lines = new List<string>
                {
                    $"RECORD {last.W}-{last.L}",
                    $"SEASON GRADE {CareerRules.Letter(last.Grade)} ({last.Grade})",
                    last.Champion ? "CHAMPIONS!" : last.Playoffs ? "MADE THE PLAYOFFS" : "MISSED THE PLAYOFFS",
                    "CHAMPION: " + champ,
                };
                if (last.Promoted) lines.Add("PROMOTED TO THE " + CareerRules.Tiers[Mathf.Min(save.TierNo + 1, CareerRules.Tiers.Length - 1)].Name.ToUpperInvariant() + "!");
                else if (T.MinGrade >= 0) lines.Add($"TO MOVE UP: GRADE {T.MinGrade}+ AND A PLAYOFF SPOT");
                for (int i = 0; i < lines.Count; i++)
                    Label(box, new Vector2(0.5f, 1f), new Vector2(0, -110 - i * 58), new Vector2(480, 48), i == lines.Count - 1 && last.Promoted ? 32 : 28, lines[i],
                        i == lines.Count - 1 && last.Promoted ? Gold : Color.white);
            }
            Button(box, new Vector2(0.5f, 0f), new Vector2(0, 70), new Vector2(420, 100), "NEXT SEASON", 50, Gold, () =>
            {
                CareerRules.NextSeason(save); CareerSession.LastOutcome = null; CareerSession.LastDrill = null; CareerSession.Write(); ShowHub();
            }, Ink);
        }

        /// <summary>This week's practice drill on the real field (five reps); good reps become development points.</summary>
        public void PlayDrill()
        {
            GameSetup.Career = true;
            GameSetup.Drill = true;
            GameSetup.Started = true;
            UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.name);
        }

        /// <summary>True when the app closed in the middle of this week's game (O2): PLAY GAME picks it back up.</summary>
        static bool ResumeDue()
        {
            var i = ResumeStore.Has ? ResumeStore.Peek() : null;
            var save = CareerSession.Save;
            return i != null && i.Career && save != null && i.Games == save.Games && i.Season == save.Season && i.TierNo == save.TierNo;
        }

        public void PlayGame()
        {
            if (ResumeDue() && ResumeStore.Arm()) { UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.name); return; }
            GameSetup.Drill = false;
            GameSetup.Career = true;
            GameSetup.Started = true;
            UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.name);
        }

        void Close()
        {
            _confirmDelete = false;
            OnClose?.Invoke();
            Destroy(_canvas.gameObject);
            Destroy(this);
        }

        // ------------------------------------------------------------------ widgets

        void Title(RectTransform p, string title, string sub)
        {
            Label(p, new Vector2(0.5f, 1f), new Vector2(0, -95), new Vector2(1200, 120), 100, title, Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            var bar = Img(p, "TitleBar", _slant, Gold); UiKit.Place(bar, new Vector2(0.5f, 1f), new Vector2(0, -160), new Vector2(520, 12));
            Label(p, new Vector2(0.5f, 1f), new Vector2(0, -196), new Vector2(1400, 40), 28, sub, Soft, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
        }

        void Stepper(RectTransform p, Vector2 pos, string label, string value, Action<int> step, float w = 420)
        {
            Label(p, new Vector2(0.5f, 1f), pos + new Vector2(0, 50), new Vector2(w, 32), 24, label, Gold);
            var box = Img(p, label, _round, Panel); UiKit.Place(box, new Vector2(0.5f, 1f), pos, new Vector2(w, 72));
            Label(box, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w - 150, 60), 36, value.ToUpperInvariant(), Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            Button(box, new Vector2(0f, 0.5f), new Vector2(38, 0), new Vector2(64, 64), "<", 40, new Color(0, 0, 0, 0.45f), () => step(-1), Color.white, _circle);
            Button(box, new Vector2(1f, 0.5f), new Vector2(-38, 0), new Vector2(64, 64), ">", 40, new Color(0, 0, 0, 0.45f), () => step(1), Color.white, _circle);
        }

        RectTransform Button(RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size, string text, int fontSize, Color bg, Action click, Color? fg = null, Sprite sprite = null)
        {
            var b = Img(parent, "Btn " + text, sprite ?? _slant, bg);
            UiKit.Place(b, anchor, pos, size);
            Clickable(b, click);
            var t = Label(b, new Vector2(0.5f, 0.5f), new Vector2(0, 2), size - new Vector2(30, 10), fontSize, text, fg ?? Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            if (fg.HasValue && fg.Value == Ink) t.GetComponent<Shadow>().enabled = false;
            return b;
        }

        static void Clickable(RectTransform rt, Action click)
        {
            var img = rt.GetComponent<Image>(); img.raycastTarget = true;
            rt.gameObject.AddComponent<UnityEngine.UI.Button>().onClick.AddListener(() => click());
        }

        static RectTransform Img(Transform parent, string name, Sprite sprite, Color c)
        {
            var rt = UiKit.Img(parent, name, sprite, c);
            var img = rt.GetComponent<Image>();
            if (sprite != null && sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
            return rt;
        }

        static Text Label(RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, string text, Color color,
            TextAnchor align = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Bold)
        {
            var holder = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(parent, false);
            UiKit.Place(holder, anchor, pos, size);
            return UiKit.Label(holder, text, fontSize, color, align, style);
        }

        /// <summary>What an ability does in a game, in plain words: "+4 ACCURACY IN GAMES".</summary>
        public static string Perk(Ability a)
        {
            string b = ""; foreach (var k in a.Boosts) b += (b == "" ? "" : ", ") + RatingName(k);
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
                case Rating.AWR: return "AWARENESS";
                case Rating.ACC: return "ACCURACY";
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
