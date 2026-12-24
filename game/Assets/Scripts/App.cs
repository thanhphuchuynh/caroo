using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Caro5D.Play;
using Caro5D.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Caro5D.Game
{
    /// <summary>Builds the scene, connects the parts and handles the mouse. The scene file is empty.</summary>
    public sealed class App : MonoBehaviour
    {
        /// <summary>The preview covers this much on the right.</summary>
        public const float PreviewInset = 330;

        /// <summary>Moving the mouse this far with the button down is dragging, not clicking.</summary>
        const float DragFrom = 6;

        /// <summary>
        /// A second press at the same place within this time belongs to the first one. By then another board or the table may
        /// be there, and a stone cannot be taken back.
        /// </summary>
        public const float DoubleClickSeconds = .4f;

        public CameraRig Rig { get; private set; } = null!;
        public TableView View { get; private set; } = null!;
        public Hud Hud { get; private set; } = null!;
        public Session Session { get; private set; } = null!;
        public bool ShowNearWins { get; private set; } = true;

        /// <summary>True when nothing moves by itself, so that every frame of a check looks the same.</summary>
        public static bool IsStill { get; private set; }

        /// <summary>Holds what is around the table, which is made again in another language.</summary>
        VisualElement around = null!;

        string? savesFolder;
        SavedGames? saves;
        string notice = "";

        /// <summary>Which pair of boards is on the light table.</summary>
        int light;

        /// <summary>How often in a row the player asked for the boards to play.</summary>
        int looks;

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
            savesFolder = check != null ? check.SavesFolder : Path.Combine(Application.persistentDataPath, "games");

            // The size in the build settings and the size of the last time are in pixels. On a Retina screen, and after somebody
            // made the window tiny, the buttons would not fit.
            var scale = check != null ? check.Scale : ScreenScale();
            if (check == null && Screen.width < 900 * scale) Screen.SetResolution((int)(1280 * scale), (int)(800 * scale), false);

            QualitySettings.antiAliasing = 4;
            var lens = new GameObject("Camera").AddComponent<Camera>();
            lens.clearFlags = CameraClearFlags.SolidColor;
            lens.backgroundColor = Palette.Desk;

            var settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.themeStyleSheet = Resources.Load<ThemeStyleSheet>("Theme");
            settings.scaleMode = PanelScaleMode.ConstantPixelSize;
            settings.scale = scale;
            var document = new GameObject("Panel").AddComponent<UIDocument>();
            document.panelSettings = settings;
            var root = document.rootVisualElement;
            root.AddToClassList("all");
            root.EnableInClassList("still", IsStill);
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
            around = new VisualElement { name = "around", pickingMode = PickingMode.Ignore };
            around.StretchToParentSize();
            root.Add(around);
            Hud = new Hud(around, this);
            Hud.ShowStart(check?.Game == null);

            while (!(Rig.PanelSize.x > 0)) yield return null;
            ListenTo(root, surface);
            Refresh(MotionStart.Skip);
            LookAt(DueBoards(), 0, true);
            if (check != null) yield return check.Run(this);
        }

        /// <summary>How many pixels one panel point has: 2 on a Retina screen. Those have 160 pixels per inch or more, others about 110.</summary>
        static float ScreenScale() => Screen.dpi >= 140 ? 2 : 1;

        const string LanguageKey = "language";

        /// <summary>What the player chose the last time, else English.</summary>
        static Language RememberedLanguage() => PlayerPrefs.GetInt(LanguageKey, 0) == (int)Language.Vietnamese ? Language.Vietnamese : Language.English;

        /// <summary>From the start screen: says everything in this language, now and the next time.</summary>
        public void Speak(Language language)
        {
            Texts.Language = language;
            if (!Application.isBatchMode) PlayerPrefs.SetInt(LanguageKey, (int)language);
            var chosen = Hud.Chosen;
            around.Clear();
            Hud = new Hud(around, this);
            Hud.Choose(chosen);
            Hud.ShowStart(true);
            Refresh();
        }

        public void StartGame(GameSetup setup)
        {
            Session = new Session(GameState.Start(setup));
            saves = savesFolder != null ? new SavedGames(savesFolder) : null;
            notice = "";
            looks = 0;
            Refresh(MotionStart.Skip);
            LookAt(DueBoards(), 0, true);
        }

        /// <summary>Does something to the session, then draws what changed and saves the game.</summary>
        public void Act(Action action)
        {
            LightOff();
            View.Finish();
            var (state, pending) = (Session.State, Session.Pending);
            action();
            notice = "";
            looks = 0;
            var isPlayed = Session.State != state;
            if (isPlayed && saves?.Save(Session.State) == false) notice = Texts.NotSaved;

            if (isPlayed) Refresh(pending == null ? MotionStart.Move : MotionStart.Skip);
            else if (Session.Pending == pending) Hud.Refresh(notice);
            else if (Session.Pending == null) Refresh(MotionStart.Skip);
            else Refresh(pending != null && SpotOf(pending) == SpotOf(Session.Pending) ? MotionStart.Card : MotionStart.Move);

            if (isPlayed) Rig.Glide(() => LookAfterMove(state, pending != null));
            else if (Session.Pending != pending) Rig.Glide(Session.Pending != null ? (Action)LookAtPreview : LookAfterCancel);
        }

        static string SpotOf(Pending pending) => new Move(pending.Move.Timeline, pending.Move.Board, pending.Move.Cell).ToString();

        public void Refresh(MotionStart start = MotionStart.Skip)
        {
            var old = View.Table?.Centre(1, 1).ToUnity();
            View.Show(Session.Shown, Session.State, ShowNearWins, start);
            if (old is Vector2 step) Rig.Stretch(View.Table!.Centre(1, 1).ToUnity() / step);
            Hud.Refresh(notice);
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
            notice = pairs.Count == 0 ? Texts.NothingToLayOver : Texts.Of(pairs[light]);
            if (pairs.Count > 0)
            {
                View.Light(pairs[light]);
                var lower = Session.Shown.Timelines.Single(t => t.Id == pairs[light].Lower);
                LookAt(new[] { (lower.Id, lower.Latest.Number) }, Session.Pending != null ? PreviewInset : 0, true);
            }
            Hud.Refresh(notice);
        }

        public void LightOff()
        {
            if (!View.IsLit) return;
            View.Light(null);
            Rig.Glide(Rig.GoBack);
            notice = "";
            Hud.Refresh(notice);
        }

        public void ToggleNearWins()
        {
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
            Hud.Refresh(notice);
        }

        /// <summary>All boards to play. Asked again, one after the other.</summary>
        public void LookAtDueBoards()
        {
            LightOff();
            var due = DueBoards();
            var one = looks % (due.Count + 1);
            looks = due.Count > 1 ? looks + 1 : 0;
            LookAt(one == 0 ? due : due.GetRange(one - 1, 1), 0, true);
        }

        public void LookAtEverything()
        {
            LightOff();
            LookAtEverything(0);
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
        /// Moves along with the time, so the column to play stays where it was in the window. Never gets closer by itself, and
        /// only goes further away when a board to play would be hidden.
        /// </summary>
        void LookAfterMove(GameState before, bool wasPreviewed)
        {
            var state = Session.State;
            var due = DueBoards();
            if (state.WinningLine != null)
            {
                Frame(due, 0, true);
                return;
            }
            if (!(state.PresentNumber is int now)) return;
            if (!wasPreviewed) Rig.Shift(View.Table.Centre(0, now).ToUnity() - View.Table.Centre(0, before.PresentNumber!.Value).ToUnity());
            if (!due.All(b => IsVisible(b, 0))) Frame(due, 0, false);
        }

        /// <summary>The boards may have moved, so the ones to play may be gone from the window.</summary>
        void LookAfterCancel()
        {
            var due = DueBoards();
            if (!due.All(b => IsVisible(b, 0))) Frame(due, 0, false);
        }

        /// <summary>Makes sure the new board can be seen next to the preview, with the board it comes from and its neighbours.</summary>
        void LookAtPreview()
        {
            var step = new Step(Session.State, Session.Shown);
            var made = (step.Stone.Timeline, step.Stone.Board);
            if (IsVisible(made, PreviewInset) && IsVisible((step.Move.Timeline, step.Move.Board), PreviewInset)) return;
            var around = Session.Shown.Timelines
                .Where(t => Math.Abs(t.Id - made.Timeline) <= 1 && t.BoardAt(made.Board) != null).Select(t => (t.Id, made.Board))
                .Append((step.Move.Timeline, step.Move.Board)).ToList();
            Frame(around, PreviewInset, false);
        }

        bool IsVisible((int Timeline, int Board) board, float rightInset) => Rig.Shows(View.CornersOf(board.Timeline, board.Board), rightInset);

        void LookAt(IReadOnlyCollection<(int, int)> boards, float rightInset, bool mayZoomIn) => Rig.Glide(() => Frame(boards, rightInset, mayZoomIn));

        void Frame(IReadOnlyCollection<(int Timeline, int Board)> boards, float rightInset, bool mayZoomIn) =>
            Rig.Frame(boards.SelectMany(b => View.CornersOf(b.Timeline, b.Board)).ToList(), rightInset, mayZoomIn);

        void ListenTo(VisualElement root, VisualElement surface)
        {
            // Before any button gets it: a second click on "Chơi" must not play a stone on the board that was behind it.
            root.RegisterCallback<PointerDownEvent>(e =>
            {
                var at = (Vector2)e.position;
                isSecondPress = Time.unscaledTime - lastPress.Time < DoubleClickSeconds && (at - lastPress.At).magnitude < DragFrom;
                lastPress = (Time.unscaledTime, at);
            }, TrickleDown.TrickleDown);
            surface.RegisterCallback<PointerDownEvent>(e =>
            {
                if (pressedAt != null || (isSecondPress && e.button == 0)) return;
                pressedAt = draggedTo = e.position;
                button = e.button;
                isDragging = false;
                isTurning = e.button == 1 || e.altKey || e.shiftKey;
                surface.CapturePointer(e.pointerId);
            });
            surface.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!(pressedAt is Vector2 start))
                {
                    View.Hover(View.IsLit ? null : View.SpotAt(e.position));
                    return;
                }
                isDragging |= ((Vector2)e.position - start).magnitude >= DragFrom;
                if (!isDragging) return;
                View.Hover(null);
                if (isTurning) Rig.Orbit((Vector2)e.position - draggedTo);
                else Rig.Pan(draggedTo, e.position);
                draggedTo = e.position;
            });
            surface.RegisterCallback<PointerUpEvent>(e =>
            {
                if (e.button != button) return;
                var isClick = pressedAt != null && !isDragging;
                pressedAt = null;
                surface.ReleasePointer(e.pointerId);
                if (!isClick) return;
                if (View.IsLit) LightOff();
                else if (button == 1) Act(Session.Cancel);
                else if (button == 0 && View.SpotAt(e.position) is Spot spot) Act(() => Session.Click(spot));
            });
            surface.RegisterCallback<PointerCaptureOutEvent>(_ => pressedAt = null);
            surface.RegisterCallback<PointerLeaveEvent>(_ => View.Hover(null));
            surface.RegisterCallback<WheelEvent>(e => Rig.Zoom(e.mousePosition, Mathf.Clamp(Mathf.Exp(-.03f * e.delta.y), .8f, 1.25f)));
        }

        void Update()
        {
            if (Hud == null || modifiers.Any(Input.GetKey)) return;
            foreach (var key in Hud.Keys)
                if (Input.GetKeyDown(key)) Hud.Press(key);
        }
    }
}
