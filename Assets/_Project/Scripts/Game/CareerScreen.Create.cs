using System;
using System.Collections.Generic;
using FootballGame.Game.Art;
using FootballGame.Game.Menu;
using FootballGame.Sim.Career;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game
{
    /// <summary>
    /// Dec 21 (Chris): "begin your career by naming your player and creating them, on different screens: a few basic
    /// info pieces, then body type, then stats. Have the screens look cool." Five pages: the position, the profile (type
    /// your name, number, hometown, skin tone, the pro team you're aiming for), the body (three builds per position, then
    /// height and weight, with what each does to the ratings), the skills (10 starting points, at most 5 on one rating) and
    /// the rookie card with START CAREER. A 3D model of your player in your dream team's uniform turns on a card beside
    /// every step after the position.
    /// </summary>
    public sealed partial class CareerScreen
    {
        static readonly string[] Towns =
        {
            "HOUSTON, TX", "MIAMI, FL", "ATLANTA, GA", "COLUMBUS, OH", "PITTSBURGH, PA", "LOS ANGELES, CA", "NEW ORLEANS, LA",
            "DETROIT, MI", "DALLAS, TX", "CHICAGO, IL", "BIRMINGHAM, AL", "MEMPHIS, TN", "PHOENIX, AZ", "SEATTLE, WA",
            "BALTIMORE, MD", "CHARLOTTE, NC", "TAMPA, FL", "OMAHA, NE", "KANSAS CITY, MO", "DENVER, CO", "JACKSON, MS",
            "SAN ANTONIO, TX", "COLUMBIA, SC", "LOUISVILLE, KY", "OAKLAND, CA", "ST. LOUIS, MO", "NASHVILLE, TN", "TULSA, OK",
        };

        const int Steps = 5;
        int _townI, _bodyFor = -1, _posPick = -1;
        PlayerPreview _preview;
        readonly Dictionary<Rating, int> _spend = new Dictionary<Rating, int>();
        Text _cardName;

        int Spent() { int n = 0; foreach (var v in _spend.Values) n += v; return n; }
        int SpentOn(Rating r) => _spend.TryGetValue(r, out var v) ? v : 0;
        TeamStyle Dream => League.Teams[_proTeam];

        /// <summary>A new position (or the first time here): the middle build and no points spent yet.</summary>
        void SyncBody()
        {
            EnsureDraft();
            if (_bodyFor == (int)_draft.Pos) { CareerBody.Ensure(_draft); return; }
            _bodyFor = (int)_draft.Pos;
            CareerBody.Pick(_draft, CareerBody.Types(_draft.Pos)[1].Id);
            _spend.Clear();
        }

        /// <summary>A step's page: its title, which step it is, and how far along that is.</summary>
        void Step(int step, string title, string line, Action<MenuSheet> build, Action back) => Go("Create " + step, step, p =>
        {
            p.Head(title, $"Step {step} of {Steps}. {line}");
            build(p);
        }, back);

        // ------------------------------------------------------------------ step 1: position

        /// <summary>Pick a position and go on to the player builder (tests and captures).</summary>
        public void PickPosition(CareerPos pos) { EnsureDraft(); _posPick = (int)pos; _draft.Pos = pos; _posChosen = true; ShowCreate(); }

        void ShowPosition()
        {
            EnsureDraft();
            RectTransform chosen = null;
            Step(1, "CHOOSE YOUR POSITION", "It shapes your whole career.", p =>
            {
                var all = (CareerPos[])Enum.GetValues(typeof(CareerPos));
                int[] across = new int[2];
                foreach (var pos in all)
                {
                    int row = CareerRules.IsDefense(pos) ? 1 : 0; bool on = _posPick == (int)pos;
                    const float w = 326, h = 204;
                    var card = p.Piece(Style.Option(p.Stage, across[row]++ * (w + 12), 124 + row * (h + 14), w, h, on, () => { _posPick = (int)pos; _draft.Pos = pos; ShowPosition(); }), PieceKind.Card);
                    if (on) chosen = card;
                    Style.Name(card, 24, 18, 110, pos.ToString(), 58);
                    Style.Words(card, 126, 26, 184, 34, JobName(pos), 27, MenuTone.Plain, TextAnchor.MiddleRight, true);
                    Style.Words(card, 25, 78, w - 48, 66, PosText[(int)pos], 24, MenuTone.Soft);
                    var keys = CareerRules.KeyRatings(pos);
                    Style.Words(card, 25, 152, w - 48, 32, $"{Named(keys[0])}, {MenuWords.Inside(RatingName(keys[1]))}, {MenuWords.Inside(RatingName(keys[2]))}", 23);
                }
                if (_posPick >= 0)
                {
                    var names = new List<string>(); foreach (var k in CareerRules.KeyRatings(_draft.Pos)) names.Add(MenuWords.Inside(RatingName(k)));
                    p.Say(2, 576, 850, 84, "You develop " + string.Join(", ", names) + ".", 26);
                }
                else p.Say(2, 576, 850, 84, "Tap the one you want to play.", 26);
                p.Press(900, 572, 440, 100, "CONTINUE", _posPick >= 0 ? MenuTone.Main : MenuTone.Dim, () => { if (_posPick >= 0) { _posChosen = true; ShowCreate(); } }, 54);
            }, Close);
            _pages.Pop(chosen);
        }

        // ------------------------------------------------------------------ step 2: profile

        void ShowCreate()
        {
            EnsureDraft();
            if (!_posChosen) { ShowPosition(); return; }
            SyncBody();
            Step(2, "WHO ARE YOU?", JobName(_draft.Pos) + ". Name, number and where you're from.", p =>
            {
                // type a name (the phone keyboard opens), or roll a random one
                NameField(p, 0, "First name", _draft.First, v => { _draft.First = v; RefreshCardName(); });
                NameField(p, 344, "Last name", _draft.Last, v => { _draft.Last = v; RefreshCardName(); });
                p.Press(688, 158, 192, 80, "RANDOM", MenuTone.Plain, () =>
                {
                    _firstI = UnityEngine.Random.Range(0, Firsts.Length); _lastI = UnityEngine.Random.Range(0, Lasts.Length);
                    _draft.First = Firsts[_firstI]; _draft.Last = Lasts[_lastI]; ShowCreate();
                });
                Choose(p, 0, 252, 300, "Jersey number", _draft.Number.ToString(), d => { _draft.Number = (_draft.Number - 1 + d + 99) % 99 + 1; ShowCreate(); });
                Choose(p, 314, 252, 566, "Hometown", TownName(Towns[_townI]), d => { _townI = (_townI + d + Towns.Length) % Towns.Length; _draft.Hometown = Towns[_townI]; ShowCreate(); });

                p.Above(2, 380, 400, "Skin tone");
                var tones = p.Piece(MenuPage.At(MenuPage.NewRect(p.Stage, "Tones"), 0, 414, 880, 84));
                for (int i = 0; i < Uniform.ToneCount; i++) { int k = i; Style.Swatch(tones, i * 98, 0, 84, Uniform.ToneColor(i), _draft.Skin == i, () => { _draft.Skin = k; ShowCreate(); }); }

                // the pro team you're aiming for: its logo, and your card wears its colors
                Choose(p, 0, 512, 880, "The pro team you're aiming for", FullName(Dream), d => { _proTeam = (_proTeam + d + League.Teams.Length) % League.Teams.Length; ShowCreate(); });
                PreviewCard(p, 904, 124, 436, 432, false);
                p.Press(904, 572, 436, 100, "NEXT", MenuTone.Main, ShowBody, 60);
            }, () => { _posChosen = false; ShowPosition(); });
        }

        /// <summary>"Houston, TX".</summary>
        static string TownName(string town)
        {
            if (string.IsNullOrEmpty(town)) return "";
            var c = town.ToLowerInvariant().ToCharArray();
            int state = town.LastIndexOf(',');
            for (int i = 0; i < c.Length; i++) if (i == 0 || c[i - 1] == ' ' || state >= 0 && i > state) c[i] = char.ToUpperInvariant(c[i]);
            return new string(c);
        }

        // ------------------------------------------------------------------ step 3: body type

        /// <summary>The body type step (tests and captures call it too).</summary>
        public void ShowBody()
        {
            EnsureDraft(); _posChosen = true; SyncBody();
            Step(3, "BUILD YOUR FRAME", "Heavier is stronger but slower. Taller jumps higher but turns slower.", p =>
            {
                var types = CareerBody.Types(_draft.Pos);
                for (int i = 0; i < types.Length; i++)
                {
                    var t = types[i];
                    var card = p.Piece(Style.Option(p.Stage, 0, 124 + i * 186, 520, 176, t.Id == _draft.Build, () => { CareerBody.Pick(_draft, t.Id); ShowBody(); }), PieceKind.Card);
                    Style.Name(card, 26, 20, 330, t.Name, 42);
                    Style.Words(card, 340, 22, 154, 34, CareerBody.HeightText(t.Height) + ", " + t.Weight, 26, MenuTone.Soft, TextAnchor.MiddleRight);
                    Style.Words(card, 27, 64, 470, 36, t.Blurb, 24, MenuTone.Soft);
                    Mods(card, 27, 112, t.Mods);
                }
                PreviewCard(p, 544, 124, 392, 548, true);

                var (h0, h1) = CareerBody.HeightRange(_draft.Pos); var (w0, w1) = CareerBody.WeightRange(_draft.Pos);
                Choose(p, 960, 118, 380, $"Height, {CareerBody.HeightText(h0)} to {CareerBody.HeightText(h1)}", CareerBody.HeightText(_draft.Height), d => { CareerBody.SetHeight(_draft, _draft.Height + d); ShowBody(); });
                Choose(p, 960, 236, 380, $"Weight, {w0} to {w1} pounds", _draft.Weight.ToString(), d => { CareerBody.SetWeight(_draft, _draft.Weight + d * 5); ShowBody(); });

                var fx = p.Box(960, 362, 380, 196);
                Style.Words(fx, 24, 8, 330, 30, "What your body does", 24, MenuTone.Soft);
                var mods = CareerBody.Mods(_draft);
                int row = 0;
                foreach (var k in CareerRules.KeyRatings(_draft.Pos))
                {
                    if (!mods.TryGetValue(k, out var v) || v == 0 || row >= 6) continue;
                    // two columns of three
                    float x = 24 + row % 2 * 174, y = 42 + row / 2 * 49; row++;
                    Style.Name(fx, x, y + 4, 60, Signed(v), 32, TextAnchor.MiddleLeft, v > 0 ? MenuTone.Good : MenuTone.Bad);
                    Style.Words(fx, x + 50, y, 116, 40, Named(k), 22);
                }
                if (row == 0) Style.Words(fx, 24, 60, 330, 60, "Nothing up, nothing down: an even build.", 24);
                p.Press(960, 572, 380, 100, "NEXT", MenuTone.Main, ShowSkills, 60);
            }, ShowCreate);
        }

        void Mods(RectTransform card, float x, float y, (Rating R, int By)[] mods)
        {
            foreach (var (r, by) in mods)
            {
                Style.Words(card, x, y, 44, 34, Signed(by), 28, by > 0 ? MenuTone.Good : MenuTone.Bad, TextAnchor.MiddleLeft, true);
                string name = Plain(Short3(r)); float w = 12 + name.Length * 11f;
                Style.Words(card, x + 34, y, w, 34, name, 23);
                x += 34 + w;
            }
        }

        static string Short3(Rating r)
        {
            switch (r)
            {
                case Rating.ACC: return "ACC"; case Rating.PWR: return "ARM"; case Rating.SPD: return "SPD"; case Rating.ACL: return "ACCEL";
                case Rating.AGI: return "AGI"; case Rating.AWR: return "AWR"; case Rating.STR: return "STR"; case Rating.CAR: return "BALL SEC";
                case Rating.BTK: return "BTK"; case Rating.VIS: return "VISION"; case Rating.CTH: return "CATCH"; case Rating.RTE: return "ROUTE";
                case Rating.REL: return "RELEASE"; case Rating.JMP: return "JUMP"; case Rating.RBK: return "BLOCK"; case Rating.TAK: return "TACKLE";
                case Rating.PRS: return "RUSH"; case Rating.BSH: return "SHED"; case Rating.MCV: return "MAN"; case Rating.ZCV: return "ZONE";
                default: return r.ToString();
            }
        }

        // ------------------------------------------------------------------ step 4: skills

        /// <summary>The starting-stats step (tests and captures call it too).</summary>
        public void ShowSkills()
        {
            EnsureDraft(); _posChosen = true; SyncBody();
            int left = CareerBody.CreatePoints - Spent(), cap = CareerRules.Tiers[0].Cap;
            Step(4, "SHAPE YOUR GAME", $"Spend {CareerBody.CreatePoints} starting points, up to {CareerBody.CreateMax} on one rating. Nothing goes past {cap}.", p =>
            {
                PreviewCard(p, 0, 124, 392, 548, true);
                var box = p.Box(416, 124, 924, 434);
                Style.Name(box, 30, 18, 400, Many(left, "point left", "points left"), 44, TextAnchor.MiddleLeft, left > 0 ? MenuTone.Star : MenuTone.Plain);
                Style.Words(box, 560, 18, 230, 40, "Overall", 26, MenuTone.Soft, TextAnchor.MiddleRight);
                Style.Name(box, 800, 12, 96, CareerBody.Overall(_draft, _spend).ToString(), 58, TextAnchor.MiddleRight);
                var keys = CareerRules.KeyRatings(_draft.Pos);
                var mods = CareerBody.Mods(_draft);
                float rowH = Mathf.Min(66, 354f / keys.Length);
                for (int i = 0; i < keys.Length; i++)
                {
                    var k = keys[i];
                    int mod = mods.TryGetValue(k, out var m) ? m : 0, add = SpentOn(k), from = 70 + mod;
                    float y = 72 + i * rowH;
                    if (i % 2 == 0) Style.Band(box, 14, y, 896, rowH - 2, 0.05f);
                    RatingRow(box, y, rowH - 2, k, from, add, 55, 85, mod != 0 ? Signed(mod) + " body" : "", mod > 0 ? MenuTone.Good : MenuTone.Bad, add > 0, left > 0 && add < CareerBody.CreateMax && from + add < cap,
                        () => { if (SpentOn(k) > 0) { _spend[k] = SpentOn(k) - 1; ShowSkills(); } },
                        () => { if (CareerBody.CreatePoints - Spent() > 0 && SpentOn(k) < CareerBody.CreateMax && from + SpentOn(k) < cap) { _spend[k] = SpentOn(k) + 1; ShowSkills(); } });
                }
                p.Press(416, 572, 220, 100, "AUTO", MenuTone.Plain, () => { _spend.Clear(); foreach (var kv in CareerBody.AutoSpend(_draft)) _spend[kv.Key] = kv.Value; ShowSkills(); }, 38);
                p.Press(650, 572, 220, 100, "RESET", MenuTone.Plain, () => { _spend.Clear(); ShowSkills(); }, 38);
                p.Press(904, 572, 436, 100, "NEXT", MenuTone.Main, ShowCard, 60);
            }, ShowBody);
        }

        /// <summary>Spread any unspent starting points the way AUTO would, on top of what the player chose.</summary>
        void FillUnspent()
        {
            int left = CareerBody.CreatePoints - Spent();
            if (left <= 0) return;
            int cap = CareerRules.Tiers[0].Cap;
            var plan = CareerBody.AutoSpend(_draft);
            var order = new List<Rating>(plan.Keys);
            order.Sort((a, b) => plan[b].CompareTo(plan[a]));
            for (int guard = 0; left > 0 && guard < 100; guard++)
            {
                bool any = false;
                foreach (var k in order.Count > 0 ? order : new List<Rating>(CareerRules.KeyRatings(_draft.Pos)))
                {
                    if (left <= 0) break;
                    if (SpentOn(k) >= CareerBody.CreateMax || 70 + CareerBody.Mod(_draft, k) + SpentOn(k) >= cap) continue;
                    _spend[k] = SpentOn(k) + 1; left--; any = true;
                }
                if (!any) { order = new List<Rating>(CareerRules.KeyRatings(_draft.Pos)); if (guard > 2) break; }
            }
        }

        // ------------------------------------------------------------------ step 5: the rookie card

        /// <summary>The finished player as a card, then START CAREER (tests and captures call it too).</summary>
        public void ShowCard()
        {
            EnsureDraft(); _posChosen = true; SyncBody();
            FillUnspent();
            Tidy();
            Step(5, "YOUR ROOKIE CARD", $"This is where it starts: {CareerRules.Tiers[0].Name}, season 1.", p =>
            {
                PreviewCard(p, 0, 124, 412, 548, true);
                var info = p.Box(436, 124, 904, 432);
                Style.Name(info, 32, 24, 660, _draft.First + " " + _draft.Last, 60);
                Style.Words(info, 33, 82, 660, 34, $"{JobName(_draft.Pos)}, number {_draft.Number}, {MenuWords.Inside(CareerBody.TypeOf(_draft).Name)}", 28, MenuTone.Plain, TextAnchor.MiddleLeft, true);
                Style.Words(info, 33, 116, 660, 32, $"{CareerBody.HeightText(_draft.Height)}, {_draft.Weight} pounds, from {TownName(_draft.Hometown)}", 25, MenuTone.Soft);
                Style.Name(info, 700, 22, 172, CareerBody.Overall(_draft, _spend).ToString(), 110, TextAnchor.MiddleRight);
                Style.Words(info, 700, 116, 172, 32, "Overall", 25, MenuTone.Soft, TextAnchor.MiddleRight);

                var pts = CareerBody.StartPts(_draft, _spend);
                var keys = CareerRules.KeyRatings(_draft.Pos);
                for (int i = 0; i < keys.Length; i++)
                {
                    float x = 32 + i % 2 * 430, y = 166 + i / 2 * 52;
                    int v = 70 + pts[keys[i]];
                    Style.Words(info, x, y, 190, 48, Named(keys[i]), 26);
                    Style.Bar(info, x + 196, y + 19, 130, 10, Mathf.InverseLerp(55, 85, v));
                    Style.Name(info, x + 334, y + 8, 70, v.ToString(), 36, TextAnchor.MiddleRight);
                }
                Style.Words(info, 33, 382, 840, 34, "The dream: suit up for the " + FullName(Dream) + ".", 25, MenuTone.Soft);
                p.Press(804, 572, 536, 100, "START CAREER", MenuTone.Main, StartCareer, 60);
            }, ShowSkills);
        }

        /// <summary>Names trimmed and never empty (the hub shows "J. CARTER").</summary>
        void Tidy()
        {
            _draft.First = (_draft.First ?? "").Trim(); _draft.Last = (_draft.Last ?? "").Trim();
            if (_draft.First.Length == 0) _draft.First = Firsts[_firstI];
            if (_draft.Last.Length == 0) _draft.Last = Lasts[_lastI];
            if (string.IsNullOrEmpty(_draft.Hometown)) _draft.Hometown = Towns[_townI];
        }

        public void StartCareer()
        {
            EnsureDraft(); SyncBody(); FillUnspent(); Tidy();
            var save = CareerRules.NewCareer(_draft, CareerBody.StartPts(_draft, _spend), (uint)Environment.TickCount | 1u, _proTeam);
            CareerSession.Save = save;
            CareerSession.LastOutcome = null; CareerSession.LastScore = null;
            CareerSession.Write();
            ShowHub(1);
        }

        /// <summary>Redraw the profile step (tests and captures).</summary>
        public void ShowCreate_ForTests() => ShowCreate();

        /// <summary>Type a name for the tests (as if typed on the keyboard).</summary>
        public void SetName(string first, string last) { EnsureDraft(); _draft.First = first; _draft.Last = last; }

        /// <summary>Pick a body type by its index (0-2) for the tests.</summary>
        public void PickBody(int i) { EnsureDraft(); SyncBody(); CareerBody.Pick(_draft, CareerBody.Types(_draft.Pos)[Mathf.Clamp(i, 0, 2)].Id); ShowBody(); }

        // ------------------------------------------------------------------ pieces

        /// <summary>A small heading and a value with arrows under it.</summary>
        void Choose(MenuSheet p, float x, float y, float w, string what, string value, Action<int> step)
        {
            p.Above(x + 2, y, w, what);
            p.Piece(Style.Stepper(p.Stage, x, y + 34, w, 80, value, step).transform.parent.GetComponent<RectTransform>());
        }

        /// <summary>A text box with its label; tapping it opens the keyboard. Keeps the page (no redraw while typing).</summary>
        void NameField(MenuSheet p, float x, string label, string value, Action<string> changed)
        {
            p.Above(x + 2, 124, 330, label);
            var input = p.Piece(Style.Field(p.Stage, x, 158, 330, 80, value, "Tap to type", 38, 14));
            input.contentType = InputField.ContentType.Name;   // letters, capitalised; the phone keyboard shows names
            input.onValueChanged.AddListener(v => changed(v));
            input.onEndEdit.AddListener(v => changed(v.Trim()));
        }

        void RefreshCardName()
        {
            if (_cardName != null) _cardName.text = ((_draft.First ?? "") + " " + (_draft.Last ?? "")).Trim().ToUpperInvariant();
        }

        /// <summary>
        /// The player card: your dream team's colors, its logo behind you, the 3D model (drag to spin), and your number and
        /// name; with <paramref name="body"/> it also gives height, weight and the body type.
        /// </summary>
        void PreviewCard(MenuSheet p, float x, float y, float w, float h, bool body)
        {
            var s = Dream;
            var card = p.Piece(Style.Panel(p.Stage, x, y, w, h), PieceKind.Card);
            Style.Paint(card, LogoPainter.C(s.Primary), LogoPainter.C(s.Secondary));
            Style.Image(card, w * 0.5f - 150, 40, 300, 300, LogoPainter.Sprite(s, 256), 0.16f);
            float foot = body ? 132 : 104, tall = h - foot + 44;
            var player = MenuPage.At(MenuPage.NewRect(card, "Model"), w * 0.5f - tall * 0.375f, 6, tall * 0.75f, tall);
            Preview(s, _draft, false).View(player, player.sizeDelta);
            Style.Shade(card, 4, h - foot - 40, w - 8, foot + 36, 26);
            Style.Name(card, 24, h - foot + 16, 100, _draft.Number.ToString(), 74);
            _cardName = Style.Name(card, 124, h - foot + 12, w - 146, "", 38);
            RefreshCardName();
            Style.Words(card, 125, h - foot + 50, w - 146, 30, body ? $"{_draft.Pos}, {CareerBody.HeightText(_draft.Height)}, {_draft.Weight} pounds" : $"{_draft.Pos}, {TownName(_draft.Hometown)}", 24, MenuTone.Soft);
            if (body) Style.Words(card, 125, h - foot + 80, w - 146, 30, Plain(CareerBody.TypeOf(_draft).Name), 24, MenuTone.Plain, TextAnchor.MiddleLeft, true);
            Style.Image(card, w - 88, 20, 66, 66, LogoPainter.Sprite(s, 128));
            Style.Words(card, 24, 18, 200, 30, "Drag to turn", 22);
        }

        /// <summary>The 3D player in a team's uniform: whole and turning, or from the hips up.</summary>
        PlayerPreview Preview(TeamStyle team, CreatedPlayer player, bool close)
        {
            if (_preview == null) _preview = PlayerPreview.Create(transform);
            _preview.Show(player, team);
            _preview.Frame(close);
            return _preview;
        }

        void DropPreview()
        {
            if (_preview != null) Destroy(_preview.gameObject);
            _preview = null; _cardName = null;
        }

        void OnDestroy() => DropPreview();
    }
}
