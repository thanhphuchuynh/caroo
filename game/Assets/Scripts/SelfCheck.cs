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
        const float PreviewInset = 340;

        Camera lens = null!;
        RenderTexture picture = null!, panel = null!;
        bool failed;

        /// <summary>-open game.txt, cut after -moves.</summary>
        public GameState Game { get; private set; } = GameState.Start(GameSetup.Default);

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
            Game = GameRecord.Read(File.ReadAllText(file));
            if (Argument("-moves") is string moves)
                Game = Game.History.Take(int.Parse(moves)).Aggregate(GameState.Start(Game.Setup), (state, move) => state.TryApply(move).State);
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
            if (Has("-plain")) app.ShowNearWins = false;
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
            else app.FrameAll(preview != null ? PreviewInset : 0);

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

        /// <summary>-frame "timeline board timeline board": two opposite corners.</summary>
        static void FrameBoards(App app, int[] corners)
        {
            var a = app.View.Table.Centre(corners[0], corners[1]).ToUnity();
            var b = app.View.Table.Centre(corners[2], corners[3]).ToUnity();
            var half = Vector2.one * app.View.Table.BoardSize / 2;
            app.Rig.Frame(Vector2.Min(a, b) - half, Vector2.Max(a, b) + half, 0);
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
