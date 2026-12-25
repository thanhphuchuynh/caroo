using System.Linq;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>What the Eraser and the Magnifier say.</summary>
    public static partial class Texts
    {
        /// <summary>How sure the advice is, and the card to play with it, if there is one.</summary>
        public static string Of(Advice advice)
        {
            var text = advice.Kind == AdviceKind.Wins
                ? advice.Moves.Count == 1 ? Say("This stone wins by force.", "Quân này thắng chắc.") : Say("These stones win by force.", "Các quân này thắng chắc.")
                : advice.Kind == AdviceKind.Holds
                    ? Say("This holds: after it nothing can be forced against you.", "Đi thế này thì giữ được: sau đó không ai ép được bạn.")
                    : Say("Nothing is certain here. This is what the hard level would play.", "Ở đây không có gì chắc. Mức khó sẽ đi thế này.");
            var card = advice.Moves.Select(m => m.Card).FirstOrDefault(c => c != Card.None);
            return card == Card.None ? text : $"{text} {HintWith(card)}";
        }

        public static string Erased => Say("Your last turn is taken back. The eraser is used up.", "Đã xóa lượt vừa rồi. Cục tẩy đã dùng hết.");
    }
}
