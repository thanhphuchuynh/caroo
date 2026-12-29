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

namespace Caro5D.Game
{
    /// <summary>
    /// The trailer: the real app plays by itself, one picture after the other, and every sound is written down with its time.
    /// Everything happens on a beat, so that the music fits. film.sh puts the pictures and the music together.
    /// </summary>
    public sealed partial class SelfCheck
    {
        /// <summary>100 beats a minute, and 60 pictures a second.</summary>
        const float Beat = .6f, Picture60 = 1 / 60f;

        /// <summary>Where the camera is at a beat. Two at the same beat are a cut.</summary>
        sealed class Key
        {
            public float At, Board, Row, Size, Pitch = 90, Yaw, BoardYaw;

            public static Key Between(Key a, Key b, float t) => new Key
            {
                Board = Mathf.Lerp(a.Board, b.Board, t), Row = Mathf.Lerp(a.Row, b.Row, t), Size = Mathf.Lerp(a.Size, b.Size, t),
                Pitch = Mathf.Lerp(a.Pitch, b.Pitch, t), Yaw = Mathf.Lerp(a.Yaw, b.Yaw, t), BoardYaw = Mathf.Lerp(a.BoardYaw, b.BoardYaw, t),
            };
        }

        /// <summary>A line of the trailer.</summary>
        sealed class Line
        {
            public float From, To, Tilt;
            public VisualElement Strip = null!;

            /// <summary>What on the table it belongs to. It goes where that goes.</summary>
            public Func<Vector3>? Place;
        }

        /// <summary>Before everything else in a frame: time goes on, and the camera is where the script says.</summary>
        [DefaultExecutionOrder(-1000)]
        sealed class Director : MonoBehaviour
        {
            public App App = null!;
            public List<Key> Keys = new List<Key>();
            public readonly List<Line> Lines = new List<Line>();
            public readonly List<(float From, float To, Flight Stone)> Flights = new List<(float, float, Flight)>();
            public readonly List<(float From, float To, Tunnel Way)> Tunnels = new List<(float, float, Tunnel)>();
            public readonly List<float> Hits = new List<float>();
            public readonly List<(float At, float Dark)> Dark = new List<(float, float)>();
            public VisualElement Curtain = null!;

            public float Now => Clock.Now / Beat;

            static void Put(VisualElement element, Vector2 at) => (element.style.left, element.style.top) = (at.x, at.y);

            void Update()
            {
                Clock.Advance(Picture60);
                var now = Now;
                var next = Keys.FindIndex(k => k.At > now);
                var key = next < 0 ? Keys[Keys.Count - 1] : next == 0 ? Keys[0]
                    : Key.Between(Keys[next - 1], Keys[next], Mathf.SmoothStep(0, 1, (now - Keys[next - 1].At) / (Keys[next].At - Keys[next - 1].At)));
                // Boards that grow move apart, and the camera moves away with them.
                var step = App.View.Table.Centre(0, 1).X;
                var kick = Hits.Where(h => h <= now).Select(h => .045f * Mathf.Exp(-(now - h) * 4)).DefaultIfEmpty(0).Sum();
                App.Rig.Put(new Vector2(key.Board, key.Row) * step, key.Size * step / 12 * (1 - kick), key.Pitch, key.Yaw, key.BoardYaw);

                foreach (var line in Lines)
                {
                    var (into, left) = ((now - line.From) * Beat / .26f, (line.To - now) * Beat / .16f);
                    line.Strip.style.visibility = into >= 0 && left >= 0 ? Visibility.Visible : Visibility.Hidden;
                    // A little too large at first, as if somebody put it down.
                    var t = Mathf.Clamp01(into) - 1;
                    var size = 1 + 2.7f * t * t * t + 1.7f * t * t;
                    line.Strip.style.scale = new Scale(Vector2.one * Mathf.Lerp(.55f, 1, size));
                    line.Strip.style.opacity = Mathf.Min(Mathf.Clamp01(2 * into), Mathf.Clamp01(left));
                    line.Strip.style.rotate = new Rotate(line.Tilt * (1 - .8f * t));
                    if (line.Place != null && line.Strip.style.visibility == Visibility.Visible) Put(line.Strip, App.Rig.ToPanel(line.Place()));
                }

                foreach (var (from, to, stone) in Flights) stone.Show(App.View, App.Rig, (now - from) / (to - from));
                foreach (var (from, to, way) in Tunnels) way.Show((now - from) / (to - from));

                var after = Dark.FindIndex(d => d.At > now);
                Curtain.style.opacity = after < 0 ? Dark[Dark.Count - 1].Dark : after == 0 ? Dark[0].Dark
                    : Mathf.Lerp(Dark[after - 1].Dark, Dark[after].Dark, (now - Dark[after - 1].At) / (Dark[after].At - Dark[after - 1].At));
            }
        }

        /// <summary>After everything else in a frame: takes the picture of the frame before, and lets the camera draw the next.</summary>
        [DefaultExecutionOrder(1000)]
        sealed class Lens : MonoBehaviour
        {
            public Camera Camera = null!;
            public RenderTexture Panel = null!;
            public Stream? Film;
            public int Pictures;
            Texture2D image = null!;
            byte[] bytes = null!;

            void LateUpdate()
            {
                if (Film != null)
                {
                    if (image == null) image = new Texture2D(Panel.width, Panel.height, TextureFormat.RGBA32, false);
                    RenderTexture.active = Panel;
                    image.ReadPixels(new Rect(0, 0, Panel.width, Panel.height), 0, 0, false);
                    RenderTexture.active = null;
                    var raw = image.GetRawTextureData<byte>();
                    if (bytes == null) bytes = new byte[raw.Length];
                    raw.CopyTo(bytes);
                    Film.Write(bytes, 0, bytes.Length);
                    Pictures++;
                }
                Camera.Render();
            }
        }

        static string Films(string english, string vietnamese) => Texts.Language == Language.Vietnamese ? vietnamese : english;

        IEnumerator Film(App app, string folder)
        {
            // -until: only so many beats. -from: nothing is written before this one.
            var (from, end) = (Argument("-from") is string f ? float.Parse(f, CultureInfo.InvariantCulture) : 0, Argument("-until") is string u ? float.Parse(u, CultureInfo.InvariantCulture) : 108);
            var root = app.Rig.Surface.panel.visualTree;
            var table = app.Rig.Surface.parent;
            Clock.Hold(app.Rig.Surface.panel);
            // What is not seen covers nothing.
            app.View.IsCovered = _ => false;

            // Darker at the edges, so that the eye stays in the middle.
            var edge = new Texture2D(160, 90, TextureFormat.RGBA32, false);
            for (var x = 0; x < 160; x++)
                for (var y = 0; y < 90; y++)
                {
                    var away = new Vector2((x - 79.5f) / 80, (y - 44.5f) / 45).magnitude;
                    edge.SetPixel(x, y, new Color(.02f, .06f, .05f, .62f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.62f, 1.4f, away))));
                }
            edge.Apply();
            VisualElement Cover(Action<VisualElement> how)
            {
                var cover = new VisualElement { pickingMode = PickingMode.Ignore };
                cover.StretchToParentSize();
                how(cover);
                return cover;
            }
            table.Insert(table.IndexOf(root.Q("names")) + 1, Cover(c => c.style.backgroundImage = edge));
            var curtain = Cover(c => c.style.backgroundColor = new Color(.03f, .07f, .06f));
            table.Add(curtain);
            var stage = Cover(c => { });
            table.Add(stage);

            var director = gameObject.AddComponent<Director>();
            (director.App, director.Curtain) = (app, curtain);
            director.enabled = false;
            var camera = gameObject.AddComponent<Lens>();
            (camera.Camera, camera.Panel) = (lens, panel);

            VisualElement Paper(string text, float size, float side, Color color)
            {
                var paper = new VisualElement();
                paper.style.paddingLeft = paper.style.paddingRight = side;
                paper.style.paddingTop = side / 5;
                paper.style.paddingBottom = side * .3f;
                Drawings.Wiped(paper);
                var label = new Label(text);
                // This handwriting is small for its size.
                label.style.fontSize = 1.2f * size;
                label.style.color = color;
                label.style.unityFontDefinition = new FontDefinition { font = Resources.Load<Font>("PatrickHand-Regular") };
                paper.Add(label);
                return paper;
            }
            void Line(float at, float to, string text, float height = .82f, float size = 44, float tilt = -1.2f)
            {
                var strip = new VisualElement { pickingMode = PickingMode.Ignore };
                strip.style.position = Position.Absolute;
                strip.style.left = strip.style.right = 0;
                strip.style.top = Length.Percent(100 * height);
                strip.style.alignItems = Align.Center;
                strip.Add(Paper(text, size, 40, Palette.Ink));
                stage.Add(strip);
                director.Lines.Add(new Line { From = at, To = to, Strip = strip, Tilt = tilt });
            }
            // On the table, next to a board: this many cells to the right of its middle, and above it.
            void Tag(float at, float to, Func<(int Timeline, int Board)> of, Vector2 away, string text, Color color, float size = 30)
            {
                var strip = Paper(text, size, 26, color);
                strip.pickingMode = PickingMode.Ignore;
                strip.style.position = Position.Absolute;
                strip.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50));
                stage.Add(strip);
                director.Lines.Add(new Line { From = at, To = to, Strip = strip, Tilt = -1.5f, Place = () =>
                {
                    var (timeline, board) = of();
                    return CameraRig.OnDesk(app.View.Table.Centre(timeline, board).ToUnity() + away);
                } });
            }
            void Fly(float at, float to, Spot start, Spot end) => director.Flights.Add((at, to, new Flight(stage, Side.X, start, end)));
            IEnumerator At(float beat)
            {
                while (director.Now < beat - .01f) yield return null;
            }
            void Shot(float at, float board, float row, float size, float pitch = 90, float yaw = 0, float boardYaw = 0) =>
                director.Keys.Add(new Key { At = at, Board = board, Row = row, Size = size, Pitch = pitch, Yaw = yaw, BoardYaw = boardYaw });

            // Only the points are seen of everything around the table, unless a page is what the picture is about.
            void Bare()
            {
                app.Hud.ShowStart(false);
                foreach (var name in new[] { "hand-X", "hand-O", "middle", "tools", "signs", "preview" }) root.Q(name).style.opacity = 0;
                // The points stay clear of the strip, also of one that nobody sees.
                root.Q("middle").style.translate = new Translate(0, -2000);
            }

            // At once, but it is seen how the board comes about.
            void Stone(string text)
            {
                var move = Move.Parse(text);
                var before = app.Session.State;
                if (move.Card != Card.None) app.Act(() => app.Session.Want(move.Card));
                app.Act(() => app.Session.Click(new Spot(move.Timeline, move.Board, move.Cell)));
                if (app.Session.Pending != null)
                {
                    if (move.Card != Card.None) app.Act(() => app.Session.ChooseCard(move.Card));
                    app.Act(app.Session.Confirm);
                    app.Refresh(MotionStart.Move);
                }
                if (app.Session.State == before) UnityEngine.Debug.LogError($"{text} was not played: {app.Session.Message}");
            }
            void Set(GameSetup setup, params string[] moves)
            {
                app.Speaker.IsOn = false;
                app.StartGame(setup);
                Bare();
                foreach (var move in moves) Stone(move);
                app.View.Finish();
                app.Refresh();
                app.Speaker.IsOn = true;
            }
            var noCards = new GameSetup(new PlayerSetup(PlayerSetup.NoLimit, 0, 0), new PlayerSetup(PlayerSetup.NoLimit, 0, 0));
            var cards = new GameSetup(new PlayerSetup(PlayerSetup.NoLimit, 1, 1), new PlayerSetup(PlayerSetup.NoLimit, 1, 1));

            // ---- The script: what is said, where the camera is, how dark it is.
            director.Dark.AddRange(new[] { (0f, 1f), (2f, 0f), (11.9f, 0f), (12f, .3f), (15.8f, .42f), (16.4f, 0f),
                (31.6f, 0f), (32f, .5f), (32.6f, 0f), (47.7f, 0f), (48f, .4f), (48.5f, 0f), (71.6f, 0f), (72f, .5f), (72.6f, 0f),
                (94f, 0f), (95.9f, .2f), (96f, .62f), (104f, .62f), (107.4f, 1f) });
            director.Hits.AddRange(new[] { 12f, 20, 28, 32, 40, 48, 52, 56, 60, 64, 68, 72, 92, 96 });

            // Under the lines, which are added after it. It opens on the beat when the stone is played.
            director.Tunnels.Add((17.6f, 20.4f, new Tunnel(stage, 8, 6)));

            Line(1, 4.6f, Films("You know this game.", "Trò này ai cũng biết."));
            Line(12.5f, 15.7f, Films("You lost.", "Bạn thua rồi."), .78f, 60, -2);
            Line(16.4f, 18.6f, Films("Every turn is still there.", "Mọi lượt đi vẫn còn đây."), .8f);
            Line(18.9f, 21.2f, Films("So go back in time.", "Vậy thì về quá khứ."), .85f, 44, 1);
            Line(21.6f, 25, Films("Play it differently: a new timeline.", "Đi khác đi: một timeline mới mở ra."), .85f);
            Line(25.4f, 28, Films("The old one is still there.", "Timeline cũ vẫn còn đó."), .85f, 44, 1);
            Line(28.4f, 31.6f, Films("Win the game you just lost.", "Thắng luôn ván vừa thua."), .85f);
            Tag(21.2f, 31.7f, () => (1, 7), new Vector2(-12.5f, 0), Films("New timeline", "Timeline mới"), Palette.Of(Side.X));
            Tag(21.2f, 31.7f, () => (0, 8), new Vector2(0, -4.8f), Films("Lost", "Thua"), Palette.Of(Side.O));
            Tag(28.6f, 31.7f, () => (1, 9), new Vector2(0, -4.8f), Films("Won", "Thắng"), Palette.Of(Side.X));
            Line(32.8f, 36.6f, Films("Two timelines. One row.", "Hai timeline. Một hàng."));
            Line(42.5f, 47.4f, Films("3 on this timeline + 2 on that one = 5 in a row", "3 quân timeline này + 2 quân timeline kia = 5"), .85f, 38, 1);
            Line(48.4f, 51.7f, Films("Turn the board.", "Xoay cả bàn cờ."));
            Line(52.3f, 55.7f, Films("Make it bigger.", "Nới rộng bàn cờ."), .82f, 44, 1);
            Line(56.3f, 59.7f, Films("Old timelines drift away.", "Timeline cũ trôi đi."));
            Line(60.4f, 63.7f, Films("8 opponents. 16 items. One life.", "8 đối thủ. 16 món đồ. Thua là hết."), .87f, 38, 1);
            Line(64.3f, 67.7f, Films("12 puzzles.", "12 câu đố."), .87f, 38);
            Line(68.3f, 71.6f, Films("Play a friend, or a stranger.", "Chơi với bạn bè, hoặc người lạ."), .87f, 38, 1);
            Line(74, 78, Films("Think ahead.", "Tính trước."));
            Line(80, 84, Films("On every timeline.", "Trên mọi timeline."), .82f, 44, 1);
            Line(86, 90, Films("At the same time.", "Cùng một lúc."));

            // A game that everybody knows. Board after board, one stone on each beat.
            Shot(0, 0, 0, 8);
            Shot(4, 0, 0, 6.2f);
            // The camera moves away as well, so that the boards that were played stay in the picture.
            for (var stone = 0; stone < 8; stone++)
            {
                Shot(4 + stone, .94f * stone, 0, 6.2f + .45f * stone);
                Shot(4 + stone + .8f, .94f * (stone + 1), 0, 6.2f + .45f * (stone + 1));
            }
            Shot(12, 7.52f, -.05f, 9.8f);
            Shot(15.8f, 8, -.08f, 7);
            // The whole game from above, and then where the two timelines part. Both stay in the picture until one is won.
            Shot(17, 4, -.1f, 32);
            Shot(18.2f, 4.05f, -.1f, 31);
            Shot(20, 7, .33f, 15.2f);
            Shot(26, 7.3f, .33f, 15.4f);
            Shot(28, 7.5f, .33f, 15.6f);
            Shot(32, 7.5f, .33f, 15.4f);
            Fly(17.6f, 20, new Spot(0, 8, new Cell(-2, -1)), new Spot(0, 6, new Cell(-2, -1)));
            // One row over two boards, seen from the side and then through both.
            Shot(32, 3.8f, .45f, 11.5f, 32, -48);
            Shot(36, 4.1f, .45f, 10.5f, 35, -34);
            Shot(40.9f, 4.7f, .42f, 9, 40, -12);
            Shot(41, 5, -.1f, 7.6f);
            Shot(48, 5, -.1f, 6.2f);
            // Cards.
            Shot(48, 5.3f, .86f, 8, 56, -20);
            Shot(52, 6, .9f, 6.4f, 48, 12);
            Shot(52, 4.2f, .86f, 8, 58, 14);
            Shot(56, 5, .9f, 7.2f, 48, -10);
            Shot(56, 7.1f, .66f, 15.5f);
            Shot(60, 6.9f, .8f, 14.5f);
            Shot(60, 4, 0, 10);
            Shot(72, 6, 0, 9);

            // ---- And what happens.
            app.HidesWayBack = true;
            app.ShowsJourneys = false;
            if (app.ShowNearWins) app.ToggleNearWins();
            Set(noCards);
            director.enabled = true;

            Process? encoder = null;
            var cues = new List<string>();
            app.Speaker.OnStart = (sound, step) => cues.Add(FormattableString.Invariant($"{Clock.Now - from * Beat:F4} {sound} {step}"));
            IEnumerator Roll()
            {
                yield return At(from);
                encoder = Encoder(folder);
                camera.Film = encoder!.StandardInput.BaseStream;
            }
            StartCoroutine(Roll());

            var game = Puzzles.All[6].Start.History.Select(m => m.ToString()).ToList();
            for (var stone = 0; stone < game.Count; stone++)
            {
                yield return At(4 + stone);
                Stone(game[stone]);
            }
            yield return At(12);
            app.ToggleNearWins();
            app.Speaker.Play(Sound.Lose);
            yield return At(16);
            app.ToggleNearWins();
            var back = new Spot(0, 6, new Cell(-2, -1));
            yield return At(17.2f);
            app.View.Point(new[] { back });
            // It is loudest at its end, on the beat.
            app.Speaker.Play(Sound.Travel);
            yield return At(20);
            Stone("0 6 -2 -1");
            yield return At(23);
            Stone("1 7 2 3");
            yield return At(26);
            app.View.Point(new[] { new Spot(1, 8, new Cell(-3, -2)) });
            yield return At(27);
            Stone("1 8 -3 -2");

            yield return At(32);
            Set(noCards, "0 0 0 0", "0 1 0 1", "0 2 1 0", "0 3 1 1", "0 2 -2 0", "1 3 3 3");
            if (!app.ShowNearWins) app.ToggleNearWins();
            yield return At(36);
            Stone("0 4 2 0");
            yield return At(38);
            Stone("1 4 -1 0");
            yield return At(41);
            app.NextLight();
            yield return At(42);
            var won = Scoring.Of(app.Session.State, Side.X).Where(p => p.Kind == PointKind.WinAcross || p.Kind == PointKind.FastWin).ToList();
            app.Hud.Pop(won, 0, new Spot(0, 5, new Cell(0, 0)));
            for (var i = 0; i < won.Count; i++) app.Speaker.Play(Sound.Coin, App.PopGap * i, i);

            // The two cards. The page of the preview is not shown, only what the card does.
            yield return At(48);
            if (app.ShowNearWins) app.ToggleNearWins();
            Set(cards, "0 0 0 0", "0 1 0 1", "0 2 1 0", "0 3 2 1", "0 2 -1 -1", "1 3 -2 1", "0 4 -1 2", "1 4 1 -2", "0 5 3 0");
            foreach (var (beat, card) in new[] { (48.5f, Card.Rotate90), (50f, Card.FlipHorizontal), (51f, Card.Rotate180) })
            {
                yield return At(beat);
                if (app.Session.Pending == null)
                {
                    app.Act(() => app.Session.Want(card));
                    app.Act(() => app.Session.Click(new Spot(1, 5, new Cell(1, 1))));
                }
                app.Act(() => app.Session.ChooseCard(card));
                if (app.Session.Pending?.Move.Card != card) UnityEngine.Debug.LogError($"{card} is not previewed: {app.Session.Message}");
                app.Speaker.Play(Sound.Card);
            }
            yield return At(52);
            Set(cards, "0 0 0 0", "0 1 0 1", "0 2 1 0", "0 3 2 1", "0 2 -1 -1", "1 3 -2 1", "0 4 -1 2");
            yield return At(53);
            Stone("1 4 1 -2 expand");

            // One timeline too many.
            yield return At(56);
            Set(noCards, "0 0 0 0", "0 1 -1 1", "0 2 1 0", "0 3 -1 0", "0 4 1 1", "0 5 1 -1", "0 4 2 -1", "1 5 0 -1", "0 6 0 2", "1 6 2 2", "0 7 -2 2", "1 7 -2 0");
            yield return At(57);
            app.View.Pace = .62f;
            Stone("1 6 2 1");

            // What else there is, page by page.
            yield return At(60);
            app.View.Pace = 1;
            app.Speaker.IsOn = false;
            var run = Caro5D.Play.Run.Start(1, Enum.GetValues(typeof(Item)).Cast<Item>().ToList()).AfterGame(GameResult.XWins, 900);
            app.ContinueWith(run);
            app.Speaker.IsOn = true;
            Bare();
            void Large(string name, float scale)
            {
                root.Q(name).Q("card").style.scale = new Scale(Vector2.one * scale);
                root.Q(name).Q("card").style.translate = new Translate(0, Length.Percent(-9));
            }
            Large("shop", 1.22f);
            Large("puzzle-list", 1.3f);
            Large("online-page", 1.3f);
            root.Q("start").style.opacity = 0;
            yield return At(61.5f);
            app.Buy(1);
            yield return At(62.5f);
            app.Buy(0);
            yield return At(64);
            app.Hud.HideShop();
            app.Hud.ShowPuzzles();
            yield return At(68);
            app.Hud.CloseEverything();
            app.Hud.ShowStart(true);
            app.Hud.ShowOnline();

            // A whole game of two computers, with everything in it.
            yield return At(72);
            app.Hud.CloseEverything();
            var duel = GameRecord.Read(File.ReadAllText(Argument("-duel")!));
            Set(duel.Setup);
            if (!app.ShowNearWins) app.ToggleNearWins();
            app.View.Pace = 1.7f;
            var played = duel.History.Select(m => m.ToString()).ToList();
            var (first, last) = (73f, 92f);
            float WhenOf(int number) => number == played.Count - 1 ? last : first + (last - 1.5f - first) * number / (played.Count - 2);
            for (var number = 0; number < played.Count; number++)
            {
                // The camera is always a little ahead, and goes around the table as the game gets wilder.
                var part = (float)number / (played.Count - 1);
                var board = Move.Parse(played[number]).Board;
                if (number % 3 == 0 || number == played.Count - 1)
                    Shot(WhenOf(number), Mathf.Max(.6f, board + .1f), .25f, Mathf.Lerp(8.5f, 19, Mathf.Min(1, 1.5f * part)), Mathf.Lerp(66, 48, part), Mathf.Lerp(-6, -30, part));
            }
            var ending = director.Keys[director.Keys.Count - 1];
            Shot(93.5f, ending.Board - .3f, .1f, 20);
            Shot(96, ending.Board - .2f, .1f, 19);
            Shot(108, ending.Board, .1f, 17);
            for (var number = 0; number < played.Count; number++)
            {
                yield return At(WhenOf(number));
                Stone(played[number]);
            }

            // The name of the game.
            yield return At(96);
            app.LightOff();
            var name = new VisualElement();
            name.style.position = Position.Absolute;
            name.style.left = name.style.right = 0;
            name.style.top = Length.Percent(27);
            name.style.alignItems = Align.Center;
            var page = new VisualElement();
            page.style.paddingTop = 46;
            page.style.paddingBottom = 26;
            page.style.paddingLeft = page.style.paddingRight = 74;
            page.style.alignItems = Align.Center;
            Drawings.Slate(page);
            Label Written(string text, float size)
            {
                var label = new Label(text);
                label.style.fontSize = size;
                label.style.color = (Color)Palette.Ink;
                label.style.unityFontDefinition = new FontDefinition { font = Resources.Load<Font>("PatrickHand-Regular") };
                page.Add(label);
                return label;
            }
            Written(Texts.Title, 104);
            Written(Texts.Subtitle, 23);
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginTop = 14;
            page.Add(row);
            name.Add(page);
            stage.Add(name);
            director.Lines.Add(new Line { From = 96, To = 200, Strip = name, Tilt = -1 });
            app.Speaker.Play(Sound.Win);
            var five = Enumerable.Range(0, 5).Select(_ =>
            {
                var x = Drawings.Glyph(Side.X, "glyph");
                x.style.width = x.style.height = 58;
                x.style.marginLeft = x.style.marginRight = 5;
                x.style.visibility = Visibility.Hidden;
                row.Add(x);
                return x;
            }).ToList();
            for (var i = 0; i < 5; i++)
            {
                yield return At(98 + .5f * i);
                five[i].style.visibility = Visibility.Visible;
                app.Speaker.Play(notesOfTheRow[i]);
            }
            yield return At(end);

            camera.Film = null;
            if (encoder != null)
            {
                encoder.StandardInput.Close();
                encoder.WaitForExit();
                if (encoder.ExitCode != 0) UnityEngine.Debug.LogError($"ffmpeg ended with {encoder.ExitCode}");
            }
            File.WriteAllLines(Path.Combine(folder, "cues.txt"), cues);
            Say($"{camera.Pictures} pictures, {cues.Count} sounds");
        }

        /// <summary>Takes raw pictures of the panel, and makes a film without sound of them.</summary>
        Process? Encoder(string folder)
        {
            return Process.Start(new ProcessStartInfo
            {
                FileName = Argument("-ffmpeg") ?? "ffmpeg",
                Arguments = $"-y -loglevel error -f rawvideo -pix_fmt rgba -s {panel.width}x{panel.height} -r 60 -i - -vf vflip,scale=out_color_matrix=bt709:out_range=tv,format=yuv420p "
                    + $"-c:v libx264 -preset veryfast -crf 14 -color_primaries bt709 -color_trc bt709 -colorspace bt709 -color_range tv \"{folder}/pictures.mp4\"",
                UseShellExecute = false, RedirectStandardInput = true,
            });
        }

        /// <summary>
        /// A film of two short games as a player sees them, with the whole interface: a game that is lost and then won in the
        /// past, and a row over two timelines.
        /// </summary>
        IEnumerator Demo(App app, string folder)
        {
            Clock.Hold(app.Rig.Surface.panel);
            var camera = gameObject.AddComponent<Lens>();
            (camera.Camera, camera.Panel) = (lens, panel);
            var cues = new List<string>();
            app.Speaker.OnStart = (sound, step) => cues.Add(FormattableString.Invariant($"{Clock.Now:F4} {sound} {step}"));
            var encoder = Encoder(folder);
            camera.Film = encoder!.StandardInput.BaseStream;

            IEnumerator For(float seconds)
            {
                for (var until = Clock.Now + seconds; Clock.Now < until;)
                {
                    Clock.Advance(Picture60);
                    yield return null;
                }
            }
            IEnumerator Game(params string[] moves)
            {
                app.Think = (seed, level, state) => Move.Parse(moves[state.History.Count]);
                app.StartGame(new GameSetup(new PlayerSetup(PlayerSetup.NoLimit, 0, 0), new PlayerSetup(PlayerSetup.NoLimit, 0, 0)), Side.O);
                app.Hud.ShowStart(false);
                yield return For(1);
                while (app.Session.State.History.Count < moves.Length)
                {
                    var number = app.Session.State.History.Count;
                    if (app.Session.IsComputersTurn || app.IsOnJourney)
                    {
                        yield return For(Picture60);
                        continue;
                    }
                    var move = Move.Parse(moves[number]);
                    var spot = new Spot(move.Timeline, move.Board, move.Cell);
                    var isJump = app.Session.State.IsOld(move.Timeline, move.Board);
                    // Time to see what is lost, and where a stone could go back to.
                    yield return For(isJump ? 1.6f : .55f);
                    if (isJump)
                    {
                        app.View.Point(new[] { spot });
                        yield return For(1.2f);
                    }
                    app.Act(() => app.Session.Click(spot));
                    if (app.Session.Pending != null)
                    {
                        yield return For(1.8f);
                        app.Act(app.Session.Confirm);
                    }
                    if (app.Session.State.History.Count == number)
                    {
                        UnityEngine.Debug.LogError($"{move} was not played: {app.Session.Message}");
                        yield break;
                    }
                }
            }
            yield return Game(Puzzles.All[6].Start.History.Select(m => m.ToString()).Concat(new[] { "0 6 -2 -1", "1 7 2 3", "1 8 -3 -2" }).ToArray());
            yield return For(3.5f);
            yield return Game("0 0 0 0", "0 1 0 1", "0 2 1 0", "0 3 1 1", "0 2 -2 0", "1 3 3 3", "0 4 2 0", "1 4 -1 0");
            yield return For(5.5f);

            camera.Film = null;
            encoder.StandardInput.Close();
            encoder.WaitForExit();
            if (encoder.ExitCode != 0) UnityEngine.Debug.LogError($"ffmpeg ended with {encoder.ExitCode}");
            File.WriteAllLines(Path.Combine(folder, "cues.txt"), cues);
            Say($"{camera.Pictures} pictures, {cues.Count} sounds");
        }

        static readonly Sound[] notesOfTheRow = { Sound.Note1, Sound.Note2, Sound.Note3, Sound.Note4, Sound.Note5 };
    }
}
