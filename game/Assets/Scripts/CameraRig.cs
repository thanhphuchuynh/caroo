using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Caro5D.Game
{
    /// <summary>
    /// Straight: down on the desk, the boards lie on it. Timelines: the boards stand along the time, one timeline behind the
    /// other, so a row over two boards is seen in depth. History: the boards stand across the time, like cards in a box.
    /// </summary>
    public enum Look { Straight, Timelines, History }

    /// <summary>
    /// Where the camera is, and how the boards stand. Panel points are what mouse events use; desk points are what
    /// <see cref="Play.Table"/> uses. There is no perspective: far boards are as large as near ones.
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        const float GlideSeconds = .43f;

        /// <summary>How fast zooming gets to where it should be; higher is faster.</summary>
        const float Eagerness = 14;

        const float Margin = 28;

        /// <summary>The boxes of the players and the buttons cover this much of the top and the bottom.</summary>
        const float TopInset = 150;

        /// <summary>The buttons on a phone are higher.</summary>
        static float BottomInset => App.IsTouch ? 90 : 76;

        /// <summary>The same between the two boxes, and how wide these are.</summary>
        const float TurnInset = 104, PlayerInset = 312;

        /// <summary>How far down the notes in the middle reach.</summary>
        public float NoteInset { get; set; }

        /// <summary>The widest cell that still lets a whole board take less than about half of the window.</summary>
        public float WideCell => .45f * Mathf.Min(PanelSize.y, PanelSize.x) / boardSize;

        /// <summary>The camera is this far from the middle of the picture. Only the depth buffer cares.</summary>
        const float Far = 10000;

        /// <summary>Boards that lie down are this high above the desk, and the ones that stand end this high above it.</summary>
        const float Gap = .6f;

        static readonly int right = Shader.PropertyToID("_BoardRight"), up = Shader.PropertyToID("_BoardUp"), front = Shader.PropertyToID("_BoardFront"),
            shadow = Shader.PropertyToID("_BoardShadow"), lift = Shader.PropertyToID("_BoardLift");

        /// <summary>From straight above the boards lie on the desk. When the camera gets lower than this, they start to stand up.</summary>
        const float LyingFrom = 86, StandingFrom = 55;

        public const float LowestPitch = 12, DegreesPerPoint = .35f;

        /// <summary>The boards turn to the next side of the desk when the camera is this far past the front of them.</summary>
        const float TurnsAfter = 50;

        struct Pose
        {
            /// <summary>The desk point in the middle of the panel.</summary>
            public Vector2 Focus;

            /// <summary>Half the height of the panel, in cells.</summary>
            public float Size;

            /// <summary>In degrees: how far down the camera looks, where it looks to, and where the boards are turned to.</summary>
            public float Pitch, Yaw, BoardYaw;

            public Quaternion Camera => Quaternion.Euler(Pitch, Yaw, 0);

            /// <summary>The boards seen from behind: forward is away from the viewer.</summary>
            public Quaternion Boards => Quaternion.Euler(90 * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(StandingFrom, LyingFrom, Pitch)), BoardYaw, 0);

            public static Pose Between(Pose a, Pose b, float part) => new Pose
            {
                Focus = Vector2.Lerp(a.Focus, b.Focus, part),
                Size = Mathf.Lerp(a.Size, b.Size, part),
                Pitch = Mathf.Lerp(a.Pitch, b.Pitch, part),
                Yaw = Mathf.Lerp(a.Yaw, b.Yaw, part),
                BoardYaw = Mathf.Lerp(a.BoardYaw, b.BoardYaw, part),
            };
        }

        Camera lens = null!;
        Pose now = new Pose { Size = 10, Pitch = 90 };
        Pose from, to;
        Pose? remembered;
        float glide = 1;
        float? zoomTo;

        /// <summary>The side of the desk that the boards face, a multiple of 90 degrees. They get there in a few frames.</summary>
        float facing;

        Vector2 zoomPoint;

        Vector2 min, max;
        float boardSize = 7;

        /// <summary>Goes up when anything on the panel moves.</summary>
        public int Version { get; private set; }

        /// <summary>Covers the whole panel and gets the mouse events of the table.</summary>
        public VisualElement Surface { get; private set; } = null!;

        public Vector2 PanelSize => Surface.layout.size;

        /// <summary>Down to here boards are shown. The ruler is below.</summary>
        public float Bottom => PanelSize.y - BottomInset;

        /// <summary>The last look that was chosen. The player may have turned the camera since then.</summary>
        public Look Look { get; private set; }

        public bool IsStraight => now.Pitch >= LyingFrom && facing == 0;

        /// <summary>True when the boards stand across the time.</summary>
        public bool IsAcross => Mathf.RoundToInt(facing / 90) % 2 != 0;

        public bool IsGliding => glide < 1;

        bool zoomedByHand;

        /// <summary>True when the player chose this size, so nothing else should change it without need.</summary>
        public bool IsZoomedByHand => zoomedByHand;

        public void Init(Camera camera, VisualElement surface)
        {
            lens = camera;
            lens.orthographic = true;
            lens.nearClipPlane = 1;
            lens.farClipPlane = 2 * Far;
            Surface = surface;
            surface.RegisterCallback<GeometryChangedEvent>(_ => Version++);
            Apply();
        }

        /// <summary>The part of the desk that has something on it. The camera stays over it.</summary>
        public void Limit(Vector2 min, Vector2 max, float boardSize)
        {
            (this.min, this.max, this.boardSize) = (min, max, boardSize);
            Apply();
        }

        /// <summary>0 when the boards lie on the desk, 1 when they stand.</summary>
        public float Standing => StandingIn(now);

        static float StandingIn(Pose pose) => (pose.Boards * Vector3.up).y;

        /// <summary>The middles of all boards have the same height, so the same cells of two boards do too.</summary>
        float Lift(Pose pose) => Gap + StandingIn(pose) * boardSize / 2;

        /// <summary>A point of the board with this middle, in space.</summary>
        public Vector3 OnBoard(Vector2 centre, Vector2 at) => new Vector3(centre.x, Lift(now), centre.y) + now.Boards * at;

        public static Vector3 OnDesk(Vector2 point) => new Vector3(point.x, 0, point.y);

        /// <summary>How many points on the panel one cell is wide, when it is seen from the front.</summary>
        public float CellWidth => PanelSize.y / (2 * now.Size);

        /// <summary>Where a point is in the picture, in cells, to the right and up. Its place in depth does not matter.</summary>
        Vector2 InPicture(Vector3 point) => new Vector2(Vector3.Dot(point, now.Camera * Vector3.right), Vector3.Dot(point, now.Camera * Vector3.up));

        /// <summary>The desk point that is at this place in the picture.</summary>
        Vector2 OnDeskAt(Vector2 inPicture)
        {
            var (a, b) = (now.Camera * Vector3.right, now.Camera * Vector3.up);
            var scale = a.x * b.z - a.z * b.x;
            return new Vector2(inPicture.x * b.z - inPicture.y * a.z, inPicture.y * a.x - inPicture.x * b.x) / scale;
        }

        /// <summary>From the middle of the panel to this point, in cells.</summary>
        Vector2 FromMiddle(Vector2 panelPoint) => Vector2.Scale(panelPoint - PanelSize / 2, new Vector2(1, -1)) / CellWidth;

        public Vector2 ToDesk(Vector2 panelPoint) => OnDeskAt(InPicture(OnDesk(now.Focus)) + FromMiddle(panelPoint));

        public Vector2 ToPanel(Vector3 point) =>
            PanelSize / 2 + Vector2.Scale(InPicture(point) - InPicture(OnDesk(now.Focus)), new Vector2(1, -1)) * CellWidth;

        /// <summary>The point of a board that is under this point of the panel, and how close it is to the viewer.</summary>
        public (Vector2 At, float Nearness) ToBoard(Vector2 panelPoint, Vector2 centre)
        {
            var (ahead, away) = (now.Camera * Vector3.forward, now.Boards * Vector3.forward);
            var start = OnDesk(ToDesk(panelPoint));
            var middle = OnBoard(centre, Vector2.zero);
            var way = Vector3.Dot(middle - start, away) / Vector3.Dot(ahead, away);
            var at = Quaternion.Inverse(now.Boards) * (start + ahead * way - middle);
            return (at, -way);
        }

        /// <summary>Moves the desk so that what was under the first point is under the second one.</summary>
        public void Pan(Vector2 fromPanel, Vector2 toPanel)
        {
            Stop();
            MoveTo(now.Focus + ToDesk(fromPanel) - ToDesk(toPanel));
        }

        /// <summary>Makes things bigger by this factor, in a few frames. What is under the point stays there.</summary>
        public void Zoom(Vector2 panelPoint, float factor)
        {
            var wanted = zoomTo ?? now.Size;
            Stop();
            zoomedByHand = true;
            zoomPoint = panelPoint;
            zoomTo = Mathf.Clamp(wanted / factor, SizeFor(Vector2.one * (boardSize + 1)), SizeFor((max - min) * 1.3f + Vector2.one * boardSize));
            if (App.IsStill) ZoomBy(1);
        }

        /// <summary>Under two fingers: what was at the first point is at the second one, this much larger, at once.</summary>
        public void Pinch(Vector2 from, Vector2 to, float factor)
        {
            Stop();
            zoomedByHand = true;
            var held = ToDesk(from);
            now.Size = Mathf.Clamp(now.Size / factor, SizeFor(Vector2.one * (boardSize + 1)), SizeFor((max - min) * 1.3f + Vector2.one * boardSize));
            Apply();
            MoveTo(now.Focus + held - ToDesk(to));
        }

        void ZoomBy(float part)
        {
            var fixedPoint = ToDesk(zoomPoint);
            now.Size = Mathf.Lerp(now.Size, zoomTo!.Value, part);
            MoveTo(now.Focus + fixedPoint - ToDesk(zoomPoint));
            if (Mathf.Abs(now.Size / zoomTo.Value - 1) < .001f) zoomTo = null;
        }

        void MoveTo(Vector2 focus)
        {
            now.Focus = Vector2.Max(min, Vector2.Min(max, focus));
            Apply();
        }

        /// <summary>The player takes over. A change of the look still has to be finished.</summary>
        void Stop()
        {
            if (glide < 1) (now.Pitch, now.Yaw, now.BoardYaw) = (to.Pitch, to.Yaw, to.BoardYaw);
            glide = 1;
            zoomTo = null;
        }

        /// <summary>
        /// Turns the camera around the middle of the window, as if the desk was taken by hand. The boards stand up when it gets
        /// lower, and always show their front.
        /// </summary>
        public void Orbit(Vector2 way)
        {
            Stop();
            now.Pitch = Mathf.Clamp(now.Pitch + way.y * DegreesPerPoint, LowestPitch, 90);
            now.Yaw += way.x * DegreesPerPoint;
            if (Mathf.Abs(now.Yaw - facing) > TurnsAfter) facing = Mathf.Round(now.Yaw / 90) * 90;
            if (App.IsStill) now.BoardYaw = facing;
            Apply();
        }

        /// <summary>Goes to where these steps lead, but in one smooth movement.</summary>
        public void Glide(Action steps)
        {
            var start = now;
            if (glide < 1) now = to;
            zoomTo = null;
            now.BoardYaw = facing;
            steps();
            if (!App.IsStill)
            {
                (from, to, now) = (start, now, start);
                glide = 0;
            }
            Apply();
        }

        /// <summary>Only inside <see cref="Glide"/>, like the two below.</summary>
        public void Turn(Look look)
        {
            Look = look;
            (now.Pitch, now.Yaw, facing) = look switch
            {
                Look.Timelines => (38, -22, 0),
                Look.History => (38, -55, -90),
                _ => (90f, 0f, 0f),
            };
            now.BoardYaw = facing;
        }

        public void Shift(Vector2 way) => now.Focus += way;

        /// <summary>For a film: the camera is here, whatever it was doing.</summary>
        /// <param name="size">Half the height of the picture, in cells.</param>
        public void Put(Vector2 focus, float size, float pitch, float yaw, float boardYaw)
        {
            (glide, zoomTo, facing) = (1, null, Mathf.Round(boardYaw / 90) * 90);
            now = new Pose { Focus = focus, Size = size, Pitch = pitch, Yaw = yaw, BoardYaw = boardYaw };
            Apply();
        }

        /// <summary>Keeps where the camera is, or is going to, for <see cref="GoBack"/>.</summary>
        public void Remember() => remembered = glide < 1 ? to : now;

        /// <summary>Only inside <see cref="Glide"/>.</summary>
        public void GoBack()
        {
            if (remembered is Pose pose) (now.Focus, now.Size) = (pose.Focus, pose.Size);
            remembered = null;
        }

        /// <summary>Shows these points in a free area, as large as possible, but one cell never wider than this.</summary>
        public void Frame(IReadOnlyCollection<Vector3> points, float rightInset, float widestCell)
        {
            zoomedByHand = false;
            var area = BestArea(points, rightInset);
            var (low, high) = BoxOf(points);
            now.Size = Mathf.Max(SizeIn(area, points), PanelSize.y / (2 * widestCell));
            now.Focus = OnDeskAt((low + high) / 2 - FromMiddle(area.center));
        }

        /// <summary>How wide a cell would be if these points filled the free area.</summary>
        public float CellFor(IReadOnlyCollection<Vector3> points, float rightInset) => PanelSize.y / (2 * SizeIn(BestArea(points, rightInset), points));

        float SizeIn(Rect area, IReadOnlyCollection<Vector3> points)
        {
            var (low, high) = BoxOf(points);
            return Mathf.Max((high.y - low.y) / area.height, (high.x - low.x) / area.width) * PanelSize.y / 2;
        }

        Rect BestArea(IReadOnlyCollection<Vector3> points, float rightInset) => FreeAreas(rightInset).OrderBy(area => SizeIn(area, points)).First();

        /// <summary>Keeps looking at the same board when the boards move apart.</summary>
        public void Stretch(Vector2 factor)
        {
            now.Focus *= factor;
            from.Focus *= factor;
            to.Focus *= factor;
            Apply();
        }

        /// <summary>The size of the picture when a flat area fills the panel.</summary>
        float SizeFor(Vector2 area) => Mathf.Max(area.y, area.x * PanelSize.y / PanelSize.x) / 2;

        /// <summary>
        /// The parts of the panel that nothing covers: below everything at the top, or between the two players, where only the
        /// strip with the turn is.
        /// </summary>
        IEnumerable<Rect> FreeAreas(float rightInset)
        {
            var bottom = Bottom;
            var (top, middle) = (Mathf.Max(TopInset, NoteInset), Mathf.Max(TurnInset, NoteInset));
            yield return Rect.MinMaxRect(Margin, top, Mathf.Max(Margin + 100, PanelSize.x - rightInset - Margin), Mathf.Max(top + 100, bottom));
            var right = PanelSize.x - Mathf.Max(PlayerInset, rightInset + Margin);
            if (right - PlayerInset > 150) yield return Rect.MinMaxRect(PlayerInset, middle, right, Mathf.Max(middle + 100, bottom));
        }

        (Vector2 Low, Vector2 High) BoxOf(IReadOnlyCollection<Vector3> points)
        {
            var places = points.Select(InPicture).ToList();
            return (places.Aggregate(Vector2.Min), places.Aggregate(Vector2.Max));
        }

        /// <summary>True when all these points can be seen and nothing covers them.</summary>
        public bool Shows(IEnumerable<Vector3> points, float rightInset)
        {
            const float Slack = 4;
            var places = points.Select(ToPanel).ToList();
            return FreeAreas(rightInset).Any(area => places.All(p =>
                p.x >= area.xMin - Slack && p.y >= area.yMin - Slack && p.x <= area.xMax + Slack && p.y <= area.yMax + Slack));
        }

        void Update()
        {
            if (App.IsStill) return;
            if (zoomTo != null) ZoomBy(1 - Mathf.Exp(-Eagerness * Clock.Delta));
            if (glide >= 1)
            {
                if (now.BoardYaw == facing) return;
                now.BoardYaw = Mathf.Abs(now.BoardYaw - facing) < .1f ? facing : Mathf.Lerp(now.BoardYaw, facing, 1 - Mathf.Exp(-Eagerness * Clock.Delta));
                Apply();
                return;
            }
            glide = Mathf.Min(1, glide + Clock.Delta / GlideSeconds);
            now = Pose.Between(from, to, Mathf.SmoothStep(0, 1, glide));
            Apply();
        }

        void Apply()
        {
            lens.orthographicSize = now.Size;
            lens.transform.rotation = now.Camera;
            lens.transform.position = OnDesk(now.Focus) - now.Camera * Vector3.forward * Far;

            Shader.SetGlobalVector(right, now.Boards * Vector3.right);
            Shader.SetGlobalVector(up, now.Boards * Vector3.up);
            Shader.SetGlobalVector(front, now.Boards * Vector3.back);
            Shader.SetGlobalFloat(lift, Lift(now));

            // Lying boards have their shadow at the lower right, standing ones behind them on the left.
            Shader.SetGlobalVector(shadow, Vector2.Lerp(new Vector2(.6f, -.75f), new Vector2(-.5f, .3f), Standing));
            Version++;
        }
    }
}
