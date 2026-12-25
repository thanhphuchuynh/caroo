using System.Linq;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>What the Eraser and the Magnifier say.</summary>
    public static partial class Texts
    {
        /// <summary>
        /// How sure the advice is, and the cards to play with it. One stone needs only the name of its card. With several
        /// stones each card is named with the timeline of its stone, or nobody would know which stone it goes with.
        /// </summary>
        public static string Of(Advice advice)
        {
            var text = advice.Kind == AdviceKind.Wins
                ? advice.Moves.Count == 1 ? Say("This stone wins by force.", "Quân này thắng chắc.") : Say("These stones win by force.", "Các quân này thắng chắc.")
                : advice.Kind == AdviceKind.Holds
                    ? Say("This holds: after it nothing can be forced against you.", "Đi thế này thì giữ được: sau đó không ai ép được bạn.")
                    : Say("Nothing is certain here. This is what the hard level would play.", "Ở đây không có gì chắc. Mức khó sẽ đi thế này.");
            var cards = advice.Moves.Where(m => m.Card != Card.None).ToList();
            if (cards.Count == 0) return text;
            if (advice.Moves.Count == 1) return $"{text} {HintWith(cards[0].Card)}";
            return $"{text} {string.Join(" ", cards.Select(m => Say($"On timeline {Timeline(m.Timeline)}: {Of(m.Card)}.", $"Ở timeline {Timeline(m.Timeline)}: {Of(m.Card)}.")))}";
        }

        public static string Erased => Say("Your last turn is taken back. The eraser is used up.", "Đã xóa lượt vừa rồi. Cục tẩy đã dùng hết.");
    }
}
