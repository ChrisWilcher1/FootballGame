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
    /// Dec 21 (Chris): "begin your career by naming your player and creating them, on different screens: a few basic
    /// info pieces, then body type, then stats. Have the screens look cool." Five steps under one step bar:
    /// POSITION (CareerScreen.cs), PROFILE (type your name, number, hometown, skin tone, the pro team you're aiming
    /// for), BODY (three builds per position, then height and weight, with what each does to the ratings), SKILLS
    /// (10 starting points, at most 5 on one rating) and the ROOKIE CARD reveal with START CAREER. A 3D model of
    /// your player in your dream team's uniform turns on a card beside every step after the position.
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

        static readonly string[] StepNames = { "POSITION", "PROFILE", "BODY", "SKILLS", "ROOKIE CARD" };
        static readonly Color Up = new Color(0.45f, 0.92f, 0.55f), Down = new Color(1f, 0.48f, 0.42f);

        int _townI, _bodyFor = -1;
        PlayerPreview _preview;
        readonly Dictionary<Rating, int> _spend = new Dictionary<Rating, int>();
        Text _cardName, _cardNumber;
        Sprite _fadeDown, _fadeUp;
        Sprite FadeUp => _fadeUp != null ? _fadeUp : (_fadeUp = UiKit.Fade(64, true));
        Sprite FadeDown => _fadeDown != null ? _fadeDown : (_fadeDown = UiKit.Fade(64, false));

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

        // ------------------------------------------------------------------ step 2: profile

        void ShowCreate()
        {
            EnsureDraft();
            if (!_posChosen) { ShowPosition(); return; }
            SyncBody();
            var p = NewPage();
            CreateHead(p, 1, "WHO ARE YOU?", _draft.Pos + "  ·  " + PosNames[(int)_draft.Pos] + "  ·  NAME, NUMBER AND WHERE YOU'RE FROM");

            // name: type it (the phone keyboard opens), or roll a random one
            NameField(p, new Vector2(-610, -320), 500, "FIRST NAME", _draft.First, v => { _draft.First = v; RefreshCardName(); });
            NameField(p, new Vector2(-90, -320), 500, "LAST NAME", _draft.Last, v => { _draft.Last = v; RefreshCardName(); });
            Button(p, new Vector2(0.5f, 1f), new Vector2(250, -320), new Vector2(124, 76), "RANDOM", 22, Btn, () =>
            {
                _firstI = UnityEngine.Random.Range(0, Firsts.Length); _lastI = UnityEngine.Random.Range(0, Lasts.Length);
                _draft.First = Firsts[_firstI]; _draft.Last = Lasts[_lastI]; ShowCreate();
            });

            Stepper(p, new Vector2(-700, -480), "JERSEY NUMBER", "#" + _draft.Number, d => { _draft.Number = (_draft.Number - 1 + d + 99) % 99 + 1; ShowCreate(); }, 320);
            Stepper(p, new Vector2(-150, -480), "HOMETOWN", Towns[_townI], d => { _townI = (_townI + d + Towns.Length) % Towns.Length; _draft.Hometown = Towns[_townI]; ShowCreate(); }, 640);

            // skin tone
            Label(p, new Vector2(0.5f, 1f), new Vector2(-345, -580), new Vector2(600, 32), 24, "SKIN TONE", Gold);
            int n = Uniform.ToneCount;
            for (int i = 0; i < n; i++)
            {
                int k = i;
                bool on = _draft.Skin == i;
                var ring = Img(p, "Tone" + i, _circle, on ? Gold : new Color(1, 1, 1, 0.15f));
                UiKit.Place(ring, new Vector2(0.5f, 1f), new Vector2(-345 + (i - (n - 1) * 0.5f) * 84, -640), on ? new Vector2(76, 76) : new Vector2(64, 64));
                var sw = Img(ring, "Swatch", _circle, Uniform.ToneColor(i)); UiKit.Place(sw, new Vector2(0.5f, 0.5f), Vector2.zero, on ? new Vector2(62, 62) : new Vector2(52, 52));
                Clickable(ring, () => { _draft.Skin = k; ShowCreate(); });
            }

            // the pro team you're aiming for: its logo, and your card wears its colors
            var s = Dream;
            Stepper(p, new Vector2(-345, -790), "PRO TEAM YOU'RE AIMING FOR", (s.City + " " + s.Name).ToUpperInvariant(),
                d => { _proTeam = (_proTeam + d + League.Teams.Length) % League.Teams.Length; ShowCreate(); }, 1030);
            var logo = Img(p, "DreamLogo", LogoPainter.Sprite(s, 128), Color.white);
            UiKit.Place(logo, new Vector2(0.5f, 1f), new Vector2(-345 - 515 + 130, -790), new Vector2(64, 64));
            logo.GetComponent<Image>().preserveAspect = true;

            PreviewCard(p, new Vector2(560, -575), new Vector2(480, 650), false);
            NavButtons(p, () => { _posChosen = false; ShowPosition(); }, "NEXT: BODY TYPE", ShowBody);
        }

        // ------------------------------------------------------------------ step 3: body type

        /// <summary>The body type step (tests and captures call it too).</summary>
        public void ShowBody()
        {
            EnsureDraft(); _posChosen = true; SyncBody();
            var p = NewPage();
            CreateHead(p, 2, "BUILD YOUR FRAME", "PICK A BODY TYPE, THEN FINE-TUNE HEIGHT AND WEIGHT");
            var types = CareerBody.Types(_draft.Pos);
            for (int i = 0; i < types.Length; i++)
            {
                var t = types[i];
                bool on = t.Id == _draft.Build;
                var card = Img(p, "Body" + t.Id, _round, on ? new Color(0.12f, 0.22f, 0.45f, 0.97f) : Panel);
                UiKit.Place(card, new Vector2(0.5f, 1f), new Vector2(-560, -330 - i * 200), new Vector2(660, 184));
                if (on)
                {
                    var edge = Img(card, "Edge", _round, Gold); UiKit.Place(edge, new Vector2(0f, 0.5f), new Vector2(4, 0), new Vector2(8, 168));
                }
                Label(card, new Vector2(0f, 1f), new Vector2(30 + 220, -36), new Vector2(440, 44), 34, t.Name, on ? Gold : Color.white, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
                Label(card, new Vector2(1f, 1f), new Vector2(-30 - 90, -36), new Vector2(180, 36), 24, CareerBody.HeightText(t.Height) + "  " + t.Weight, Soft, TextAnchor.MiddleRight);
                Label(card, new Vector2(0f, 1f), new Vector2(30 + 300, -82), new Vector2(600, 34), 22, t.Blurb, on ? Color.white : Soft, TextAnchor.MiddleLeft, FontStyle.Normal);
                Label(card, new Vector2(0f, 1f), new Vector2(30 + 300, -138), new Vector2(600, 40), 22, ModLine(t.Mods), Color.white, TextAnchor.MiddleLeft);
                string id = t.Id;
                Clickable(card, () => { CareerBody.Pick(_draft, id); ShowBody(); });
            }

            PreviewCard(p, new Vector2(220, -575), new Vector2(440, 640), true);

            // fine-tune: height and weight
            var (h0, h1) = CareerBody.HeightRange(_draft.Pos); var (w0, w1) = CareerBody.WeightRange(_draft.Pos);
            Stepper(p, new Vector2(700, -320), "HEIGHT  " + CareerBody.HeightText(h0) + " – " + CareerBody.HeightText(h1), CareerBody.HeightText(_draft.Height),
                d => { CareerBody.SetHeight(_draft, _draft.Height + d); ShowBody(); }, 420);
            Stepper(p, new Vector2(700, -470), "WEIGHT  " + w0 + " – " + w1 + " LB", _draft.Weight + " LB",
                d => { CareerBody.SetWeight(_draft, _draft.Weight + d * 5); ShowBody(); }, 420);

            var fx = Img(p, "Effects", _round, Panel);
            UiKit.Place(fx, new Vector2(0.5f, 1f), new Vector2(700, -715), new Vector2(420, 330));
            Label(fx, new Vector2(0.5f, 1f), new Vector2(0, -32), new Vector2(380, 32), 24, "WHAT YOUR BODY DOES", Gold, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            var mods = CareerBody.Mods(_draft);
            int row = 0;
            foreach (var k in CareerRules.KeyRatings(_draft.Pos))
            {
                if (!mods.TryGetValue(k, out var v)) continue;
                if (row >= 6) break;
                float y = -76 - row++ * 36;
                Label(fx, new Vector2(0f, 1f), new Vector2(30 + 130, y), new Vector2(260, 32), 22, RatingName(k), Color.white, TextAnchor.MiddleLeft);
                Label(fx, new Vector2(1f, 1f), new Vector2(-30 - 50, y), new Vector2(100, 32), 26, (v > 0 ? "+" : "") + v, v > 0 ? Up : Down, TextAnchor.MiddleRight, FontStyle.BoldAndItalic);
            }
            if (row == 0) Label(fx, new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(380, 60), 22, "NO CHANGE: AN EVEN BUILD", Soft);
            Label(fx, new Vector2(0.5f, 0f), new Vector2(0, 36), new Vector2(380, 56), 20, "HEAVIER: STRONGER BUT SLOWER\nTALLER: JUMPS HIGHER, LESS AGILE", Soft);

            NavButtons(p, ShowCreate, "NEXT: SKILLS", ShowSkills);
        }

        static string ModLine((Rating R, int By)[] mods)
        {
            var parts = new List<string>();
            foreach (var (r, by) in mods)
                parts.Add("<color=" + (by > 0 ? "#73EB8C" : "#FF7A6B") + ">" + (by > 0 ? "+" : "−") + Math.Abs(by) + " " + Short3(r) + "</color>");
            return string.Join("   ", parts);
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
            var p = NewPage();
            int left = CareerBody.CreatePoints - Spent();
            CreateHead(p, 3, "SHAPE YOUR GAME", "SPEND " + CareerBody.CreatePoints + " STARTING POINTS  ·  UP TO +" + CareerBody.CreateMax + " ON ONE RATING  ·  MAX " + CareerRules.Tiers[0].Cap);

            PreviewCard(p, new Vector2(-600, -575), new Vector2(440, 640), true);

            var box = Img(p, "Skills", _round, Panel);
            UiKit.Place(box, new Vector2(0.5f, 1f), new Vector2(250, -575), new Vector2(1100, 650));
            // points left, big, and the overall it makes
            var chip = Img(box, "Left", _slant, left > 0 ? Gold : new Color(0.2f, 0.26f, 0.36f, 0.95f));
            UiKit.Place(chip, new Vector2(0f, 1f), new Vector2(190, -52), new Vector2(300, 70));
            Label(chip, new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(270, 60), 32, left + (left == 1 ? " POINT LEFT" : " POINTS LEFT"), left > 0 ? Ink : Soft, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic)
                .GetComponent<Shadow>().enabled = left <= 0;
            int ovr = CareerBody.Overall(_draft, _spend);
            Label(box, new Vector2(1f, 1f), new Vector2(-150, -52), new Vector2(240, 64), 50, ovr.ToString(), Color.white, TextAnchor.MiddleRight, FontStyle.BoldAndItalic);
            Label(box, new Vector2(1f, 1f), new Vector2(-300, -52), new Vector2(140, 30), 22, "OVERALL", Gold, TextAnchor.MiddleRight);
            Button(box, new Vector2(0.5f, 1f), new Vector2(-110, -52), new Vector2(160, 60), "AUTO", 26, Sel, () => { _spend.Clear(); foreach (var kv in CareerBody.AutoSpend(_draft)) _spend[kv.Key] = kv.Value; ShowSkills(); });
            Button(box, new Vector2(0.5f, 1f), new Vector2(60, -52), new Vector2(160, 60), "RESET", 26, Btn, () => { _spend.Clear(); ShowSkills(); });

            var keys = CareerRules.KeyRatings(_draft.Pos);
            var mods = CareerBody.Mods(_draft);
            int cap = CareerRules.Tiers[0].Cap;
            float rowH = Mathf.Min(66, 520f / keys.Length);
            for (int i = 0; i < keys.Length; i++)
            {
                var k = keys[i];
                int mod = mods.TryGetValue(k, out var m) ? m : 0, add = SpentOn(k), baseV = 70 + mod, v = baseV + add;
                float y = -122 - i * rowH;
                if (i % 2 == 0) { var band = Img(box, "Band", _round, new Color(1, 1, 1, 0.04f)); UiKit.Place(band, new Vector2(0.5f, 1f), new Vector2(0, y), new Vector2(1070, rowH - 4)); }
                Label(box, new Vector2(0f, 1f), new Vector2(40 + 140, y), new Vector2(280, rowH - 8), 26, RatingName(k), Color.white, TextAnchor.MiddleLeft);
                if (mod != 0) Label(box, new Vector2(0f, 1f), new Vector2(340, y), new Vector2(80, rowH - 8), 20, (mod > 0 ? "+" : "−") + Math.Abs(mod) + " BODY", mod > 0 ? Up : Down, TextAnchor.MiddleCenter);
                // the bar: 55..85, your base in blue-green, the points you add in gold
                var track = Img(box, "Track", _round, new Color(1, 1, 1, 0.08f)); UiKit.Place(track, new Vector2(0f, 1f), new Vector2(400 + 190, y), new Vector2(380, 14));
                float fb = Mathf.InverseLerp(55, 85, baseV), fv = Mathf.InverseLerp(55, 85, v);
                var fill = Img(track, "Base", _round, Color.Lerp(new Color(0.9f, 0.55f, 0.2f), new Color(0.3f, 0.75f, 0.95f), fb));
                fill.anchorMin = new Vector2(0, 0); fill.anchorMax = new Vector2(fb, 1); fill.offsetMin = fill.offsetMax = Vector2.zero;
                if (add > 0)
                {
                    var gold = Img(track, "Add", _round, Gold);
                    gold.anchorMin = new Vector2(fb, 0); gold.anchorMax = new Vector2(fv, 1); gold.offsetMin = gold.offsetMax = Vector2.zero;
                }
                Label(box, new Vector2(0f, 1f), new Vector2(850, y), new Vector2(110, rowH - 8), 34, v.ToString(), add > 0 ? Gold : Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
                bool canAdd = left > 0 && add < CareerBody.CreateMax && v < cap, canSub = add > 0;
                Button(box, new Vector2(0f, 1f), new Vector2(950, y), new Vector2(74, rowH - 10), "–", 40, canSub ? Btn : new Color(0.1f, 0.12f, 0.17f, 0.5f),
                    () => { if (SpentOn(k) > 0) { _spend[k] = SpentOn(k) - 1; ShowSkills(); } }, canSub ? Color.white : new Color(1, 1, 1, 0.3f), _round);
                Button(box, new Vector2(0f, 1f), new Vector2(1036, y), new Vector2(74, rowH - 10), "+", 40, canAdd ? Sel : new Color(0.1f, 0.12f, 0.17f, 0.5f),
                    () => { if (CareerBody.CreatePoints - Spent() > 0 && SpentOn(k) < CareerBody.CreateMax && 70 + CareerBody.Mod(_draft, k) + SpentOn(k) < cap) { _spend[k] = SpentOn(k) + 1; ShowSkills(); } },
                    canAdd ? Color.white : new Color(1, 1, 1, 0.3f), _round);
            }
            if (left > 0) Label(box, new Vector2(0.5f, 0f), new Vector2(0, 26), new Vector2(1000, 28), 20, "POINTS YOU DON'T SPEND ARE SPREAD FOR YOU (THE AUTO PLAN)", Soft);
            else Label(box, new Vector2(0.5f, 0f), new Vector2(0, 26), new Vector2(1000, 28), 20, "YOUR GAMES AND PRACTICE EARN MORE POINTS ALL CAREER", Soft);

            NavButtons(p, ShowBody, "NEXT: ROOKIE CARD", ShowCard);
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
            var p = NewPage();
            CreateHead(p, 4, "YOUR ROOKIE CARD", "THIS IS WHERE IT STARTS: " + CareerRules.Tiers[0].Name.ToUpperInvariant() + ", SEASON 1");

            PreviewCard(p, new Vector2(-420, -575), new Vector2(500, 680), true);

            var info = Img(p, "Info", _round, Panel);
            UiKit.Place(info, new Vector2(0.5f, 1f), new Vector2(380, -560), new Vector2(980, 610));
            var edge = Img(info, "Edge", _round, Gold); UiKit.Place(edge, new Vector2(0.5f, 1f), new Vector2(0, -3), new Vector2(980, 6));
            Label(info, new Vector2(0f, 1f), new Vector2(40 + 330, -70), new Vector2(660, 80), 64, (_draft.First + " " + _draft.Last).ToUpperInvariant(), Color.white, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            var body = CareerBody.TypeOf(_draft);
            Label(info, new Vector2(0f, 1f), new Vector2(40 + 330, -130), new Vector2(660, 34), 26,
                "#" + _draft.Number + "  ·  " + PosNames[(int)_draft.Pos] + "  ·  " + body.Name, Gold, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            Label(info, new Vector2(0f, 1f), new Vector2(40 + 330, -172), new Vector2(660, 30), 24,
                CareerBody.HeightText(_draft.Height) + "  ·  " + _draft.Weight + " LB  ·  " + (_draft.Hometown ?? "").ToUpperInvariant(), Soft, TextAnchor.MiddleLeft);
            // overall, in a gold badge
            var badge = Img(info, "Ovr", _circle, Gold); UiKit.Place(badge, new Vector2(1f, 1f), new Vector2(-120, -110), new Vector2(150, 150));
            Label(badge, new Vector2(0.5f, 0.5f), new Vector2(0, 14), new Vector2(140, 80), 70, CareerBody.Overall(_draft, _spend).ToString(), Ink, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic).GetComponent<Shadow>().enabled = false;
            Label(badge, new Vector2(0.5f, 0.5f), new Vector2(0, -40), new Vector2(140, 24), 20, "OVERALL", Ink).GetComponent<Shadow>().enabled = false;

            // every rating, two columns
            var pts = CareerBody.StartPts(_draft, _spend);
            var keys = CareerRules.KeyRatings(_draft.Pos);
            for (int i = 0; i < keys.Length; i++)
            {
                int col = i % 2, row = i / 2;
                int v = 70 + pts[keys[i]];
                float x = 40 + col * 460, y = -240 - row * 62;
                Label(info, new Vector2(0f, 1f), new Vector2(x + 140, y), new Vector2(280, 40), 24, RatingName(keys[i]), Color.white, TextAnchor.MiddleLeft);
                var track = Img(info, "Track", _round, new Color(1, 1, 1, 0.08f)); UiKit.Place(track, new Vector2(0f, 1f), new Vector2(x + 140, y - 26), new Vector2(280, 8));
                float f = Mathf.InverseLerp(55, 85, v);
                var fill = Img(track, "Fill", _round, Color.Lerp(new Color(0.9f, 0.55f, 0.2f), new Color(0.3f, 0.85f, 0.45f), f));
                fill.anchorMin = new Vector2(0, 0); fill.anchorMax = new Vector2(f, 1); fill.offsetMin = fill.offsetMax = Vector2.zero;
                Label(info, new Vector2(0f, 1f), new Vector2(x + 340, y - 6), new Vector2(100, 48), 36, v.ToString(), Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            }
            var s = Dream;
            Label(info, new Vector2(0.5f, 0f), new Vector2(0, 34), new Vector2(920, 30), 22, "THE DREAM: SUIT UP FOR THE " + (s.City + " " + s.Name).ToUpperInvariant(), Soft);

            Button(p, new Vector2(0f, 0f), new Vector2(230, 72), new Vector2(300, 84), "BACK", 38, Btn, ShowSkills);
            Button(p, new Vector2(1f, 0f), new Vector2(-330, 82), new Vector2(560, 112), "START CAREER", 56, Gold, StartCareer, Ink);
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
            DropPreview();
            ShowHub();
        }

        /// <summary>Redraw the profile step (tests and captures).</summary>
        public void ShowCreate_ForTests() => ShowCreate();

        /// <summary>Type a name for the tests (as if typed on the keyboard).</summary>
        public void SetName(string first, string last) { EnsureDraft(); _draft.First = first; _draft.Last = last; }

        /// <summary>Pick a body type by its index (0-2) for the tests.</summary>
        public void PickBody(int i) { EnsureDraft(); SyncBody(); CareerBody.Pick(_draft, CareerBody.Types(_draft.Pos)[Mathf.Clamp(i, 0, 2)].Id); ShowBody(); }

        // ------------------------------------------------------------------ pieces

        /// <summary>The step bar across the top, then the page title.</summary>
        void CreateHead(RectTransform p, int step, string title, string sub)
        {
            for (int i = 0; i < StepNames.Length; i++)
            {
                int k = i;
                bool on = i == step, done = i < step;
                var chip = Img(p, "Step" + i, _slant, on ? Gold : done ? new Color(0.14f, 0.24f, 0.45f, 0.95f) : new Color(0.06f, 0.075f, 0.12f, 0.95f));
                UiKit.Place(chip, new Vector2(0.5f, 1f), new Vector2(-560 + i * 280, -46), new Vector2(270, 48));
                var t = Label(chip, new Vector2(0.5f, 0.5f), new Vector2(0, 1), new Vector2(250, 40), 22, (i + 1) + "  " + StepNames[i],
                    on ? Ink : done ? Gold : new Color(Soft.r, Soft.g, Soft.b, 0.6f), TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
                if (on) t.GetComponent<Shadow>().enabled = false;
                if (done) Clickable(chip, () => GoStep(k));
            }
            Label(p, new Vector2(0.5f, 1f), new Vector2(0, -128), new Vector2(1400, 90), 76, title, Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            var bar = Img(p, "TitleBar", _slant, Gold); UiKit.Place(bar, new Vector2(0.5f, 1f), new Vector2(0, -178), new Vector2(420, 9));
            Label(p, new Vector2(0.5f, 1f), new Vector2(0, -208), new Vector2(1600, 32), 24, sub, Soft, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
        }

        void GoStep(int k)
        {
            switch (k)
            {
                case 0: _posChosen = false; ShowPosition(); break;
                case 1: ShowCreate(); break;
                case 2: ShowBody(); break;
                case 3: ShowSkills(); break;
                default: ShowCard(); break;
            }
        }

        void NavButtons(RectTransform p, Action back, string next, Action go)
        {
            Button(p, new Vector2(0f, 0f), new Vector2(230, 72), new Vector2(300, 84), "BACK", 38, Btn, back);
            Button(p, new Vector2(1f, 0f), new Vector2(-330, 78), new Vector2(560, 100), next, 40, Gold, go, Ink);
        }

        /// <summary>A text box with its label; tapping it opens the keyboard. Keeps the page (no redraw while typing).</summary>
        void NameField(RectTransform p, Vector2 pos, float w, string label, string value, Action<string> changed)
        {
            Label(p, new Vector2(0.5f, 1f), pos + new Vector2(0, 50), new Vector2(w, 32), 24, label, Gold);
            var box = Img(p, label, _round, new Color(0.02f, 0.03f, 0.06f, 0.96f)); UiKit.Place(box, new Vector2(0.5f, 1f), pos, new Vector2(w, 76));
            box.GetComponent<Image>().raycastTarget = true;
            var line = Img(box, "Underline", _round, new Color(Gold.r, Gold.g, Gold.b, 0.85f)); UiKit.Place(line, new Vector2(0.5f, 0f), new Vector2(0, 4), new Vector2(w - 40, 4));
            var textGo = new GameObject("Text", typeof(RectTransform));
            textGo.transform.SetParent(box, false);
            UiKit.Fill(textGo.GetComponent<RectTransform>(), 20, 6, 20, 6);   // the holder fills the box (UiKit.Label fills its holder)
            var text = UiKit.Label(textGo.GetComponent<RectTransform>(), "", 40, Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            text.resizeTextForBestFit = false; text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            var phGo = new GameObject("Placeholder", typeof(RectTransform));
            phGo.transform.SetParent(box, false);
            UiKit.Fill(phGo.GetComponent<RectTransform>(), 20, 6, 20, 6);
            var ph = UiKit.Label(phGo.GetComponent<RectTransform>(), "TAP TO TYPE", 30, new Color(Soft.r, Soft.g, Soft.b, 0.45f), TextAnchor.MiddleCenter, FontStyle.Italic);
            var input = box.gameObject.AddComponent<InputField>();
            input.textComponent = text; input.placeholder = ph;
            input.characterLimit = 14;
            input.contentType = InputField.ContentType.Name;   // letters, capitalised; the phone keyboard shows names
            input.lineType = InputField.LineType.SingleLine;
            input.caretColor = Gold; input.customCaretColor = true;
            input.selectionColor = new Color(0.25f, 0.5f, 1f, 0.5f);
            input.text = value;
            input.onValueChanged.AddListener(v => changed(v));
            input.onEndEdit.AddListener(v => { changed(v.Trim()); });
        }

        void RefreshCardName()
        {
            if (_cardName != null) _cardName.text = ((_draft.First ?? "") + " " + (_draft.Last ?? "")).Trim().ToUpperInvariant();
        }

        /// <summary>
        /// The player card: your dream team's colors, its logo behind you, the 3D model (drag to spin), and a name plate
        /// with your number; with <paramref name="body"/> the plate also gives height, weight and the body type.
        /// </summary>
        void PreviewCard(RectTransform p, Vector2 pos, Vector2 size, bool body)
        {
            var s = Dream;
            Color prim = LogoPainter.C(s.Primary), sec = LogoPainter.C(s.Secondary);
            var frame = Img(p, "CardFrame", _round, Gold); UiKit.Place(frame, new Vector2(0.5f, 1f), pos, size + new Vector2(10, 10));
            var card = Img(frame, "Card", _round, Color.Lerp(prim, Color.black, 0.45f)); UiKit.Place(card, new Vector2(0.5f, 0.5f), Vector2.zero, size);
            // a light from above and the team's second color low down
            var glow = Img(card, "Glow", FadeUp, new Color(1f, 1f, 1f, 0.16f)); UiKit.Place(glow, new Vector2(0.5f, 1f), new Vector2(0, -size.y * 0.25f), new Vector2(size.x - 16, size.y * 0.5f));
            var low = Img(card, "Low", FadeDown, new Color(sec.r, sec.g, sec.b, 0.28f)); UiKit.Place(low, new Vector2(0.5f, 0f), new Vector2(0, size.y * 0.22f), new Vector2(size.x - 16, size.y * 0.44f));
            var mark = Img(card, "Logo", LogoPainter.Sprite(s, 256), new Color(1, 1, 1, 0.14f)); UiKit.Place(mark, new Vector2(0.5f, 1f), new Vector2(0, -size.y * 0.36f), new Vector2(size.x * 0.86f, size.x * 0.86f));
            mark.GetComponent<Image>().preserveAspect = true;
            // the model
            if (_preview == null) _preview = PlayerPreview.Create(transform);
            _preview.Show(_draft, s);
            var holder = new GameObject("Model", typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(card, false);
            UiKit.Place(holder, new Vector2(0.5f, 1f), new Vector2(0, -size.y * 0.42f), new Vector2(size.x, size.x * 4f / 3f));
            _preview.View(holder, new Vector2(size.x, size.x * 4f / 3f));
            // the name plate
            float plateH = body ? 150 : 128;
            var plate = Img(card, "Plate", FadeDown, new Color(0.01f, 0.015f, 0.03f, 0.97f));
            UiKit.Place(plate, new Vector2(0.5f, 0f), new Vector2(0, plateH * 0.5f + 6), new Vector2(size.x - 16, plateH + 50));
            _cardNumber = Label(card, new Vector2(0f, 0f), new Vector2(26 + 70, plateH * 0.5f + 8), new Vector2(140, 100), 82, _draft.Number.ToString(), Gold, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            _cardName = Label(card, new Vector2(0f, 0f), new Vector2(170 + (size.x - 200) * 0.5f, plateH * 0.5f + 30), new Vector2(size.x - 200, 50), 38, "", Color.white, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            RefreshCardName();
            string tag = body ? _draft.Pos + "  ·  " + CareerBody.HeightText(_draft.Height) + "  ·  " + _draft.Weight + " LB" : _draft.Pos + "  ·  " + (_draft.Hometown ?? "").ToUpperInvariant();
            Label(card, new Vector2(0f, 0f), new Vector2(170 + (size.x - 200) * 0.5f, plateH * 0.5f - 12), new Vector2(size.x - 200, 32), 22, tag, Soft, TextAnchor.MiddleLeft);
            if (body) Label(card, new Vector2(0f, 0f), new Vector2(170 + (size.x - 200) * 0.5f, plateH * 0.5f - 46), new Vector2(size.x - 200, 28), 20, CareerBody.TypeOf(_draft).Name, Gold, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            var tl = Img(card, "TeamLogo", LogoPainter.Sprite(s, 128), Color.white); UiKit.Place(tl, new Vector2(1f, 1f), new Vector2(-48, -48), new Vector2(68, 68));
            tl.GetComponent<Image>().preserveAspect = true;
            Label(card, new Vector2(0f, 1f), new Vector2(26 + 110, -44), new Vector2(220, 30), 20, "DRAG TO TURN", new Color(1, 1, 1, 0.45f), TextAnchor.MiddleLeft);
        }

        void DropPreview()
        {
            if (_preview != null) Destroy(_preview.gameObject);
            _preview = null; _cardName = null; _cardNumber = null;
        }

        void OnDestroy() => DropPreview();
    }
}
