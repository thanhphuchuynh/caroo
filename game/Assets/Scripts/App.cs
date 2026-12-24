using System.Collections;
using Caro5D.Play;
using Caro5D.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Caro5D.Game
{
    /// <summary>Builds the scene and connects the parts. The scene file is empty.</summary>
    public sealed class App : MonoBehaviour
    {
        public CameraRig Rig { get; private set; } = null!;
        public TableView View { get; private set; } = null!;
        public Session Session { get; private set; } = null!;
        public bool ShowNearWins { get; set; } = true;

        [RuntimeInitializeOnLoadMethod]
        static void Boot() => new GameObject("App").AddComponent<App>();

        IEnumerator Start()
        {
            var check = Application.isBatchMode ? gameObject.AddComponent<SelfCheck>() : null;

            QualitySettings.antiAliasing = 4;
            var lens = new GameObject("Camera").AddComponent<Camera>();
            lens.clearFlags = CameraClearFlags.SolidColor;
            lens.backgroundColor = Palette.Background;

            var settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.themeStyleSheet = Resources.Load<ThemeStyleSheet>("Theme");
            settings.scaleMode = PanelScaleMode.ConstantPixelSize;
            settings.scale = check != null ? check.Scale : ScreenScale();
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
            Session = new Session(check != null ? check.Game : GameState.Start(GameSetup.Default));

            while (!(Rig.PanelSize.x > 0)) yield return null;
            Refresh();
            FrameAll(0);
            if (check != null) yield return check.Run(this);
        }

        /// <summary>How many pixels one panel point has: 2 on a Retina screen. Those have about 220 pixels per inch, others about 110.</summary>
        static float ScreenScale() => Mathf.Max(1, Mathf.Round(Screen.dpi / 110));

        public void Refresh() => View.Show(Session.Shown, Session.State, ShowNearWins);

        public void FrameAll(float rightInset)
        {
            var (min, max) = View.Table.Bounds;
            Rig.Frame(min.ToUnity(), max.ToUnity(), rightInset);
        }
    }
}
