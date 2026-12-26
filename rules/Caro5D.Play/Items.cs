namespace Caro5D.Play
{
    /// <summary>
    /// What a player can buy in the shop of a run. Things from a pencil case: some add to the hand, some raise the points of a
    /// game, some help once per game, and three change a rule of the game.
    /// </summary>
    public enum Item
    {
        // The hand.
        Stamp, Tape, Compass, CorrectionPen,

        // The points of a game.
        Highlighter, TimeCard, RedPen, Stopwatch, CleanSheet, PiggyBank, Sticker,

        // Help, once per game.
        Eraser, Magnifier,

        // A rule.
        Hourglass, BigSheet, SecondNotebook,
    }
}
