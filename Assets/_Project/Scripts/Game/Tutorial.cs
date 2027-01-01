using System;
using FootballGame.Sim.Matches;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game
{
    /// <summary>
    /// The tutorial (Chris, Dec 21: "there needs to be a tutorial in the game"): four short lessons played on the real
    /// field with the real controls, one move at a time. Each lesson is a practice drill with no rep limit; a coach card
    /// says what to do next, rings the button that does it, and ticks the step off the moment you do it. When every
    /// step is done the lesson ends. Lessons done are kept on the phone.
    /// </summary>
    public static class Tutorial
    {
        /// <summary>What the coach can see this frame.</summary>
        public struct Probe
        {
            public Match M;
            public ControlPresses Presses;
            public ControlMode Mode;
            public bool Turbo, ViewHeld, KickAiming;
            /// <summary>Good reps since the step began (field goals made in the kicking lesson).</summary>
            public int GoodSinceStep;
            /// <summary>Seconds the current condition has held (sprinting, for the sprint steps).</summary>
            public float Held;
        }

        public sealed class Step
        {
            public string Head, Text;
            /// <summary>Buttons to ring while this step is up (MatchControls keys).</summary>
            public string[] Ring;
            /// <summary>What to say and ring instead with Settings > Defense flicks on (null: the same).</summary>
            public string FlickText; public string[] FlickRing;
            public string TextNow => FlickText != null && Controls.ControlSettings.DefenseFlicks ? FlickText : Text;
            public string[] RingNow => FlickRing != null && Controls.ControlSettings.DefenseFlicks ? FlickRing : Ring;
            /// <summary>True on the frame the step is done.</summary>
            public Func<Probe, bool> Done;
            /// <summary>A condition that has to hold for a moment (sprinting): seconds, with <see cref="Hold"/>.</summary>
            public float HoldSecs;
            public Func<Probe, bool> Hold;
        }

        public sealed class Lesson
        {
            public string Name, Blurb;
            /// <summary>What to do in the playbook, which covers the coach card: the title of its page says it instead.</summary>
            public string Pick;
            public DrillKind Kind;
            public double Los;
            public Step[] Steps;
        }

        // the back (or the receiver after the catch) with the ball: not the quarterback before the handoff
        static bool Carrying(Probe p) => p.Mode == ControlMode.Carrier;

        public static readonly Lesson[] Lessons =
        {
            new Lesson
            {
                Name = "PASSING", Pick = "PICK ANY PLAY", Blurb = "SNAP IT, THROW IT,\nCATCH IT AND RUN", Kind = DrillKind.Pass, Los = 35,
                Steps = new[]
                {
                    new Step { Head = "SNAP THE BALL", Text = "Pick any play from the playbook, then tap SNAP to start it.", Ring = new[] { "snap" },
                               Done = p => p.M.Phase == Phase.Live },
                    new Step { Head = "THROW IT", Text = "Tap a numbered button to throw a soft, lofted pass. Each button's shape matches the marker over a receiver.", Ring = new[] { "t1", "t2", "t3" },
                               Done = p => p.Mode == ControlMode.Quarterback && (p.Presses.Pass1 || p.Presses.Pass2 || p.Presses.Pass3) && !p.Presses.PassBullet },
                    new Step { Head = "MAKE THE CATCH", Text = "While the ball's in the air you're the receiver: tap HIGH POINT, SECURE or IN STRIDE to choose how to catch it.", Ring = new[] { "high", "secure", "stride" },
                               Done = p => p.Mode == ControlMode.Receiver && p.Presses.Catch > 0 },
                    new Step { Head = "RUN AFTER THE CATCH", Text = "Steer with your left thumb. Push the stick past the orange ring to sprint (or hold TURBO with Classic controls).", Ring = new[] { "turbo", "stick" },
                               HoldSecs = 0.5f, Hold = p => Carrying(p) && p.Turbo, Done = p => false },
                    new Step { Head = "THROW A BULLET", Text = "Touch and hold a numbered button, then let go. The longer you hold, the harder it goes: it beats a close defender, but an open man may drop it.", Ring = new[] { "t1", "t2", "t3" },
                               Done = p => p.Mode == ControlMode.Quarterback && p.Presses.PassBullet },
                    new Step { Head = "PLACE THE PASS", Text = "Slide your thumb off a numbered button to put the ball away from the defender: up if he's trailing, down toward you if he's deeper. The ring shows where it lands: green is open, red is covered.", Ring = new[] { "t1", "t2", "t3" },
                               Done = p => p.Mode == ControlMode.Quarterback && (p.Presses.Pass1 || p.Presses.Pass2 || p.Presses.Pass3) && Mathf.Abs(p.Presses.AimX) + Mathf.Abs(p.Presses.AimZ) > 0.6f },
                }
            },
            new Lesson
            {
                Name = "RUNNING", Pick = "PICK A RUN PLAY", Blurb = "HIT THE HOLE AND\nMAKE THEM MISS", Kind = DrillKind.Run, Los = 35,
                Steps = new[]
                {
                    new Step { Head = "TAKE THE HANDOFF", Text = "Pick a run play and tap SNAP. The quarterback hands it to your back and you take over.", Ring = new[] { "snap" },
                               Done = Carrying },
                    new Step { Head = "SPRINT", Text = "Push the stick past the orange ring to sprint (or hold TURBO with Classic controls). Sprinting tires him out, so pick your moment.", Ring = new[] { "turbo", "stick" },
                               HoldSecs = 0.5f, Hold = p => Carrying(p) && p.Turbo, Done = p => false },
                    new Step { Head = "JUKE", Text = "Tap JUKE, or swipe left or right on the right side, to cut past a tackler.", Ring = new[] { "juke" },
                               Done = p => Carrying(p) && p.Presses.Action },
                    new Step { Head = "SPIN", Text = "Tap SPIN to spin out of a tackler's arms.", Ring = new[] { "spin" },
                               Done = p => Carrying(p) && p.Presses.Spin },
                    new Step { Head = "STIFF ARM", Text = "Tap STIFF ARM, or swipe up, to shove a tackler away.", Ring = new[] { "stiff" },
                               Done = p => Carrying(p) && p.Presses.StiffArm },
                    new Step { Head = "DIVE FOR IT", Text = "Tap DIVE to stretch for extra yards, the first down or the goal line. You go down where you land.", Ring = new[] { "dive" },
                               Done = p => Carrying(p) && p.Presses.Dive },
                }
            },
            new Lesson
            {
                Name = "DEFENSE", Pick = "PICK ANY DEFENSE", Blurb = "PICK YOUR MAN,\nREAD IT, BRING HIM DOWN", Kind = DrillKind.Tackle, Los = 35,
                Steps = new[]
                {
                    new Step { Head = "PICK YOUR MAN", Text = "Pick any defense, then tap any defender on the field to play him (SWITCH works too). The stick moves him before the snap. The ring shows who you are.", Ring = new[] { "switch" },
                               Done = p => p.M.Phase == Phase.PreSnap && (p.Presses.Select > 0 || p.Presses.Switch) },
                    new Step { Head = "READ THE OFFENSE", Text = "Hold ZOOM OUT to see the whole field and every defender's job. The game waits. Let go to get back to the play.", Ring = new[] { "view" },
                               Done = p => p.ViewHeld },
                    new Step { Head = "SWITCH ON THE RUN", Text = "Let the play start, then tap SWITCH to jump to the defender closest to the ball.", Ring = new[] { "switch" },
                               Done = p => p.M.Phase == Phase.Live && p.Mode == ControlMode.Defense && p.Presses.Switch },
                    new Step { Head = "MAKE THE TACKLE", Text = "Run at the ball carrier and tap TACKLE when you're close. Let go of the stick and he plays his assignment.", Ring = new[] { "tackle" },
                               Done = p => p.Mode == ControlMode.Defense && p.Presses.Action && !p.Presses.HitStick },
                    new Step { Head = "BIG HIT", Text = "Flick up off TACKLE (or swipe up) for a big hit. It can jar the ball loose, but you miss more often.", Ring = new[] { "tackle" },
                               Done = p => p.Mode == ControlMode.Defense && p.Presses.HitStick },
                    new Step { Head = "DIVE TACKLE", Text = "From a few yards away, tap DIVE to lay out at the runner. Miss and you're on the turf.", Ring = new[] { "dive" },
                               FlickText = "From a few yards away, flick down off TACKLE to lay out at the runner. Miss and you're on the turf.", FlickRing = new[] { "tackle" },
                               Done = p => p.Mode == ControlMode.Defense && p.Presses.Dive },
                }
            },
            new Lesson
            {
                Name = "KICKING", Pick = "PICK FIELD GOAL", Blurb = "POWER, AIM AND\nSPLIT THE UPRIGHTS", Kind = DrillKind.Kick, Los = 82,
                Steps = new[]
                {
                    new Step { Head = "SET THE POWER", Text = "Pick FIELD GOAL, then put your thumb on KICK and pull back the way the arrow points. The further you pull, the harder the kick.", Ring = new[] { "kick" },
                               Done = p => p.KickAiming },
                    new Step { Head = "AIM AND KICK", Text = "While you hold it, slide left or right to aim at the posts, then let go. (A quick tap kicks it for you.)", Ring = new[] { "kick" },
                               Done = p => p.Presses.KickGo || (p.Mode == ControlMode.Kick && p.Presses.Snap) },
                    new Step { Head = "SPLIT THE UPRIGHTS", Text = "Make one. A strong pull is best, not all the way back: watch where the marker says it will land.", Ring = new[] { "kick" },
                               Done = p => p.GoodSinceStep > 0 },
                }
            },
        };

        static Lesson Short(int of, string blurb, params int[] steps) =>
            new Lesson { Name = Lessons[of].Name, Blurb = blurb, Pick = Lessons[of].Pick, Kind = Lessons[of].Kind, Los = Lessons[of].Los, Steps = Array.ConvertAll(steps, i => Lessons[of].Steps[i]) };

        /// <summary>
        /// The same moves, only the ones a first match needs: a new owner plays these with the new team before its first
        /// match (My Team). Their numbers follow on from <see cref="Lessons"/>.
        /// </summary>
        public static readonly Lesson[] TeamLessons =
        {
            Short(0, "Snap it, throw it, catch it and run", 0, 1, 2, 3),
            Short(1, "Take the handoff, sprint and juke", 0, 1, 2),
            Short(2, "Pick your man, switch and tackle", 0, 2, 3),
        };

        public static int Total => Lessons.Length + TeamLessons.Length;
        public static bool IsTeam(int lesson) => lesson >= Lessons.Length;
        static Lesson[] SetOf(int lesson) => IsTeam(lesson) ? TeamLessons : Lessons;
        /// <summary>Where a lesson stands in its set, from 0.</summary>
        public static int Place(int lesson) => IsTeam(lesson) ? lesson - Lessons.Length : lesson;
        public static int CountIn(int lesson) => SetOf(lesson).Length;
        public static Lesson Get(int lesson) => SetOf(lesson)[Place(lesson)];

        const string DoneKey = "fg.tutorial.done.", OfferedKey = "fg.tutorial.offered";
        public static bool IsDone(int lesson) => PlayerPrefs.GetInt(DoneKey + lesson, 0) == 1;
        public static void MarkDone(int lesson) { PlayerPrefs.SetInt(DoneKey + lesson, 1); PlayerPrefs.Save(); }
        public static bool AnyDone { get { for (int i = 0; i < Lessons.Length; i++) if (IsDone(i)) return true; return false; } }
        /// <summary>The title screen offers the tutorial once, on the first launch.</summary>
        public static bool Offered { get => PlayerPrefs.GetInt(OfferedKey, 0) == 1; set { PlayerPrefs.SetInt(OfferedKey, value ? 1 : 0); PlayerPrefs.Save(); } }

        /// <summary>Starts a lesson: the scene reloads into it (MatchRunner reads <see cref="GameSetup.Tutorial"/>).</summary>
        public static void Begin(int lesson, int home, int away)
        {
            GameSetup.Home = home; GameSetup.Away = away;
            GameSetup.Started = true; GameSetup.Career = false; GameSetup.Drill = false; GameSetup.Online = false;
            GameSetup.Practice = -1; GameSetup.Resume = false;
            GameSetup.Tutorial = Mathf.Clamp(lesson, 0, Total - 1);
            LoadingScreen.Load(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        }
    }

    /// <summary>
    /// The coach card on the field during a tutorial lesson: top left, the lesson and its step, what to do, a dot per
    /// step, a ring pulsing around the button to use, and NICE! when a step is done.
    /// </summary>
    public sealed class TutorialCoach : MonoBehaviour
    {
        static readonly Color Gold = new Color(1f, 0.8f, 0.18f);
        static readonly Color Green = new Color(0.3f, 0.9f, 0.45f);
        static readonly Color Panel = new Color(0.035f, 0.05f, 0.09f, 0.94f);
        static readonly Color Soft = new Color(0.78f, 0.84f, 0.95f);

        public int LessonIndex;
        public Tutorial.Lesson Lesson;
        public int StepIndex { get; private set; }
        public bool Complete { get; private set; }
        /// <summary>True while something else has the screen (menus, the pause menu, the opening shot).</summary>
        public Func<bool> Hidden;
        /// <summary>Called once when the last step is done.</summary>
        public Action OnComplete;

        Match _m;
        MatchControls _ctl;
        Canvas _canvas;
        RectTransform _root, _panel, _doneFlash;
        readonly RectTransform[] _rings = new RectTransform[3];
        Text _head, _text, _count;
        Image[] _dots;
        Graphic _edge;
        int _goodAtStep;
        bool _rebase;
        float _held, _flashT, _t;
        string _flashText;

        public void Init(int lesson, Match m, MatchControls ctl)
        {
            LessonIndex = lesson; Lesson = Tutorial.Get(lesson); _m = m; _ctl = ctl;
            _goodAtStep = m.Drill != null ? m.Drill.Good : 0;
            Build();
            ShowStep();
        }

        public Tutorial.Step Current => Complete ? null : Lesson.Steps[StepIndex];

        /// <summary>Under the playbook's title: the lesson, and the move that comes once a play is picked.</summary>
        public string NextUp => $"Lesson {Tutorial.Place(LessonIndex) + 1} of {Tutorial.CountIn(LessonIndex)}. Next: {Menu.MenuWords.Inside(Lesson.Steps[StepIndex].Head)}.";

        /// <summary>Feeds the coach what the player did since the last frame's read.</summary>
        public void Observe(ControlPresses presses)
        {
            if (Complete || _m == null) return;
            if (_rebase && _m.Phase != Phase.Live && _m.Phase != Phase.PreSnap) { _rebase = false; if (_m.Drill != null) _goodAtStep = _m.Drill.Good; }
            var s = Current;
            var p = new Tutorial.Probe
            {
                M = _m, Presses = presses, Mode = _ctl.Mode, Turbo = _ctl.Turbo, ViewHeld = _ctl.ViewHeld, KickAiming = _ctl.KickAiming,
                GoodSinceStep = _m.Drill != null ? _m.Drill.Good - _goodAtStep : 0,
            };
            bool done = s.Done(p);
            if (!done && s.Hold != null)
            {
                _held = s.Hold(p) ? _held + Time.deltaTime : 0f;
                done = _held >= s.HoldSecs;
            }
            if (done) Advance(false);
        }

        /// <summary>Moves on: the step is done (or skipped).</summary>
        public void Advance(bool skipped)
        {
            if (Complete) return;
            _flashText = skipped ? "SKIPPED" : StepIndex == Lesson.Steps.Length - 1 ? "LESSON COMPLETE!" : "NICE!";
            _flashT = 1.3f;
            Haptics.Light();
            StepIndex++;
            _held = 0f;
            _goodAtStep = _m.Drill != null ? _m.Drill.Good : 0;
            // a play under way counts for nothing in the next step: the kick that finished AIM AND KICK is pressed before
            // the snap, so a step that changes pre-snap waits for that play too
            _rebase = _m.Phase == Phase.Live || _m.Phase == Phase.PreSnap;
            if (StepIndex >= Lesson.Steps.Length)
            {
                StepIndex = Lesson.Steps.Length - 1;
                Complete = true;
                Tutorial.MarkDone(LessonIndex);
                OnComplete?.Invoke();
            }
            ShowStep();
        }

        // ------------------------------------------------------------ drawing

        void Build()
        {
            var go = new GameObject("TutorialCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 92;   // over the touch controls (90), so the ring shows around a button
            _root = go.GetComponent<RectTransform>();
            var safe = UiKit.SetupCanvas(go);
            var ring = RingSprite();
            for (int i = 0; i < _rings.Length; i++)
            {
                _rings[i] = UiKit.Img(_root, "Ring" + i, ring, Gold);
                _rings[i].GetComponent<Image>().raycastTarget = false;
                _rings[i].gameObject.SetActive(false);
            }

            _panel = Menu.MenuStyle.Steel(safe, "CoachCard", 20, 3);
            UiKit.Place(_panel, new Vector2(0f, 1f), new Vector2(36, -30), new Vector2(640, 214), new Vector2(0f, 1f));
            _edge = Menu.MenuStyle.Chip(_panel, "Edge", Gold, 0).GetComponent<Graphic>();
            UiKit.Place(_edge.rectTransform, new Vector2(0f, 0.5f), new Vector2(3, 0), new Vector2(8, 170), new Vector2(0f, 0.5f));
            _count = Label(_panel, new Vector2(0f, 1f), new Vector2(30, -12), new Vector2(590, 30), 22, TextAnchor.UpperLeft, Soft, FontStyle.BoldAndItalic);
            _head = Label(_panel, new Vector2(0f, 1f), new Vector2(30, -42), new Vector2(590, 44), 36, TextAnchor.UpperLeft, Gold, FontStyle.BoldAndItalic);
            _text = Label(_panel, new Vector2(0f, 1f), new Vector2(30, -90), new Vector2(590, 92), 26, TextAnchor.UpperLeft, Color.white, FontStyle.Bold);
            _text.resizeTextForBestFit = true; _text.resizeTextMinSize = 18;
            _dots = new Image[Lesson.Steps.Length];
            var circle = UiKit.Circle(32);
            for (int i = 0; i < _dots.Length; i++)
            {
                var d = UiKit.Img(_panel, "Dot" + i, circle, Soft);
                UiKit.Place(d, new Vector2(1f, 1f), new Vector2(-22 - (_dots.Length - 1 - i) * 24, -26), new Vector2(16, 16));
                _dots[i] = d.GetComponent<Image>();
            }
            // SKIP: a step you can't get to happen (or already know) shouldn't hold the lesson up
            var skip = Menu.MenuStyle.Chip(_panel, "Skip", new Color(1f, 1f, 1f, 0.12f));
            UiKit.Place(skip, new Vector2(1f, 0f), new Vector2(-14, 12), new Vector2(150, 44), new Vector2(1f, 0f));
            skip.GetComponent<Graphic>().raycastTarget = true;
            skip.gameObject.AddComponent<Button>().onClick.AddListener(() => Advance(true));
            Label(skip, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(140, 40), 22, TextAnchor.MiddleCenter, Soft, FontStyle.BoldAndItalic).text = "SKIP STEP";
            ((RectTransform)_text.rectTransform.parent).sizeDelta = new Vector2(430, 92);   // clear of SKIP (the label fills its holder)

            _doneFlash = Menu.MenuStyle.Chip(safe, "Nice", new Color(Green.r * 0.6f, Green.g * 0.6f, Green.b * 0.6f, 0.95f), 14);
            UiKit.Place(_doneFlash, new Vector2(0f, 1f), new Vector2(36, -256), new Vector2(360, 60), new Vector2(0f, 1f));
            Label(_doneFlash, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(340, 54), 32, TextAnchor.MiddleCenter, Color.white, FontStyle.BoldAndItalic).name = "NiceText";
            _doneFlash.gameObject.SetActive(false);
        }

        void ShowStep()
        {
            var s = Lesson.Steps[StepIndex];
            _count.text = $"TUTORIAL  ·  LESSON {Tutorial.Place(LessonIndex) + 1} OF {Tutorial.CountIn(LessonIndex)}  ·  {Lesson.Name}";
            if (Complete)
            {
                _head.text = "LESSON COMPLETE!"; _head.color = Green;
                _text.text = "That's every move in this lesson. Finish the play.";
            }
            else
            {
                _head.text = $"{StepIndex + 1}. {s.Head}"; _head.color = Gold;
                _text.text = s.TextNow;
            }
            for (int i = 0; i < _dots.Length; i++)
                _dots[i].color = Complete || i < StepIndex ? Green : i == StepIndex ? Gold : new Color(Soft.r, Soft.g, Soft.b, 0.35f);
        }

        void LateUpdate()
        {
            _t += Time.unscaledDeltaTime;
            bool hide = Hidden != null && Hidden();
            if (_panel.gameObject.activeSelf == hide) _panel.gameObject.SetActive(!hide);
            if (_flashT > 0f)
            {
                _flashT -= Time.unscaledDeltaTime;
                bool on = !hide && _flashT > 0f;
                if (_doneFlash.gameObject.activeSelf != on) _doneFlash.gameObject.SetActive(on);
                if (on)
                {
                    _doneFlash.GetComponentInChildren<Text>().text = _flashText;
                    _doneFlash.localScale = Vector3.one * (1f + Mathf.Max(0f, _flashT - 1.1f) * 1.2f);
                }
            }
            else if (_doneFlash.gameObject.activeSelf) _doneFlash.gameObject.SetActive(false);
            _edge.color = Color.Lerp(Gold, Green, _flashT > 0f ? 1f : 0f);

            // ring the button(s) this step uses, when they're on screen
            var keys = hide || Complete ? null : Current.RingNow;
            int shown = 0;
            if (keys != null && _ctl != null)
                foreach (var k in keys)
                {
                    // the stick has its own ring to push past: that one flashes, because a gold one hid it or the TURBO tag
                    if (k == "stick") { _ctl.TeachTurbo = true; continue; }
                    if (shown >= _rings.Length || !_ctl.ButtonScreenRect(k, out var r)) continue;
                    var ring = _rings[shown++];
                    float scale = _canvas.scaleFactor > 0f ? _canvas.scaleFactor : 1f;
                    // with the flicks on, their words stand around TACKLE: the ring stays between them and the button
                    bool tight = k == "tackle" && Controls.ControlSettings.DefenseFlicks;
                    float pulse = tight ? 1.04f + 0.03f * Mathf.Sin(_t * 6f) : 1.18f + 0.12f * Mathf.Sin(_t * 6f);
                    float size = Mathf.Max(r.width, r.height) / scale * pulse;
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, r.center, null, out var local);
                    UiKit.Place(ring, new Vector2(0.5f, 0.5f), local, new Vector2(size, size));
                    var img = ring.GetComponent<Image>();
                    img.color = new Color(Gold.r, Gold.g, Gold.b, 0.65f + 0.35f * Mathf.Sin(_t * 6f));
                    if (!ring.gameObject.activeSelf) ring.gameObject.SetActive(true);
                }
            for (int i = shown; i < _rings.Length; i++) if (_rings[i].gameObject.activeSelf) _rings[i].gameObject.SetActive(false);
        }

        static Sprite _ring;
        static Sprite RingSprite()
        {
            if (_ring != null) return _ring;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f, outer = n * 0.5f - 1.5f, inner = outer - 9f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    float a = Mathf.Clamp01(outer - d) * Mathf.Clamp01(d - inner);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px); tex.Apply();
            return _ring = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        static Text Label(RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, TextAnchor align, Color color, FontStyle style)
        {
            var holder = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(parent, false);
            UiKit.Place(holder, anchor, pos, size, anchor);
            return Menu.MenuStyle.Dress(UiKit.Label(holder, "", fontSize, color, align, style), style);
        }
    }
}
