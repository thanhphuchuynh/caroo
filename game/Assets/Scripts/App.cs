using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Caro5D.Play;
using Caro5D.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Caro5D.Game
{
    /// <summary>Builds the scene, connects the parts and handles the mouse. The scene file is empty.</summary>
    public sealed partial class App : MonoBehaviour
    {
        /// <summary>The preview covers this much on the right.</summary>
        public const float PreviewInset = 330;

        /// <summary>True on a phone or a tablet: fingers instead of a mouse, and no keys.</summary>
        public static bool IsTouch { get; private set; }

        /// <summary>A cell narrower than this is hard to read, and easy to miss with the mouse, or with a finger.</summary>
        public static float SmallestCell => IsTouch ? 30 : 18;

        /// <summary>Moving the mouse this far with the button down is dragging, not clicking. A finger is never quite still.</summary>
        static float DragFrom => IsTouch ? 12 : 6;

        /// <summary>
        /// A second press at the same place within this time belongs to the first one. By then another board or the table may
        /// be there, and a stone cannot be taken back.
        /// </summary>
        public const float DoubleClickSeconds = .4f;

        public CameraRig Rig { get; private set; } = null!;
        public TableView View { get; private set; } = null!;
        public Hud Hud { get; private set; } = null!;
        public Session Session { get; private set; } = null!;
        public Speaker Speaker { get; private set; } = null!;
        public bool ShowNearWins { get; private set; } = true;

        /// <summary>True when nothing moves by itself, so that every frame of a check looks the same.</summary>
        public static bool IsStill { get; private set; }

        /// <summary>Holds what is around the table, which is made again in another language.</summary>
        VisualElement around = null!;

        string? savesFolder;
        SavedGames? saves;
        string notice = "";

        Lesson? lesson;

        // What the signs at the edge were made for.
        int hiddenVersion = -1;
        GameState? hiddenState;
        bool hiddenLit;

        // Something that happens by itself a moment later.
        Action? planned;
        float plannedAt;

        /// <summary>The next move of the computer. It is worked out next to the drawing, so that nothing stutters.</summary>
        Task<Move?>? thinking;

        /// <summary>
        /// How the computer chooses, from a seed, the level and the game, when a check wants to say so. Otherwise the opponent
        /// of the run chooses, or the bot of the level.
        /// </summary>
        public Func<int, Level, GameState, Move>? Think { get; set; }

        /// <summary>How well the computer plays, if it does.</summary>
        public Level Level { get; private set; }

        /// <summary>What the player won and lost against each level. Empty in a check, which never touches what a player has.</summary>
        readonly Dictionary<Level, Tally> tallies = new Dictionary<Level, Tally>();

        /// <summary>True once this game ended for the first time. Only that end can go into the tally.</summary>
        bool hasEnded;

        /// <summary>Between two payments that pop one after the other, in seconds.</summary>
        public const float PopGap = .09f;

        /// <summary>What a win paid comes this long after the strip says who won, when its own sound has been heard.</summary>
        const float AfterTheWin = .8f;

        static readonly IReadOnlyList<Payment> nothing = new Payment[0];

        /// <summary>Works out the points of the game against the computer. Null where nothing is paid: between two people, in the lesson, in a puzzle.</summary>
        Scorer? scorer;

        /// <summary>What the game on the table has paid.</summary>
        IReadOnlyList<Payment> paid = nothing;

        /// <summary>What the turn that won paid. It pops when the strip says who won, not before the row is drawn.</summary>
        IReadOnlyList<Payment> toPop = nothing;

        /// <summary>True in a game that pays points.</summary>
        public bool IsScored => scorer != null;

        public int Points => Scoring.Total(paid);

        /// <summary>The best score of a game that counted, against each level. Empty in a check.</summary>
        readonly Dictionary<Level, int> bests = new Dictionary<Level, int>();

        public int BestOf(Level level) => bests.TryGetValue(level, out var best) ? best : 0;

        static string BestKey(Level level) => $"best-{level}";

        /// <summary>The run that goes on, or the one that has just ended while its page is open. Null before the first one.</summary>
        public Run? Run { get; private set; }

        /// <summary>The run as it was when the game on the table began: its opponent, and the items that count in this game. Null in any other game.</summary>
        public Run? Faced { get; private set; }

        /// <summary>What stays after runs: the records, and the items that the shops can offer.</summary>
        public RunBook Book { get; private set; } = RunBook.New;

        /// <summary>What the run that has just ended unlocked, and the best score before it.</summary>
        public IReadOnlyList<Item> NewItems { get; private set; } = new Item[0];

        public int BestBefore { get; private set; }

        /// <summary>True when the game on the table belongs to the run.</summary>
        public bool IsRunGame => Faced != null;

        /// <summary>True while a run waits to be played on.</summary>
        public bool HasRun => Run != null && (Run.Phase == RunPhase.Game || Run.Phase == RunPhase.Shop);

        const string RunKey = "run", BookKey = "run-book";

        /// <summary>What a check keeps instead of the settings of the player, so that it can close the app and open it again.</summary>
        readonly Dictionary<string, string> kept = new Dictionary<string, string>();

        string Kept(string key) => Application.isBatchMode ? (kept.TryGetValue(key, out var text) ? text : "") : PlayerPrefs.GetString(key, "");

        /// <summary>Written at once, because by itself Unity only does so when the app is closed properly.</summary>
        void Keep(string key, string text)
        {
            if (Application.isBatchMode)
            {
                kept[key] = text;
                return;
            }
            PlayerPrefs.SetString(key, text);
            PlayerPrefs.Save();
        }

        void KeepRun() => Keep(RunKey, Run!.Write());

        /// <summary>The run and the book as they were kept. What cannot be read is as if it had never been there.</summary>
        void ReadRun()
        {
            // One by one, so that neither takes the other with it.
            Book = Read(BookKey, RunBook.Read) ?? RunBook.New;
            Run = Read(RunKey, Play.Run.Read);

            T? Read<T>(string key, Func<string, T> read) where T : class
            {
                try
                {
                    return Kept(key) is var text && text != "" ? read(text) : null;
                }
                catch (FormatException error)
                {
                    Debug.LogWarning($"What was kept as \"{key}\" cannot be read: {error.Message}");
                    return null;
                }
            }
        }

        /// <summary>As if the app had been closed and opened: everything that is kept is read again, and the start screen is there.</summary>
        public void Reopen()
        {
            Online?.Dispose();
            (Online, table) = (null, null);
            StartGame(GameSetup.Default);
            ReadRun();
            ReadOnline();
            // Everything around the table is made again, so no page of before is still open.
            around.Clear();
            Hud = new Hud(around, this);
            Hud.ShowStart(true);
            Refresh();
        }

        /// <summary>For a check: what is kept under this name becomes something that cannot be read.</summary>
        public void Damage(string key) => kept[key] = "damaged";

        /// <summary>For a check: goes on with this run, as if it had been played up to here.</summary>
        public void ContinueWith(Run run)
        {
            Run = run;
            KeepRun();
            StartRun();
        }

        /// <summary>From the start screen: goes on with the run where it was, or begins a new one.</summary>
        public void StartRun()
        {
            Remember(PlayedKey, 1);
            if (!HasRun)
            {
                // In a check the same run has to come out every time.
                Run = Play.Run.Start(Application.isBatchMode ? 1 : UnityEngine.Random.Range(0, int.MaxValue), Book.Unlocked);
                KeepRun();
            }
            Hud.ShowStart(false);
            if (Run!.Phase == RunPhase.Shop) Hud.ShowShop();
            else StartRunGame();
        }

        /// <summary>The game against the opponent of the run: a new one, or the one that was going on when the app was closed.</summary>
        void StartRunGame()
        {
            var run = Run!;
            var computer = run.Player.Opponent();
            Session? old = null;
            try
            {
                if (run.Game != "") old = Session.Read(run.Game, run.Setup, computer, run.Items);
            }
            catch (FormatException error)
            {
                Debug.LogWarning($"The game of the run cannot be read, so it starts again: {error.Message}");
            }
            Begin(old ?? new Session(GameState.Start(run.Setup), computer, run.Items), new Scorer(run.Player, run.Items), run.Opponent!.Level, run);
        }

        /// <summary>
        /// After every stone of a game of the run: the run remembers the game, so that closing the app is no way to start it
        /// again. A win is the run's at once. A loss is not, until the player has seen it and ends the run.
        /// </summary>
        void FollowTheRun()
        {
            if (Faced == null || Run == null || Run.Phase != RunPhase.Game) return;
            var state = Session.State;
            var isWon = state.WinningLine is Line win && win.Side == Run.Player;
            Run = isWon || state.Result == GameResult.Draw ? Run.AfterGame(state.Result, Points) : Run.Playing(Session.Write());
            KeepRun();
            if (Run.Phase == RunPhase.Cleared) CloseTheBook();
        }

        /// <summary>The run is over: its score and what it unlocked go into the book, and no run waits any more.</summary>
        void CloseTheBook()
        {
            BestBefore = Book.Best;
            Book = Book.After(Run!, out var unlocked);
            NewItems = unlocked;
            Keep(BookKey, Book.Write());
            Keep(RunKey, "");
        }

        /// <summary>After a game of the run that was won: the shop, or the page of a run that is cleared.</summary>
        public void GoOnWithRun()
        {
            if (Run == null || Session.State.Result == GameResult.InProgress) return;
            if (Run.Phase == RunPhase.Shop) Hud.ShowShop();
            else if (Run.Phase == RunPhase.Cleared) Hud.ShowRunEnd();
        }

        /// <summary>After a game of the run that was lost: this is the end of the run.</summary>
        public void EndRun()
        {
            var state = Session.State;
            if (Faced == null || Run == null || Run.Phase != RunPhase.Game || !(state.WinningLine is Line win) || win.Side == Run.Player) return;
            Run = Run.AfterGame(state.Result, 0);
            CloseTheBook();
            Hud.ShowRunEnd();
        }

        /// <summary>From the start screen: the run ends where it stands, and counts.</summary>
        public void GiveUp()
        {
            if (!HasRun) return;
            Run = Run!.GiveUp();
            CloseTheBook();
            Hud.ShowStart(true);
            Hud.ShowRunEnd();
        }

        public void Buy(int offer)
        {
            if (Run == null || !Run.CanBuy(offer)) return;
            Run = Run.Buy(offer);
            KeepRun();
            Speaker.Play(Sound.Purchase);
            Hud.ShowShop();
        }

        public void Drop(Item item)
        {
            if (Run == null || Run.Phase != RunPhase.Shop || !Run.Items.Contains(item)) return;
            Run = Run.Drop(item);
            KeepRun();
            Speaker.Play(Sound.Erase);
            Hud.ShowShop();
        }

        public void Reroll()
        {
            if (Run == null || !Run.CanReroll) return;
            Run = Run.Reroll();
            KeepRun();
            Speaker.Play(Sound.Card);
            Hud.ShowShop();
        }

        public void NextOpponent()
        {
            if (Run == null || Run.Phase != RunPhase.Shop) return;
            Run = Run.LeaveShop();
            KeepRun();
            Hud.HideShop();
            StartRunGame();
        }

        /// <summary>
        /// After something was taken back: the game is worth what it is worth now, and nothing pops. Going back from a lost
        /// game, which is worth nothing, brings its points back, but they were seen and heard before.
        /// </summary>
        void LookBack()
        {
            Look();
            Pop(nothing, 0);
        }

        /// <summary>
        /// After a stone: looks at what the game on the table is worth now, and gives what is new in it. Null when it is worth
        /// less, because it was lost.
        /// </summary>
        IReadOnlyList<Payment>? Look()
        {
            if (scorer == null) return nothing;
            var now = scorer.Look(Session.State);
            var same = 0;
            while (same < now.Count && same < paid.Count && now[same].Equals(paid[same])) same++;
            var isLess = same < paid.Count;
            paid = now;
            return isLess && same == now.Count ? null : now.Skip(same).ToList();
        }

        /// <summary>Shows what Look found: at once, or when the row that won is drawn.</summary>
        // On a journey back in time only when the stone is there.
        void Pay(IReadOnlyList<Payment>? fresh)
        {
            if (fresh == null) Pop(nothing, 0);
            else if (fresh.Count > 0 && IsResultShown) Pop(fresh, Session.State.WinningLine != null ? AfterTheWin : journey != null ? FlightSeconds : 0);
            else if (fresh.Count > 0) toPop = fresh;
        }

        /// <summary>Every payment pops by the label of the player, with a tick that is higher than the one before.</summary>
        void Pop(IReadOnlyList<Payment> fresh, float delay)
        {
            toPop = nothing;
            Hud.Pop(fresh, delay, PaidFor());
            for (var i = 0; i < fresh.Count; i++) Speaker.Play(Sound.Coin, delay + PopGap * i, i);
        }

        /// <summary>
        /// The stone that the points are for: the last one of the player. In a row that won, its highest cell, so that the
        /// points lie over nothing of the row.
        /// </summary>
        Spot? PaidFor()
        {
            var player = Session.Computer?.Opponent();
            if (Session.State.WinningLine is Line win && win.Side == player) 
            {
                // Of a level row the middle one.
                var middle = win.Cells.Average(c => c.Cell.X);
                var highest = win.Cells.OrderBy(c => c.Cell.Y).ThenBy(c => Math.Abs(c.Cell.X - middle)).First();
                return new Spot(highest.Timeline, Session.State.Timelines.Single(t => t.Id == highest.Timeline).Latest.Number, highest.Cell);
            }
            return View.Table.Arrows.LastOrDefault(a => GameState.MoverOf(a.FromBoard) == player)?.Stone;
        }

        /// <summary>Where this cell is on the panel now. On the light table both boards lie where the lower one is.</summary>
        public Vector2 PlaceOf(Spot spot)
        {
            if (View.Lit is Overlay lit) spot = new Spot(lit.Lower, Session.Shown.Timelines.Single(t => t.Id == lit.Lower).Latest.Number, spot.Cell);
            // The camera or the game may have moved on. What drifted away meanwhile is nowhere.
            return Session.Shown.Timelines.Any(t => t.Id == spot.Timeline) ? Rig.ToPanel(View.InSpace(spot)) : new Vector2(float.NaN, float.NaN);
        }

        /// <summary>After a game the player lost to the computer: where it slipped, once that is worked out.</summary>
        public Slip? Slip { get; private set; }

        /// <summary>The search for it, which runs next to the drawing, and the lost game it is for.</summary>
        Task<Slip?>? reviewing;
        GameState? reviewed;

        /// <summary>True from going back to that board until the next stone. Only then a hint can be asked for.</summary>
        bool isAtSlip;

        /// <summary>The cells of the hint, while it is shown.</summary>
        IReadOnlyList<Spot> hinted = new Spot[0];

        /// <summary>The puzzle that is being solved, or null in a game.</summary>
        public PuzzleRun? Puzzle { get; private set; }

        /// <summary>
        /// True while a turn of the puzzle is over and the search has not said yet whether it was right. Until then nobody
        /// may ask the puzzle how it stands: the search runs next to the drawing, and asking would wait for it.
        /// </summary>
        public bool IsJudging { get; private set; }

        readonly HashSet<int> solved = new HashSet<int>();

        public bool IsSolved(int number) => solved.Contains(number);

        static string PuzzleKey(int number) => $"puzzle-{number}";

        void ReadSolved()
        {
            if (Application.isBatchMode) return;
            foreach (var puzzle in Puzzles.All)
                if (PlayerPrefs.GetInt(PuzzleKey(puzzle.Number), 0) == 1) solved.Add(puzzle.Number);
        }

        /// <summary>Opens a puzzle. Nothing of it goes into the tally or into the folder of games.</summary>
        public void StartPuzzle(int number)
        {
            StartGame(Puzzles.All[number - 1].Start.Setup);
            saves = null;
            Puzzle = new PuzzleRun(Puzzles.All[number - 1]);
            Session = Puzzle.Session;
            MeasureNotes();
            Refresh();
            LookAtPuzzle();
        }

        /// <summary>
        /// The boards to play, as large as they fit. How they came about does not matter, except when X can go back in time:
        /// then the last few boards are shown too.
        /// </summary>
        void LookAtPuzzle()
        {
            var state = Session.State;
            var from = state.PresentNumber!.Value - 2 * state.JumpsLeft(Side.X);
            var boards = state.JumpsLeft(Side.X) == 0 ? DueBoards()
                : state.Timelines.SelectMany(t => t.Boards.Where(b => b.Number >= from).Select(b => (t.Id, b.Number))).ToList();
            LookAt(boards, 0, true);
        }

        /// <summary>The puzzle once more from its start.</summary>
        public void RetryPuzzle()
        {
            if (Puzzle == null) return;
            LightOff();
            View.Finish();
            (planned, thinking, IsJudging) = (null, null, false);
            hinted = new Spot[0];
            Speaker.Play(Sound.Erase);
            Puzzle.Retry();
            Session = Puzzle.Session;
            notice = "";
            MeasureNotes();
            Refresh();
            LookAtPuzzle();
        }

        /// <summary>The puzzle after this one, or the list after the last.</summary>
        public void NextPuzzle()
        {
            if (Puzzle == null) return;
            if (Puzzle.Puzzle.Number < Puzzles.All.Count) StartPuzzle(Puzzle.Puzzle.Number + 1);
            else Hud.ShowPuzzles();
        }

        /// <summary>How the puzzle stands, or null in a game and while the search still has to say.</summary>
        public PuzzleState? Verdict => Puzzle == null || IsJudging ? (PuzzleState?)null : Puzzle.State;

        /// <summary>How many cells of the row that won have had their note.</summary>
        int cellsHeard;

        /// <summary>True from the stone that won until the strip says so.</summary>
        bool isWinToCome;

        /// <summary>One for each cell of a row of five. A longer row, made by filling a gap, ends on the highest one.</summary>
        static readonly Sound[] notes = { Sound.Note1, Sound.Note2, Sound.Note3, Sound.Note4, Sound.Note5 };

        /// <summary>False between the stone that wins and the last cell of its row: first the row is drawn, then the strip says who won.</summary>
        public bool IsResultShown => Session.State.WinningLine == null || View.IsWinDrawn;

        /// <summary>A note for every cell of the row as it appears. With the last one the strip says who won, and that has its sound too.</summary>
        void FollowTheWin()
        {
            var cells = View.WinCells;
            if (cells == cellsHeard) return;
            // A slow frame can bring two cells at once. Their notes still come one after the other.
            if (!IsStill)
                for (var cell = cellsHeard; cell < cells; cell++) Speaker.Play(notes[Math.Min(cell, notes.Length - 1)], (cell - cellsHeard) * .07f);
            cellsHeard = cells;
            if (!View.IsWinDrawn || !isWinToCome) return;
            isWinToCome = false;
            // The stone that won can be taken back while its row is still being drawn.
            if (!(Session.State.WinningLine is Line won)) return;
            Speaker.Play(won.Side == Session.Computer ? Sound.Lose : Sound.Win, IsStill ? 0 : .4f);
            Hud.Refresh(notice, lesson);
            // After the sound of the win, what the win paid.
            if (toPop.Count > 0) Pop(toPop, AfterTheWin);
        }

        /// <summary>Which pair of boards is on the light table.</summary>
        int light;

        /// <summary>How often in a row the player asked for the boards to play.</summary>
        int looks;

        /// <summary>The same for the places where X and where O can win.</summary>
        readonly int[] nearWinLooks = new int[2];

        /// <summary>With one of these down, a key belongs to the system: Cmd+H hides the app.</summary>
        static readonly KeyCode[] modifiers =
        {
            KeyCode.LeftCommand, KeyCode.RightCommand, KeyCode.LeftControl, KeyCode.RightControl, KeyCode.LeftAlt, KeyCode.RightAlt,
        };

        // While a mouse button is down: where it went down, and where the mouse was last.
        Vector2? pressedAt;
        int button;
        (float Time, Vector2 At) lastPress = (float.MinValue, default);
        bool isSecondPress;
        Vector2 draggedTo;
        bool isDragging;

        /// <summary>With the right button, or with Option or Shift for those who have only one, dragging turns the camera.</summary>
        bool isTurning;

        [RuntimeInitializeOnLoadMethod]
        static void Boot() => new GameObject("App").AddComponent<App>();

        IEnumerator Start()
        {
            var check = Application.isBatchMode ? gameObject.AddComponent<SelfCheck>() : null;
            IsStill = check != null && !check.Moves;
            Texts.Language = check != null ? check.Language : RememberedLanguage();
            Texts.IsTouch = IsTouch = check != null ? check.IsTouch : Application.isMobilePlatform;
            if (IsTouch)
            {
                Application.targetFrameRate = 60;
                // Or a mouse that is not there would point at a cell after every tap.
                Input.simulateMouseWithTouches = false;
            }
            savesFolder = check != null ? check.SavesFolder : Path.Combine(Application.persistentDataPath, "games");

            // The size in the build settings and the size of the last time are in pixels. On a Retina screen, and after somebody
            // made the window tiny, the buttons would not fit.
            var scale = check != null ? check.Scale : ScreenScale();
            // The first time it opens it takes most of the screen, because three boards above each other need the height.
            if (check == null && !IsTouch && (Screen.width < 900 * scale || !PlayerPrefs.HasKey(OpenedKey)))
            {
                var screen = Screen.currentResolution;
                Screen.SetResolution((int)Mathf.Max(960 * scale, .85f * screen.width), (int)Mathf.Max(640 * scale, .85f * screen.height), false);
                Remember(OpenedKey, 1);
            }

            QualitySettings.antiAliasing = 4;
            var lens = new GameObject("Camera").AddComponent<Camera>();
            lens.clearFlags = CameraClearFlags.SolidColor;
            lens.backgroundColor = Palette.Desk;
            // Without a listener no sound of any source is heard.
            lens.gameObject.AddComponent<AudioListener>();

            var settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.themeStyleSheet = Resources.Load<ThemeStyleSheet>("Theme");
            settings.scaleMode = PanelScaleMode.ConstantPixelSize;
            settings.scale = scale;
            var document = new GameObject("Panel").AddComponent<UIDocument>();
            document.panelSettings = settings;
            var root = document.rootVisualElement;
            root.AddToClassList("all");
            root.EnableInClassList("still", IsStill);
            root.EnableInClassList("touch", IsTouch);
            root.styleSheets.Add(Resources.Load<StyleSheet>("Style"));

            // The root element does not get mouse events, so one child covers all of it.
            var surface = new VisualElement { name = "surface" };
            surface.StretchToParentSize();
            root.Add(surface);
            var names = new VisualElement { name = "names", pickingMode = PickingMode.Ignore };
            names.StretchToParentSize();
            root.Add(names);
            check?.DrawInto(lens, settings, surface);

            Rig = gameObject.AddComponent<CameraRig>();
            Rig.Init(lens, surface);
            View = gameObject.AddComponent<TableView>();
            View.Init(Rig, names);
            Session = new Session(check?.Game ?? GameState.Start(GameSetup.Default));
            ReadTallies();
            ReadSolved();
            ReadRun();
            // A check never talks to the real server.
            if (check != null) server = check.Server;
            ReadOnline();
            Speaker = new Speaker(gameObject, check != null || PlayerPrefs.GetInt(SoundKey, 1) == 1, check != null || PlayerPrefs.GetInt(MusicKey, 1) == 1);
            Hud.Pressed += () => Speaker.Play(Sound.Press);
            around = new VisualElement { name = "around", pickingMode = PickingMode.Ignore };
            around.StretchToParentSize();
            root.Add(around);
            Hud = new Hud(around, this);
            View.IsCovered = place => Hud.Covers(place);
            around.RegisterCallback<GeometryChangedEvent>(e => Hud.FitInto(e.newRect.size));
            Hud.ShowStart(check?.Game == null);

            while (!(Rig.PanelSize.x > 0)) yield return null;
            ListenTo(root, surface);
            Refresh(MotionStart.Skip);
            LookAt(DueBoards(), 0, true);
            if (check != null) yield return check.Run(this);
        }

        /// <summary>
        /// How many pixels one panel point has: 2 on a Retina screen. Those have 160 pixels per inch or more, others about 110.
        /// A phone always has room for 600 points from top to bottom, which is the least that the pages need. A tablet is
        /// large enough for smaller writing, and gets 720.
        /// </summary>
        static float ScreenScale()
        {
            if (!IsTouch) return Screen.dpi >= 140 ? 2 : 1;
            var (across, down) = ((float)Mathf.Max(Screen.width, Screen.height), (float)Mathf.Min(Screen.width, Screen.height));
            return Mathf.Min(down / (Screen.dpi > 0 && down / Screen.dpi > 4 ? 720 : 600), across / 900);
        }

        const string LanguageKey = "language", OpenedKey = "opened", PlayedKey = "played", LevelKey = "level", SoundKey = "sound", MusicKey = "music";

        /// <summary>Turns the sounds off, or on again, also for the next time.</summary>
        public void ToggleSound()
        {
            Speaker.IsOn = !Speaker.IsOn;
            Remember(SoundKey, Speaker.IsOn ? 1 : 0);
            Hud.Refresh(notice, lesson);
        }

        /// <summary>The music alone, because many want to hear the stones and not the music, or the other way round.</summary>
        public void ToggleMusic()
        {
            Speaker.Music.IsOn = !Speaker.Music.IsOn;
            Remember(MusicKey, Speaker.Music.IsOn ? 1 : 0);
            Hud.Refresh(notice, lesson);
        }

        /// <summary>For the next time the app opens. Written at once, because by itself Unity only does so when the app is closed properly.</summary>
        static void Remember(string key, int value)
        {
            if (Application.isBatchMode) return;
            PlayerPrefs.SetInt(key, value);
            PlayerPrefs.Save();
        }

        /// <summary>True until the lesson or a game was started on this computer.</summary>
        public static bool IsNew => Application.isBatchMode || !PlayerPrefs.HasKey(PlayedKey);

        /// <summary>What the player chose the last time, else English.</summary>
        static Language RememberedLanguage() => PlayerPrefs.GetInt(LanguageKey, 0) == (int)Language.Vietnamese ? Language.Vietnamese : Language.English;

        /// <summary>The level of the last game against the computer. Somebody new begins with the easy one.</summary>
        public static Level RememberedLevel() => Application.isBatchMode ? Level.Easy : (Level)PlayerPrefs.GetInt(LevelKey, (int)Level.Easy);

        public Tally TallyOf(Level level) => tallies.TryGetValue(level, out var tally) ? tally : default;

        static readonly string[] tallyKeys = { "wins", "losses", "streak", "best" };

        static string TallyKey(Level level, int part) => $"tally-{level}-{tallyKeys[part]}";

        void ReadTallies()
        {
            if (Application.isBatchMode) return;
            foreach (Level level in Enum.GetValues(typeof(Level)))
            {
                int Part(int part) => PlayerPrefs.GetInt(TallyKey(level, part), 0);
                tallies[level] = new Tally(Part(0), Part(1), Part(2), Part(3));
                bests[level] = PlayerPrefs.GetInt(BestKey(level), 0);
            }
        }

        /// <summary>
        /// The first time a game ends, its result goes into the tally, if it counts. Whatever the player takes back and plays
        /// again afterwards changes nothing.
        /// </summary>
        void CountResult()
        {
            var state = Session.State;
            if (hasEnded || !Session.IsOver) return;
            hasEnded = true;
            if (Session.IsRemote) CountStranger();
            if (lesson != null || Puzzle != null || IsRunGame || !Session.Counts || !(state.WinningLine is Line win)) return;

            var tally = TallyOf(Level).After(win.Side != Session.Computer);
            tallies[Level] = tally;
            var parts = new[] { tally.Wins, tally.Losses, tally.Streak, tally.Best };
            for (var part = 0; part < parts.Length; part++) Remember(TallyKey(Level, part), parts[part]);

            if (win.Side == Session.Computer || Points <= BestOf(Level)) return;
            bests[Level] = Points;
            Remember(BestKey(Level), Points);
        }

        /// <summary>The computer has just won: looks for the turn where the game slipped. A practice game gets that too.</summary>
        void ReviewIfLost()
        {
            var state = Session.State;
            // Not in a run either: there no turn that was answered comes back.
            if (lesson != null || Puzzle != null || IsRunGame || Session.IsRemote || Session.Computer == null || state.WinningLine?.Side != Session.Computer) return;
            reviewed = state;
            reviewing = Task.Run(() => Review.Find(state));
        }

        void ForgetSlip()
        {
            (Slip, reviewing, reviewed, isAtSlip) = (null, null, null, false);
            hinted = new Spot[0];
        }

        /// <summary>Back to the board where the lost game slipped, to try something else. From there on it is practice.</summary>
        public void BackToSlip()
        {
            if (!(Slip is Slip slip)) return;
            LightOff();
            View.Finish();
            planned = null;
            if (!Session.RewindTo(slip.Before)) return;
            Speaker.Play(Sound.Erase);
            isAtSlip = true;
            notice = saves?.Save(Session.State) == false ? Texts.NotSaved : Texts.Slipped(slip.Board);
            ForgetLooks();
            LookBack();
            MeasureNotes();
            Refresh();
            Rig.Glide(LookAgain);
        }

        /// <summary>
        /// True while a turn that would have held can be shown, or the next stone of a puzzle. A puzzle that went wrong has a
        /// hint too, whoever is to move: it starts again and shows the first stone.
        /// </summary>
        public bool CanHint => Puzzle != null ? Verdict == PuzzleState.Refuted || (Verdict == PuzzleState.Solving && !Session.IsComputersTurn)
            : isAtSlip && Slip != null && Slip.Better.Count > 0;

        /// <summary>
        /// Marks the stones of a turn that would have held. In a puzzle: the first stone of a win from where the player is,
        /// and when the puzzle went wrong, from its start.
        /// </summary>
        public void ShowHint()
        {
            if (!CanHint) return;
            if (Puzzle == null) hinted = Slip!.Better.Select(m => new Spot(m.Timeline, m.Board, m.Cell)).ToList();
            else
            {
                if (Puzzle.State == PuzzleState.Refuted) RetryPuzzle();
                // A stone of this turn after which no win is left comes back first, or there would be nothing to point at.
                else if (Puzzle.BackToAWin())
                {
                    View.Finish();
                    Speaker.Play(Sound.Erase);
                }
                var move = Puzzle.HintMove;
                hinted = Puzzle.Hint();
                notice = move != null && move.Card != Card.None ? Texts.HintWith(move.Card) : "";
            }
            MeasureNotes();
            Refresh();
            if (hinted.Count > 0) LookAt(hinted.Select(h => (h.Timeline, h.Board)).Distinct().ToList(), 0, true);
        }

        /// <summary>The level to try next: after a win that counted, when there is a harder one.</summary>
        public Level? NextLevel => lesson == null && Puzzle == null && !IsRunGame && Session.Counts && Session.State.WinningLine is Line win && win.Side != Session.Computer
            && TallyOf(Level).Streak >= 1 && Level != Level.Hard ? Level + 1 : (Level?)null;

        /// <summary>The same game once more. After the lesson: the first game, against the easy computer.</summary>
        public void PlayAgain()
        {
            if (Session.IsRemote)
            {
                AskAgain();
                return;
            }
            // In a run only a game that nobody won is played again.
            if (IsRunGame)
            {
                if (Run != null && Run.Phase == RunPhase.Game && Session.State.Result == GameResult.Draw) StartRunGame();
                return;
            }
            if (lesson == null)
            {
                StartNewGame(Session.State.Setup, Session.Computer, Level);
                return;
            }
            Hud.Choose(GameSetup.First);
            Hud.ChooseOpponent(Side.O);
            Hud.ChooseLevel(Level.Easy);
            StartNewGame(GameSetup.First, Side.O, Level.Easy);
        }

        public void TryNextLevel()
        {
            if (!(NextLevel is Level harder)) return;
            Hud.ChooseLevel(harder);
            StartNewGame(Session.State.Setup, Session.Computer, harder);
        }

        /// <summary>From the start screen: says everything in this language, now and the next time.</summary>
        public void Speak(Language language)
        {
            Texts.Language = language;
            Remember(LanguageKey, (int)language);
            var (chosen, computer, level) = (Hud.Chosen, Hud.Computer, Hud.Level);
            around.Clear();
            Hud = new Hud(around, this);
            Hud.Choose(chosen);
            Hud.ChooseOpponent(computer);
            Hud.ChooseLevel(level);
            Hud.ShowStart(true);
            Refresh();
        }

        /// <summary>True when a check wants to play on an empty board, where it knows which cells are free.</summary>
        public bool WithoutStones { get; set; }

        /// <summary>A game with new stones on its board. A check always gets the same ones.</summary>
        /// <param name="computer">The side that the computer plays, or null for two people.</param>
        public void StartNewGame(GameSetup setup, Side? computer, Level level)
        {
            var seed = Application.isBatchMode ? 1 : UnityEngine.Random.Range(0, int.MaxValue);
            StartGame(WithoutStones ? Opening.On(setup, seed, 0, 0) : Opening.On(setup, seed), computer, level);
        }

        /// <summary>A game from exactly this start.</summary>
        /// <param name="computer">The side that the computer plays, or null for two people.</param>
        public void StartGame(GameSetup setup, Side? computer = null, Level level = Level.Normal)
        {
            Remember(PlayedKey, 1);
            if (computer != null) Remember(LevelKey, (int)level);
            Begin(new Session(GameState.Start(setup), computer), computer is Side machine ? new Scorer(machine.Opponent()) : null, level, null);
        }

        /// <param name="run">The run that this game belongs to, or null.</param>
        void Begin(Session session, Scorer? points, Level level, Run? run)
        {
            // Nothing of the game before may go on: not its light table, and no move that was still to come.
            LightOff();
            View.Finish();
            (planned, thinking, hasEnded, Puzzle, IsJudging) = (null, null, false, null, false);
            (advising, advised, table) = (null, null, null);
            ForgetSlip();
            Level = level;
            lesson = null;
            (scorer, Faced, Session) = (points, run, session);
            // A game that is continued has paid already, and none of it pops again.
            (paid, toPop) = (points?.Look(session.State) ?? nothing, nothing);
            Hud.Pop(nothing, 0, null);
            // A game of a run is kept with the run, and is nobody's file.
            saves = run == null && savesFolder != null ? new SavedGames(savesFolder) : null;
            notice = "";
            ForgetLooks();
            Refresh(MotionStart.Skip);
            MeasureNotes();
            LookAt(DueBoards(), 0, true);
            if (!session.IsRemote) PlanNext();
        }

        /// <summary>Does something to the session, then draws what changed and saves the game.</summary>
        public void Act(Action action)
        {
            LightOff();
            View.Finish();
            var (state, pending) = (Session.State, Session.Pending);
            action();
            notice = "";
            ForgetLooks();
            var isPlayed = Session.State != state;
            var jump = isPlayed && ShowsJourneys && !IsStill && Session.State.History.Count == state.History.Count + 1 ? new Step(state, Session.State) : (Step?)null;
            if (jump?.IsJump != true) jump = null;
            var fresh = isPlayed ? Look() : nothing;
            if (isPlayed) FollowTheRun();
            if (isPlayed)
            {
                // A stone that was played where the Magnifier pointed takes its own mark away. Any other stone takes all of them.
                var last = Session.State.History[Session.State.History.Count - 1];
                bool IsThere(Spot spot) => spot.Timeline == last.Timeline && spot.Board == last.Board && spot.Cell.Equals(last.Cell);
                var followed = IsRunGame && Session.State.History.Count == state.History.Count + 1 && hinted.Any(IsThere);
                IReadOnlyList<Spot> left = followed ? hinted.Where(h => !IsThere(h)).ToList() : new List<Spot>();
                IsJudging = Puzzle != null && Session.IsComputersTurn;
                if (Puzzle != null && Session.State.WinningLine?.Side == Side.X && solved.Add(Puzzle.Puzzle.Number)) Remember(PuzzleKey(Puzzle.Puzzle.Number), 1);
                isWinToCome = Session.State.WinningLine != null;
                Speaker.Play(Sounds.Of(state, Session.State), jump != null ? FlightSeconds : 0);
                ForgetSlip();
                hinted = left;
                CountResult();
                ReviewIfLost();
                if (table != null) Online?.Play(Session.State);
            }
            MeasureNotes();
            if (isPlayed && saves?.Save(Session.State) == false) notice = Texts.NotSaved;

            if (isPlayed) Refresh(pending == null ? MotionStart.Move : MotionStart.Confirm);
            else if (Session.Pending == pending) Hud.Refresh(notice, lesson);
            else if (Session.Pending == null) Refresh(MotionStart.Skip);
            else Refresh(pending != null && SpotOf(pending) == SpotOf(Session.Pending) ? MotionStart.Card : MotionStart.Move);

            if (jump is Step back) SetOut(back, state, pending != null);
            else if (isPlayed) Rig.Glide(() => LookAfterMove(state, pending != null));
            Pay(fresh);
            if (isPlayed) PlanNext();
            else if (Session.Pending != pending) Rig.Glide(Session.Pending != null ? (Action)LookAtPreview : LookAgain);
        }

        /// <summary>For a film, which has a camera of its own.</summary>
        public bool ShowsJourneys { get; set; } = true;

        /// <summary>How long a stone flies back in time, and how long the boards are looked at from far away after it has made its board.</summary>
        const float FlightSeconds = 1.7f, WideSeconds = 1.1f;

        /// <summary>
        /// Somebody has just gone back in time: when that began, when it is over, and what to look at then. Whatever the player does
        /// meanwhile ends it at once.
        /// </summary>
        sealed class Journey
        {
            public float Began, Ends;
            public bool IsNamed;
            public Flight Stone = null!;
            public Tunnel Tunnel = null!;
            public Action Land = null!;
        }
        Journey? journey;

        /// <summary>True while a journey back in time is shown.</summary>
        public bool IsOnJourney => journey != null;

        /// <summary>
        /// The camera moves away until the present, the old board and the new timeline are all seen. The stone flies back, and only
        /// then the new timeline grows out of the old board.
        /// </summary>
        void SetOut(Step jump, GameState before, bool wasPreviewed)
        {
            Refresh(MotionStart.Move);
            var left = before.Timelines.Single(t => t.Id == jump.Move.Timeline).Latest.Number;
            var tree = Session.State.Timelines.Select(t => (t.Id, t.Latest.Number)).ToList();
            // Also when that timeline drifts away now: until the stone is there it still lies beside the others.
            tree.Add((jump.Move.Timeline, jump.Move.Board));
            tree.Add((jump.Move.Timeline, left));
            tree = tree.Distinct().ToList();
            Rig.Remember();
            Rig.Glide(() => Rig.Frame(Corners(tree).Concat(View.EndsOfNames()).ToList(), 0, Rig.WideCell));
            var from = new Spot(jump.Move.Timeline, left, jump.Move.Cell);
            var to = new Spot(from.Timeline, jump.Move.Board, jump.Move.Cell);
            View.HoldBack(FlightSeconds, wasPreviewed);
            journey = new Journey
            {
                Began = Clock.Now, Ends = Clock.Now + View.TimeLeft + View.WinTimeLeft + WideSeconds, Stone = new Flight(View.Names, jump.Side, from, to), Tunnel = new Tunnel(View.Names, left, jump.Move.Board),
                Land = () =>
                {
                    // When everything can be read from here, the player keeps seeing where the timelines part.
                    if (Session.State.WinningLine == null && Rig.CellWidth >= SmallestCell && DueBoards().All(b => IsVisible(b, 0))) return;
                    Rig.Glide(() =>
                    {
                        Rig.GoBack();
                        LookAfterMove(before, wasPreviewed);
                    });
                },
            };
        }

        void FollowTheJourney()
        {
            if (journey == null) return;
            if (pressedAt != null) EndJourney();
            else if (Clock.Now < journey.Ends)
            {
                var part = (Clock.Now - journey.Began) / FlightSeconds;
                journey.Stone.Show(View, Rig, part);
                journey.Tunnel.Show(part);
                if (journey.IsNamed || View.IsMoving) return;
                journey.IsNamed = true;
                View.NameNewTimeline();
            }
            else
            {
                var land = journey.Land;
                EndJourney();
                land();
            }
        }

        void EndJourney()
        {
            if (journey != null && Clock.Now < journey.Began + FlightSeconds) Speaker.Arrive();
            journey?.Stone.End();
            journey?.Tunnel.End();
            journey = null;
        }

        /// <summary>True while something moves, or is going to happen by itself.</summary>
        public bool IsBusy => planned != null || journey != null || (!IsStill && (View.IsMoving || Rig.IsGliding));

        /// <summary>
        /// The Eraser of a run: the last turn that the computer answered comes back, with the answer, also when that answer
        /// won the game. Once in a game.
        /// </summary>
        public void Erase()
        {
            if (!Session.CanErase) return;
            LightOff();
            View.Finish();
            planned = null;
            Session.Erase();
            Speaker.Play(Sound.Erase);
            notice = Texts.Erased;
            ForgetLooks();
            LookBack();
            FollowTheRun();
            MeasureNotes();
            Refresh();
            Rig.Glide(LookAgain);
        }

        /// <summary>The advice that is being worked out next to the drawing, and the game it is for.</summary>
        Task<Advice>? advising;
        GameState? advised;

        /// <summary>
        /// The Magnifier of a run: marks the stones of this turn that win by force, or that hold. Once in a game. Looking
        /// takes a moment, and what it finds is for the game as it was when it was asked.
        /// </summary>
        public void Advise()
        {
            if (!(Session.TakeAdvice() is GameState state)) return;
            LightOff();
            (advised, advising) = (state, Task.Run(() => Advice.For(state)));
            notice = Texts.Looking;
            MeasureNotes();
            Refresh();
        }

        /// <summary>The advice is there. It is shown, unless the player has played on meanwhile.</summary>
        void ShowAdvice()
        {
            var done = advising!;
            advising = null;
            if (done.IsFaulted) Debug.LogException(done.Exception!.InnerException);
            if (done.IsFaulted || Session.State != advised)
            {
                if (notice == Texts.Looking) Say("");
                return;
            }
            hinted = done.Result.Moves.Select(m => new Spot(m.Timeline, m.Board, m.Cell)).ToList();
            notice = Texts.Of(done.Result);
            // Now that the player has seen it, the run remembers that it is used. Closing the app while it was still being
            // worked out costs nothing, and after this it is no way to ask again.
            FollowTheRun();
            MeasureNotes();
            Refresh();
            LookAt(hinted.Select(h => (h.Timeline, h.Board)).Distinct().ToList(), 0, true);
        }

        /// <summary>From a thing on the label of the player: uses it when that is possible now, and else says what it does.</summary>
        public void Use(Item item)
        {
            if (item == Item.Eraser && Session.CanErase) Erase();
            else if (item == Item.Magnifier && Session.CanAdvise) Advise();
            else Say($"{Texts.NameOf(item)}: {Texts.About(item)}");
        }

        /// <summary>True while pressing this thing on the label does something.</summary>
        public bool CanUse(Item item) => (item == Item.Eraser && Session.CanErase) || (item == Item.Magnifier && Session.CanAdvise);

        /// <summary>Shows a note until the next thing happens.</summary>
        public void Say(string text)
        {
            notice = text;
            Hud.Refresh(notice, lesson);
        }

        /// <summary>Takes the last stone back.</summary>
        public void Undo()
        {
            // In a puzzle only the stones of the turn that goes on come back: a turn that was judged stays.
            if (lesson != null || (Puzzle != null ? !Puzzle.CanUndo : !Session.CanUndo)) return;
            LightOff();
            View.Finish();
            planned = null;
            ForgetSlip();
            Speaker.Play(Sound.Erase);
            Session.Undo();
            notice = saves?.Save(Session.State) == false ? Texts.NotSaved : "";
            ForgetLooks();
            LookBack();
            FollowTheRun();
            MeasureNotes();
            Refresh();
            Rig.Glide(LookAgain);
        }

        /// <summary>Shows the first game for somebody who has never played.</summary>
        public void StartLesson()
        {
            StartGame(Lesson.Setup);
            saves = null;
            lesson = new Lesson();
            Session = lesson.Session;
            MeasureNotes();
            Refresh();
            LookAtTargets();
        }

        /// <summary>
        /// What happens by itself after a move: the opponent of the lesson or the computer plays, or a row over two timelines that won
        /// is laid on the light table, because there it is one straight row.
        /// </summary>
        void PlanNext()
        {
            var isAnswer = lesson?.Reply != null || Session.IsComputersTurn;
            planned = lesson?.Reply != null ? (Action?)PlayReply : Session.IsComputersTurn ? (Action)PlayForComputer
                : Session.State.WinningLine?.IsCross == true ? (Action)NextLight : null;
            if (Session.IsComputersTurn && Puzzle is PuzzleRun run)
            {
                // The judge looks at the turn that is over, and gives the stone that O answers with, if there is one to play.
                thinking = Task.Run(() => run.Reply);
            }
            else if (Session.IsComputersTurn && Session.IsRemote)
            {
                // It comes when the other player has played.
                thinking = table != null && Online != null ? Online.MoveAt(Session.State.History.Count) : new TaskCompletionSource<Move?>().Task;
            }
            else if (Session.IsComputersTurn)
            {
                // In a check the same game has to come out every time.
                var (state, seed) = (Session.State, Application.isBatchMode ? Session.State.History.Count : UnityEngine.Random.Range(0, int.MaxValue));
                var (think, level, opponent) = (Think, Level, Faced?.Opponent);
                thinking = Task.Run<Move?>(() => think != null ? think(seed, level, state) : opponent != null ? opponent.Choose(state, seed) : new Bot(seed, level).Choose(state));
            }

            // Time to see what was played before, and the row that won.
            plannedAt = Clock.Now + View.TimeLeft + View.WinTimeLeft + (isAnswer ? .7f : 1.1f);
            // Nobody answers before the journey back in time is over.
            if (journey != null) plannedAt = Mathf.Max(plannedAt, journey.Ends + .4f);
            if (planned == null) LookAtTargets();
            else if (IsStill && !Session.IsRemote) DoPlanned();
        }

        void DoPlanned()
        {
            var action = planned;
            planned = null;
            action?.Invoke();
        }

        void PlayReply() => Act(lesson!.PlayReply);

        void PlayForComputer()
        {
            Move? move;
            try
            {
                move = thinking!.Result;
            }
            catch (AggregateException error)
            {
                // Any move is better than a game that waits forever.
                Debug.LogException(error.InnerException);
                move = Session.State.LegalMoves().First();
            }

            // The puzzle is judged now. When there is nothing left for O to show, the strip says how it stands.
            IsJudging = false;
            if (move != null) Act(() => Session.PlayForComputer(move));
            else
            {
                MeasureNotes();
                Refresh();
            }
        }

        /// <summary>
        /// The computer is ready, and the player can see what it does: no page covers the table, the light table is off, and
        /// nobody is moving the camera.
        /// </summary>
        bool MayGoOn => Clock.Now >= plannedAt && !Hud.IsCovering && !View.IsLit && pressedAt == null
            && (!Session.IsComputersTurn || (thinking != null && thinking.IsCompleted));

        void LookAtTargets()
        {
            if (lesson == null || Session.State.Result != GameResult.InProgress) return;
            // For the last stones both timelines, because the row goes over both.
            var boards = DueBoards().Concat(lesson.Targets.Select(t => (t.Timeline, t.Board)))
                .Concat(Session.State.Timelines.Count > 1 ? Session.State.Timelines.Select(t => (t.Id, t.Latest.Number)) : new (int, int)[0]).Distinct().ToList();
            if (boards.Count > 0) LookAt(boards, Session.Pending != null ? PreviewInset : 0, true);
        }

        static string SpotOf(Pending pending) => new Move(pending.Move.Timeline, pending.Move.Board, pending.Move.Cell).ToString();

        /// <summary>For a film: every old board is as bright as the others, whoever could go back to it.</summary>
        public bool HidesWayBack { get; set; }

        public void Refresh(MotionStart start = MotionStart.Skip)
        {
            var old = View.Table?.Centre(1, 1).ToUnity();
            // The lesson marks one thing at a time, and a puzzle nothing that gives the answer away.
            // Against the computer the way back is always that of the player, also while the computer thinks, so nothing flickers.
            var traveller = Session.IsOver || HidesWayBack ? null : Session.Computer?.Opponent() ?? (lesson != null ? Side.X : Session.State.ToMove);
            View.Show(Session.Shown, Session.State, ShowNearWins && lesson == null && Puzzle == null, start, traveller);
            View.Point(lesson != null && Session.Pending == null ? lesson.Targets : hinted);
            if (old is Vector2 step) Rig.Stretch(View.Table!.Centre(1, 1).ToUnity() / step);
            Hud.Refresh(notice, lesson);
        }

        /// <summary>Lays two boards over each other, then the next two. After the last pair everything is as it was.</summary>
        public void NextLight()
        {
            View.Finish();
            var pairs = Overlay.Of(Session.Shown);
            if (!View.IsLit) Rig.Remember();
            light = View.IsLit ? light + 1 : 0;
            if (light == pairs.Count && View.IsLit)
            {
                LightOff();
                return;
            }
            // The strip with the turn already says how somebody won.
            notice = pairs.Count == 0 ? Texts.NothingToLayOver : pairs[light].Win != null ? "" : Texts.Of(pairs[light]);
            if (pairs.Count > 0)
            {
                View.Light(pairs[light]);
                MeasureNotes();
                var lower = Session.Shown.Timelines.Single(t => t.Id == pairs[light].Lower);
                LookAt(new[] { (lower.Id, lower.Latest.Number) }, Session.Pending != null ? PreviewInset : 0, true);
            }
            Hud.Refresh(notice, lesson);
        }

        public void LightOff()
        {
            EndJourney();
            if (planned == (Action)NextLight) planned = null;
            if (!View.IsLit) return;
            View.Light(null);
            MeasureNotes();
            Rig.Glide(Rig.GoBack);
            notice = "";
            Hud.Refresh(notice, lesson);
        }

        public void ToggleNearWins()
        {
            LightOff();
            ShowNearWins = !ShowNearWins;
            Refresh();
        }

        public void NextLook() => LookFrom((Look)(((int)Rig.Look + 1) % 3));

        /// <summary>Turns the camera, and shows how the boards to play came about: some boards before them, one after, and their neighbours.</summary>
        public void LookFrom(Look look)
        {
            const int Before = 3;
            LightOff();
            var due = DueBoards();
            var boards = Session.Shown.Timelines.SelectMany(t => t.Boards.Select(b => (t.Id, b.Number)))
                .Where(b => due.Any(d => Math.Abs(d.Timeline - b.Id) <= 1 && b.Number <= d.Board + 1 && b.Number >= d.Board - Before)).ToList();
            Rig.Glide(() =>
            {
                Rig.Turn(look);
                Frame(boards, Session.Pending != null ? PreviewInset : 0, true);
            });
            notice = Texts.TurnByHand;
            Hud.Refresh(notice, lesson);
        }

        /// <summary>All boards to play. Asked again, one after the other.</summary>
        public void LookAtDueBoards()
        {
            LightOff();
            var due = DueBoards();
            var together = AsManyAsFit(due, due[0], 0);
            var one = together.Count == due.Count ? looks % (due.Count + 1) : looks % due.Count + 1;
            looks = due.Count > 1 ? looks + 1 : 0;
            LookAt(one == 0 ? due : due.GetRange(one - 1, 1), 0, true);
        }

        /// <summary>From the strip: goes to where this side can win. Asked again, to the next place.</summary>
        public void LookAtNearWin(Side side)
        {
            LightOff();
            nearWinLooks[(int)side]++;
            var places = NearWins.Closest(Session.State, side);
            var place = places[NearWinShown(side) % places.Count];
            LookAt(place.Boards(onlyWhereItStops: Rig.CellFor(Corners(place.Boards()), 0) < SmallestCell), 0, true);
            Hud.Refresh(notice, lesson);
        }

        /// <summary>The place that the strip names: the first one, or the one that was looked at last.</summary>
        public int NearWinShown(Side side) => Math.Max(nearWinLooks[(int)side] - 1, 0);

        void ForgetLooks()
        {
            looks = 0;
            isPartShown = false;
            Array.Clear(nearWinLooks, 0, nearWinLooks.Length);
        }

        public void LookAtEverything()
        {
            LightOff();
            LookAtEverything(0);
        }

        /// <summary>Below this a cell is a dot, and nobody can read a board.</summary>
        const float ReadableCell = 9;

        /// <summary>True after the button for the overview showed only a part of the game.</summary>
        bool isPartShown;

        /// <summary>
        /// From the button: the whole game when it can be read like that, else the latest boards that can. Asked again, the whole game.
        /// </summary>
        public void Overview()
        {
            LightOff();
            var all = Session.Shown.Timelines.SelectMany(t => t.Boards.Select(b => (Timeline: t.Id, b.Number))).ToList();
            bool IsReadable(List<(int, int)> boards) => Rig.CellFor(Corners(boards).Concat(View.EndsOfNames()).ToList(), 0) >= ReadableCell;
            List<(int, int)> From(int number) => all.Where(b => b.Number >= number).Select(b => (b.Timeline, b.Number)).ToList();
            var (first, last) = (all.Min(b => b.Number), all.Max(b => b.Number));
            // Never less than a few boards: three timelines in a small window are small anyhow.
            var from = isPartShown ? first : Enumerable.Range(first, last - first + 1).FirstOrDefault(n => n >= last - 3 || IsReadable(From(n)));
            isPartShown = from > first;
            Rig.Glide(() => Rig.Frame(Corners(From(from)).Concat(View.EndsOfNames()).ToList(), 0, Rig.WideCell));
            Say(isPartShown ? Texts.AgainForAll : "");
        }

        public void LookAtEverything(float rightInset) =>
            LookAt(Session.Shown.Timelines.SelectMany(t => t.Boards.Select(b => (t.Id, b.Number))).ToList(), rightInset, true);

        /// <summary>The boards to play now, or those of the winning line.</summary>
        List<(int Timeline, int Board)> DueBoards()
        {
            var state = Session.State;
            var ids = state.WinningLine is Line win ? win.Cells.Select(c => c.Timeline).Distinct()
                : state.ToMove != null ? state.PlayableTimelines
                : state.Timelines.Select(t => t.Id);
            return state.Timelines.Where(t => ids.Contains(t.Id)).Select(t => (t.Id, t.Latest.Number)).ToList();
        }

        /// <summary>
        /// Moves along with the time, so the column to play stays where it was in the window. When a board to play would be hidden,
        /// or too small to read and to click on, the camera goes to as many of them as can be large enough.
        /// </summary>
        void LookAfterMove(GameState before, bool wasPreviewed)
        {
            var state = Session.State;
            if (state.WinningLine != null)
            {
                Frame(DueBoards(), 0, true);
                return;
            }
            if (!(state.PresentNumber is int now)) return;
            if (!wasPreviewed) Rig.Shift(View.Table.Centre(0, now).ToUnity() - View.Table.Centre(0, before.PresentNumber!.Value).ToUnity());
            var step = new Step(before, state);
            // The player saw no preview of what the computer does.
            if (step.IsJump && step.Side == Session.Computer) LookAtStep(step, 0);
            KeepDueBoardsInSight(step.Stone.Timeline);
        }

        /// <summary>After something was taken back or cancelled, the boards to play may be gone from the window.</summary>
        void LookAgain() => KeepDueBoardsInSight(0);

        void KeepDueBoardsInSight(int nearTimeline)
        {
            var due = DueBoards();
            var isLarge = Rig.CellWidth >= SmallestCell || Rig.IsZoomedByHand;
            if (isLarge && due.All(b => IsVisible(b, 0))) return;

            // Several boards that do not fit are shown one after the other. The next one is the closest to where the player was.
            var next = due.OrderBy(b => Math.Abs(b.Timeline - nearTimeline)).First();
            var together = AsManyAsFit(due, next, 0);
            if (isLarge && together.Count < due.Count && together.All(b => IsVisible(b, 0))) return;
            Rig.Frame(Corners(together), 0, Rig.CellWidth >= SmallestCell ? Rig.CellWidth : 1.25f * SmallestCell);
        }

        /// <summary>This board, and the others from the closest one on, as long as the cells are large enough.</summary>
        List<(int Timeline, int Board)> AsManyAsFit(IEnumerable<(int Timeline, int Board)> boards, (int Timeline, int Board) first, float rightInset)
        {
            var together = new List<(int, int)> { first };
            foreach (var board in boards.Where(b => b != first).OrderBy(b => Math.Abs(b.Timeline - first.Timeline)))
                if (Rig.CellFor(Corners(together.Append(board)), rightInset) >= SmallestCell) together.Add(board);
            return together;
        }

        void LookAtPreview() => LookAtStep(new Step(Session.State, Session.Shown), PreviewInset);

        /// <summary>Makes sure the new board can be seen, if possible with the board it comes from and its neighbours.</summary>
        void LookAtStep(Step step, float rightInset)
        {
            var made = (step.Stone.Timeline, step.Stone.Board);
            // What a preview would send away is shown too, when there is room for it.
            var goes = Session.Pending != null && View.Table.Leaving is Timeline leaves ? new[] { (leaves.Id, leaves.Latest.Number) } : new (int, int)[0];
            // The board that it comes from, unless that has just drifted away.
            var from = Session.Shown.Timelines.Any(t => t.Id == step.Move.Timeline) ? new[] { (step.Move.Timeline, step.Move.Board) } : new (int, int)[0];
            var at = Session.Shown.Timelines.ToList().FindIndex(t => t.Id == made.Timeline);
            // Where moves happened again, the last board is the one that is played on.
            var last = step.LastBoard > step.Stone.Board ? new[] { (step.Stone.Timeline, step.LastBoard) } : new (int, int)[0];
            if (Rig.CellWidth >= SmallestCell && IsVisible(made, rightInset) && last.Concat(from).Concat(goes).All(b => IsVisible(b, rightInset))) return;
            var around = Session.Shown.Timelines
                .Where((t, i) => Math.Abs(i - at) <= 1 && t.BoardAt(made.Board) != null).Select(t => (t.Id, made.Board))
                .Concat(last).Concat(from).ToList();
            var together = AsManyAsFit(around, made, rightInset);
            // Nobody clicks on it, so it may be a little smaller than what is played on.
            if (Rig.CellFor(Corners(together.Concat(goes)), rightInset) >= .8f * SmallestCell) together.AddRange(goes);
            Rig.Frame(Corners(together), rightInset, Mathf.Max(Rig.CellWidth, 1.25f * SmallestCell));
        }

        /// <summary>The search is done. What it found is offered, unless the player has moved on meanwhile.</summary>
        void ShowSlip()
        {
            var done = reviewing!;
            reviewing = null;
            if (done.IsFaulted) Debug.LogException(done.Exception!.InnerException);
            if (done.IsFaulted || Session.State != reviewed) return;
            Slip = done.Result;
            Hud.Refresh(notice, lesson);
        }

        void LateUpdate()
        {
            Hud?.PlacePops();
            if (Hud == null || View.Table == null || (hiddenVersion == Rig.Version && hiddenState == Session.Shown && hiddenLit == View.IsLit)) return;
            (hiddenVersion, hiddenState, hiddenLit) = (Rig.Version, Session.Shown, View.IsLit);
            ShowHiddenBoards();
        }

        /// <summary>A sign at the edge of the window for every board to play that is outside, or behind something.</summary>
        public void ShowHiddenBoards()
        {
            var hidden = View.IsLit || Session.Pending != null || Session.State.ToMove == null || Session.IsOver || !(Rig.PanelSize.x > 0) ? new List<(int Timeline, int Board)>()
                : DueBoards().Where(b => !Rig.Shows(new[] { View.InSpace(new Spot(b.Timeline, b.Board, new Cell(0, 0))) }, 0)).ToList();
            Hud.ShowHidden(hidden.Select(b => (b.Timeline, Rig.ToPanel(View.InSpace(new Spot(b.Timeline, b.Board, new Cell(0, 0)))))).ToList(), Rig.PanelSize);
        }

        /// <summary>From a sign at the edge.</summary>
        public void LookAtDueBoard(int timeline)
        {
            var board = DueBoards().Where(b => b.Timeline == timeline).ToList();
            if (board.Count > 0) LookAt(board, 0, false);
        }

        bool IsVisible((int Timeline, int Board) board, float rightInset) => Rig.Shows(View.CornersOf(board.Timeline, board.Board), rightInset);

        void LookAt(IReadOnlyCollection<(int, int)> boards, float rightInset, bool mayZoomIn) => Rig.Glide(() => Frame(boards, rightInset, mayZoomIn));

        /// <summary>True while the strip says what the player could do, and what the opponent threatens.</summary>
        public bool IsHelping => ShowNearWins && lesson == null && Puzzle == null && Session.Pending == null && !Session.IsComputersTurn && Session.Ended == OnlineEnd.None;

        /// <summary>Tells the camera how much of the top is covered now: by the strip with the turn, a note, and the names of two sheets.</summary>
        void MeasureNotes()
        {
            var state = Session.State;
            var isWon = state.WinningLine != null || Session.Ended != OnlineEnd.None;
            var isHelping = IsHelping;
            var lines = new[] { Texts.Todo(state), isHelping ? Texts.Chance(state) : "", isHelping ? Texts.Danger(state) : "" }.Count(t => t != "");
            // In a run a note can be what the Magnifier found, or what a thing on the label does.
            var hasNote = lesson != null || Session.Message != "" || (View.IsLit && !isWon) || isAtSlip || (IsRunGame && notice != "");

            // Room for the word NOW between the strip and the boards, but three boards need the height themselves.
            var now = state.PlayableTimelines.Count < 3 ? 28 : 0;
            // A puzzle that went wrong has two buttons on its strip. A note may also be there for a hint that names a card.
            var puzzleExtra = Verdict == PuzzleState.Refuted && !isWon ? 44 : 0;
            Rig.NoteInset = (isWon ? 168 + ResultExtra(state) : 74 + now + 17 * lines + puzzleExtra) + (hasNote || (Puzzle != null && notice != "") ? 84 : 0)
                + (View.IsLit ? 42 : 0) + (CanHint ? 34 : 0)
                + (OnlineNote != "" ? 38 : 0) + (SecondsLeft != null ? 24 : 0);
        }

        /// <summary>True when the strip of the game that is over says a score: the player won a game that pays points.</summary>
        public bool HasScore => scorer != null && Session.State.WinningLine is Line win && win.Side != Session.Computer;

        /// <summary>
        /// How much higher the strip of a game that was won is than its name and one button: a line for the tally, and in a
        /// narrow window a second line for the tally and for a row over two timelines, and a second row when there are more
        /// than two buttons.
        /// </summary>
        float ResultExtra(GameState state)
        {
            if (Puzzle != null) return 0;
            var hasTally = lesson == null && !IsRunGame && Session.Computer != null && (Session.IsPractice || Session.Counts || Session.Rival == Rival.Stranger);
            // After a game that the computer won, a third button comes a moment later, and the room for it is kept at once.
            var buttons = 2 + (NextLevel != null || (Session.Computer != null && !Session.IsRemote && Session.Winner == Session.Computer) ? 1 : 0);
            return (hasTally ? 20 : 0) + (HasScore ? 20 : 0) + (!Hud.IsNarrow ? 0 : (hasTally ? 18 : 0) + (state.WinningLine?.IsCross == true ? 18 : 0) + (buttons > 2 ? 40 : 0));
        }

        void Frame(IReadOnlyCollection<(int Timeline, int Board)> boards, float rightInset, bool mayZoomIn) =>
            Rig.Frame(Corners(boards), rightInset, mayZoomIn ? Rig.WideCell : Mathf.Min(Rig.WideCell, Rig.CellWidth));

        List<Vector3> Corners(IEnumerable<(int Timeline, int Board)> boards) => boards.SelectMany(b => View.CornersOf(b.Timeline, b.Board)).ToList();

        void Click(Spot spot)
        {
            if (lesson == null || lesson.Allows(spot) || Session.State.Result != GameResult.InProgress)
            {
                Act(() => Session.Click(spot));
                return;
            }
            notice = lesson.Reply == null ? Texts.LessonHint : "";
            Hud.Refresh(notice, lesson);
        }

        /// <summary>Where each finger is that touches the table, and true from the second one until all are up.</summary>
        readonly Dictionary<int, Vector2> fingers = new Dictionary<int, Vector2>();
        bool isPinching;

        /// <summary>The cell of the first tap, and the game it was in. The second tap there plays.</summary>
        (Spot Spot, GameState Game)? aimed;

        /// <summary>True once a stone was played with two taps. Then nobody has to be told any more.</summary>
        bool knowsTwoTaps;

        /// <summary>One of two fingers has moved: what was between them follows, and grows as they move apart.</summary>
        void Pinch(int finger, Vector2 to)
        {
            if (fingers.Count != 2 || !fingers.ContainsKey(finger)) return;
            var other = fingers.First(f => f.Key != finger).Value;
            var from = fingers[finger];
            fingers[finger] = to;
            Rig.Pinch((from + other) / 2, (to + other) / 2, Mathf.Max((to - other).magnitude, 1) / Mathf.Max((from - other).magnitude, 1));
        }

        /// <summary>
        /// A click or a tap on a cell. A cell is smaller than a finger, and a stone that was played cannot always be taken
        /// back, so the first tap only shows it there. Whatever opens a preview does so at once: there it can be cancelled.
        /// </summary>
        void Tap(Spot spot)
        {
            var state = Session.State;
            if (Session.Ended != OnlineEnd.None) return;
            var isPlain = Session.Pending == null && Session.Wants == Card.None && !Session.IsComputersTurn && !state.IsOld(spot.Timeline, spot.Board)
                && (lesson == null || lesson.Allows(spot)) && state.TryApply(new Move(spot.Timeline, spot.Board, spot.Cell)).Error == MoveError.None;
            if (!IsTouch || !isPlain || (aimed is (Spot Spot, GameState Game) first && first.Spot.Equals(spot) && first.Game == state))
            {
                knowsTwoTaps |= isPlain;
                aimed = null;
                View.Hover(null);
                Click(spot);
                return;
            }
            aimed = (spot, state);
            View.Hover(spot);
            if (!knowsTwoTaps) Say(Texts.TapAgain);
        }

        void ListenTo(VisualElement root, VisualElement surface)
        {
            // Before any button gets it: a second click on "Chơi" must not play a stone on the board that was behind it.
            root.RegisterCallback<PointerDownEvent>(e =>
            {
                var at = (Vector2)e.position;
                // A finger never plays with one tap, so a second one that comes soon is meant.
                isSecondPress = !IsTouch && Clock.Now - lastPress.Time < DoubleClickSeconds && (at - lastPress.At).magnitude < DragFrom;
                lastPress = (Clock.Now, at);
            }, TrickleDown.TrickleDown);
            surface.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.pointerType == UnityEngine.UIElements.PointerType.touch)
                {
                    fingers[e.pointerId] = e.position;
                    if (fingers.Count > 1)
                    {
                        // What the first finger began was no tap.
                        (pressedAt, isPinching) = (null, true);
                        View.Hover(null);
                        aimed = null;
                        surface.CapturePointer(e.pointerId);
                        return;
                    }
                }
                if (pressedAt != null || (isSecondPress && e.button == 0)) return;
                pressedAt = draggedTo = e.position;
                button = e.button;
                isDragging = false;
                isTurning = e.button == 1 || e.altKey || e.shiftKey;
                surface.CapturePointer(e.pointerId);
            });
            surface.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (isPinching)
                {
                    Pinch(e.pointerId, e.position);
                    return;
                }
                if (!(pressedAt is Vector2 start))
                {
                    View.Hover(View.IsLit || Session.IsComputersTurn || Session.Ended != OnlineEnd.None ? null : View.SpotAt(e.position));
                    return;
                }
                isDragging |= ((Vector2)e.position - start).magnitude >= DragFrom;
                if (!isDragging) return;
                View.Hover(null);
                aimed = null;
                if (isTurning) Rig.Orbit((Vector2)e.position - draggedTo);
                else Rig.Pan(draggedTo, e.position);
                draggedTo = e.position;
            });
            surface.RegisterCallback<PointerUpEvent>(e =>
            {
                fingers.Remove(e.pointerId);
                if (isPinching)
                {
                    // Until every finger is up, none of them taps or drags.
                    isPinching = fingers.Count > 0;
                    surface.ReleasePointer(e.pointerId);
                    return;
                }
                if (e.button != button) return;
                var isClick = pressedAt != null && !isDragging;
                pressedAt = null;
                surface.ReleasePointer(e.pointerId);
                if (!isClick) return;
                if (View.IsLit) LightOff();
                else if (button == 1) Act(Session.Cancel);
                else if (button == 0 && View.SpotAt(e.position) is Spot spot) Tap(spot);
            });
            surface.RegisterCallback<PointerCaptureOutEvent>(_ => pressedAt = null);
            surface.RegisterCallback<PointerCancelEvent>(e =>
            {
                fingers.Remove(e.pointerId);
                isPinching &= fingers.Count > 0;
            });
            surface.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                // A finger leaves the screen after every tap, and what it marked stays.
                if (!IsTouch) View.Hover(null);
            });
            surface.RegisterCallback<WheelEvent>(e =>
            {
                EndJourney();
                Rig.Zoom(e.mousePosition, Mathf.Clamp(Mathf.Exp(-.03f * e.delta.y), .8f, 1.25f));
            });
        }

        void Update()
        {
            if (Hud == null) return;
            Speaker.Update();
            FollowTheWin();
            FollowTheJourney();
            FollowOnline();
            if (planned != null && MayGoOn) DoPlanned();
            if (reviewing != null && reviewing.IsCompleted) ShowSlip();
            if (advising != null && advising.IsCompleted) ShowAdvice();
            if (modifiers.Any(Input.GetKey))
            {
                if (Input.GetKeyDown(KeyCode.Z)) Hud.Press(KeyCode.Z);
                if (Input.GetKeyDown(KeyCode.V) && Hud.IsTyping) Hud.PasteCode(GUIUtility.systemCopyBuffer);
                return;
            }
            if (Hud.IsTyping)
                foreach (var letter in Input.inputString) Hud.Type(letter);
            foreach (var key in Hud.Keys)
                if (Input.GetKeyDown(key)) Hud.Press(key);
        }
    }
}
