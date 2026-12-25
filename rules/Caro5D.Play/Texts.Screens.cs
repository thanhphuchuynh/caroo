namespace Caro5D.Play
{
    /// <summary>What the screens of a run and of the points say, where no other part of the texts has it.</summary>
    public static partial class Texts
    {
        /// <summary>On the label of the player, while a game against the computer goes on.</summary>
        public static string ScoreOf(int points) => Say($"Score {points}", $"Điểm {points}");
    }
}
