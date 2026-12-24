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
        public const float PreviewInset = 340;

        /// <summary>Moving the mouse this far with the button down is dragging, not clicking.</summary>
        const float DragFrom = 6;

        public CameraRig Rig { get; private set; } = null!;
        public TableView View { get; private set; } = null!;
        public Hud Hud { get; private set; } = null!;
        public Session Session { get; private set; } = null!;
        public bool ShowNearWins { get; private set; } = true;

        string? savesFolder;
        SavedGames? saves;
        string notice = "";

        // While a mouse button is down: where it went down, and where the mouse was last.
        Vector2? pressedAt;
        Vector2 draggedTo;
        bool isDragging;

        [RuntimeInitializeOnLoadMethod]
        static void Boot() => new GameObject("App").AddComponent<App>();

        IEnumerator Start()
        {
            var check = Application.isBatchMode ? gameObject.AddComponent<SelfCheck>() : null;
            savesFolder = check != null ? check.SavesFolder : Path.Combine(Application.persistentDataPath, "games");

            // The size in the build settings and the size of the last time are in pixels. On a Retina screen, and after somebody
            // made the window tiny, the buttons would not fit.
            var scale = check != null ? check.Scale : ScreenScale();
            if (check == null && Screen.width < 900 * scale) Screen.SetResolution((int)(1280 * scale), (int)(800 * scale), false);

            QualitySettings.antiAliasing = 4;
            var lens = new GameObject("Camera").AddComponent<Camera>();
            lens.clearFlags = CameraClearFlags.SolidColor;
            lens.backgroundColor = Palette.Background;

            var settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.themeStyleSheet = Resources.Load<ThemeStyleSheet>("Theme");
            settings.scaleMode = PanelScaleMode.ConstantPixelSize;
            settings.scale = scale;
            var document = new GameObject("Panel").AddComponent<UIDocument>();
            document.panelSettings = settings;
            var root = document.rootVisualElement;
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
            Hud = new Hud(root, this);
            Hud.ShowStart(check?.Game == null);

            while (!(Rig.PanelSize.x > 0)) yield return null;
            ListenTo(surface);
            Refresh();
            LookAt(DueBoards(), 0, true);
            if (check != null) yield return check.Run(this);
        }

        /// <summary>How many pixels one panel point has: 2 on a Retina screen. Those have about 220 pixels per inch, others about 110.</summary>
        static float ScreenScale() => Mathf.Max(1, Mathf.Round(Screen.dpi / 110));

        public void StartGame(GameSetup setup)
        {
            Session = new Session(GameState.Start(setup));
            saves = savesFolder != null ? new SavedGames(savesFolder) : null;
            notice = "";
            Refresh();
            LookAt(DueBoards(), 0, true);
        }

        /// <summary>Does something to the session, then draws what changed and saves the game.</summary>
        public void Act(Action action)
        {
            var (state, pending) = (Session.State, Session.Pending);
            action();
            notice = "";
            var isPlayed = Session.State != state;
            if (isPlayed && saves?.Save(Session.State) == false) notice = Texts.NotSaved;

            if (isPlayed || Session.Pending != pending) Refresh();
            else Hud.Refresh(notice);

            if (isPlayed) LookAfterMove();
            else if (Session.Pending != null && Session.Pending != pending) LookAtPreview();
        }

        public void Refresh()
        {
            View.Show(Session.Shown, Session.State, ShowNearWins);
            Hud.Refresh(notice);
        }

        public void ToggleNearWins()
        {
            ShowNearWins = !ShowNearWins;
            Refresh();
        }

        public void ToggleTilt()
        {
            Rig.Tilted = !Rig.Tilted;
            Hud.Refresh(notice);
        }

        public void LookAtDueBoards() => LookAt(DueBoards(), 0, true);

        public void LookAtEverything(float rightInset)
        {
            var (min, max) = View.Table.Bounds;
            Rig.Frame(min.ToUnity(), max.ToUnity(), rightInset, true);
        }

        /// <summary>The boards to play now, or those of the winning line.</summary>
        List<(int Timeline, int Board)> DueBoards()
        {
            var state = Session.State;
            var ids = state.WinningLine is Line win ? win.Cells.Select(c => c.Timeline).Distinct()
                : state.ToMove != null ? state.PlayableTimelines
                : state.Timelines.Select(t => t.Id);
            return state.Timelines.Where(t => ids.Contains(t.Id)).Select(t => (t.Id, t.Latest.Number)).ToList();
        }

        void LookAfterMove()
        {
            var due = DueBoards();
            if (Session.State.WinningLine != null) LookAt(due, 0, true);
            else if (Session.State.ToMove != null && !due.Any(b => IsVisible(b, 0))) LookAt(due, 0, false);
        }

        /// <summary>Makes sure the new board can be seen next to the preview, with the boards above and below it.</summary>
        void LookAtPreview()
        {
            var made = new Step(Session.State, Session.Shown).Stone;
            var board = (made.Timeline, made.Board);
            if (IsVisible(board, PreviewInset)) return;
            var around = Session.Shown.Timelines
                .Where(t => Math.Abs(t.Id - made.Timeline) <= 1 && t.BoardAt(made.Board) != null).Select(t => (t.Id, made.Board)).ToList();
            LookAt(around, PreviewInset, false);
        }

        bool IsVisible((int, int) board, float rightInset)
        {
            var (min, max) = BoundsOf(new[] { board });
            return Rig.Shows(min, max, rightInset);
        }

        void LookAt(IReadOnlyCollection<(int, int)> boards, float rightInset, bool mayZoomIn)
        {
            var (min, max) = BoundsOf(boards);
            Rig.Frame(min, max, rightInset, mayZoomIn);
        }

        (Vector2 Min, Vector2 Max) BoundsOf(IReadOnlyCollection<(int Timeline, int Board)> boards)
        {
            var centres = boards.Select(b => View.Table.Centre(b.Timeline, b.Board).ToUnity()).ToList();
            var half = Vector2.one * (View.Table.BoardSize / 2 + 1);
            return (centres.Aggregate(Vector2.Min) - half, centres.Aggregate(Vector2.Max) + half);
        }

        void ListenTo(VisualElement surface)
        {
            surface.RegisterCallback<PointerDownEvent>(e =>
            {
                if (pressedAt != null) return;
                pressedAt = draggedTo = e.position;
                isDragging = false;
                surface.CapturePointer(e.pointerId);
            });
            surface.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!(pressedAt is Vector2 start))
                {
                    View.Hover(SpotAt(e.position));
                    return;
                }
                isDragging |= ((Vector2)e.position - start).magnitude >= DragFrom;
                if (!isDragging) return;
                View.Hover(null);
                Rig.Pan(draggedTo, e.position);
                draggedTo = e.position;
            });
            surface.RegisterCallback<PointerUpEvent>(e =>
            {
                var isClick = pressedAt != null && !isDragging && e.button == 0;
                pressedAt = null;
                surface.ReleasePointer(e.pointerId);
                if (isClick && SpotAt(e.position) is Spot spot) Act(() => Session.Click(spot));
            });
            surface.RegisterCallback<PointerCaptureOutEvent>(_ => pressedAt = null);
            surface.RegisterCallback<PointerLeaveEvent>(_ => View.Hover(null));
            surface.RegisterCallback<WheelEvent>(e => Rig.Zoom(e.mousePosition, Mathf.Clamp(Mathf.Exp(-.03f * e.delta.y), .5f, 2)));
        }

        Spot? SpotAt(Vector2 panelPoint) => View.Table.Hit(Rig.ToTable(panelPoint).ToTable());

        void Update()
        {
            if (Hud == null) return;
            foreach (var key in Hud.Keys)
                if (Input.GetKeyDown(key)) Hud.Press(key);
        }
    }
}
