namespace Caro5D.Play
{
    /// <summary>What the screens of a run and of the points say, where no other part of the texts has it.</summary>
    public static partial class Texts
    {
        /// <summary>On the label of the player, while a game against the computer goes on.</summary>
        public static string ScoreOf(int points) => Say($"Score {points}", $"Điểm {points}");

        /// <summary>On the label of the player in a run: what is held, and what the game on the table has paid so far.</summary>
        public static string CoinsAnd(int coins, int points) => points > 0 ? $"{Coins(coins)} +{points}" : Coins(coins);

        /// <summary>On the strip of a game of the run that was won.</summary>
        public static string Earned(int points) => $"+{Coins(points)}";

        /// <summary>After a game of the run that was lost, for somebody who has the Eraser.</summary>
        public static string UseEraser => Say("Take the last turn back", "Xóa lượt vừa đi");

        /// <summary>While the Magnifier is at work.</summary>
        public static string Looking => Say("Looking at the boards ...", "Đang xem các bàn ...");

        /// <summary>The second press of Drop, which gives nothing back.</summary>
        public static string DropSure => Say("Drop for good?", "Bỏ luôn?");

        /// <summary>On the start screen, once a run has ended.</summary>
        public static string BestRun(int score) => Say($"Best run: {Coins(score)}", $"Lượt hay nhất: {Coins(score)}");
    }
}
