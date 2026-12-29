using System.Collections.Generic;
using System.Linq;
using Caro5D.Play;
using UnityEngine;

namespace Caro5D.Game
{
    /// <summary>
    /// What was left on the big board by the lecture before: formulas about time above and below the game, and a light cone and
    /// a wormhole where the gaps between the boards cross. It lies under everything else and says nothing about the game.
    /// </summary>
    sealed class Lecture
    {
        /// <summary>Only signs that the font has. Another font would step in for the others, and not on every machine.</summary>
        static readonly string[] formulas =
        {
            "ds² = −c²dt² + dx² + dy² + dz²", "E = mc²", "t' = t / √(1 − v²/c²)", "S = k log W", "R = 2GM / c²", "T = 2π √(l / g)", "E² = p²c² + m²c⁴",
        };

        const float Height = 1.5f, Strength = .36f;

        readonly GameObject place;
        readonly Mesh drawings;
        readonly int order;
        readonly Font font = Resources.Load<Font>("PatrickHand-Regular");
        readonly List<TextMesh> texts = new List<TextMesh>();

        /// <param name="drawings">Where the drawings go. The texts are drawn in the same order as this.</param>
        public Lecture(GameObject drawings, Mesh mesh)
        {
            (place, this.drawings, order) = (drawings, mesh, drawings.GetComponent<MeshRenderer>().sortingOrder);
        }

        /// <summary>Wiped away while a warning is shown, because that is what the player has to read then.</summary>
        public bool IsShown { get => place.activeSelf; set => place.SetActive(value); }

        public void Write(Table table)
        {
            var (min, max) = (table.Bounds.Min.ToUnity(), table.Bounds.Max.ToUnity());
            var count = 0;
            // They always begin at the same place, so that nothing jumps when the game gets longer.
            for (var x = min.x - 26; x < max.x + 40; x += 21)
            {
                Text(count++, new Vector2(x, max.y + 4.2f + 1.3f * (count % 3)));
                Text(count++, new Vector2(x + 9, min.y - 5.2f - 1.1f * (count % 3)));
            }
            for (var i = count; i < texts.Count; i++) texts[i].gameObject.SetActive(false);
            Draw(table, min, max);
        }

        void Text(int number, Vector2 at)
        {
            if (number == texts.Count)
            {
                var text = new GameObject("Formula").AddComponent<TextMesh>();
                text.transform.SetParent(place.transform);
                text.transform.rotation = Quaternion.Euler(90, 0, 0);
                (text.font, text.fontSize, text.characterSize) = (font, 72, Height * 10 / 72);
                (text.anchor, text.color) = (TextAnchor.MiddleLeft, (Color)Palette.Ink.Fade(Strength));
                var drawer = text.GetComponent<MeshRenderer>();
                (drawer.sharedMaterial, drawer.sortingOrder) = (font.material, order);
                texts.Add(text);
            }
            texts[number].gameObject.SetActive(true);
            // Neighbours are never the same, above and below neither.
            texts[number].text = formulas[number * 3 % formulas.Length];
            texts[number].transform.position = CameraRig.OnDesk(at);
        }

        void Draw(Table table, Vector2 min, Vector2 max)
        {
            var sketch = new Sketch().OnDesk(0);
            var color = Palette.Ink.Fade(Strength);
            var (step, rise) = (table.Centre(0, 1).ToUnity().x, table.Centre(1, 0).ToUnity().y);
            var used = new HashSet<int>(table.Arrows.Where(a => a.Jumper != null).Select(a => a.FromBoard));
            for (var y = min.y + table.BoardSize / 2 + rise / 2; y < max.y; y += rise)
                for (var column = 0; column * step < max.x - step; column += 2)
                {
                    // There a line goes from one timeline to the next.
                    if (used.Contains(column)) continue;
                    var at = new Vector2((column + .5f) * step, y);
                    if (column % 4 == 0) Cone(at);
                    else Wormhole(at);
                }
            sketch.CopyTo(drawings);

            void Cone(Vector2 at)
            {
                foreach (var side in new[] { -1, 1 })
                {
                    sketch.Line(at + new Vector2(-1.5f, 1.5f * side), at + new Vector2(1.5f, -1.5f * side), .09f, color);
                    Round(at + new Vector2(0, 1.5f * side), 1.5f, .3f);
                }
            }

            void Wormhole(Vector2 at)
            {
                foreach (var part in new[] { -1f, -.5f, 0, .5f, 1 }) Round(at + new Vector2(0, 1.5f * part), .7f + 1 * part * part, .13f + .17f * part * part);
                foreach (var side in new[] { -1, 1 })
                    sketch.Stroke(Enumerable.Range(0, 13).Select(i => (i - 6) / 6f).Select(p => at + new Vector2(side * (.7f + p * p), 1.5f * p)).ToList(), .09f, color, 1, 1);
            }

            void Round(Vector2 at, float wide, float high) => sketch.Stroke(Enumerable.Range(0, 25)
                .Select(i => i * Mathf.PI / 12).Select(a => at + new Vector2(wide * Mathf.Cos(a), high * Mathf.Sin(a))).ToList(), .08f, color, 1, 1);
        }
    }
}
