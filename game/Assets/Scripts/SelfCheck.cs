using System;
using System.Collections;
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
    public sealed class SelfCheck : MonoBehaviour
    {
        Camera lens = null!;
        RenderTexture picture = null!, panel = null!;
        bool failed;

        /// <summary>-open game.txt, cut after -moves. Without it the app begins with the start screen.</summary>
        public GameState? Game { get; private set; }

        /// <summary>-saves: where to save the games, or nothing to save none.</summary>
        public string? SavesFolder => Argument("-saves");

        /// <summary>-scale: pixels per panel point.</summary>
        public float Scale { get; private set; } = 1;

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
                failed = true;
                Say($"{type}: {text}\n{trace}");
            };

            if (Argument("-scale") is string scale) Scale = float.Parse(scale, CultureInfo.InvariantCulture);
            var size = (Argument("-size") ?? "1280x800").Split('x').Select(int.Parse).ToArray();
            picture = new RenderTexture(size[0], size[1], 24) { antiAliasing = 4 };
            panel = new RenderTexture(size[0], size[1], 24);

            if (!(Argument("-open") is string file)) return;
            var game = GameRecord.Read(File.ReadAllText(file));
            if (Argument("-moves") is string moves)
                game = game.History.Take(int.Parse(moves)).Aggregate(GameState.Start(game.Setup), (state, move) => state.TryApply(move).State);
            Game = game;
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
            app.Rig.Tilted = Has("-tilt");
            if (Argument("-replay") is string record) yield return Replay(app, File.ReadAllText(record));
            if (Has("-drag")) yield return Drag(app);

            if (Has("-plain")) app.ToggleNearWins();
            if (Has("-rules")) app.Hud.ShowRules();
            var preview = Argument("-preview");
            if (preview != null)
            {
                var move = Move.Parse(preview);
                app.Session.WantsCard = true;
                app.Session.Click(new Spot(move.Timeline, move.Board, move.Cell));
                app.Session.ChooseCard(move.Card);
                if (app.Session.Pending == null || app.Session.Message != "") Debug.LogError($"cannot preview {preview}: {app.Session.Message}");
            }
            app.Refresh();
            if (Argument("-frame") is string corners) FrameBoards(app, corners.Split(' ').Select(int.Parse).ToArray());
            else app.LookAtEverything(preview != null ? App.PreviewInset : 0);

            Spot? hover = null;
            if (Argument("-hover") is string at)
            {
                var spot = Move.Parse(at);
                hover = new Spot(spot.Timeline, spot.Board, spot.Cell);
                app.View.Hover(hover);
            }

            if (Has("-time")) Measure(app);
            if (Argument("-shot") is string shot) yield return Shoot(shot);
            Application.Quit(failed ? 1 : 0);
        }

        /// <summary>Plays a recorded game again with mouse events, and compares the result with the record, move by move.</summary>
        IEnumerator Replay(App app, string record)
        {
            var game = GameRecord.Read(record);
            app.Hud.Choose(game.Setup);
            yield return Click(app, "play");
            int moves = 0, notices = 0;
            foreach (var move in game.History)
            {
                var spot = new Spot(move.Timeline, move.Board, move.Cell);
                var centre = app.View.Table.Centre(spot.Timeline, spot.Board).ToUnity();
                var half = Vector2.one * app.View.Table.BoardSize / 2;
                app.Rig.Frame(centre - half, centre + half, 0, true);
                if (move.Card != Card.None) yield return Click(app, "use-card");
                yield return Click(app, app.Rig.ToPanel(app.View.Table.At(spot).ToUnity()));
                if (move.Card != Card.None) yield return Click(app, $"card-{move.Card}");
                if (app.Session.Pending != null) yield return Click(app, "confirm");

                if (app.Hud.Message.Contains(Texts.NotSaved)) notices++;
                var played = app.Session.State.History;
                if (played.Count == ++moves && played[moves - 1].ToString() == move.ToString()) continue;
                Debug.LogError($"move {moves}, {move}, was not played. The last one is {(played.Count > 0 ? played[played.Count - 1].ToString() : "none")}. {app.Hud.Message}");
                yield break;
            }
            if (notices != (Has("-expect-notice") ? 1 : 0)) Debug.LogError($"{notices} moves said that the game is not saved");
            if (GameRecord.Write(app.Session.State) != record) Debug.LogError("the game is different from the record");
        }

        /// <summary>Presses on a free cell, moves the mouse and lets go: the table moves, and no stone is played.</summary>
        IEnumerator Drag(App app)
        {
            yield return Click(app, "play");
            var start = app.Rig.ToPanel(app.View.Table.At(new Spot(0, 0, new Cell(0, 0))).ToUnity());
            var end = start + new Vector2(40, 0);
            Send(app, EventType.MouseDown, start);
            for (var i = 1; i <= 8; i++) Send(app, EventType.MouseMove, Vector2.Lerp(start, end, i / 8f));
            Send(app, EventType.MouseUp, end);
            yield return null;

            var now = app.Rig.ToPanel(app.View.Table.At(new Spot(0, 0, new Cell(0, 0))).ToUnity());
            if (app.Session.State.History.Count > 0) Debug.LogError("dragging played a stone");
            if ((now - end).magnitude > 1) Debug.LogError($"the cell is at {now}, but the mouse is at {end}");
        }

        /// <summary>Clicks in the middle of a button, if that is what the mouse finds there.</summary>
        IEnumerator Click(App app, string button)
        {
            yield return null;
            yield return null;
            var root = app.Rig.Surface.panel.visualTree;
            var target = root.Q(button);
            if (target == null) Debug.LogError($"there is no {button}");
            else if (root.panel.Pick(target.worldBound.center) != target) Debug.LogError($"{button} is covered or outside the window");
            else yield return Click(app, target.worldBound.center);
        }

        static IEnumerator Click(App app, Vector2 at)
        {
            Send(app, EventType.MouseMove, at);
            Send(app, EventType.MouseDown, at);
            Send(app, EventType.MouseUp, at);
            yield return null;
        }

        static void Send(App app, EventType type, Vector2 at)
        {
            var mouse = new Event { type = type, mousePosition = at, button = 0, clickCount = 1 };
            using EventBase sent = type == EventType.MouseDown ? PointerDownEvent.GetPooled(mouse)
                : type == EventType.MouseUp ? PointerUpEvent.GetPooled(mouse) : (EventBase)PointerMoveEvent.GetPooled(mouse);
            app.Rig.Surface.panel.visualTree.SendEvent(sent);
        }

        /// <summary>-frame "timeline board timeline board": two opposite corners.</summary>
        static void FrameBoards(App app, int[] corners)
        {
            var a = app.View.Table.Centre(corners[0], corners[1]).ToUnity();
            var b = app.View.Table.Centre(corners[2], corners[3]).ToUnity();
            var half = Vector2.one * app.View.Table.BoardSize / 2;
            app.Rig.Frame(Vector2.Min(a, b) - half, Vector2.Max(a, b) + half, 0, true);
        }

        /// <summary>The second drawing, because code is compiled during the first one, and the slowest cell to point at.</summary>
        static void Measure(App app)
        {
            var game = app.Session.State;
            var show = 0.0;
            for (var i = 0; i < 2; i++) show = Milliseconds(app.Refresh);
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
