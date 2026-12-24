using UnityEngine;
using UnityEngine.UIElements;

namespace Caro5D.Game
{
    /// <summary>
    /// Looks at the table, straight down or tilted. Panel points are what mouse events use; table points are what
    /// <see cref="Play.Table"/> uses.
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        const float TiltedPitch = 42;
        const float FieldOfView = 30;
        const float GlideSeconds = .25f;
        const float Margin = 28;

        /// <summary>The status box and the buttons cover this much of the top and the bottom.</summary>
        const float TopInset = 120, BottomInset = 90;

        Camera lens = null!;

        // The table point in the middle of the panel, and how far away the camera is.
        Vector2 focus;
        float distance = 100;
        bool tilted;

        (Vector2 Focus, float Distance) from, to;
        float glide = 1;

        Vector2 min, max;
        float boardSize = 7;

        /// <summary>Goes up when anything on the panel moves.</summary>
        public int Version { get; private set; }

        /// <summary>Covers the whole panel and gets the mouse events of the table.</summary>
        public VisualElement Surface { get; private set; } = null!;

        public Vector2 PanelSize => Surface.layout.size;

        public bool Tilted
        {
            get => tilted;
            set
            {
                tilted = value;
                Apply();
            }
        }

        public void Init(Camera camera, VisualElement surface)
        {
            lens = camera;
            lens.fieldOfView = FieldOfView;
            Surface = surface;
            surface.RegisterCallback<GeometryChangedEvent>(_ => Version++);
            Apply();
        }

        /// <summary>The part of the table that has something on it. The camera stays over it.</summary>
        public void Limit(Vector2 min, Vector2 max, float boardSize)
        {
            (this.min, this.max, this.boardSize) = (min, max, boardSize);
        }

        public Vector2 ToTable(Vector2 panelPoint)
        {
            var ray = lens.ViewportPointToRay(new Vector2(panelPoint.x / PanelSize.x, 1 - panelPoint.y / PanelSize.y));
            var hit = ray.GetPoint(-ray.origin.y / ray.direction.y);
            return new Vector2(hit.x, hit.z);
        }

        public Vector2 ToPanel(Vector2 tablePoint)
        {
            var point = lens.WorldToViewportPoint(new Vector3(tablePoint.x, 0, tablePoint.y));
            return new Vector2(point.x * PanelSize.x, (1 - point.y) * PanelSize.y);
        }

        /// <summary>How wide one cell is on the panel, in the middle.</summary>
        public float CellWidth => PanelSize.y / (2 * distance * Mathf.Tan(FieldOfView / 2 * Mathf.Deg2Rad));

        /// <summary>Moves the table so that what was under the first point is under the second one.</summary>
        public void Pan(Vector2 fromPanel, Vector2 toPanel)
        {
            glide = 1;
            focus += ToTable(fromPanel) - ToTable(toPanel);
            focus = Vector2.Max(min, Vector2.Min(max, focus));
            Apply();
        }

        /// <summary>Makes things bigger by this factor. What is under the point stays there.</summary>
        public void Zoom(Vector2 panelPoint, float factor)
        {
            glide = 1;
            var fixedPoint = ToTable(panelPoint);
            distance = Mathf.Clamp(distance / factor, DistanceFor(Vector2.one * (boardSize + 1)), DistanceFor((max - min) * 1.3f + Vector2.one * boardSize));
            Apply();
            focus += fixedPoint - ToTable(panelPoint);
            focus = Vector2.Max(min, Vector2.Min(max, focus));
            Apply();
        }

        /// <summary>How far away the camera is when an area of this size fills the panel, seen from straight above.</summary>
        float DistanceFor(Vector2 size) =>
            Mathf.Max(size.y, size.x * PanelSize.y / PanelSize.x) / (2 * Mathf.Tan(FieldOfView / 2 * Mathf.Deg2Rad));

        /// <summary>True when all of this part can be seen, left of the strip on the right and above the buttons.</summary>
        public bool Shows(Vector2 min, Vector2 max, float rightInset)
        {
            var box = PanelBoxOf(min, max);
            return box.xMin >= 0 && box.yMin >= 0 && box.xMax <= PanelSize.x - rightInset && box.yMax <= PanelSize.y - BottomInset;
        }

        /// <summary>
        /// Shows this part of the table left of the strip on the right, as large as possible, but a board never takes more
        /// than about half of the height or the width.
        /// </summary>
        /// <param name="mayZoomIn">Whether the camera may get closer than it is.</param>
        public void Frame(Vector2 min, Vector2 max, float rightInset, bool mayZoomIn)
        {
            var start = (focus, distance);
            var area = Rect.MinMaxRect(Margin, TopInset, Mathf.Max(Margin + 100, PanelSize.x - rightInset - Margin),
                Mathf.Max(TopInset + 100, PanelSize.y - BottomInset));

            float near = DistanceFor(Vector2.one * (boardSize / .45f)), far = DistanceFor((max - min) * 10 + Vector2.one * boardSize);
            if (!mayZoomIn) near = Mathf.Max(near, distance);
            far = Mathf.Max(far, near);
            for (var i = 0; i < 20; i++)
            {
                distance = (near + far) / 2;
                if (Fits()) far = distance;
                else near = distance;
            }
            distance = far;
            Fits();

            (from, to) = (start, (focus, distance));
            glide = Application.isBatchMode ? 1 : 0;
            if (glide == 0) (focus, distance) = start;
            Apply();

            // Puts the part in the middle of the free area, then says whether all of it is inside.
            bool Fits()
            {
                focus = (min + max) / 2;
                Apply();
                for (var i = 0; i < 3; i++)
                {
                    focus += ToTable(PanelBoxOf(min, max).center) - ToTable(area.center);
                    Apply();
                }
                var box = PanelBoxOf(min, max);
                return box.width <= area.width && box.height <= area.height;
            }
        }

        Rect PanelBoxOf(Vector2 min, Vector2 max)
        {
            var a = ToPanel(min);
            var b = ToPanel(max);
            var c = ToPanel(new Vector2(min.x, max.y));
            var d = ToPanel(new Vector2(max.x, min.y));
            var low = Vector2.Min(Vector2.Min(a, b), Vector2.Min(c, d));
            var high = Vector2.Max(Vector2.Max(a, b), Vector2.Max(c, d));
            return new Rect(low, high - low);
        }

        void Update()
        {
            if (glide >= 1) return;
            glide = Mathf.Min(1, glide + Time.unscaledDeltaTime / GlideSeconds);
            var eased = Mathf.SmoothStep(0, 1, glide);
            focus = Vector2.Lerp(from.Focus, to.Focus, eased);
            distance = Mathf.Lerp(from.Distance, to.Distance, eased);
            Apply();
        }

        void Apply()
        {
            var view = lens.transform;
            view.rotation = Quaternion.Euler(tilted ? TiltedPitch : 90, 0, 0);
            view.position = new Vector3(focus.x, 0, focus.y) - view.forward * distance;
            lens.nearClipPlane = distance * .05f;
            lens.farClipPlane = distance * 10;
            Version++;
        }
    }
}
