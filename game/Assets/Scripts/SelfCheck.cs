using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Caro5D.Play;
using Caro5D.Rules;
using UnityEngine;
using UnityEngine.UIElements;
using Debug = UnityEngine.Debug;

namespace Caro5D.Game
{
    /// <summary>
    /// Only with -batchmode: draws into textures instead of a window, does what the arguments say and quits. The exit code
    /// is 1 when anything went wrong.
    /// </summary>
    public sealed partial class SelfCheck : MonoBehaviour
    {
        Camera lens = null!;
        RenderTexture picture = null!, panel = null!;
        bool failed;
        Vector2 lastClick;

        /// <summary>One check breaks the computer. The errors with this text are the ones it wants.</summary>
        const string OnPurpose = "broken on purpose";
        int brokenOnPurpose;

        /// <summary>-open game.txt, cut after -moves. Without it the app begins with the start screen.</summary>
        public GameState? Game { get; private set; }

        /// <summary>-saves: where to save the games, or nothing to save none.</summary>
        public string? SavesFolder => Argument("-saves");

        /// <summary>-scale: pixels per panel point.</summary>
        public float Scale { get; private set; } = 1;

        /// <summary>-vietnamese, else English.</summary>
        public Language Language => Has("-vietnamese") ? Language.Vietnamese : Language.English;

        /// <summary>-touch: as on a phone, with fingers and without keys.</summary>
        public bool IsTouch => Has("-touch");

        /// <summary>-animate: the boards slide and turn as in the real game, and nothing waits for them.</summary>
        public bool Moves => Has("-animate");

        static string? Argument(string name)
        {
            var arguments = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(arguments, name);
            return index < 0 || index + 1 == arguments.Length ? null : arguments[index + 1];
        }

        static bool Has(string name) => Environment.GetCommandLineArgs().Contains(name);

        void Awake()
        {
            Application.logMessageReceived += (text, trace, type) =>
            {
                if (type == LogType.Log || type == LogType.Warning) return;
                if (text.Contains(OnPurpose))
                {
                    brokenOnPurpose++;
                    return;
                }
                failed = true;
                Say($"{type}: {text}\n{trace}");

                // Whatever was going to happen next does not happen any more.
                if (type == LogType.Exception) Application.Quit(1);
            };

            if (Argument("-scale") is string scale) Scale = float.Parse(scale, CultureInfo.InvariantCulture);
            var size = (Argument("-size") ?? "1280x800").Split('x').Select(int.Parse).ToArray();
            picture = new RenderTexture(size[0], size[1], 24) { antiAliasing = 4 };
            panel = new RenderTexture(size[0], size[1], 24);

            if (!(Argument("-open") is string file)) return;
            var game = GameRecord.Read(File.ReadAllText(file));
            // A negative number counts from the end: -1 is the game without its last move.
            if (Argument("-moves") is string moves)
                game = game.History.Take(int.Parse(moves) < 0 ? game.History.Count + int.Parse(moves) : int.Parse(moves))
                    .Aggregate(GameState.Start(game.Setup), (state, move) => state.TryApply(move).State);
            Game = game;
        }

        /// <summary>No check takes this long. One that waits for something that never comes must not wait forever.</summary>
        void Update()
        {
            // Losing a whole game against the computer, and looking for where it slipped, takes longer than the rest. So do whole games over the internet.
            var LongestSeconds = Has("-film") || Has("-demo") ? 1500 : Has("-review") || Has("-computer") || Has("-strangers") || Has("-online") ? 150 : 60;
            if (Time.realtimeSinceStartup < LongestSeconds || failed) return;
            Debug.LogError("this check does not come to an end");
            Application.Quit(1);
        }

        static void Say(string text) => Console.WriteLine(text);

        /// <summary>The camera draws into one texture, which lies behind the panel, and the panel draws into another one.</summary>
        public void DrawInto(Camera lens, PanelSettings settings, VisualElement surface)
        {
            this.lens = lens;
            lens.targetTexture = picture;
            surface.style.backgroundImage = Background.FromRenderTexture(picture);
            settings.targetTexture = panel;
            settings.clearColor = true;
        }

        public IEnumerator Run(App app)
        {
            if (Argument("-demo") is string demo)
            {
                yield return Demo(app, demo);
                Application.Quit(failed ? 1 : 0);
                yield break;
            }
            if (Argument("-film") is string film)
            {
                yield return Film(app, film);
                Application.Quit(failed ? 1 : 0);
                yield break;
            }
            if (Argument("-look") is string look) app.LookFrom(Enum.Parse<Look>(look, true));
            if (Argument("-turn") is string turned) TurnTo(app, turned.Split(' ').Select(int.Parse).ToArray());
            if (Argument("-replay") is string record) yield return Replay(app, File.ReadAllText(record));
            if (Has("-drag")) yield return Drag(app);
            if (Has("-start")) yield return StartScreen(app);
            if (Has("-lesson")) yield return Learn(app);
            if (Has("-undo")) yield return Undo(app);
            if (Argument("-computer") is string player) yield return AgainstComputer(app, Enum.Parse<Side>(player));
            if (Argument("-follow") is string followed) yield return Follow(app, GameRecord.Read(File.ReadAllText(followed)));
            if (Has("-orbit")) yield return Orbit(app);
            if (Has("-double")) yield return DoubleClick(app);
            if (Has("-hits")) Hits(app);
            if (Has("-lights")) yield return Lights(app);
            if (Has("-near-wins")) yield return NearWinsInTheStrip(app);
            if (Has("-signs")) yield return SignsWhileMoving(app);
            if (Has("-broken-computer")) yield return BrokenComputer(app);
            if (Has("-tally")) yield return Tally(app);
            if (Has("-review")) yield return Review(app);
            if (Has("-sounds")) yield return Hear(app);
            if (Has("-win-drawn")) yield return WinDrawn(app);
            if (Has("-puzzles")) yield return SolvePuzzles(app);
            if (Has("-points")) yield return Points(app);
            if (Has("-run")) yield return PlayARun(app);
            if (Has("-help")) yield return HelpInARun(app);
            if (Has("-boss")) yield return Boss(app);
            if (Has("-full")) yield return FullOfThings(app);
            if (Has("-rule-items")) yield return RuleItems(app);
            if (Has("-time-machine")) yield return TimeMachine(app);
            if (Has("-overview")) yield return LookOver(app);
            if (Has("-online")) yield return WithAFriend(app);
            if (Has("-strangers")) yield return WithStrangers(app);
            if (Has("-no-server")) yield return WithoutAServer(app);
            if (Has("-fingers")) yield return Fingers(app);
            // For a picture: the first moment of the game against this opponent of a run.
            if (Argument("-against") is string number)
            {
                var run = Caro5D.Play.Run.Start(1, RunBook.New.Unlocked);
                for (var i = 1; i < int.Parse(number); i++) run = run.AfterGame(run.Player == Side.X ? GameResult.XWins : GameResult.OWins, 300).LeaveShop();
                app.ContinueWith(run);
                yield return WaitUntil(() => !app.IsBusy && !app.Session.IsComputersTurn, "the computer");
            }
            if (Argument("-cancel") is string cancelled) yield return CancelPreview(app, Move.Parse(cancelled));

            // For pictures: a puzzle at its start, or the list of them.
            if (Argument("-puzzle") is string opened)
            {
                app.Hud.ShowStart(false);
                app.StartPuzzle(int.Parse(opened));
                for (var i = 0; i < 3; i++) yield return null;
            }
            if (Has("-puzzle-list")) app.Hud.ShowPuzzles();
            if (Has("-plain")) app.ToggleNearWins();
            if (Has("-rules"))
            {
                app.Hud.ShowRules();
                for (var i = 0; i < 4; i++) yield return null;
                var page = app.Rig.Surface.panel.visualTree.Q("rules").Q("card").worldBound;
                if (page.width < 640) Debug.LogError($"the page with the rules is only {page.width} wide");
            }
            var preview = Argument("-preview");
            if (preview != null)
            {
                var move = Move.Parse(preview);
                app.Session.Want(move.Card);
                app.Session.Click(new Spot(move.Timeline, move.Board, move.Cell));
                app.Session.ChooseCard(move.Card);
                if (app.Session.Pending == null || app.Session.Message != "") Debug.LogError($"cannot preview {preview}: {app.Session.Message}");
            }
            if (Argument("-puzzle") != null || Has("-puzzle-list") || Argument("-follow") != null || Has("-lesson") || Has("-near-wins") || Argument("-computer") != null || Has("-tally") || Has("-review") || Has("-sounds") || Has("-win-drawn") || Has("-puzzles") || Has("-points") || Has("-run") || Has("-help") || Has("-boss") || Has("-full") || Has("-rule-items") || Has("-time-machine") || Has("-overview") || Has("-online") || Has("-strangers") || Has("-no-server") || Has("-fingers") || Argument("-against") != null)
            {
                app.View.Finish();
                if (Argument("-shot") is string picture) yield return Shoot(picture);
                Application.Quit(failed ? 1 : 0);
                yield break;
            }
            app.Refresh();
            if (Argument("-frame") is string corners) FrameBoards(app, corners.Split(' ').Select(int.Parse).ToArray());
            else if (Argument("-look") != null) app.LookFrom(app.Rig.Look);
            else app.LookAtEverything(preview != null ? App.PreviewInset : 0);

            if (Argument("-light") is string times) for (var i = 0; i < int.Parse(times); i++) app.NextLight();

            Spot? hover = null;
            if (Argument("-hover") is string at)
            {
                var spot = Move.Parse(at);
                hover = new Spot(spot.Timeline, spot.Board, spot.Cell);
                app.View.Hover(hover);
            }

            if (Argument("-freeze") is string seconds)
            {
                app.Refresh(MotionStart.Move);
                app.View.Freeze(float.Parse(seconds, CultureInfo.InvariantCulture));
            }
            if (Has("-time")) Measure(app);
            if (Has("-items"))
            {
                ShowItems(app);
                yield return null;
            }
            if (Argument("-shot") is string shot) yield return Shoot(shot);
            Application.Quit(failed ? 1 : 0);
        }

        /// <summary>For a picture: every item of a run, large and as small as it is by the player's label.</summary>
        static void ShowItems(App app)
        {
            var page = new VisualElement { name = "all-items" };
            page.StretchToParentSize();
            page.style.flexDirection = FlexDirection.Row;
            page.style.flexWrap = Wrap.Wrap;
            page.style.backgroundColor = (Color)Palette.OldPaper;
            foreach (Item item in Enum.GetValues(typeof(Item)))
            {
                var box = new VisualElement();
                box.style.width = 156;
                box.style.height = 190;
                box.style.alignItems = Align.Center;
                foreach (var size in new[] { 112, 28 })
                {
                    var drawing = Drawings.Of(item, "item-picture");
                    drawing.style.width = drawing.style.height = size;
                    box.Add(drawing);
                }
                box.Add(new Label(item.ToString()));
                page.Add(box);
            }
            app.Rig.Surface.panel.visualTree.Add(page);
        }

        /// <summary>Plays a recorded game again with mouse events, and compares the result with the record, move by move.</summary>
        IEnumerator Replay(App app, string record)
        {
            var game = GameRecord.Read(record);
            app.Hud.ShowStart(false);
            app.StartGame(game.Setup);
            int moves = 0, notices = 0;
            foreach (var move in game.History)
            {
                yield return Play(app, move);
                if (app.Hud.Message.Contains(Texts.NotSaved)) notices++;
                var played = app.Session.State.History;
                if (played.Count == ++moves && played[moves - 1].ToString() == move.ToString()) continue;
                Debug.LogError($"move {moves}, {move}, was not played. The last one is {(played.Count > 0 ? played[played.Count - 1].ToString() : "none")}. {app.Hud.Message}");
                yield break;
            }
            if (notices != (Has("-expect-notice") ? 1 : 0)) Debug.LogError($"{notices} moves said that the game is not saved");
            if (GameRecord.Write(app.Session.State) != record) Debug.LogError("the game is different from the record");
            if (app.View.IsLit != (app.Session.State.WinningLine?.IsCross == true) && !Moves) Debug.LogError("a row over two timelines that wins is shown on the light table, and nothing else");
        }

        /// <summary>Starts a game for two people.</summary>
        IEnumerator PlayTogether(App app)
        {
            yield return Click(app, "two-players");
            yield return Click(app, "play");
        }

        /// <summary>Plays one move with the mouse, card and preview included.</summary>
        IEnumerator Play(App app, Move move)
        {
            var spot = new Spot(move.Timeline, move.Board, move.Cell);
            app.Rig.Glide(() => app.Rig.Frame(app.View.CornersOf(spot.Timeline, spot.Board).ToList(), App.PreviewInset, app.Rig.WideCell));
            while (app.Rig.IsGliding) yield return null;
            var side = GameState.MoverOf(move.Board);
            if (move.Card != Card.None) yield return Click(app, $"{(move.Card.IsRotation() ? "rotate" : "expand")}-{side}");
            yield return Click(app, app.Rig.ToPanel(app.View.InSpace(spot)));
            if (move.Card != Card.None) yield return Click(app, $"card-{move.Card}");
            if (app.Session.Pending != null) yield return Click(app, "confirm");
        }

        /// <summary>
        /// Plays against the computer with the mouse until somebody wins, or for as many -steps as asked for. The moves of the player
        /// come from the same bot. Whatever is clicked while the computer thinks does nothing. Then the last stone is taken back.
        /// </summary>
        IEnumerator AgainstComputer(App app, Side player)
        {
            yield return Click(app, $"play-{player}");
            var level = Argument("-level") is string chosen ? Enum.Parse<Level>(chosen) : Level.Easy;
            if (Argument("-level") != null) yield return Click(app, $"level-{level}");
            if (Has("-full")) yield return Click(app, "full-game");
            yield return Click(app, "play");
            var begun = app.Session.State.Setup;
            if (begun.Timelines != 1 || begun.X.ExpandCards != (Has("-full") ? 1 : 0)) Debug.LogError($"the game began with {begun.Timelines} timelines and {begun.X.ExpandCards} cards");
            if (app.Session.Computer != player.Opponent() || app.Level != level) Debug.LogError($"the computer plays {app.Session.Computer}, {app.Level}");
            var limit = Argument("-steps") is string steps ? int.Parse(steps) : int.MaxValue;
            var longest = 0.0;
            for (var step = 0; step < limit; step++)
            {
                while (app.IsBusy) yield return null;
                if (app.Session.State.Result != GameResult.InProgress) break;
                if (app.Session.State.ToMove != player) Debug.LogError("the computer does not play");

                var before = app.Session.State;
                if (before.History.Count > 0)
                {
                    // After a jump the board that was made is on another timeline, the first or the last one. When that is far away,
                    // both boards together would be too small to read.
                    var last = before.History[before.History.Count - 1];
                    var isJump = before.Timelines.FirstOrDefault(t => t.Id == last.Timeline)?.Latest.Number != last.Board + 1;
                    var made = (player == Side.O ? before.Timelines.Last() : before.Timelines.First()).Id;
                    if (isJump && last.Timeline == 0 && !app.Rig.Shows(app.View.CornersOf(last.Timeline, last.Board), 0))
                        Debug.LogError($"the computer played {last}, and the board it went back to is not seen");
                }
                var watch = Stopwatch.StartNew();
                var move = new Bot(step).Choose(before);
                longest = Math.Max(longest, watch.Elapsed.TotalSeconds);
                yield return Play(app, move);
                var played = app.Session.State.History;
                if (played.Count <= before.History.Count || played[before.History.Count].ToString() != move.ToString())
                    Debug.LogError($"{move} was not played. {app.Hud.Message}");
                if (!app.Session.IsComputersTurn) continue;

                // Only when things take their time, as in a real window.
                var count = played.Count;
                var state = app.Session.State;
                var free = Enumerable.Range(0, 49).Select(i => new Cell(i % 7 - 3, i / 7 - 3)).First(c => state.Timelines[0].Latest[c] == null);
                yield return Press(app, app.Rig.ToPanel(app.View.InSpace(new Spot(0, state.Timelines[0].Latest.Number, free))));
                if (app.Session.IsComputersTurn && app.Session.State.History.Count != count) Debug.LogError("the player played for the computer");
            }
            while (app.IsBusy) yield return null;

            var end = app.Session.State;
            var replayed = GameState.Start(end.Setup);
            foreach (var move in end.History)
            {
                // In a check the computer begins to count at the number of moves.
                if (replayed.ToMove != player && new Bot(replayed.History.Count, level).Choose(replayed).ToString() != move.ToString())
                    Debug.LogError($"{move} is not what the computer plays at the level {level}");
                replayed = replayed.TryApply(move).State;
            }
            Say(FormattableString.Invariant($"{end.History.Count} moves, {end.Result}, {end.Timelines.Count} timelines, the bot needs {longest:F2} s at most"));
            if (Argument("-shot") != null) yield break;
            yield return Click(app, "undo");
            var now = app.Session.State;
            var old = now.Timelines.Sum(t => t.Boards.Count - 1);
            if (app.View.KeptBoards > old) Debug.LogError($"{app.View.KeptBoards} old boards are kept, but there are only {old}");
            if (now.ToMove != player || now.History.Count >= end.History.Count) Debug.LogError($"after taking a stone back it is the turn of {now.ToMove}");
            foreach (var file in SavesFolder != null ? Directory.GetFiles(SavesFolder) : new string[0])
                if (File.ReadAllText(file) != GameRecord.Write(now)) Debug.LogError("the saved game is a different one");
        }

        /// <summary>The computer cannot choose a move. It is reported, and the game goes on all the same.</summary>
        IEnumerator BrokenComputer(App app)
        {
            app.Think = (seed, level, state) => throw new InvalidOperationException(OnPurpose);
            yield return Click(app, "play");
            for (var turn = 1; turn <= 3; turn++)
            {
                yield return Click(app, app.Rig.ToPanel(app.View.InSpace(new Spot(0, app.Session.State.PresentNumber!.Value, new Cell(turn, turn)))));
                if (app.Session.IsComputersTurn || app.Session.State.History.Count != 2 * turn) Debug.LogError($"the game does not go on after {app.Session.State.History.Count} moves");
            }
            if (brokenOnPurpose != 3) Debug.LogError($"{brokenOnPurpose} errors were reported");
        }

        /// <summary>Presses on a sign at the edge and lets go while the camera moves, as right after a move.</summary>
        IEnumerator SignsWhileMoving(App app)
        {
            FrameBoards(app, new[] { 0, 0, 0, 0 });
            for (var i = 0; i < 4; i++) yield return null;
            var (id, number) = (app.Session.State.PlayableTimelines.Max(), app.Session.State.PresentNumber!.Value);
            var corners = app.View.CornersOf(id, number).ToList();
            if (app.Rig.Shows(corners, 0)) Debug.LogError($"timeline {id} is seen before the click");
            var at = app.Rig.Surface.panel.visualTree.Q($"hidden-{id}").worldBound.center;
            Send(app, EventType.MouseMove, at);
            Send(app, EventType.MouseDown, at);
            app.Rig.Pan(at, at + new Vector2(0, 5));
            for (var i = 0; i < 3; i++) yield return null;
            Send(app, EventType.MouseUp, at);
            yield return null;
            if (!app.Rig.Shows(corners, 0)) Debug.LogError($"the click on the sign to timeline {id} was lost");
        }

        /// <summary>Presses on a free cell, moves the mouse and lets go: the table moves, and no stone is played.</summary>
        IEnumerator Drag(App app)
        {
            yield return PlayTogether(app);
            var start = app.Rig.ToPanel(app.View.InSpace(new Spot(0, 0, new Cell(0, 0))));
            var end = start + new Vector2(40, 0);
            Send(app, EventType.MouseDown, start);
            for (var i = 1; i <= 8; i++) Send(app, EventType.MouseMove, Vector2.Lerp(start, end, i / 8f));
            Send(app, EventType.MouseUp, end);
            yield return null;

            var now = app.Rig.ToPanel(app.View.InSpace(new Spot(0, 0, new Cell(0, 0))));
            if (app.Session.State.History.Count > 0) Debug.LogError("dragging played a stone");
            if ((now - end).magnitude > 1) Debug.LogError($"the cell is at {now}, but the mouse is at {end}");
        }

        /// <summary>Nothing lies over it and it is in the window. The library also finds what is far outside, where no mouse and no finger comes.</summary>
        static bool IsInReach(VisualElement root, VisualElement target) =>
            root.worldBound.Contains(target.worldBound.min) && root.worldBound.Contains(target.worldBound.max) && root.panel.Pick(target.worldBound.center) == target;

        /// <summary>Clicks in the middle of a button, if that is what the mouse finds there.</summary>
        IEnumerator Click(App app, string button)
        {
            yield return null;
            yield return null;
            var root = app.Rig.Surface.panel.visualTree;
            var target = root.Q(button);
            // What kind of game Play begins is behind one more button.
            if (target != null && !IsShown(target) && root.Q("setup").Q(button) != null)
            {
                yield return Click(app, "change");
                yield return null;
                yield return null;
            }
            if (target == null) Debug.LogError($"there is no {button}");
            else if (!IsInReach(root, target)) Debug.LogError($"{button} is covered or outside the window");
            else yield return Click(app, target.worldBound.center);
        }

        /// <summary>A person needs a moment before clicking at the same place again. Sooner, it is a double click.</summary>
        IEnumerator Click(App app, Vector2 at)
        {
            if ((at - lastClick).magnitude < 10) yield return new WaitForSecondsRealtime(App.DoubleClickSeconds + .1f);
            lastClick = at;
            yield return Press(app, at);
        }

        static IEnumerator Press(App app, Vector2 at)
        {
            Send(app, EventType.MouseMove, at);
            Send(app, EventType.MouseDown, at);
            Send(app, EventType.MouseUp, at);
            yield return null;
        }

        static void Send(App app, EventType type, Vector2 at, int button = 0)
        {
            var mouse = new Event { type = type, mousePosition = at, button = button, clickCount = 1 };
            using EventBase sent = type == EventType.MouseDown ? PointerDownEvent.GetPooled(mouse)
                : type == EventType.MouseUp ? PointerUpEvent.GetPooled(mouse) : (EventBase)PointerMoveEvent.GetPooled(mouse);
            app.Rig.Surface.panel.visualTree.SendEvent(sent);
        }

        /// <summary>-turn "pitch yaw": as if the player had turned the camera there.</summary>
        static void TurnTo(App app, int[] angles)
        {
            app.LookFrom(Look.Straight);
            app.Rig.Orbit(new Vector2(0, -1e6f));
            app.Rig.Orbit(new Vector2(angles[1], angles[0] - CameraRig.LowestPitch) / CameraRig.DegreesPerPoint);
        }

        /// <summary>The game gets what was chosen on the start screen, also when the language changes in between.</summary>
        IEnumerator StartScreen(App app)
        {
            // Few things to choose from at first. What Play begins is said in one line, and the choices behind it are one click away.
            var root = app.Rig.Surface.panel.visualTree;
            var buttons = root.Q("start").Query<Button>().ToList().Where(IsShown).Select(b => b.name).ToList();
            if (buttons.Count > 9 || !buttons.Contains("play") || !buttons.Contains("learn") || !buttons.Contains("run")) Debug.LogError($"the start screen shows {string.Join(", ", buttons)}");
            // The music begins with this page, so it can be turned off on it.
            foreach (var isOn in new[] { false, true })
            {
                yield return Click(app, "start-music");
                if (app.Speaker.Music.IsOn != isOn || root.Q("start-music").Q<Label>().text != Texts.MusicIs(isOn)) Debug.LogError($"the button for the music does not turn it {(isOn ? "on" : "off")}");
            }
            string Summary() => root.Q<Label>("summary").text;
            if (Summary() != Texts.Summary(GameSetup.First, Side.O, Level.Easy)) Debug.LogError($"Play begins \"{Summary()}\"");
            // Every game begins with one board, unless the player asks for two.
            if ((app.Hud.Chosen.Timelines, app.Hud.Chosen.X.ExpandCards) != (1, 0)) Debug.LogError($"somebody new starts with {app.Hud.Chosen.Timelines} timelines and {app.Hud.Chosen.X.ExpandCards} cards");
            foreach (var (button, timelines, cards) in new[] { ("full-game", 1, 1), ("first-game", 1, 0) })
            {
                yield return Click(app, button);
                var chosen = app.Hud.Chosen;
                if ((chosen.Timelines, chosen.X.ExpandCards, chosen.O.RotateCards) != (timelines, cards, cards) || !app.Rig.Surface.panel.visualTree.Q(button).ClassListContains("on"))
                    Debug.LogError($"{button} has {chosen.Timelines} timelines and {chosen.X.ExpandCards} cards");
            }
            // Interference comes with two timelines, and goes with them.
            foreach (var (button, timelines, echoes) in new[] { ("interference", 2, true), ("two-timelines", 1, false), ("interference", 2, true), ("full-game", 2, true) })
            {
                yield return Click(app, button);
                if (Argument("-stop") == "interference" && button == "full-game") yield break;
                var chosen = app.Hud.Chosen;
                if ((chosen.Timelines, chosen.Echoes) != (timelines, echoes) || root.Q("interference").ClassListContains("on") != echoes || IsShown(root.Q("about-interference")) != echoes)
                    Debug.LogError($"after {button} there are {chosen.Timelines} timelines, with interference: {chosen.Echoes}");
            }
            yield return Click(app, "two-timelines");
            foreach (var button in new[] { "full-game", "play-O", "two-timelines", "level-Normal" }) yield return Click(app, button);
            // For a picture of the page with all its choices.
            if (Argument("-stop") == "choices") yield break;
            var chosenNow = Texts.Summary(app.Hud.Chosen, Side.X, Level.Normal);
            if (Summary() != chosenNow || app.Hud.Chosen.Timelines != 2) Debug.LogError($"Play begins \"{Summary()}\" and not \"{chosenNow}\"");
            foreach (var button in new[] { "language-Vietnamese", "play" }) yield return Click(app, button);
            var setup = app.Session.State.Setup;
            var got = string.Join(" ", new[] { setup.X, setup.O }.Select(p => $"{p.Jumps},{p.ExpandCards},{p.RotateCards},{p.Stones.Count}"));
            if (app.Level != Level.Normal) Debug.LogError($"the computer plays {app.Level}");
            // The button for two timelines was pressed once, and that turned them on.
            if (got != "99,1,1,2 99,1,1,2" || setup.Timelines != 2) Debug.LogError($"the game starts with {got} and {setup.Timelines} timelines");
            var turn = app.Rig.Surface.panel.visualTree.Q("turn").Q<Label>().text;

            // The ruler stays as low as the camera takes for granted, or it lies over the boards. The panel needs some frames for its layout.
            for (var i = 0; i < 4; i++) yield return null;
            var ruler = app.Rig.Surface.panel.visualTree.Q("ruler").worldBound;
            if (ruler.yMin < app.Rig.Bottom) Debug.LogError($"the ruler begins at {ruler.yMin}, and boards are shown down to {app.Rig.Bottom}");
            if (turn != "Tới lượt bạn" || app.Session.State.History.Count != 2) Debug.LogError($"it says {turn} after {app.Session.State.History.Count} moves");
        }

        /// <summary>Clicks where the lesson points, and once somewhere else, until it is over.</summary>
        IEnumerator Learn(App app)
        {
            yield return Click(app, "learn");
            var limit = Argument("-steps") is string steps ? int.Parse(steps) : 20;
            for (var step = 0; step < limit && app.Session.State.Result == GameResult.InProgress; step++)
            {
                while (app.IsBusy) yield return null;
                if (app.Session.Pending != null)
                {
                    yield return Click(app, "confirm");
                    continue;
                }
                var target = app.View.PointedAt[0];
                var played = app.Session.State.History.Count;
                yield return Click(app, app.Rig.ToPanel(app.View.InSpace(new Spot(target.Timeline, target.Board, new Cell(target.Cell.X, target.Cell.Y - 1)))));
                if (app.Session.State.History.Count != played || app.Session.Pending != null) Debug.LogError("a wrong cell was played");
                yield return Click(app, app.Rig.ToPanel(app.View.InSpace(target)));
                if (app.Session.State.History.Count == played && app.Session.Pending == null) Debug.LogError($"{target} was not played. {app.Hud.Message}");
            }
            while (app.IsBusy) yield return null;
            if (limit == 20 && (app.Session.State.WinningLine?.IsCross != true || !app.View.IsLit)) Debug.LogError("the lesson does not end on the light table");
            if (limit != 20) yield break;

            // From the lesson straight into the first game, against the easy computer.
            var next = app.Rig.Surface.panel.visualTree.Q("play-again")?.Q<Label>().text;
            if (next != Texts.PlayFirstGame) Debug.LogError($"after the lesson the button says \"{next}\"");
            yield return Click(app, "play-again");
            yield return WaitUntil(() => !app.IsBusy, "the first game to begin");
            var first = app.Session.State;
            if (first.History.Count != 0 || first.Setup.Timelines != 1 || first.Setup.X.ExpandCards + first.Setup.X.RotateCards != 0 || app.Session.Computer != Side.O || app.Level != Level.Easy)
                Debug.LogError($"after the lesson: {first.History.Count} moves, {first.Setup.Timelines} timelines, the computer plays {app.Session.Computer} at {app.Level}");
        }

        /// <summary>Waits for something that should come by itself, but not forever.</summary>
        static IEnumerator WaitUntil(Func<bool> isThere, string what, float seconds = 5)
        {
            var until = Time.realtimeSinceStartup + seconds;
            while (!isThere() && Time.realtimeSinceStartup < until) yield return null;
            if (!isThere()) Debug.LogError($"waited in vain for {what}");
        }

        /// <summary>True when neither the element nor anything around it is hidden.</summary>
        static bool IsShown(VisualElement? element)
        {
            for (var inner = element; inner != null; inner = inner.parent)
                if (inner.resolvedStyle.display == DisplayStyle.None) return false;
            return element != null;
        }

        /// <summary>
        /// Every kind of move asks for its sounds, a button for its tap, taking back for the rubber. With the sound off nothing is
        /// asked for, and ten sounds at once do not pile up.
        /// </summary>
        IEnumerator Hear(App app)
        {
            // Nobody clicks as fast as a check. Without a pause everything would be at once, where the fifth sound is dropped.
            static IEnumerator Pause()
            {
                yield return new WaitForSecondsRealtime(.2f);
            }

            var heard = app.Speaker.Heard;
            var root = app.Rig.Surface.panel.visualTree;
            string Since(int count) => string.Join(" ", heard.Skip(count));
            string Of(GameState before) => string.Join(" ", Sounds.Of(before, app.Session.State));

            // A check goes the whole way of a sound, so that it cannot break unseen. Nobody hears it: the listener is turned down.
            if (UnityEngine.Object.FindObjectsByType<AudioListener>().Length != 1) Debug.LogError("exactly one AudioListener has to be there, or nobody hears a sound");
            if (AudioListener.volume != 0) Debug.LogError("a check must not make noise: the listener is not turned down");

            var before = app.Session.State;
            var count = heard.Count;
            var plain = new Move(0, before.PresentNumber!.Value, new Cell(1, -1));
            yield return Play(app, plain);
            if (app.Session.State == before || Since(count) != Of(before) || !Since(count).Contains($"Stone{before.ToMove}"))
                Debug.LogError($"a stone sounds like \"{Since(count)}\", not like \"{Of(before)}\"");

            // The stone is on its way out: the source plays it, and the clock of the sound runs.
            var (clock, isPlayed) = (AudioSettings.dspTime, false);
            for (var until = Time.realtimeSinceStartup + .2f; Time.realtimeSinceStartup < until;)
            {
                isPlayed |= app.Speaker.IsPlaying;
                yield return null;
            }
            if (app.Speaker.Started != heard.Count) Debug.LogError($"{heard.Count} sounds were asked for and {app.Speaker.Started} started");
            if (!isPlayed || !(AudioSettings.dspTime > clock)) Debug.LogError("the stone was started, but the source does not play it");
            count = heard.Count;
            yield return Click(app, "undo");
            if (Since(count) != "Press Erase") Debug.LogError($"taking back sounds like \"{Since(count)}\"");

            // With a card, through the preview: three buttons, then the move.
            yield return Pause();
            count = heard.Count;
            yield return Play(app, new Move(plain.Timeline, plain.Board, plain.Cell, Card.Expand));
            if (Since(count) != "Press Press Press " + Of(before) || !Of(before).StartsWith("Card Stone"))
                Debug.LogError($"a stone with a card sounds like \"{Since(count)}\", and the move alone like \"{Of(before)}\"");

            yield return Pause();
            yield return Click(app, "sound");
            if (app.Speaker.IsOn || root.Q("sound").ClassListContains("on")) Debug.LogError("the sound is still on");
            before = app.Session.State;
            count = heard.Count;
            yield return Play(app, app.Session.State.LegalMoves().First());
            if (app.Session.State == before || heard.Count != count) Debug.LogError($"with the sound off there was \"{Since(count)}\"");

            yield return Pause();
            app.Hud.Press(KeyCode.M);
            if (!app.Speaker.IsOn || !root.Q("sound").ClassListContains("on")) Debug.LogError("the key M does not turn the sound on again");
            count = heard.Count;
            for (var i = 0; i < 10; i++) app.Speaker.Play(Sound.Press);
            if (heard.Count - count != 4) Debug.LogError($"of ten sounds at once {heard.Count - count} were taken");

            // Going back in time is heard first, and the stone where it arrives: at once, when the player does not wait.
            yield return new WaitForSecondsRealtime(1.1f);
            var started = app.Speaker.Started;
            app.Speaker.Play(new[] { Sound.Timeline, Sound.StoneX }, 9);
            yield return Pause();
            if (app.Speaker.Started != started + 1 || heard[heard.Count - 3] != Sound.Travel) Debug.LogError($"{app.Speaker.Started - started} sounds started when the journey began");
            app.Speaker.Arrive();
            yield return new WaitForSecondsRealtime(.4f);
            if (app.Speaker.Started != started + 3) Debug.LogError($"{app.Speaker.Started - started} of 3 sounds were heard after a journey that was cut short");

            // The music plays by itself, softer than the stones, steps back for the end of a game, comes again, and has a button of its own.
            var music = app.Speaker.Music;
            yield return new WaitForSecondsRealtime(3);
            if (!music.IsPlaying || Mathf.Abs(music.Volume - Music.Loudness) > .01f) Debug.LogError($"the music plays: {music.IsPlaying}, at {music.Volume}");
            app.Speaker.Play(Sound.Win);
            yield return new WaitForSecondsRealtime(1.2f);
            if (Mathf.Abs(music.Volume - Music.Behind) > .01f) Debug.LogError($"the music is at {music.Volume} while a win is heard");
            yield return new WaitForSecondsRealtime(2.5f);
            if (Mathf.Abs(music.Volume - Music.Loudness) > .01f) Debug.LogError($"the music stays at {music.Volume} after a win");
            yield return Click(app, "music");
            yield return new WaitForSecondsRealtime(2);
            if (music.IsOn || music.IsPlaying || root.Q("music").ClassListContains("on")) Debug.LogError("the music is still on");
            if (!app.Speaker.IsOn) Debug.LogError("the button for the music turns the sounds off too");
            app.Hud.Press(KeyCode.N);
            yield return new WaitForSecondsRealtime(2);
            if (!music.IsPlaying || !root.Q("music").ClassListContains("on")) Debug.LogError("the key N does not turn the music on again");
        }

        /// <summary>
        /// The stone that wins is played. With -animate the row is drawn cell by cell with a note for each, and only then the
        /// strip says who won. Without, everything is there at once.
        /// </summary>
        IEnumerator WinDrawn(App app)
        {
            var root = app.Rig.Surface.panel.visualTree;
            var heard = app.Speaker.Heard;
            var last = GameRecord.Read(File.ReadAllText(Argument("-open")!)).History.Last();
            var count = heard.Count;
            yield return Play(app, last);
            if (app.Session.State.WinningLine == null)
            {
                Debug.LogError("the last move does not win");
                yield break;
            }

            // Filling a gap gives a row of six or more, and every cell of it is drawn.
            var cells = app.Session.State.WinningLine!.Cells.Count;
            if (Moves)
            {
                yield return null;
                if (app.View.WinCells >= cells || app.View.IsWinDrawn || app.IsResultShown) Debug.LogError($"right after the stone {app.View.WinCells} cells of the row are drawn");
                if (IsShown(root.Q("play-again")) || root.Q("turn").ClassListContains("won")) Debug.LogError("the strip says who won before the row is drawn");
                var seen = new List<int>();
                var until = Time.realtimeSinceStartup + 4;
                while (!app.View.IsWinDrawn && Time.realtimeSinceStartup < until)
                {
                    if (seen.Count == 0 || seen[seen.Count - 1] != app.View.WinCells) seen.Add(app.View.WinCells);
                    yield return null;
                }
                // On a busy computer a frame can bring two cells. They must still come in more than one step, and never go back.
                if (seen.Count < 2 || seen.Zip(seen.Skip(1), (a, b) => b - a).Any(step => step < 1))
                    Debug.LogError($"the cells of the row came as {string.Join(" ", seen)}");
                yield return null;
                yield return null;
            }

            var sounds = string.Join(" ", heard.Skip(count));
            // There are five notes. The cells after the fifth get the highest one again.
            var wanted = Moves ? string.Join(" ", Enumerable.Range(1, cells).Select(cell => $"Note{Math.Min(cell, 5)}")) + " Win" : "Win";
            if (app.View.WinCells != cells || !app.IsResultShown) Debug.LogError($"{app.View.WinCells} cells of the row are drawn in the end");
            if (!IsShown(root.Q("play-again")) || !root.Q("turn").ClassListContains("won")) Debug.LogError("the strip does not say who won");
            if (!sounds.EndsWith(wanted) || sounds.Contains("Note") != Moves) Debug.LogError($"winning sounds like \"{sounds}\"");
        }

        /// <summary>
        /// Opens the list, solves all twelve puzzles by following the hint, and on the way: half a turn is not judged and can
        /// be taken back, a wrong turn is refuted and can be tried again, nothing is marked that gives the answer away, and
        /// the list knows what was solved.
        /// </summary>
        IEnumerator SolvePuzzles(App app)
        {
            var root = app.Rig.Surface.panel.visualTree;
            string Strip() => root.Q("turn").Q<Label>().text;
            IEnumerator Settle()
            {
                yield return WaitUntil(() => !app.IsBusy && !app.IsJudging && (!app.Session.IsComputersTurn || app.Puzzle!.State != PuzzleState.Solving
                    || app.Session.State.Result != GameResult.InProgress), "the puzzle to go on", 20);
            }

            yield return Click(app, "puzzles");
            var count = root.Q<Label>("solved-count")?.text;
            if (!IsShown(root.Q("puzzle-list")) || count != Texts.SolvedCount(0, 12)) Debug.LogError($"the list of puzzles says \"{count}\"");

            // -first: only so many, because with everything moving twelve take longer than a check may.
            var last = Argument("-first") is string first ? int.Parse(first) : Puzzles.All.Count;
            for (var number = 1; number <= last; number++)
            {
                yield return Click(app, number == 1 ? "puzzle-1" : "next-puzzle");
                yield return Settle();
                if (!(app.Puzzle is PuzzleRun run) || run.Puzzle.Number != number || app.Session != run.Session || app.Hud.IsCovering)
                {
                    Debug.LogError($"puzzle {number} did not open");
                    yield break;
                }
                if (app.IsHelping || root.Q("near-wins").enabledSelf || IsShown(root.Q("chance")) || IsShown(root.Q("danger")))
                    Debug.LogError($"puzzle {number} shows who can win, which gives the answer away");
                if (Strip() != Texts.Puzzle(number, run.Puzzle.Turns)) Debug.LogError($"puzzle {number} begins with \"{Strip()}\"");

                if (number == 1)
                {
                    // Two boards: after one stone nothing is judged, and Z takes it back.
                    yield return Click(app, "hint");
                    yield return Play(app, run.HintMove!);
                    yield return Settle();
                    if (run.State != PuzzleState.Solving || app.Session.State.History.Count != run.Puzzle.Start.History.Count + 1 || IsShown(root.Q("retry")))
                        Debug.LogError("half a turn was judged");
                    yield return Click(app, "undo");
                    if (app.Session.State != run.Puzzle.Start) Debug.LogError("the stone of a turn that goes on cannot be taken back");

                    // A stone that spoils the win: nothing is left to point at, so the hint takes it back first.
                    yield return Play(app, Spoiling(run));
                    yield return Settle();
                    if (run.State != PuzzleState.Solving || !IsShown(root.Q("hint"))) Debug.LogError($"after half a wrong turn the puzzle is {run.State}");
                    yield return Click(app, "hint");
                    if (app.Session.State != run.Puzzle.Start || app.View.PointedAt.Count != 1)
                        Debug.LogError($"after a stone that spoils the win the hint points at {app.View.PointedAt.Count} cells, with {app.Session.State.History.Count - run.Puzzle.Start.History.Count} stones played");

                    // The whole turn wrong: no turn is left, and nothing is there for O to show. Retry and Hint are, and the hint starts again.
                    yield return Play(app, Spoiling(run));
                    yield return Settle();
                    yield return Play(app, Ordinary(app.Session.State).First());
                    yield return Settle();
                    yield return null;
                    if (run.State != PuzzleState.Refuted || Strip() != Texts.NoTurnLeft || !IsShown(root.Q("retry")) || !IsShown(root.Q("hint")))
                        Debug.LogError($"after a wrong turn in a puzzle of one turn: {run.State}, \"{Strip()}\", retry {IsShown(root.Q("retry"))}, hint {IsShown(root.Q("hint"))}");
                    yield return Click(app, "hint");
                    yield return Settle();
                    if (app.Session.State != run.Puzzle.Start || run.State != PuzzleState.Solving || app.View.PointedAt.Count != 1)
                        Debug.LogError($"the hint after a wrong turn points at {app.View.PointedAt.Count} cells, and the puzzle is {run.State}");
                }

                if (number == 4)
                {
                    // A stone in the corner threatens nothing. O answers, and the puzzle says that it got out.
                    yield return Play(app, run.Session.State.LegalMoves().First());
                    yield return Settle();
                    if (run.State != PuzzleState.Refuted || app.Session.State.ToMove != Side.X || Strip() != Texts.Refuted || !IsShown(root.Q("retry")) || IsShown(root.Q("next-puzzle")))
                        Debug.LogError($"after a wrong turn: {run.State}, {app.Session.State.ToMove} to move, \"{Strip()}\"");
                    if (app.Session.CanUndo && root.Q("undo").enabledSelf) Debug.LogError("a turn that was judged can be taken back");
                    yield return Click(app, "retry");
                    yield return Settle();
                    if (app.Session.State != run.Puzzle.Start || run.State != PuzzleState.Solving || Strip() != Texts.Puzzle(4, 2)) Debug.LogError("trying again does not start again");
                }

                for (var stone = 0; stone < 12 && run.State == PuzzleState.Solving; stone++)
                {
                    var hinted = run.HintMove;
                    yield return Click(app, "hint");
                    var pointed = app.View.PointedAt.Count == 1 ? app.View.PointedAt[0] : (Spot?)null;
                    if (hinted == null || pointed == null || !pointed.Value.Equals(new Spot(hinted.Timeline, hinted.Board, hinted.Cell)))
                    {
                        Debug.LogError($"puzzle {number}: the hint points at {app.View.PointedAt.Count} cells, and the way to win begins with {hinted}");
                        yield break;
                    }
                    if (hinted.Card != Card.None && !app.Hud.Message.Contains(Texts.Of(hinted.Card))) Debug.LogError($"the hint does not name the card {hinted.Card}: \"{app.Hud.Message}\"");
                    yield return Play(app, hinted);
                    yield return Settle();
                }
                yield return WaitUntil(() => app.IsResultShown, "the row that won");
                yield return null;
                if (run.State != PuzzleState.Solved || !app.IsSolved(number) || Strip() != Texts.Solved || !IsShown(root.Q("next-puzzle")))
                    Debug.LogError($"puzzle {number} is {run.State}, and the strip says \"{Strip()}\"");
                if (app.TallyOf(app.Level).Wins != 0 || IsShown(root.Q("tally")) || IsShown(root.Q("play-again"))) Debug.LogError("a puzzle counts as a game");
            }

            // After the last one, back to the list, which knows what was solved. From an earlier one, by way of the start screen.
            if (last == Puzzles.All.Count) yield return Click(app, "next-puzzle");
            else
            {
                yield return Click(app, "again");
                yield return Click(app, "puzzles");
            }
            count = root.Q<Label>("solved-count")?.text;
            if (!IsShown(root.Q("puzzle-list")) || count != Texts.SolvedCount(last, 12) || !root.Q($"puzzle-{last}").ClassListContains("solved")
                || root.Q("puzzle-12").ClassListContains("solved") != (last == 12))
                Debug.LogError($"after puzzle {last} the list says \"{count}\"");
            yield return Click(app, "close-puzzles");
            if (IsShown(root.Q("puzzle-list")) || !IsShown(root.Q("start"))) Debug.LogError("closing the list does not lead to the start screen");
        }

        /// <summary>A computer that plays far from everything, the same way every time: the first free one of these cells.</summary>
        static Move FarAway(GameState state)
        {
            var timeline = state.Timelines.First(t => state.PlayableTimelines.Contains(t.Id));
            var cells = new[] { new Cell(-3, -3), new Cell(3, 3), new Cell(-3, 3), new Cell(3, -3), new Cell(-3, 0), new Cell(3, 0), new Cell(0, 3), new Cell(0, -3) };
            return cells.Select(cell => new Move(timeline.Id, timeline.Latest.Number, cell)).First(move => state.TryApply(move).Error == MoveError.None);
        }

        /// <summary>A row where no stone lies at the start. Five stones lie in five rows at most, and here are six.</summary>
        static int FreeRow(GameState state) => Enumerable.Range(-2, 6).First(y => state.Setup.X.Stones.Concat(state.Setup.O.Stones).All(c => c.Y != y));

        /// <summary>
        /// A game against the computer pays points while it goes on. What a turn paid pops by the player's label with a tick
        /// for each, the label adds it up, a stone taken back takes its points back, and the strip of a game that was won says
        /// the score and the best one. Nothing of this is there between two people, in the lesson or in a puzzle.
        /// </summary>
        IEnumerator Points(App app)
        {
            var root = app.Rig.Surface.panel.visualTree;
            var heard = app.Speaker.Heard;
            app.Think = (seed, level, state) => FarAway(state);
            List<string> Pops() => root.Q("pops").Query<Label>().ToList().Select(label => label.text).ToList();
            string Label() => root.Q<Label>("score-X") is Label label && IsShown(label) ? label.text : "(none)";
            int Coins(int since) => heard.Skip(since).Count(sound => sound == Sound.Coin);
            IEnumerator Stone(int timeline, int x, int y)
            {
                var board = app.Session.State.Timelines.Single(t => t.Id == timeline).Latest.Number;
                yield return Play(app, new Move(timeline, board, new Cell(x, y)));
                yield return WaitUntil(() => !app.IsBusy && (!app.Session.IsComputersTurn || app.Session.State.Result != GameResult.InProgress), "the computer");
                yield return null;
                yield return null;
            }

            // What the stone that was just played added to the list of payments, as the pops say it.
            List<string> Fresh(GameState before)
            {
                var (was, now) = (Scoring.Of(before, Side.X), Scoring.Of(app.Session.State, Side.X));
                var same = 0;
                while (same < was.Count && same < now.Count && was[same].Equals(now[same])) same++;
                return now.Skip(same).Select(Texts.Pop).ToList();
            }
            void Compare(string when, IReadOnlyList<string> fresh, int coinsBefore)
            {
                var total = Scoring.Total(Scoring.Of(app.Session.State, Side.X));
                if (app.Points != total || Label() != Texts.ScoreOf(total)) Debug.LogError($"{when}: the label says \"{Label()}\" and the app {app.Points}, and the game is worth {total}");
                if (fresh.Count > 0 && !Pops().SequenceEqual(fresh)) Debug.LogError($"{when}: the pops are \"{string.Join(", ", Pops())}\", and the turn paid \"{string.Join(", ", fresh)}\"");
                if (Coins(coinsBefore) != fresh.Count) Debug.LogError($"{when}: {Coins(coinsBefore)} coins were heard for {fresh.Count} payments");
            }

            app.WithoutStones = true;
            yield return Click(app, "play-X");
            yield return Click(app, "first-game");
            // Rows over two boards pay the most, and come soonest with two of them.
            yield return Click(app, "two-timelines");
            yield return Click(app, "play");
            if (Label() != Texts.ScoreOf(0) || Pops().Count != 0) Debug.LogError($"a game begins with \"{Label()}\" and {Pops().Count} pops");

            // The points come where the stone was played, and stay in the window.
            void NearTheStone(string when)
            {
                var stone = app.View.Table.Arrows.Last(a => GameState.MoverOf(a.FromBoard) == Side.X).Stone;
                var (pops, at) = (root.Q("pops").worldBound, app.PlaceOf(stone));
                var gap = new Vector2(Mathf.Max(pops.xMin - at.x, at.x - pops.xMax, 0), Mathf.Max(pops.yMin - at.y, at.y - pops.yMax, 0));
                if (gap.magnitude > 1.5f * app.Rig.CellWidth) Debug.LogError($"{when}: the points are at {pops}, and the stone is at {at}");
                if (pops.xMin < 0 || pops.xMax > app.Rig.PanelSize.x || pops.Overlaps(root.Q("turn").worldBound)) Debug.LogError($"{when}: the points at {pops} are outside or under the strip");
            }

            // Three stones on one timeline and two on the other make a row over both. Every turn is one stone on each.
            var paidInAll = 0;
            foreach (var (first, second) in new[] { ((-1, 0), (2, 0)), ((0, 0), (3, 0)) })
            {
                var (before, count) = (app.Session.State, heard.Count);
                yield return Stone(0, first.Item1, first.Item2);
                // A turn is paid when it is over, not stone by stone.
                if (Fresh(before).Count != 0 || Coins(count) != 0) Debug.LogError("half a turn was paid");
                // Nobody clicks as fast as a check: all at once, a tick would be one sound too many.
                yield return new WaitForSecondsRealtime(.2f);
                yield return Stone(1, second.Item1, second.Item2);
                var fresh = Fresh(before);
                paidInAll += fresh.Count;
                Compare($"after the turn that ends with {second}", fresh, count);
                if (fresh.Count > 0) NearTheStone($"after the turn that ends with {second}");
            }
            if (paidInAll == 0) Debug.LogError("two turns that make a row over two timelines paid nothing");
            // For a picture: -stop turn ends here, -stop win after the game.
            if (Argument("-stop") == "turn") yield break;

            // The last stone back: its points go, and so do the pops. Played again, they come once.
            var (whole, worth) = (app.Session.State, app.Points);
            yield return Click(app, "undo");
            yield return null;
            var half = Scoring.Total(Scoring.Of(app.Session.State, Side.X));
            if (app.Session.State == whole || app.Points != half || Label() != Texts.ScoreOf(half) || (half < worth && Pops().Count != 0))
                Debug.LogError($"after taking a stone back the label says \"{Label()}\", with {Pops().Count} pops; the game is worth {half}");
            yield return new WaitForSecondsRealtime(.2f);
            var (again, againCount) = (app.Session.State, heard.Count);
            yield return Stone(1, 3, 0);
            Compare("after playing the stone again", Fresh(again), againCount);
            if (app.Points != worth) Debug.LogError($"the same game is worth {app.Points} now, and was worth {worth}");

            // The stone that wins. Its payments come when the strip says who won.
            var (last, lastCount) = (app.Session.State, heard.Count);
            yield return Stone(0, 1, 0);
            yield return WaitUntil(() => app.IsResultShown, "the row that won");
            yield return null;
            yield return null;
            var won = Fresh(last);
            if (app.Session.State.WinningLine?.Side != Side.X || won.Count == 0) Debug.LogError($"the last stone wins for {app.Session.State.WinningLine?.Side} and pays {won.Count} things");
            Compare("after the win", won, lastCount);
            if (Argument("-stop") == "win") yield break;
            // A stone that the computer had answered was taken back, so this was practice: a score, but no best.
            var score = root.Q<Label>("score");
            if (!IsShown(score) || score.text != Texts.ScoreOf(app.Points) || app.BestOf(app.Level) != 0)
                Debug.LogError($"the strip of a practice game that was won says \"{score?.text}\" about the score, and the best is {app.BestOf(app.Level)}");

            // The next game starts at nothing. Won without taking anything back, it sets the best.
            yield return Click(app, "play-again");
            if (app.Points != 0 || Label() != Texts.ScoreOf(0) || Pops().Count != 0) Debug.LogError($"the next game begins with \"{Label()}\" and {Pops().Count} pops");
            foreach (var (timeline, x) in new[] { (0, -1), (1, 2), (0, 0), (1, 3) }) yield return Stone(timeline, x, 0);
            if (Moves)
            {
                // The stone that wins comes back while its row is still being drawn.
                yield return Play(app, new Move(0, app.Session.State.Timelines.Single(t => t.Id == 0).Latest.Number, new Cell(1, 0)));
                yield return WaitUntil(() => app.View.WinCells >= 2, "the first cells of the row");
                if (app.IsResultShown) Debug.LogError("the row that won was drawn at once");
                app.Undo();
                yield return new WaitForSecondsRealtime(.3f);
                if (app.Session.State.Result != GameResult.InProgress) Debug.LogError("the stone that won did not come back");
            }
            yield return Stone(0, 1, 0);
            yield return WaitUntil(() => app.IsResultShown, "the row that won");
            yield return null;
            yield return null;
            if (app.Points == 0 || score!.text != Texts.Score(app.Points, app.Points) || app.BestOf(app.Level) != app.Points)
                Debug.LogError($"the strip of a game that counts says \"{score!.text}\"; it was worth {app.Points}, and the best is {app.BestOf(app.Level)}");

            // A game that is lost is worth nothing. Taken back from there it is worth what it was, and none of that is paid again.
            app.Think = (seed, level, state) => InARow(state);
            yield return Click(app, "play-again");
            foreach (var (timeline, x) in new[] { (0, -1), (1, 2), (0, 0), (1, 3) }) yield return Stone(timeline, x, 0);
            var earned = app.Points;
            for (var stone = 0; stone < 40 && app.Session.State.Result == GameResult.InProgress; stone++)
            {
                yield return Play(app, FarAway(app.Session.State));
                yield return WaitUntil(() => !app.IsBusy && (!app.Session.IsComputersTurn || app.Session.State.Result != GameResult.InProgress), "the computer");
            }
            yield return WaitUntil(() => app.IsResultShown, "the row that won");
            yield return new WaitForSecondsRealtime(.2f);
            if (app.Session.State.WinningLine?.Side != Side.O || earned == 0 || app.Points != 0) Debug.LogError($"a lost game is worth {app.Points}, and was worth {earned} before");
            var lostCount = heard.Count;
            yield return Click(app, "undo");
            yield return null;
            yield return null;
            if (app.Points != earned || Pops().Count != 0 || Coins(lostCount) != 0)
                Debug.LogError($"after taking back from a lost game it is worth {app.Points}, not {earned}, and {Pops().Count} payments pop again with {Coins(lostCount)} coins");

            // Where nothing is paid, nothing about points is seen.
            yield return Click(app, "new-game");
            yield return Click(app, "leave-game");
            yield return Click(app, "two-players");
            yield return Click(app, "play");
            yield return Play(app, app.Session.State.LegalMoves().First());
            if (Label() != "(none)" || IsShown(root.Q("score-O")) || Pops().Count != 0 || app.Points != 0) Debug.LogError($"between two people the label says \"{Label()}\"");
            yield return Click(app, "new-game");
            yield return Click(app, "leave-game");
            yield return Click(app, "learn");
            if (Label() != "(none)" || IsShown(root.Q("score-O"))) Debug.LogError($"in the lesson the label says \"{Label()}\"");
            app.Hud.ShowStart(false);
            app.StartPuzzle(1);
            yield return null;
            if (Label() != "(none)" || IsShown(root.Q("score-O"))) Debug.LogError($"in a puzzle the label says \"{Label()}\"");
        }

        /// <summary>A computer that makes a row on the first board it has to play, from left to right, and wins when nobody stops it.</summary>
        static Move InARow(GameState state)
        {
            var timeline = state.Timelines.First(t => state.PlayableTimelines.Contains(t.Id));
            return Enumerable.Range(-2, 5).Select(x => new Move(timeline.Id, timeline.Latest.Number, new Cell(x, FreeRow(state)))).Concat(Ordinary(state))
                .First(move => state.TryApply(move).Error == MoveError.None);
        }

        /// <summary>
        /// A run from the start screen: a game that is won pays coins and opens the shop, where things are bought, dropped and
        /// drawn again; the app can be closed in a game and in the shop, and goes on where it was; a game that is lost ends
        /// the run, with its page and its records; and a run can be given up.
        /// </summary>
        IEnumerator PlayARun(App app)
        {
            var root = app.Rig.Surface.panel.visualTree;
            string TextOf(string name) => root.Q(name) is VisualElement element && IsShown(element) ? string.Join(" ", element.Query<Label>().ToList().Select(l => l.text).Where(t => t != "")) : "(none)";
            string Caption(string name) => root.Q(name) is VisualElement element && IsShown(element) ? element.Q<Label>().text : "(none)";
            List<string> Offers() => Enumerable.Range(0, 3).Select(i => TextOf($"offer-{i}")).ToList();
            IEnumerator Stone(Move move)
            {
                yield return Play(app, move);
                yield return WaitUntil(() => !app.IsBusy && (!app.Session.IsComputersTurn || app.Session.State.Result != GameResult.InProgress), "the computer");
                yield return null;
                yield return null;
            }
            Move On(int timeline, int x) => new Move(timeline, app.Session.State.Timelines.Single(t => t.Id == timeline).Latest.Number, new Cell(x, FreeRow(app.Session.State)));
            // Five in a row on the one board, against a computer that plays far away.
            IEnumerator Win(int from = 0)
            {
                for (var x = from - 2; x <= 2; x++) yield return Stone(On(0, x));
                yield return WaitUntil(() => app.IsResultShown, "the row that won");
                yield return null;
                yield return null;
            }

            // The start screen leads into a run.
            app.Think = (seed, level, state) => FarAway(state);
            if (Caption("run") != Texts.Run || IsShown(root.Q("give-up"))) Debug.LogError($"before any run the start screen says \"{Caption("run")}\"");
            // There is always something to play for: the start screen says what unlocks the next things.
            if (Caption("run-goal") != Texts.NextItems(3)) Debug.LogError($"before any run the start screen says \"{Caption("run-goal")}\" about what comes next");
            yield return Click(app, "run");
            var run = app.Run;
            if (run == null || run.Phase != RunPhase.Game || run.Stage != 0 || !app.Session.IsRun || app.Hud.IsCovering || app.Session.State.Setup.Timelines != 1
                || app.Session.State.Setup.X.ExpandCards != 0 || app.Session.Computer != Side.O)
            {
                Debug.LogError($"the run did not begin with its first game: {run?.Phase} at {run?.Stage}");
                yield break;
            }
            if (!TextOf("hand-O").Contains(Texts.OpponentOf(run)) || !TextOf("hand-O").Contains(Texts.About(run.Opponent!)))
                Debug.LogError($"the label of the opponent says \"{TextOf("hand-O")}\"");
            if (Caption("score-X") != Texts.Coins(0)) Debug.LogError($"the label of the player says \"{Caption("score-X")}\"");

            if (app.Hud.Message != "") Debug.LogError($"the first game of a run begins with the note \"{app.Hud.Message}\"");
            foreach (var x in new[] { -2, -1 }) yield return Stone(On(0, x));
            if (root.Q("undo").enabledSelf) Debug.LogError("in a run a turn that the computer answered can be taken back");

            // The app is closed in the middle of the game. The run waits, and the game goes on where it was.
            var played = string.Join(", ", app.Session.State.History);
            app.Reopen();
            yield return null;
            if (!IsShown(root.Q("start")) || Caption("run") != Texts.ContinueRun(app.Run!) || !IsShown(root.Q("give-up")))
                Debug.LogError($"with a run that goes on the start screen says \"{Caption("run")}\"");
            yield return Click(app, "run");
            if (string.Join(", ", app.Session.State.History) != played || !app.Session.IsRun || app.Hud.IsCovering)
                Debug.LogError($"after closing the app the game is \"{string.Join(", ", app.Session.State.History)}\", and was \"{played}\"");
            yield return Win(2);

            // A win pays its points as coins, at once, and leads to the shop. Nothing of free play is there.
            run = app.Run!;
            if (run.Phase != RunPhase.Shop || run.Stage != 1 || run.Coins != app.Points || run.Coins == 0)
                Debug.LogError($"after a win the run is in {run.Phase} at {run.Stage} with {run.Coins} coins; the game was worth {app.Points}");
            if (!IsShown(root.Q("to-shop")) || IsShown(root.Q("play-again")) || IsShown(root.Q("tally")) || IsShown(root.Q("again")) || app.TallyOf(Level.Easy).Wins != 0)
                Debug.LogError("after a win in a run the strip does not lead to the shop only");
            yield return Click(app, "to-shop");
            if (Argument("-stop") == "shop") yield break;
            if (!IsShown(root.Q("shop")) || Caption("shop-title") != Texts.ShopBefore(run) || Caption("shop-coins") != Texts.Coins(run.Coins)
                || !TextOf("shop-opponent").Contains(Texts.About(run.Opponent!)))
                Debug.LogError($"the shop says \"{Caption("shop-title")}\", \"{Caption("shop-coins")}\", \"{TextOf("shop-opponent")}\"");
            for (var i = 0; i < 3; i++)
                if (!(run.Offers[i] is Item offered) || !TextOf($"offer-{i}").Contains(Texts.NameOf(offered)) || !TextOf($"offer-{i}").Contains(Texts.About(offered))
                    || !TextOf($"offer-{i}").Contains(Texts.Coins(run.Price(i))) || root.Q($"offer-{i}").enabledSelf != run.CanBuy(i))
                    Debug.LogError($"place {i} of the shop says \"{TextOf($"offer-{i}")}\" for {run.Offers[i]}");

            // Enter opened the shop. Pressed twice, it must not leave it again: this shop does not come back.
            app.Hud.Press(KeyCode.Return);
            yield return null;
            if (!IsShown(root.Q("shop")) || app.Run!.Phase != RunPhase.Shop) Debug.LogError("Enter leaves the shop");

            // Three other things cost coins, and more the next time.
            var (shown, coins) = (Offers(), run.Coins);
            if (Caption("reroll") != Texts.OtherThree(50)) Debug.LogError($"the button for three other things says \"{Caption("reroll")}\"");
            if (run.CanReroll)
            {
                yield return Click(app, "reroll");
                run = app.Run!;
                if (run.Coins != coins - 50 || Caption("reroll") != Texts.OtherThree(100) || Caption("shop-coins") != Texts.Coins(run.Coins) || Offers().SequenceEqual(shown))
                    Debug.LogError($"after asking for three others: {run.Coins} coins, \"{Caption("reroll")}\", {string.Join(" | ", Offers())}");
            }

            // On to the second opponent, and a second win.
            yield return Click(app, "next-opponent");
            run = app.Run!;
            if (IsShown(root.Q("shop")) || run.Phase != RunPhase.Game || run.Stage != 1 || app.Session.State.History.Count != 0 || !TextOf("hand-O").Contains(Texts.OpponentOf(run)))
                Debug.LogError($"after the shop: {run.Phase} at {run.Stage}, \"{TextOf("hand-O")}\"");

            if (app.Session.State.Timelines.Count != 1) Debug.LogError($"the second game has {app.Session.State.Timelines.Count} boards");
            yield return Win();
            yield return Click(app, "to-shop");
            run = app.Run!;

            // Buying: the coins go, the thing is the player's, and its place is empty.
            var place = Enumerable.Range(0, 3).Where(run.CanBuy).OrderBy(run.Price).Cast<int?>().FirstOrDefault();
            if (place == null)
            {
                Debug.LogError($"after two wins nothing can be bought with {run.Coins} coins: {string.Join(" | ", Offers())}");
                yield break;
            }
            var (bought, price) = (run.Offers[place.Value]!.Value, run.Price(place.Value));
            coins = run.Coins;
            yield return Click(app, $"offer-{place}");
            run = app.Run!;
            if (run.Coins != coins - price || !run.Items.SequenceEqual(new[] { bought }) || run.Offers[place.Value] != null || root.Q($"offer-{place}").enabledSelf
                || !IsShown(root.Q($"held-{bought}")) || Caption("yours") != Texts.Yours(1, Caro5D.Play.Run.MostItems) || Caption("shop-coins") != Texts.Coins(run.Coins))
                Debug.LogError($"after buying {bought} for {price}: {run.Coins} coins, {run.Items.Count} things, \"{Caption("yours")}\"");

            if (Argument("-stop") == "bought") yield break;

            // The app is closed in the shop. It opens in the same shop.
            shown = Offers();
            app.Reopen();
            yield return null;
            yield return Click(app, "run");
            if (!IsShown(root.Q("shop")) || !Offers().SequenceEqual(shown) || app.Run!.Coins != run.Coins || !app.Run.Items.SequenceEqual(run.Items))
                Debug.LogError($"after closing the app in the shop: {string.Join(" | ", Offers())}, and before: {string.Join(" | ", shown)}");

            // Records that cannot be read do not take the run with them.
            app.Damage("run-book");
            app.Reopen();
            yield return null;
            if (!app.HasRun || app.Run!.Coins != run.Coins || app.Book.Furthest != 0) Debug.LogError($"with records that cannot be read the run is gone: {app.Run?.Phase}");
            yield return Click(app, "run");

            // Dropping asks once more, and gives nothing back.
            coins = app.Run!.Coins;
            yield return Click(app, $"drop-{bought}");
            if (app.Run.Items.Count != 1 || Caption($"drop-{bought}") == Texts.Drop) Debug.LogError("one click drops a thing, without asking");
            yield return Click(app, $"drop-{bought}");
            if (app.Run.Items.Count != 0 || app.Run.Coins != coins || IsShown(root.Q($"held-{bought}"))) Debug.LogError($"after dropping: {app.Run.Items.Count} things and {app.Run.Coins} coins");

            // The third game is lost. That ends the run, once the player has seen it.
            yield return Click(app, "next-opponent");
            app.Think = (seed, level, state) => InARow(state);
            for (var stone = 0; stone < 40 && app.Session.State.Result == GameResult.InProgress; stone++) yield return Stone(FarAway(app.Session.State));
            yield return WaitUntil(() => app.IsResultShown, "the row that won");
            yield return null;
            yield return null;
            run = app.Run!;
            if (Argument("-stop") == "lost") yield break;
            if (app.Session.State.WinningLine?.Side != Side.O || run.Phase != RunPhase.Game || !IsShown(root.Q("end-run")) || IsShown(root.Q("to-shop")) || IsShown(root.Q("play-again"))
                || IsShown(root.Q("back-to-slip")))
                Debug.LogError($"after a lost game the run is in {run.Phase}; {app.Session.State.WinningLine?.Side} won; on the strip: end-run {IsShown(root.Q("end-run"))}, to-shop {IsShown(root.Q("to-shop"))}, play-again {IsShown(root.Q("play-again"))}, back-to-slip {IsShown(root.Q("back-to-slip"))}");
            var score = run.Score;
            yield return Click(app, "end-run");
            if (!IsShown(root.Q("run-end")) || Caption("run-end-title") != Texts.RunOver(3) || Caption("run-end-score") != Texts.RunScore(score, 0)
                || Caption("run-end-furthest") != Texts.Furthest(3) || app.Book.Best != score || app.Book.Furthest != 3 || score == 0)
                Debug.LogError($"the end of the run says \"{Caption("run-end-title")}\", \"{Caption("run-end-score")}\", \"{Caption("run-end-furthest")}\"; the book has {app.Book.Best} and {app.Book.Furthest}");
            if (Caption("run-end-goal") != Texts.NextItems(3)) Debug.LogError($"the end of the run says \"{Caption("run-end-goal")}\" about what comes next");

            if (Argument("-stop") == "end") yield break;

            // A new run begins at nothing. It can be given up from the start screen, which asks once more.
            app.Think = (seed, level, state) => FarAway(state);
            yield return Click(app, "new-run");
            run = app.Run!;
            if (IsShown(root.Q("run-end")) || run.Phase != RunPhase.Game || run.Stage != 0 || run.Coins != 0 || run.Items.Count != 0 || app.Session.State.History.Count != 0)
                Debug.LogError($"a new run begins in {run.Phase} at {run.Stage} with {run.Coins} coins");
            yield return Stone(On(0, -1));
            yield return Click(app, "new-game");
            if (!IsShown(root.Q("start")) || IsShown(root.Q("leave")) || Caption("run") != Texts.ContinueRun(run)) Debug.LogError("leaving a game of a run does not lead to the start screen, where the run waits");
            yield return Click(app, "give-up");
            if (app.Run == null || app.Run.Phase != RunPhase.Game || Caption("give-up") != Texts.GiveUpSure) Debug.LogError("one click gives a run up, without asking");
            yield return Click(app, "give-up");
            if (!IsShown(root.Q("run-end")) || Caption("run-end-title") != Texts.RunOver(1) || Caption("run-end-score") != Texts.RunScore(0, score) || app.Book.Best != score)
                Debug.LogError($"after giving up: \"{Caption("run-end-title")}\", \"{Caption("run-end-score")}\"");
            yield return Click(app, "close-run-end");
            if (IsShown(root.Q("run-end")) || !IsShown(root.Q("start")) || Caption("run") != Texts.Run || IsShown(root.Q("give-up")))
                Debug.LogError($"after the end of a run the start screen says \"{Caption("run")}\"");
            if (Caption("run-records") != string.Join(" · ", Texts.BestRun(score), Texts.Furthest(3))) Debug.LogError($"the records on the start screen say \"{Caption("run-records")}\"");
        }

        /// <summary>
        /// The Eraser in a run: once in a game it takes back the last turn that the computer answered, also the one that
        /// lost the game, and closing the app does not bring it back.
        /// </summary>
        IEnumerator HelpInARun(App app)
        {
            var root = app.Rig.Surface.panel.visualTree;
            bool IsReady(Item item) => root.Q($"item-{item}") is VisualElement chip && IsShown(chip) && chip.ClassListContains("on");
            IEnumerator Stone(Move move)
            {
                yield return Play(app, move);
                yield return WaitUntil(() => !app.IsBusy && (!app.Session.IsComputersTurn || app.Session.State.Result != GameResult.InProgress), "the computer");
                yield return null;
                yield return null;
            }
            IEnumerator Lose()
            {
                for (var stone = 0; stone < 40 && app.Session.State.Result == GameResult.InProgress; stone++) yield return Stone(FarAway(app.Session.State));
                yield return WaitUntil(() => app.IsResultShown, "the row that won");
                yield return null;
                yield return null;
            }

            // A run that has the two things that help, bought in its first shop like any others.
            var run = Caro5D.Play.Run.Start(1, new[] { Item.Eraser, Item.Magnifier, Item.Stamp }).AfterGame(GameResult.XWins, 5000);
            foreach (var item in new[] { Item.Eraser, Item.Magnifier }) run = run.Buy(run.Offers.ToList().IndexOf(item));
            app.Think = (seed, level, state) => InARow(state);
            app.ContinueWith(run.LeaveShop());
            if (!app.IsRunGame || app.Hud.IsCovering || !IsShown(root.Q("item-Eraser")) || !IsShown(root.Q("item-Magnifier")))
            {
                Debug.LogError("the game of a run with two things does not show them on the label of the player");
                yield break;
            }

            // Nothing to take back before the computer has answered a turn.
            if (IsReady(Item.Eraser)) Debug.LogError("the Eraser is ready before any turn was answered");
            yield return Click(app, "item-Eraser");
            if (!app.Hud.Message.Contains(Texts.About(Item.Eraser))) Debug.LogError($"an Eraser that cannot be used says \"{app.Hud.Message}\"");

            // The Magnifier marks the stones of this turn and says what they are good for, once.
            var start = app.Session.State;
            var advice = Advice.For(start);
            if (!IsReady(Item.Magnifier)) Debug.LogError("the Magnifier is not ready on the player's turn");

            // The app is closed while the Magnifier is still looking. Nothing was shown, so it is not used up.
            // In the same frame, because on one empty board the advice is there with the next one.
            app.Use(Item.Magnifier);
            app.Reopen();
            yield return null;
            yield return Click(app, "run");
            if (!app.Session.CanAdvise || !IsReady(Item.Magnifier) || app.Session.State.History.Count != start.History.Count)
                Debug.LogError("closing the app while the Magnifier was looking used it up");
            start = app.Session.State;

            yield return Click(app, "item-Magnifier");
            yield return WaitUntil(() => app.View.PointedAt.Count > 0, "the advice", 30);
            var marked = app.View.PointedAt.Select(s => $"{s.Timeline} {s.Board} {s.Cell}").ToList();
            if (!marked.SequenceEqual(advice.Moves.Select(m => $"{m.Timeline} {m.Board} {m.Cell}")) || !app.Hud.Message.Contains(Texts.Of(advice)))
                Debug.LogError($"the Magnifier marks {string.Join(", ", marked)} and says \"{app.Hud.Message}\"; the advice is {string.Join(", ", advice.Moves)}");
            if (IsReady(Item.Magnifier) || app.Session.CanAdvise || app.Session.State != start) Debug.LogError("the Magnifier is still ready after it was used, or it played something");
            if (Argument("-stop") == "advice") yield break;
            yield return Click(app, "item-Magnifier");
            if (!app.Hud.Message.Contains(Texts.About(Item.Magnifier))) Debug.LogError($"a Magnifier that was used says \"{app.Hud.Message}\"");

            // The stones it marked are played one by one, and each mark goes with its stone.
            for (var i = 0; i < advice.Moves.Count; i++)
            {
                yield return Click(app, "item-Magnifier");
                if (app.View.PointedAt.Count != advice.Moves.Count - i) Debug.LogError($"before stone {i + 1} of the advice {app.View.PointedAt.Count} cells are marked");
                yield return Stone(advice.Moves[i]);
            }
            if (app.View.PointedAt.Count != 0) Debug.LogError("the marks of the advice stay after its turn");
            if (app.Session.State.ToMove != Side.X) yield break;
            if (!IsReady(Item.Eraser) || !app.Session.CanErase) Debug.LogError("the Eraser is not ready after the computer answered");

            // The game is lost. The Eraser is offered next to the end of the run, and takes the last turn back.
            yield return Lose();
            var lost = app.Session.State;
            if (lost.WinningLine?.Side != Side.O || !IsShown(root.Q("eraser")) || !IsShown(root.Q("end-run")) || app.Run!.Phase != RunPhase.Game)
                Debug.LogError($"after a lost game with the Eraser: {lost.WinningLine?.Side} won, eraser {IsShown(root.Q("eraser"))}, end-run {IsShown(root.Q("end-run"))}");
            yield return Click(app, "eraser");
            var back = app.Session.State;
            if (back.Result != GameResult.InProgress || back.ToMove != Side.X || back.History.Count > lost.History.Count - 2
                || !back.History.Select(m => m.ToString()).SequenceEqual(lost.History.Take(back.History.Count).Select(m => m.ToString())))
                Debug.LogError($"after the Eraser the game has {back.History.Count} stones of {lost.History.Count}, and {back.ToMove} is to move");
            if (!app.Hud.Message.Contains(Texts.Erased) || IsShown(root.Q("eraser")) || IsShown(root.Q("end-run")) || IsReady(Item.Eraser) || app.Session.CanErase)
                Debug.LogError($"after the Eraser the note says \"{app.Hud.Message}\", and the Eraser is ready: {IsReady(Item.Eraser)}");

            // Closing the app does not bring the Eraser back.
            app.Reopen();
            yield return null;
            yield return Click(app, "run");
            if (app.Session.CanAdvise || IsReady(Item.Magnifier)) Debug.LogError("closing the app brings the Magnifier back");
            if (app.Session.State.History.Count != back.History.Count || app.Session.CanErase || IsReady(Item.Eraser))
                Debug.LogError($"after closing the app the game has {app.Session.State.History.Count} stones, and the Eraser is ready: {app.Session.CanErase}");

            // Lost again: now there is only the end of the run.
            yield return Lose();
            if (app.Session.State.WinningLine?.Side != Side.O || IsShown(root.Q("eraser")) || !IsShown(root.Q("end-run")))
                Debug.LogError($"lost a second time: eraser {IsShown(root.Q("eraser"))}, end-run {IsShown(root.Q("end-run"))}");
        }

        /// <summary>
        /// The boss in the middle of a run: the computer moves first and the player is O. The coins, the things, the pops and
        /// the win are all on the side of O, and a hand with two cards of a kind says how many are left.
        /// </summary>
        IEnumerator Boss(App app)
        {
            var root = app.Rig.Surface.panel.visualTree;
            string Caption(string name) => root.Q(name) is VisualElement element && IsShown(element) ? element.Q<Label>().text : "(none)";
            string CardOf(string name) => root.Q(name)?.Q<Label>(className: "caption")?.text ?? "(none)";
            IEnumerator Stone(Move move)
            {
                yield return Play(app, move);
                yield return WaitUntil(() => !app.IsBusy && (!app.Session.IsComputersTurn || app.Session.State.Result != GameResult.InProgress), "the computer");
                yield return null;
                yield return null;
            }
            Move On(int timeline, int x, Card card = Card.None) => new Move(timeline, app.Session.State.Timelines.Single(t => t.Id == timeline).Latest.Number, new Cell(x, FreeRow(app.Session.State)), card);

            // Three opponents are beaten, and the Tape was bought on the way.
            var run = Caro5D.Play.Run.Start(1, new[] { Item.Tape, Item.Stamp, Item.Compass }).AfterGame(GameResult.XWins, 1000);
            run = run.Buy(run.Offers.ToList().IndexOf(Item.Tape)).LeaveShop().AfterGame(GameResult.XWins, 0).LeaveShop().AfterGame(GameResult.XWins, 0).LeaveShop();
            app.Think = (seed, level, state) => FarAway(state);
            app.ContinueWith(run);
            yield return WaitUntil(() => !app.IsBusy && !app.Session.IsComputersTurn, "the first stones of the computer");
            var state = app.Session.State;
            if (run.Player != Side.O || app.Session.Computer != Side.X || state.History.Count == 0 || state.ToMove != Side.O)
            {
                Debug.LogError($"against the boss the player is {run.Player}, the computer plays {app.Session.Computer}, and {state.ToMove} is to move after {state.History.Count} stones");
                yield break;
            }
            if (Caption("score-O") != Texts.Coins(run.Coins) || IsShown(root.Q("score-X")) || !IsShown(root.Q("item-Tape")) || root.Q("items-O").Q("item-Tape") == null)
                Debug.LogError($"the label of O says \"{Caption("score-O")}\"");
            if (!Caption("opponent-X").Contains(Texts.OpponentOf(run)) || !Caption("opponent-X").Contains(Texts.About(run.Opponent!)) || IsShown(root.Q("opponent-O")))
                Debug.LogError($"the label of the computer says \"{Caption("opponent-X")}\"");

            // Two Expand cards: the label counts them down.
            if (CardOf("expand-O") != $"{Texts.Expand} ×2" || CardOf("expand-X") != Texts.Expand || CardOf("rotate-O") != Texts.Rotate)
                Debug.LogError($"the cards say \"{CardOf("expand-O")}\", \"{CardOf("rotate-O")}\", and for the computer \"{CardOf("expand-X")}\"");
            yield return Stone(On(0, -2, Card.Expand));
            if (CardOf("expand-O") != $"{Texts.Expand} ×1" || app.Session.State.ExpandCards(Side.O) != 1) Debug.LogError($"after one Expand card the label says \"{CardOf("expand-O")}\"");

            var card = root.Q("expand-O");
            if (card.Children().Any(part => part.resolvedStyle.display != DisplayStyle.None && (part.worldBound.xMin < card.worldBound.xMin || part.worldBound.xMax > card.worldBound.xMax)))
                Debug.LogError("what the Expand button says does not fit on it");

            // Five in a row, as O.
            var coins = run.Coins;
            for (var x = -1; x <= 2; x++) yield return Stone(On(0, x));
            yield return WaitUntil(() => app.IsResultShown, "the row that won");
            yield return null;
            yield return null;
            run = app.Run!;
            if (app.Session.State.WinningLine?.Side != Side.O || run.Phase != RunPhase.Shop || run.Stage != 4 || app.Points == 0 || run.Coins != coins + app.Points)
                Debug.LogError($"after the win as O: {app.Session.State.WinningLine?.Side} won, the run is in {run.Phase} at {run.Stage} with {run.Coins} coins; the game was worth {app.Points}");
            if (!IsShown(root.Q("to-shop")) || IsShown(root.Q("end-run")) || Caption("score-O") != Texts.Coins(run.Coins) || root.Q("pops").Query<Label>().ToList().Count == 0)
                Debug.LogError($"after the win as O the strip and the label are wrong: \"{Caption("score-O")}\"");
            if (root.Q<Label>("score")?.text != Texts.Earned(app.Points)) Debug.LogError($"the strip says \"{root.Q<Label>("score")?.text}\" about the coins");
        }

        static void Finger(App app, int finger, UnityEngine.TouchPhase phase, Vector2 at)
        {
            var touch = new Touch { fingerId = finger, position = at, phase = phase, tapCount = 1, pressure = 1 };
            using EventBase sent = phase == UnityEngine.TouchPhase.Began ? PointerDownEvent.GetPooled(touch)
                : phase == UnityEngine.TouchPhase.Ended ? PointerUpEvent.GetPooled(touch) : (EventBase)PointerMoveEvent.GetPooled(touch);
            app.Rig.Surface.panel.visualTree.SendEvent(sent);
        }

        /// <summary>
        /// On a phone: the first tap shows where the stone would go, and the second one plays it. One finger moves the desk,
        /// two make it larger, and neither plays anything. No button names a key.
        /// </summary>
        IEnumerator Fingers(App app)
        {
            var root = app.Rig.Surface.panel.visualTree;
            IEnumerator Tap(Vector2 at)
            {
                Finger(app, 0, UnityEngine.TouchPhase.Began, at);
                Finger(app, 0, UnityEngine.TouchPhase.Ended, at);
                yield return null;
            }
            Vector2 At(int board, int x, int y) => app.Rig.ToPanel(app.View.InSpace(new Spot(0, board, new Cell(x, y))));
            int Stones() => app.Session.State.History.Count;

            app.WithoutStones = true;
            app.Think = (seed, level, state) => FarAway(state);
            yield return null;
            yield return null;
            yield return Tap(root.Q("full-game").worldBound.center);
            yield return Tap(root.Q("play").worldBound.center);
            if (app.Hud.IsCovering || app.Session.Computer != Side.O) Debug.LogError("a tap does not press a button");
            for (var i = 0; i < 4; i++) yield return null;
            foreach (var key in root.Query<Label>(className: "key").ToList()) if (IsShown(key)) Debug.LogError($"a button names the key {key.text}, and a phone has none");
            foreach (var tool in root.Q("ruler").Children().OfType<Button>())
                if (tool.worldBound.xMin < root.worldBound.xMin || tool.worldBound.xMax > root.worldBound.xMax || tool.worldBound.yMax > root.worldBound.yMax || tool.worldBound.height < 36)
                    Debug.LogError($"the tool {tool.name} is {tool.worldBound}, outside the screen or too small for a finger");

            // The first tap plays nothing, a tap somewhere else moves the mark, and the second one at the same place plays.
            yield return Tap(At(0, 0, 0));
            if (Stones() != 0 || app.Hud.Message != Texts.TapAgain) Debug.LogError($"after the first tap there are {Stones()} stones, and the note says \"{app.Hud.Message}\"");
            yield return Tap(At(0, 1, 0));
            if (Stones() != 0) Debug.LogError("a tap at another place plays a stone");
            yield return Tap(At(0, 1, 0));
            if (Stones() != 2 || app.Session.State.History[0].ToString() != "0 0 1 0") Debug.LogError($"after the second tap there are {Stones()} stones");

            // One finger moves the desk.
            var (start, before) = (At(2, 0, 0), Stones());
            Finger(app, 0, UnityEngine.TouchPhase.Began, start);
            Finger(app, 0, UnityEngine.TouchPhase.Moved, start + new Vector2(60, 30));
            Finger(app, 0, UnityEngine.TouchPhase.Moved, start + new Vector2(90, 40));
            Finger(app, 0, UnityEngine.TouchPhase.Ended, start + new Vector2(90, 40));
            yield return null;
            if (Stones() != before || (At(2, 0, 0) - start - new Vector2(90, 40)).magnitude > 2) Debug.LogError($"one finger moved the board from {start} to {At(2, 0, 0)}, with {Stones() - before} stones played");

            // Two fingers that move apart make everything larger, and what is between them stays there.
            var (middle, cell) = (At(2, 0, 0), app.Rig.CellWidth);
            var apart = new Vector2(50, 0);
            Finger(app, 0, UnityEngine.TouchPhase.Began, middle - apart);
            Finger(app, 1, UnityEngine.TouchPhase.Began, middle + apart);
            for (var step = 1; step <= 5; step++)
            {
                Finger(app, 0, UnityEngine.TouchPhase.Moved, middle - apart * (1 + .1f * step));
                Finger(app, 1, UnityEngine.TouchPhase.Moved, middle + apart * (1 + .1f * step));
            }
            Finger(app, 0, UnityEngine.TouchPhase.Ended, middle - 1.5f * apart);
            Finger(app, 1, UnityEngine.TouchPhase.Ended, middle + 1.5f * apart);
            yield return null;
            if (Stones() != before || Mathf.Abs(app.Rig.CellWidth / cell - 1.5f) > .05f || (At(2, 0, 0) - middle).magnitude > 3)
                Debug.LogError($"two fingers half again as far apart make cells of {cell} into {app.Rig.CellWidth}, and the middle went from {middle} to {At(2, 0, 0)}, with {Stones() - before} stones played");

            // After that a tap is a tap again. An old board opens the preview at once, because there it can still be cancelled.
            yield return Tap(At(2, 0, 1));
            yield return Tap(At(2, 0, 1));
            if (Stones() != before + 2) Debug.LogError($"after two fingers, two taps play {Stones() - before} stones");
            yield return Tap(root.Q("everything").worldBound.center);
            for (var i = 0; i < 4; i++) yield return null;
            yield return Tap(At(0, 0, 0));
            if (app.Session.Pending == null) Debug.LogError($"a tap on an old board shows no preview: {app.Hud.Message}");
        }

        /// <summary>
        /// The three things that change the rules, all at once: two boards of 9 by 9 to play, and going back again to before the last jump.
        /// </summary>
        IEnumerator RuleItems(App app)
        {
            var root = app.Rig.Surface.panel.visualTree;
            var run = Caro5D.Play.Run.Start(1, new[] { Item.Hourglass, Item.BigSheet, Item.SecondNotebook }).AfterGame(GameResult.XWins, 5000);
            foreach (var place in new[] { 0, 1, 2 }) run = run.Buy(place);
            app.Think = (seed, level, state) => FarAway(state);
            app.ContinueWith(run.LeaveShop());
            var state = app.Session.State;
            if (state.Timelines.Count != 2 || state.Timelines.Any(t => t.Latest.Radius != 4) || (state.Setup.X.GoesAnywhere, state.Setup.O.GoesAnywhere) != (true, false))
            {
                Debug.LogError($"the game has {state.Timelines.Count} timelines and boards of radius {state.Timelines[0].Latest.Radius}");
                yield break;
            }
            for (var turn = 0; turn < 3; turn++)
                for (var timeline = 0; timeline < 2; timeline++)
                {
                    // The outermost ring is there from the start, on every board.
                    var count = app.Session.State.History.Count;
                    yield return Play(app, new Move(timeline, 2 * turn, new Cell(4 - turn, 4)));
                    if (app.Session.State.History.Count == count) Debug.LogError($"turn {turn + 1}: the stone on timeline {timeline} was not played: {app.Hud.Message}");
                    // A stone comes back before the computer answers the turn, and not after.
                    if (timeline < 1 && !root.Q("undo").enabledSelf) Debug.LogError("in a run a stone of the turn that goes on cannot be taken back");
                    yield return WaitUntil(() => !app.IsBusy && !app.Session.IsComputersTurn, "the computer");
                }
            if (root.Q("undo").enabledSelf) Debug.LogError("in a run a turn that the computer answered can be taken back");

            // Back to the first board, and once more. The first of the two new timelines drifts away.
            for (var jump = 1; jump <= 2; jump++)
            {
                yield return Play(app, new Move(0, 0, new Cell(jump - 1, 0)));
                yield return WaitUntil(() => !app.IsBusy && !app.Session.IsComputersTurn, "the computer");
                state = app.Session.State;
                if (state.Timelines.Count != 3 || state.Timelines[2].Id != 1 + jump || root.Q<Label>("jumps-X").text != Texts.BackInTime(state, Side.X))
                    Debug.LogError($"after going back {jump} times: {state.Timelines.Count} timelines, the last is {state.Timelines[2].Id}, \"{root.Q<Label>("jumps-X").text}\", \"{app.Hud.Message}\"");
            }
            foreach (var item in new[] { Item.Hourglass, Item.BigSheet, Item.SecondNotebook })
                if (!IsShown(root.Q($"item-{item}"))) Debug.LogError($"{item} is not on the label of the player");
        }

        /// <summary>
        /// Going back in time in the app: the label says how far, an older board says why not and is dark, and with the second jump the
        /// timeline of the first one goes: the preview says so and still shows it, and then it drifts out of sight.
        /// </summary>
        IEnumerator TimeMachine(App app)
        {
            var root = app.Rig.Surface.panel.visualTree;
            string Says(Side side) => root.Q<Label>($"jumps-{side}") is Label label && IsShown(label) ? label.text : "(none)";
            void Labels(string when)
            {
                foreach (var side in new[] { Side.X, Side.O })
                    if (Says(side) != Texts.BackInTime(app.Session.State, side)) Debug.LogError($"{when} the label of {side} says \"{Says(side)}\"");
            }
            IEnumerator Turn(Func<GameState, Move> choose)
            {
                yield return Play(app, choose(app.Session.State));
                yield return WaitUntil(() => !app.IsBusy && !app.Session.IsComputersTurn, "the computer");
            }
            IEnumerator BrightWhereItCanGo(string when) => BrightWhereItCanGoIn(app, when);
            app.Think = (seed, level, state) => FarAway(state);
            app.WithoutStones = true;
            yield return Click(app, "full-game");
            yield return Click(app, "play");
            foreach (var x in new[] { 0, 1, 2 }) yield return Turn(_ => new Move(0, 2 * x, new Cell(x, x)));
            Labels("at first");
            var any = Says(Side.X);
            yield return Turn(_ => new Move(0, 4, new Cell(0, 1)));
            Labels("after the jump");
            yield return BrightWhereItCanGo("after the jump");
            if (app.Session.State.Timelines.Count != 2 || Says(Side.X) == any || Says(Side.O) != any)
                Debug.LogError($"after X went back there are {app.Session.State.Timelines.Count} timelines, and the labels say \"{Says(Side.X)}\" and \"{Says(Side.O)}\"");

            var before = app.Session.State;
            var old = new Spot(0, 2, new Cell(-1, 0));
            app.Rig.Glide(() => app.Rig.Frame(app.View.CornersOf(old.Timeline, old.Board).ToList(), App.PreviewInset, app.Rig.WideCell));
            while (app.Rig.IsGliding) yield return null;
            yield return Click(app, app.Rig.ToPanel(app.View.InSpace(old)));
            if (app.Session.State != before || app.Session.Pending != null || app.Hud.Message != Texts.Of(MoveError.BeforeLastJump, before, new Move(old.Timeline, old.Board, old.Cell)))
                Debug.LogError($"a board from before the jump says \"{app.Hud.Message}\", with a preview: {app.Session.Pending != null}");
            yield return Picture("one-jump");

            // On until there is a board of X that came after its jump. From there it goes back again.
            Move? next = null;
            for (var turn = 0; turn < 8 && next == null; turn++)
            {
                yield return Turn(state => Ordinary(state).First());
                next = app.Session.State.LegalMoves().FirstOrDefault(m => m.Card == Card.None && m.Timeline == 1 && app.Session.State.IsOld(m.Timeline, m.Board));
            }
            if (next == null) Debug.LogError("there is no board to go back to");
            else
            {
                yield return BrightWhereItCanGo("before the second jump");
                var spot = new Spot(next.Timeline, next.Board, next.Cell);
                app.Rig.Glide(() => app.Rig.Frame(app.View.CornersOf(spot.Timeline, spot.Board).ToList(), App.PreviewInset, app.Rig.WideCell));
                while (app.Rig.IsGliding) yield return null;
                yield return Click(app, app.Rig.ToPanel(app.View.InSpace(spot)));
                yield return WaitUntil(() => !app.IsBusy, "the preview");
                yield return null;
                yield return null;
                var says = root.Q("names").Query<Label>(className: "leaving").ToList().Where(IsShown).Select(l => l.text).ToList();
                var cost = root.Q("preview").Query<Label>(className: "cost").ToList().Select(l => l.text).ToList();
                if (app.View.Leaving != 1 || says.Count != 1 || says[0] != Texts.DriftsAway(1) || cost.Count != 1 || cost[0] != Texts.DriftsAway(1))
                    Debug.LogError($"the preview shows {app.View.Leaving} leaving, says \"{string.Join(", ", says)}\" there and \"{string.Join(", ", cost)}\" on its page");
                yield return Picture("goes");
                var quiet = app.Speaker.Heard.Count;
                yield return Click(app, "confirm");
                // For a strip of pictures of the journey, a quarter of a second apart. The check ends there.
                if (Moves && Argument("-strip") is string strip)
                {
                    // From now on, and nothing moves while a picture is taken.
                    var now = Clock.Now;
                    Clock.Hold(app.Rig.Surface.panel);
                    Clock.Advance(now);
                    Clock.Advance(0);
                    for (var picture = 0; picture < 12; picture++)
                    {
                        yield return Shoot(Path.Combine(strip, $"{picture:D2}.png"));
                        for (var i = 0; i < 15; i++)
                        {
                            Clock.Advance(1 / 60f);
                            yield return null;
                        }
                        Clock.Advance(0);
                    }
                    yield break;
                }
                if (Moves && app.View.Leaving != 1) Debug.LogError("the timeline is gone at once, and nobody saw it go");
                if (Moves && (!app.IsOnJourney || root.Q("tunnel") == null)) Debug.LogError("nobody saw the stone go back in time");
                if (Moves != app.Speaker.Heard.Skip(quiet).Contains(Sound.Travel)) Debug.LogError($"the journey sounds like \"{string.Join(" ", app.Speaker.Heard.Skip(quiet))}\"");
                if (Moves)
                {
                    yield return WaitUntil(() => !app.Rig.IsGliding, "the camera to move away");
                    yield return Picture("journey");
                    // From far away the present, the old board and the new timeline are all in the window.
                    var panel = new Rect(Vector2.zero, app.Rig.PanelSize);
                    foreach (var timeline in app.Session.State.Timelines)
                        if (!panel.Contains(app.Rig.ToPanel(app.View.InSpace(new Spot(timeline.Id, timeline.Latest.Number, new Cell(0, 0))))))
                            Debug.LogError($"timeline {timeline.Id} is not seen on the journey");
                    yield return WaitUntil(() => !app.View.IsMoving, "the new timeline");
                    for (var i = 0; i < 3; i++) yield return null;
                    if (!root.Q("names").Query<Label>(className: "born").ToList().Any(l => IsShown(l) && l.text == Texts.NewTimeline)) Debug.LogError("the new timeline has no name");
                }
                if (Moves && Argument("-pictures") is string folder) yield return Shoot(Path.Combine(folder, "drifting.png"));
                yield return WaitUntil(() => app.View.Leaving == null, "the old timeline to drift out of sight");
                if (Moves && root.Q("tunnel") != null && !app.IsOnJourney) Debug.LogError("the tunnel is still there");
                yield return WaitUntil(() => !app.IsBusy && !app.Session.IsComputersTurn, "the computer");
            }
            var ids = string.Join(" ", app.Session.State.Timelines.Select(t => t.Id));
            if (ids != "0 2" || app.Session.State.DriftedAway != 1) Debug.LogError($"after the second jump there are the timelines {ids}, and {app.Session.State.DriftedAway} drifted away");
            // Every timeline has its name where it is played on, in the window.
            yield return null;
            yield return null;
            foreach (var timeline in app.Session.State.Timelines)
            {
                var name = root.Q("names").Query<Label>(className: "timeline").ToList().Single(l => l.text == Texts.Timeline(timeline.Id)).worldBound;
                var board = app.Rig.ToPanel(app.View.InSpace(new Spot(timeline.Id, timeline.Latest.Number, new Cell(3, 0))));
                if (name.xMin < board.x || name.xMin > board.x + 8 * app.Rig.CellWidth || Mathf.Abs(name.center.y - board.y) > 2 * app.Rig.CellWidth)
                    Debug.LogError($"the name of timeline {timeline.Id} is at {name}, and its latest board ends at {board}");
                if (name.xMax > app.Rig.PanelSize.x) Debug.LogError($"the name of timeline {timeline.Id} is outside the window");
            }
            yield return Picture("two-jumps");
            for (var turn = 0; turn < 3; turn++) yield return Turn(state => Ordinary(state).First());
            app.LookAtEverything();
            yield return Picture("everything");
            app.NextLight();
            yield return null;
            if (!app.View.IsLit || (app.View.Lit?.Lower, app.View.Lit?.Upper) != (0, 2)) Debug.LogError($"the light table shows {app.View.Lit?.Lower} and {app.View.Lit?.Upper}");
            yield return Picture("light-table");
            app.LightOff();
            yield return Click(app, "undo");
            Labels("after taking a stone back");
        }

        /// <summary>In the picture itself: the old boards that X can go back to have a much brighter frame than all the others.</summary>
        IEnumerator BrightWhereItCanGoIn(App app, string when)
        {
            // In a check the newest board stops at the beginning of its way, over the one before it.
            app.View.Finish();
            app.LookAtEverything();
            while (app.Rig.IsGliding) yield return null;
            for (var i = 0; i < 4; i++) yield return null;
            lens.Render();
            for (var i = 0; i < 3; i++) yield return null;
            RenderTexture.active = panel;
            var image = new Texture2D(panel.width, panel.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, panel.width, panel.height), 0, 0);
            RenderTexture.active = null;

            var state = app.Session.State;
            var (open, shut) = (new List<float>(), new List<float>());
            foreach (var timeline in state.Timelines)
                foreach (var board in timeline.Boards.Where(b => b != timeline.Latest))
                {
                    // The brightest point on a way that crosses the lower edge, between two lines of the grid.
                    Vector2 Panel(int y) => app.Rig.ToPanel(app.View.InSpace(new Spot(timeline.Id, board.Number, new Cell(1, y)))) * Scale;
                    var (inside, outside) = (Panel(board.Radius), Panel(board.Radius + 2));
                    if (new[] { inside, outside }.Any(p => p.x < 0 || p.y < 0 || p.x >= image.width || p.y >= image.height)) continue;
                    (state.IsOpen(Side.X, timeline.Id, board.Number) ? open : shut).Add(Enumerable.Range(0, 60)
                        .Select(i => Vector2.Lerp(inside, outside, .32f + .2f * i / 60)).Max(p => image.GetPixel((int)p.x, image.height - 1 - (int)p.y).grayscale));
                }
            Destroy(image);
            yield return Picture("bright");
            if (open.Count > 0 && shut.Count > 0 && open.Min() < shut.Max() * 1.4f) Debug.LogError(FormattableString.Invariant($"{when}: an open board is {open.Min():F2} bright, and a shut one {shut.Max():F2}"));
            if (shut.Count == 0) Debug.LogError($"{when} no board is shut");
        }

        /// <summary>
        /// The overview shows boards that can be read: of a long game only the latest ones, and the whole game when asked again.
        /// </summary>
        IEnumerator LookOver(App app)
        {
            var root = app.Rig.Surface.panel.visualTree;
            app.Refresh();
            yield return Click(app, "everything");
            var (some, says) = (app.Rig.CellWidth, app.Hud.Message);
            yield return Picture("latest");
            yield return Click(app, "everything");
            var all = app.Rig.CellWidth;
            if (some < 1.5f * all || some < 8 || says != Texts.AgainForAll || app.Hud.Message != "" || root.Q("names").Query<Label>(className: "timeline").ToList().Any(l => l.worldBound.xMax > app.Rig.PanelSize.x)) Debug.LogError($"the overview has cells of {some}, then of {all}, and says \"{says}\", then \"{app.Hud.Message}\"");
            yield return Click(app, "everything");
            if (Mathf.Abs(app.Rig.CellWidth - some) > .1f) Debug.LogError($"a third time the overview has cells of {app.Rig.CellWidth}, and not of {some} again");
            // A short game is there as a whole, and nothing is said.
            yield return Click(app, "new-game");
            app.Hud.ShowStart(false);
            app.StartGame(GameSetup.First);
            yield return Click(app, "everything");
            if (app.Hud.Message != "") Debug.LogError($"the overview of a new game says \"{app.Hud.Message}\"");
        }

        /// <summary>Five things is the most. The shop says so, sells nothing more, and sells again when one is dropped.</summary>
        IEnumerator FullOfThings(App app)
        {
            var root = app.Rig.Surface.panel.visualTree;
            string Caption(string name) => root.Q(name) is VisualElement element && IsShown(element) ? element.Q<Label>().text : "(none)";
            bool CanPress(int place) => root.Q($"offer-{place}") is VisualElement slip && slip.enabledSelf;

            // Rich enough for anything: three things, three others, and two of those.
            var run = Caro5D.Play.Run.Start(1, Enum.GetValues(typeof(Item)).Cast<Item>().ToList()).AfterGame(GameResult.XWins, 9000);
            foreach (var place in new[] { 0, 1, 2 }) run = run.Buy(place);
            run = run.Reroll();
            foreach (var place in new[] { 0, 1 }) run = run.Buy(place);
            app.ContinueWith(run);
            yield return null;
            if (!IsShown(root.Q("shop")) || app.Run!.Items.Count != 5 || !(app.Run.Offers[2] is Item left))
            {
                Debug.LogError($"the shop of a run with five things is not open: {app.Run?.Items.Count} things");
                yield break;
            }
            if (Caption("shop-full") != Texts.Full || Caption("yours") != Texts.Yours(5, 5) || CanPress(2))
                Debug.LogError($"with five things the shop says \"{Caption("shop-full")}\", \"{Caption("yours")}\", and the last thing can be bought: {CanPress(2)}");
            foreach (var item in app.Run.Items)
                if (!IsShown(root.Q($"held-{item}")) || Caption($"drop-{item}") != Texts.Drop) Debug.LogError($"{item} is not among the things of the player, with a way to drop it");
            yield return Click(app, "offer-2");
            if (app.Run.Items.Count != 5) Debug.LogError("a sixth thing was bought");

            var dropped = app.Run.Items[0];
            yield return Click(app, $"drop-{dropped}");
            yield return Click(app, $"drop-{dropped}");
            if (app.Run.Items.Count != 4 || app.Run.Items.Contains(dropped) || IsShown(root.Q("shop-full")) || Caption("yours") != Texts.Yours(4, 5) || !CanPress(2))
                Debug.LogError($"after dropping {dropped}: {app.Run.Items.Count} things, \"{Caption("yours")}\", the last thing can be bought: {CanPress(2)}");
            yield return Click(app, "offer-2");
            if (app.Run.Items.Count != 5 || !app.Run.Items.Contains(left) || !IsShown(root.Q("shop-full"))) Debug.LogError($"after buying {left} in the free place: {app.Run.Items.Count} things");
        }

        static IEnumerable<Move> Ordinary(GameState state) =>
            state.LegalMoves().Where(m => m.Card == Card.None && !state.IsOld(m.Timeline, m.Board));

        /// <summary>An ordinary first stone of the puzzle after which no win is left in its turns.</summary>
        static Move Spoiling(PuzzleRun run)
        {
            foreach (var move in Ordinary(run.Puzzle.Start))
            {
                var tried = new PuzzleRun(run.Puzzle);
                tried.Session.Click(new Spot(move.Timeline, move.Board, move.Cell));
                if (tried.Session.State.ToMove == Side.X && tried.HintMove == null) return move;
            }
            throw new InvalidOperationException($"every first stone of puzzle {run.Puzzle.Number} keeps the win");
        }

        /// <summary>The mouse plays its side like the bot does, until the game is over.</summary>
        IEnumerator PlayToTheEnd(App app, Level like = Level.Normal, int seed = 0)
        {
            for (var step = 0; step < 300; step++)
            {
                yield return WaitUntil(() => !app.IsBusy, "the computer");
                if (app.Session.State.Result != GameResult.InProgress)
                {
                    // The strip says nothing until the row that won is drawn.
                    yield return WaitUntil(() => app.IsResultShown, "the row that won");
                    yield return null;
                    yield return null;
                    yield break;
                }
                yield return Play(app, new Bot(seed + step, like).Choose(app.Session.State));
            }
            Debug.LogError("the game does not come to an end");
        }

        /// <summary>
        /// Loses against the computer, goes back to the board where the game slipped, asks for the hint, and sees that all of
        /// this is practice: the lost game stays in the tally, and nothing else gets there.
        /// </summary>
        IEnumerator Review(App app)
        {
            var root = app.Rig.Surface.panel.visualTree;
            foreach (var button in new[] { "level-Normal", "full-game", "play" }) yield return Click(app, button);

            // The mouse plays like the easy level, which loses to Normal more often than not.
            for (var game = 0; game < 10 && app.Session.State.Result != GameResult.OWins; game++)
            {
                if (game > 0) yield return Click(app, "play-again");
                yield return PlayToTheEnd(app, Level.Easy, 1000 * game);
            }
            if (app.Session.State.Result != GameResult.OWins)
            {
                Debug.LogError("the mouse never lost");
                yield break;
            }
            var counted = app.TallyOf(Level.Normal);
            if (counted.Losses != 1 || counted.Streak != 0) Debug.LogError($"after the lost game the tally has {counted.Losses} losses");

            yield return WaitUntil(() => app.Slip != null, "the board where the game slipped", 30);
            if (!(app.Slip is Slip slip)) yield break;
            Say($"the game of {app.Session.State.History.Count} moves slipped at board {slip.Board}, after {slip.Before.History.Count} moves; {slip.Better.Count} stones would have held");
            if (Argument("-shot") != null && Has("-end")) yield break;
            var offer = root.Q("back-to-slip")?.Q<Label>().text;
            if (!IsShown(root.Q("back-to-slip")) || offer != Texts.BackTo(slip.Board)) Debug.LogError($"the strip offers \"{offer}\", not \"{Texts.BackTo(slip.Board)}\"");
            if (IsShown(root.Q("hint"))) Debug.LogError("a hint is offered before going back");

            yield return Click(app, "back-to-slip");
            yield return WaitUntil(() => !app.IsBusy, "the game to go back");
            var state = app.Session.State;
            if (state.History.Count != slip.Before.History.Count || state.ToMove != Side.X || !app.Session.IsPractice)
                Debug.LogError($"after going back: {state.History.Count} moves instead of {slip.Before.History.Count}, {state.ToMove} to move, practice {app.Session.IsPractice}");
            if (!app.Hud.Message.Contains(Texts.Slipped(slip.Board))) Debug.LogError($"after going back it says \"{app.Hud.Message}\"");
            if (IsShown(root.Q("hint")) != slip.Better.Count > 0) Debug.LogError($"{slip.Better.Count} stones would hold, and the hint is {(IsShown(root.Q("hint")) ? "" : "not ")}offered");

            if (slip.Better.Count > 0)
            {
                yield return Click(app, "hint");
                var pointed = string.Join(" ", app.View.PointedAt.Select(p => $"{p.Timeline} {p.Board} {p.Cell.X} {p.Cell.Y}").OrderBy(p => p));
                var better = string.Join(" ", slip.Better.Select(m => m.ToString()).OrderBy(m => m));
                if (pointed != better) Debug.LogError($"the hint points at {pointed}, but what holds is {better}");
                if (Argument("-shot") != null) yield break;
                yield return Play(app, slip.Better[0]);
                if (app.View.PointedAt.Count > 0 || IsShown(root.Q("hint")) || app.Hud.Message.Contains(Texts.Slipped(slip.Board)))
                    Debug.LogError("after a stone the hint is still there");
            }

            // Whatever comes of the practice game, the tally keeps the one loss.
            yield return PlayToTheEnd(app, Level.Easy, 5000);
            var after = app.TallyOf(Level.Normal);
            if ((after.Wins, after.Losses) != (counted.Wins, counted.Losses)) Debug.LogError($"the practice game changed the tally to {after.Wins} wins and {after.Losses} losses");
            if (root.Q<Label>("tally")?.text != Texts.Practice) Debug.LogError($"after the practice game the strip says \"{root.Q<Label>("tally")?.text}\"");
            yield return Click(app, "play-again");
            yield return WaitUntil(() => !app.IsBusy, "the next game");
            if (app.Slip != null || app.Session.IsPractice || app.Session.State.History.Count != 0) Debug.LogError("the next game still knows about the lost one");
        }

        /// <summary>
        /// Wins against a computer that cannot play, and looks at what the strip counts and offers afterwards: the tally, the
        /// next game at once, a practice game that counts for nothing, and a harder level after a win.
        /// </summary>
        IEnumerator Tally(App app)
        {
            app.Think = (seed, level, state) => state.LegalMoves().First();
            var root = app.Rig.Surface.panel.visualTree;
            yield return Click(app, "full-game");
            yield return Click(app, "play");

            void Expect(Tally wanted, string text)
            {
                var got = app.TallyOf(Level.Easy);
                if ((got.Wins, got.Losses, got.Streak, got.Best) != (wanted.Wins, wanted.Losses, wanted.Streak, wanted.Best))
                    Debug.LogError($"the tally is {got.Wins} {got.Losses} {got.Streak} {got.Best}, not {wanted.Wins} {wanted.Losses} {wanted.Streak} {wanted.Best}");
                var shown = root.Q<Label>("tally")?.text;
                if (shown != text || !IsShown(root.Q("tally"))) Debug.LogError($"the strip says \"{shown}\", not \"{text}\"");
            }

            IEnumerator Again(string button, Level level)
            {
                // As soon as the button is there, while the row that won may still be on its way to the light table.
                yield return WaitUntil(() => IsShown(root.Q(button)), button);
                yield return Click(app, button);
                yield return WaitUntil(() => !app.IsBusy, "the next game");
                var state = app.Session.State;
                if (state.History.Count != 0 || state.Setup.Timelines != 1 || state.Setup.X.ExpandCards != 1 || app.Session.Computer != Side.O || app.Level != level
                    || app.Hud.IsCovering || app.View.IsLit || IsShown(root.Q(button)))
                    Debug.LogError($"after {button}: {state.History.Count} moves, {state.Setup.Timelines} timelines, the computer plays {app.Session.Computer} at {app.Level}, lit {app.View.IsLit}");
            }

            yield return PlayToTheEnd(app);
            if (app.Session.State.Result != GameResult.XWins) Debug.LogError($"the mouse did not win: {app.Session.State.Result}");
            Expect(new Tally(1, 0, 1, 1), Texts.Of(Level.Easy, new Tally(1, 0, 1, 1)));
            var offer = root.Q("try-next")?.Q<Label>().text;
            if (!IsShown(root.Q("try-next")) || offer != Texts.Try(Level.Normal)) Debug.LogError($"after a win the offer is \"{offer}\"");

            yield return Again("play-again", Level.Easy);
            yield return PlayToTheEnd(app);
            Expect(new Tally(2, 0, 2, 2), Texts.Of(Level.Easy, new Tally(2, 0, 2, 2)));

            // Taking back what the computer answered makes it a practice game, and winning that counts for nothing.
            for (var i = 0; i < 8 && !app.Session.IsPractice; i++) yield return Click(app, "undo");
            if (!app.Session.IsPractice) Debug.LogError("taking back did not make it a practice game");
            yield return PlayToTheEnd(app);
            Expect(new Tally(2, 0, 2, 2), Texts.Practice);

            yield return Again("play-again", Level.Easy);
            yield return PlayToTheEnd(app);
            Expect(new Tally(3, 0, 3, 3), Texts.Of(Level.Easy, new Tally(3, 0, 3, 3)));
            // A picture shows the strip with everything on it.
            if (Argument("-shot") == null) yield return Again("try-next", Level.Normal);
        }

        /// <summary>A wrong stone is taken back with the button, and the right one can be played instead.</summary>
        IEnumerator Undo(App app)
        {
            app.WithoutStones = true;
            yield return PlayTogether(app);
            var (wrong, right) = (new Spot(0, 0, new Cell(2, 2)), new Spot(0, 0, new Cell(0, 0)));
            yield return Click(app, app.Rig.ToPanel(app.View.InSpace(wrong)));
            if (app.Session.State.History.Count != 1) Debug.LogError("nothing was played");
            yield return Click(app, "undo");
            if (app.Session.State.History.Count != 0) Debug.LogError("the stone is still there");
            yield return Click(app, app.Rig.ToPanel(app.View.InSpace(right)));
            var played = app.Session.State.History;
            if (played.Count != 1 || played[0].ToString() != "0 0 0 0") Debug.LogError("the right stone is not there");
        }

        /// <summary>
        /// Plays a game without touching the camera. After every move there must be a board to play that can be seen as a whole, with
        /// cells that are large enough.
        /// </summary>
        IEnumerator Follow(App app, GameState game)
        {
            app.StartGame(game.Setup);
            app.Hud.ShowStart(false);
            var stop = Argument("-until") is string until ? int.Parse(until) : int.MaxValue;
            var cells = new List<float>();
            foreach (var move in game.History.Take(stop))
            {
                if (move.Card != Card.None) app.Act(() => app.Session.Want(move.Card));
                app.Act(() => app.Session.Click(new Spot(move.Timeline, move.Board, move.Cell)));
                if (app.Session.Pending != null && move.Card != Card.None) app.Act(() => app.Session.ChooseCard(move.Card));
                if (app.Session.Pending != null) app.Act(app.Session.Confirm);
                var state = app.Session.State;
                if (state.ToMove == null) break;
                cells.Add(app.Rig.CellWidth);
                var seen = state.PlayableTimelines.Count(id => app.Rig.Shows(app.View.CornersOf(id, state.PresentNumber!.Value), 0));
                app.ShowHiddenBoards();
                var root = app.Rig.Surface.panel.visualTree;
                yield return null;
                yield return null;
                var now = root.Q("names").Query<Label>(className: "present").First();
                if (IsShown(now) && new[] { "turn", "hand-X", "hand-O", "ruler" }.FirstOrDefault(n => root.Q(n).worldBound.Overlaps(Rect.MinMaxRect(now.worldBound.xMin + 2, now.worldBound.yMin + 3, now.worldBound.xMax - 2, now.worldBound.yMax - 3))) is string over)
                    Debug.LogError($"after move {state.History.Count} the word NOW at {now.worldBound} is behind {over}");
                foreach (var id in state.PlayableTimelines)
                    if (!app.Rig.Shows(new[] { app.View.InSpace(new Spot(id, state.PresentNumber!.Value, new Cell(0, 0))) }, 0) && root.Q($"hidden-{id}") == null)
                        Debug.LogError($"nothing leads to the board to play on timeline {id}");
                if (seen == 0 || app.Rig.CellWidth < App.SmallestCell - .1f)
                    Debug.LogError(FormattableString.Invariant($"after move {state.History.Count}, {move}: {seen} of {state.PlayableTimelines.Count} boards to play are seen, cells are {app.Rig.CellWidth:F1} wide"));
            }
            Say(FormattableString.Invariant($"cells between {cells.Min():F0} and {cells.Max():F0} points, the middle one {cells.OrderBy(c => c).ElementAt(cells.Count / 2):F0}"));
        }

        /// <summary>Drags with the right button: the boards stand up, nothing is played, and an open preview stays open.</summary>
        IEnumerator Orbit(App app)
        {
            yield return Click(app, "full-game");
            yield return PlayTogether(app);
            yield return Click(app, "expand-X");
            var start = app.Rig.PanelSize / 2;
            Send(app, EventType.MouseDown, start, 1);
            for (var i = 1; i <= 8; i++) Send(app, EventType.MouseMove, start + new Vector2(-10, -18) * i, 1);
            Send(app, EventType.MouseUp, start + new Vector2(-80, -144), 1);
            yield return null;
            if (app.Rig.Standing < 1) Debug.LogError($"the boards stand only {app.Rig.Standing}");
            if (app.Session.State.History.Count > 0 || app.Session.Wants != Card.Expand) Debug.LogError("turning the camera did something to the game");

            Send(app, EventType.MouseDown, start, 1);
            Send(app, EventType.MouseUp, start, 1);
            yield return null;
            if (app.Session.Wants != Card.None) Debug.LogError("a right click did not put the card back");
        }

        /// <summary>
        /// Clicks twice, as people do, on a button that is over the table and on a cell. The camera moves in between, and still
        /// only one stone may be played.
        /// </summary>
        IEnumerator DoubleClick(App app)
        {
            yield return Click(app, "two-players");
            var button = app.Rig.Surface.panel.visualTree.Q("play").worldBound.center;
            yield return PressTwice(app, () => button, () =>
            {
                if (app.Session.State.History.Count > 0) Debug.LogError("the second click on the button played a stone");
            });
            yield return PressTwice(app, () => app.Rig.ToPanel(app.View.InSpace(new Spot(0, 0, new Cell(0, 0)))), () =>
            {
                if (app.Session.State.History.Count != 1 || app.Hud.Message != "") Debug.LogError($"{app.Session.State.History.Count} stones were played. {app.Hud.Message}");
            }, () => app.StartGame(GameSetup.Default));
        }

        /// <summary>
        /// Presses again after 0.18 seconds. On a busy machine that can take longer than a double click may, and then it says
        /// nothing about double clicks, so it is done once more.
        /// </summary>
        static IEnumerator PressTwice(App app, Func<Vector2> place, Action judge, Action? prepare = null)
        {
            for (var tries = 0; tries < 20; tries++)
            {
                if (prepare != null) prepare();
                else app.Hud.ShowStart(true);
                yield return new WaitForSecondsRealtime(App.DoubleClickSeconds + .1f);
                var at = place();
                var start = Time.unscaledTime;
                yield return Press(app, at);
                yield return new WaitForSecondsRealtime(.18f);
                var isInTime = Time.unscaledTime - start < App.DoubleClickSeconds;
                yield return Press(app, at);
                if (!isInTime) continue;
                judge();
                yield break;
            }
            Debug.LogError("the machine is too busy to click twice in time");
        }

        /// <summary>Lays every pair of boards over each other. A click only turns the light off, and the camera goes back.</summary>
        IEnumerator Lights(App app)
        {
            app.LookAtDueBoards();
            var (state, at) = (app.Session.State, new Spot(0, app.Session.State.PresentNumber!.Value, new Cell(3, 3)));
            var place = app.Rig.ToPanel(app.View.InSpace(at));
            foreach (var pair in Overlay.Of(state))
            {
                yield return Click(app, "light");
                if (!app.View.IsLit || app.Hud.Message != Texts.Of(pair)) Debug.LogError($"{pair.Lower} and {pair.Upper} are not on the light: {app.Hud.Message}");
            }
            yield return Click(app, app.Rig.PanelSize / 2);
            if (app.View.IsLit || app.Session.State != state || app.Session.Pending != null) Debug.LogError("the click did something else than turning the light off");
            if ((app.Rig.ToPanel(app.View.InSpace(at)) - place).magnitude > 1) Debug.LogError("the camera did not go back");

            for (var i = 0; i <= Overlay.Of(state).Count; i++) app.NextLight();
            if (app.View.IsLit) Debug.LogError("the light is still on after the last pair");
        }

        /// <summary>Clicks on the line that says where the opponent can win, until it begins again. Every place is outside the window before.</summary>
        IEnumerator NearWinsInTheStrip(App app)
        {
            var state = app.Session.State;
            var side = state.ToMove!.Value.Opponent();
            var places = NearWins.Closest(state, side);
            if (places.Count < 2) Debug.LogError($"{side} can win in {places.Count} places, too few for this check");
            for (var i = 0; i <= places.Count; i++)
            {
                var boards = places[i % places.Count].Boards(onlyWhereItStops: true);
                app.LookFrom(Look.Straight);
                FrameBoards(app, new[] { 0, 0, 0, 0 });
                if (boards.All(b => app.Rig.Shows(app.View.CornersOf(b.Timeline, b.Board), 0))) Debug.LogError($"place {i} was seen before the click");
                yield return Click(app, "danger");
                var says = app.Rig.Surface.panel.visualTree.Q("danger").Q<Label>().text;
                if (says != Texts.Danger(state, i)) Debug.LogError($"it says {says}");
                if (!boards.All(b => app.Rig.Shows(app.View.CornersOf(b.Timeline, b.Board), 0))) Debug.LogError($"{says}, but that is outside the window");
                if (app.Rig.CellWidth < App.SmallestCell) Debug.LogError($"{says}, but the cells are only {app.Rig.CellWidth} wide");
            }
            if (app.Session.State != state || app.Session.Pending != null) Debug.LogError("the click did something to the game");

            // The formulas on the board make room for a warning, and come back without it.
            if (app.View.HasLecture) Debug.LogError("there are formulas behind a warning");
            app.ToggleNearWins();
            yield return null;
            if (!app.View.HasLecture) Debug.LogError("the formulas did not come back");
        }

        /// <summary>A preview with a larger board moves all boards apart. Without it the boards to play must be in the window again.</summary>
        IEnumerator CancelPreview(App app, Move move)
        {
            app.LookAtDueBoards();
            var board = app.View.CornersOf(move.Timeline, move.Board).ToList();
            if (!app.Rig.Shows(board, 0)) app.Rig.Glide(() => app.Rig.Frame(board, App.PreviewInset, app.Rig.WideCell));
            while (app.Rig.IsGliding) yield return null;
            app.Act(() => app.Session.Want(move.Card));
            yield return Click(app, app.Rig.ToPanel(app.View.InSpace(new Spot(move.Timeline, move.Board, move.Cell))));
            if (app.Session.Pending?.Move.ToString() != move.ToString()) Debug.LogError($"{move} is not previewed. {app.Hud.Message}");
            yield return Click(app, "cancel");
            if (app.Session.Pending != null) Debug.LogError("the preview is still open");
            foreach (var id in app.Session.State.PlayableTimelines)
                if (!app.Rig.Shows(app.View.CornersOf(id, app.Session.State.PresentNumber!.Value), 0)) Debug.LogError($"the board to play on timeline {id} is outside the window");
        }

        /// <summary>Every cell that no other board covers is found where it is drawn, up to its corners, from every side.</summary>
        static void Hits(App app)
        {
            var looks = Enum.GetValues(typeof(Look)).Cast<Look>().Select(look => (Name: $"{look}", Turn: (Action)(() => app.LookFrom(look)), IsFull: true));
            var turns = new[] { new[] { 70, 30 }, new[] { 45, 90 }, new[] { 45, 150 }, new[] { 30, -200 }, new[] { 15, -20 } }
                .Select(angles => (Name: string.Join(" ", angles), Turn: (Action)(() => TurnTo(app, angles)), IsFull: false));
            foreach (var (look, turn, isFull) in looks.Concat(turns))
            {
                turn();
                app.LookAtEverything();
                int seen = 0, hidden = 0;
                foreach (var timeline in app.Session.State.Timelines)
                    foreach (var board in timeline.Boards)
                        for (var x = -board.Radius; x <= board.Radius; x++)
                            for (var y = -board.Radius; y <= board.Radius; y++)
                            {
                                var spot = new Spot(timeline.Id, board.Number, new Cell(x, y));
                                var centre = app.View.Table.Centre(timeline.Id, board.Number).ToUnity();
                                foreach (var corner in new[] { new Vector2(0, 0), new Vector2(.45f, .45f), new Vector2(-.45f, .45f), new Vector2(.45f, -.45f), new Vector2(-.45f, -.45f) })
                                {
                                    var found = app.View.SpotAt(app.Rig.ToPanel(app.Rig.OnBoard(centre, new Vector2(x, -y) + corner)));
                                    if (spot.Equals(found)) seen++;
                                    else if (found is Spot other && look != "Straight" && (other.Timeline, other.Board) != (spot.Timeline, spot.Board)) hidden++;
                                    else Debug.LogError($"{look}: {found} is where {spot} is drawn");
                                }
                            }
                Say($"{look}: {seen} points seen, {hidden} behind other boards");
                if (isFull && hidden > seen / 20) Debug.LogError("too much is hidden");
            }
        }

        /// <summary>-frame "timeline board timeline board": two opposite corners.</summary>
        static void FrameBoards(App app, int[] corners) =>
            app.Rig.Glide(() => app.Rig.Frame(app.View.CornersOf(corners[0], corners[1]).Concat(app.View.CornersOf(corners[2], corners[3])).ToList(), 0, app.Rig.WideCell));

        /// <summary>The second drawing, because code is compiled during the first one, and the slowest cell to point at.</summary>
        static void Measure(App app)
        {
            var game = app.Session.State;
            var show = 0.0;
            for (var i = 0; i < 2; i++) show = Milliseconds(() => app.Refresh());
            var spots = game.Timelines.SelectMany(t => t.Boards.Skip(t.Boards.Count - 2).SelectMany(b => b.Stones.Select(s => s.Key)
                .Append(FreeCell(b)).Select(cell => new Spot(t.Id, b.Number, cell)))).ToList();
            var hover = 0.0;
            for (var i = 0; i < 2; i++) hover = spots.Max(spot => Milliseconds(() => app.View.Hover(spot)));
            Say(FormattableString.Invariant($"{game.Timelines.Sum(t => t.Boards.Count)} boards: drawing {show:F1} ms, pointing at a cell {hover:F1} ms"));
            if (show > 100 || hover > 4) Debug.LogError("too slow");

            static Cell FreeCell(Board board) => Enumerable.Range(0, 49).Select(i => new Cell(i % 7 - 3, i / 7 - 3))
                .FirstOrDefault(c => board[c] == null);

            static double Milliseconds(Action action)
            {
                var watch = Stopwatch.StartNew();
                action();
                return watch.Elapsed.TotalMilliseconds;
            }
        }

        IEnumerator Shoot(string file)
        {
            // The panel needs some frames for its layout, and then shows the picture that is drawn here.
            for (var i = 0; i < 4; i++) yield return null;
            lens.Render();
            for (var i = 0; i < 3; i++) yield return null;

            RenderTexture.active = panel;
            var image = new Texture2D(panel.width, panel.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, panel.width, panel.height), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes(file, image.EncodeToPNG());
        }
    }
}
