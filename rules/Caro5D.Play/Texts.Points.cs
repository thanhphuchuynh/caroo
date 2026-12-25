using System;

namespace Caro5D.Play
{
    /// <summary>What the player reads about points.</summary>
    public static partial class Texts
    {
        public static string Of(PointKind kind) => kind switch
        {
            PointKind.Block => Say("Block", "Chặn"),
            PointKind.Threat => Say("Threat", "Dọa thắng"),
            PointKind.DoubleThreat => Say("Double threat", "Dọa đôi"),
            PointKind.BackInTime => Say("Back in time", "Về quá khứ"),
            PointKind.Card => Say("Card", "Thẻ"),
            PointKind.Win => Say("Win", "Thắng"),
            PointKind.WinAcross => Say("Row across boards", "Hàng xuyên bàn"),
            PointKind.FastWin => Say("Fast win", "Thắng nhanh"),
            PointKind.CleanSheet => Say("No card played", "Không dùng thẻ"),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };

        /// <summary>What pops up when a payment comes, for example "+10 Threat".</summary>
        public static string Pop(Payment payment) => $"+{payment.Points} {Of(payment.Kind)}";

        /// <summary>The score of the game that has ended, and the best one against the same level.</summary>
        public static string Score(int score, int best) => Say($"Score {score} · best {best}", $"Điểm {score} · cao nhất {best}");
    }
}
