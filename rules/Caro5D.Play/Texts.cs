using System;
using System.Collections.Generic;
using System.Linq;
using Caro5D.Rules;

namespace Caro5D.Play
{
    public enum Language { English, Vietnamese }

    /// <summary>Everything the player reads, in both languages side by side.</summary>
    public static partial class Texts
    {
        /// <summary>English, until the player chooses something else.</summary>
        public static Language Language { get; set; } = Language.English;

        /// <summary>On a phone or a tablet: there is no mouse and there are no keys to speak of.</summary>
        public static bool IsTouch { get; set; }

        static string Say(string english, string vietnamese) => Language == Language.English ? english : vietnamese;

        public static string NameOf(Language language) => language == Language.English ? "English" : "Tiếng Việt";

        public static string Of(MoveError error, GameState state, Move move) => error switch
        {
            MoveError.None => "",
            MoveError.GameOver => Say("The game is over.", "Ván đã kết thúc."),
            MoveError.NoSuchTimeline => Say("There is no board here.", "Không có bàn này."),
            MoveError.NoSuchBoard => Say("There is no board here.", "Không có bàn này."),
            MoveError.OpponentsBoard when IsWaiting(state, move.Timeline, move.Board) => Of(MoveError.BoardWaiting, state, move),
            MoveError.OpponentsBoard => WrongPast(GameState.MoverOf(move.Board)),
            MoveError.BoardWaiting => Say("This board is waiting. Play the boards with a colored frame first.", "Bàn này đang chờ. Đánh ở bàn có viền màu trước."),
            MoveError.CellOutside => Say("This cell is outside the board.", "Ô nằm ngoài bàn."),
            MoveError.CellOccupied => Say("This cell is taken.", "Ô này đã có quân."),
            MoveError.CellAlreadyPlayed => Say("This cell was already played from this board. Choose another one.", "Từ bàn này đã đánh ô này rồi. Chọn ô khác."),
            MoveError.NoJumpLeft => OnlySoOften(GameState.MoverOf(move.Board) == Side.X ? state.Setup.X.Jumps : state.Setup.O.Jumps),
            MoveError.BeforeLastJump => Say("Too old. You can only go back to boards that came after your last jump.", "Bàn này cũ quá. Chỉ về được bàn có sau lần nhảy trước của bạn."),
            MoveError.NoCardLeft => Say("No card left.", "Hết thẻ này."),
            MoveError.BoardAtMax => Say("The board cannot grow any more.", "Bàn không to thêm được nữa."),
            MoveError.RotationMakesLine => Say("It would make 5 in a row.", "Xoay xong có ngay hàng 5."),
            MoveError.RotationKeepsTurn => Say("Play the other boards first.", "Còn bàn khác phải đánh."),
            _ => throw new ArgumentOutOfRangeException(nameof(error), error, null),
        };

        static bool IsWaiting(GameState state, int timeline, int board) =>
            board > state.PresentNumber && state.Timelines.Any(t => t.Id == timeline && t.Latest.Number == board);

        static string WrongPast(Side owner)
        {
            var side = owner.Opponent();
            return Say($"This board was {owner}'s turn. {side} can only go back to boards with a {(side == Side.X ? "red" : "blue")} edge.",
                $"Bàn này là lượt của {owner}. {side} chỉ về lại được bàn có viền {(side == Side.X ? "đỏ" : "xanh")}.");
        }

        public static string Of(NotALine line)
        {
            var (enemy, timeline) = (line.Side.Opponent(), Timeline(line.Timeline));
            var ids = line.Cells.Select(c => c.Timeline).Distinct().OrderBy(id => id).Select(Timeline).ToList();
            return Say($"The row over timelines {ids[0]} and {ids[1]} does not win: ", $"Hàng qua timeline {ids[0]} và {ids[1]} chưa thắng: ") + line.Obstacle switch
            {
                Obstacle.Blocked => Say($"{enemy} blocks it on timeline {timeline}.", $"{enemy} chặn ở timeline {timeline}."),
                Obstacle.Inherited => Say($"there is an inherited stone on timeline {timeline}.", $"có quân thừa kế ở timeline {timeline}."),
                _ => Say("it must be 3 stones side by side joined to 2.", "phải là 3 quân liền nhau nối 2 quân."),
            };
        }

        public static string Of(Card card) => card switch
        {
            Card.None => Say("No card", "Không thẻ"),
            Card.Expand => Expand,
            Card.Rotate90 => $"{Rotate} 90°",
            Card.Rotate180 => $"{Rotate} 180°",
            Card.Rotate270 => $"{Rotate} 270°",
            _ => $"{Flip} {Short(card)}",
        };

        /// <summary>The name of a flip where it is clear that it is a flip.</summary>
        public static string Short(Card card) => card switch
        {
            Card.FlipHorizontal => Say("left-right", "ngang"),
            Card.FlipVertical => Say("up-down", "dọc"),
            Card.FlipMainDiagonal => Say("over \\", "chéo \\"),
            Card.FlipAntiDiagonal => Say("over /", "chéo /"),
            _ => throw new ArgumentOutOfRangeException(nameof(card), card, "This card does not flip the board."),
        };

        public static string Timeline(int id) => id > 0 ? $"+{id}" : $"{id}";

        /// <summary>What going back in time costs a side that has a timeline of its own already.</summary>
        public static string DriftsAway(int timeline) => Say($"Timeline {Timeline(timeline)} drifts away", $"Timeline {Timeline(timeline)} trôi đi");

        /// <summary>Next to the name of a timeline.</summary>
        public static string Ahead(Side side) => Say($"{side} is ahead", $"{side} đang hơn");

        /// <summary>On the board of a jump that was just played.</summary>
        public static string NewTimeline => Say("New timeline", "Timeline mới");

        /// <summary>What happens again on the timeline that a jump has just made.</summary>
        static string Echo(GameState after, Step jump)
        {
            var boards = after.Timelines.Single(t => t.Id == jump.Stone.Timeline).Boards.Skip(1).ToList();
            var (again, gone) = (boards.Count(b => b.Added != null), boards.Count(b => b.Added == null));
            return Say($"Happens again: {again} {(again == 1 ? "stone" : "stones")}", $"Diễn lại: {again} quân")
                + (gone == 0 ? "" : Say($", {gone} {(gone == 1 ? "vanishes" : "vanish")}", $", {gone} quân biến mất"));
        }

        /// <summary>What the pending move leads to, line by line.</summary>
        public static IReadOnlyList<string> Preview(GameState before, Pending pending)
        {
            var after = pending.After;
            if (after.WinningLine is Line win)
            {
                var wins = Say($"{win.Side} wins at once.", $"{win.Side} thắng ngay.");
                return pending.Move.Card.IsRotation() ? new[] { wins, Say("The rotation card is not used up.", "Thẻ xoay không bị dùng.") } : new[] { wins };
            }

            var step = new Step(before, after);
            var (timeline, neighbour) = (Timeline(step.Stone.Timeline), Timeline(before.NextToJump(step.Side).Id));
            var board = Say($"New board: timeline {timeline}, board {step.Stone.Board}", $"Bàn mới: timeline {timeline}, bàn {step.Stone.Board}");
            if (step.IsJump) board += Say($", next to timeline {neighbour}", $", kề timeline {neighbour}");
            var lines = new List<string> { board };
            if (step.IsJump && before.LeavesWithJump(step.Side) is Timeline leaves) lines.Add(DriftsAway(leaves.Id));
            if (step.LastBoard > step.Stone.Board) lines.Add(Echo(after, step));
            if (step.IsJump) lines.Add(BackInTime(after, step.Side));
            if (after.Result == GameResult.Draw)
            {
                lines.Add(Status(after));
                return lines;
            }
            lines.Add(Say($"Next to move: {after.ToMove}", $"Đi tiếp: {after.ToMove}"));
            lines.Add(Say("Near wins", "Hàng sắp thành") + $": X {NearWins.Of(after, Side.X).Count}, O {NearWins.Of(after, Side.O).Count}");
            var (x, o) = (NearWins.Waiting(after, Side.X).Count, NearWins.Waiting(after, Side.O).Count);
            if (x + o > 0) lines.Add(Say("On waiting boards", "Ở bàn đang chờ") + $": X {x}, O {o}");
            return lines;
        }

        /// <summary>On the label of a player: how far back it can go, or how often where that is limited.</summary>
        public static string BackInTime(GameState state, Side side)
        {
            var (setup, left) = (side == Side.X ? state.Setup.X : state.Setup.O, state.JumpsLeft(side));
            return left == 0 ? Say("Back in time: used", "Về quá khứ: đã dùng")
                : setup.Jumps < PlayerSetup.NoLimit ? Say($"Back in time: {left} left", $"Về quá khứ: còn {left} lần")
                : setup.GoesAnywhere || !state.HasJumped(side) ? Say("Back in time: any board", "Về quá khứ: mọi bàn")
                : Say("Back in time: newer boards", "Về quá khứ: các bàn mới");
        }

        static string OnlySoOften(int jumps) => jumps == 0 ? Say("You cannot go back in time here.", "Ở đây không được về quá khứ.")
            : jumps == 1 ? Say("You can go back in time once in a game.", "Mỗi ván chỉ được về quá khứ một lần.")
            : Say($"You can go back in time {jumps} times in a game.", $"Mỗi ván chỉ được về quá khứ {jumps} lần.");

        /// <summary>What there is to know about a board before clicking on it, or null for a board to play.</summary>
        public static string? Tip(GameState state, int timeline, int board)
        {
            if (!(state.ToMove is Side side)) return null;
            if (IsWaiting(state, timeline, board)) return Say("waiting for NOW", "đang chờ");
            if (!state.IsOld(timeline, board)) return null;
            if (GameState.MoverOf(board) != side) return Say($"only {side.Opponent()} can go back here", $"chỉ {side.Opponent()} về lại được bàn này");
            return state.IsOpen(side, timeline, board) ? Say("go back in time to here", "về quá khứ tới đây")
                    + (state.LeavesWithJump(side) is Timeline leaves ? Say($", and timeline {Timeline(leaves.Id)} drifts away", $", timeline {Timeline(leaves.Id)} sẽ trôi đi") : "")
                : state.JumpsLeft(side) > 0 ? Say("older than your last jump", "cũ hơn lần nhảy trước của bạn")
                : (side == Side.X ? state.Setup.X : state.Setup.O).Jumps > 0 ? Say("already went back", "đã về quá khứ rồi") : OnlySoOften(0);
        }

        /// <summary>The cards that cannot be played in this preview, one line for each reason.</summary>
        public static IEnumerable<string> Locked(GameState state, Pending pending)
        {
            var rotations = pending.Choices.Count(c => c.Card.IsRotation());
            foreach (var group in pending.Choices.Where(c => c.Error != MoveError.None).GroupBy(c => c.Error))
            {
                // All seven rotations together are "rotate, flip".
                var names = string.Join(", ", group.Count(c => c.Card.IsRotation()) < rotations ? group.Select(c => Of(c.Card))
                    : group.Where(c => !c.Card.IsRotation()).Select(c => Of(c.Card)).Append(Rotate).Append(Flip)
                        .Select((name, i) => i == 0 ? name : name.ToLowerInvariant()));
                yield return $"{names}: {Of(group.Key, state, pending.Move)}";
            }
        }

        /// <summary>On the arrow of a jump, back along the old timeline.</summary>
        public static string WentBack => Say("back in time", "về quá khứ");

        /// <summary>How many boards the side to move still has to play, when it is more than one.</summary>
        public static string Todo(GameState state)
        {
            var count = state.PlayableTimelines.Count;
            return count > 1 ? Say($"{count} boards to play", $"Còn {count} bàn phải đánh") : "";
        }

        /// <param name="computer">The side that the computer plays, or somebody at another device, or null for two people.</param>
        public static string Status(GameState state, Side? computer = null, Rival rival = Rival.Computer)
        {
            if (state.Result == GameResult.Draw) return Say("Draw", "Hoà");
            if (state.ToMove is Side mover)
                return computer == null ? Say($"{mover} to move", $"{mover} tới lượt")
                    : mover == computer ? Name(rival) + Say(" is thinking", " đang nghĩ") : Say("Your turn", "Tới lượt bạn");
            var winner = state.Result == GameResult.XWins ? Side.X : Side.O;
            return computer == null ? Say($"{winner} wins", $"{winner} thắng")
                : winner == computer ? Name(rival) + Say(" wins", " thắng") : Say("You win", "Bạn thắng");
        }

        /// <summary>At the start of a sentence.</summary>
        static string Name(Rival rival) => rival == Rival.Computer ? Say("The computer", "Máy") : Say("Your opponent", "Đối thủ");

        /// <summary>Who plays this side, or nothing when both sit at this device.</summary>
        public static string Who(Side side, Side? computer, Rival rival = Rival.Computer) => computer == null ? "" : side != computer ? Say("You", "Bạn")
            : rival == Rival.Computer ? Say("Computer", "Máy") : rival == Rival.Friend ? Say("Friend", "Bạn bè") : Say("Opponent", "Đối thủ");

        /// <summary>What a move of the computer, or of somebody at another device, did besides putting a stone on a board to play, or nothing.</summary>
        public static string OfComputer(GameState before, GameState after, Rival rival = Rival.Computer)
        {
            var (step, said) = (new Step(before, after), new List<string>());
            if (step.IsJump)
            {
                // Why it went back, when that can be seen: the player learns the trick from it.
                var why = !Threats.MadeWith(after, step.Side) ? ""
                    : Say($", to threaten on timeline {Timeline(step.Stone.Timeline)}", $", để dọa thắng ở timeline {Timeline(step.Stone.Timeline)}");
                said.Add(Name(rival) + Say($" went back to board {step.Move.Board} of timeline {Timeline(step.Move.Timeline)}{why}.",
                    $" về lại bàn {step.Move.Board} của timeline {Timeline(step.Move.Timeline)}{why}."));
            }
            var card = after.ExpandCards(step.Side) < before.ExpandCards(step.Side) ? Card.Expand : step.Turn;
            if (card != Card.None)
                said.Add((step.IsJump && rival == Rival.Computer ? Say("It", "Máy") : Name(rival)) + Say($" played the card {Of(card)}.", $" dùng thẻ {Of(card)}."));
            return string.Join(" ", said);
        }

        /// <summary>What the opponent of the side to move threatens, and where, or nothing.</summary>
        /// <param name="place">Which one of <see cref="NearWins.Closest"/>. After the last one it begins again.</param>
        public static string Danger(GameState state, int place = 0) =>
            state.ToMove is Side side ? Closest(state, side.Opponent(), Say($"{side.Opponent()} can win next turn", $"{side.Opponent()} có thể thắng lượt tới"), place) : "";

        /// <summary>What the side to move could do, and where, or nothing.</summary>
        /// <param name="place">Which one of <see cref="NearWins.Closest"/>. After the last one it begins again.</param>
        public static string Chance(GameState state, int place = 0) =>
            state.ToMove is Side side ? Closest(state, side, Say($"{side} can win now", $"{side} thắng được ngay"), place) : "";

        static string Closest(GameState state, Side side, string canWin, int place)
        {
            var places = NearWins.Closest(state, side);
            if (places.Count == 0) return "";
            place %= places.Count;
            var line = places[place];
            var ids = line.Cells.Select(c => c.Timeline).Distinct().OrderBy(id => id).Select(Timeline).ToList();
            var isOne = ids.Count == 1;
            var text = NearWins.IsWaiting(state, line) ? (isOne ? $"Timeline {ids[0]}: " : $"Timeline{Say("s", "")} {ids[0]} {Say("and", "và")} {ids[1]}: ") + Needs(line)
                : line.IsEcho ? canWin + (line.Missing.Count == 1 ? "" : Say($", a stone on timeline {Timeline(line.Missing[1].Timeline)}", $", một quân ở timeline {Timeline(line.Missing[1].Timeline)}"))
                    + Say($", back on board {line.Missing[0].Board} of timeline {Timeline(line.Missing[0].Timeline)}: older moves happen again",
                        $", về lại bàn {line.Missing[0].Board} của timeline {Timeline(line.Missing[0].Timeline)} rồi diễn lại")
                : canWin + (NearWins.IsJump(state, line) ? Say($", back on board {line.Due} of timeline {ids[0]}", $", về lại bàn {line.Due} của timeline {ids[0]}")
                    : isOne ? Say($" on timeline {ids[0]}", $" ở timeline {ids[0]}")
                    : Say($" over timelines {ids[0]} and {ids[1]}", $" qua timeline {ids[0]} và {ids[1]}")
                        + (line.Missing.Count == 1 ? "" : Say(", a stone on each", ", mỗi bên một quân")));
            return places.Count == 1 ? text : $"{text} ({place + 1}/{places.Count})";
        }

        /// <summary>What a line that waits still needs.</summary>
        static string Needs(NearWin line) => line.Missing.Count == 1
            ? Say($"{line.Side} needs 1 more stone on board {line.Due}, which is waiting", $"{line.Side} thiếu 1 quân ở bàn {line.Due}, bàn này đang chờ")
            : Say($"{line.Side} needs 2 more stones, and board {line.Due} is waiting", $"{line.Side} thiếu 2 quân, và bàn {line.Due} đang chờ");

        /// <summary>Where the row is that won, or nothing.</summary>
        public static string How(GameState state)
        {
            if (!(state.WinningLine is Line win)) return "";
            var parts = win.Cells.GroupBy(c => c.Timeline).OrderByDescending(g => g.Count()).Select(g => (Count: g.Count(), Timeline: Timeline(g.Key))).ToList();
            return parts.Count == 1 ? Say($"5 in a row on timeline {parts[0].Timeline}", $"5 quân liền ở timeline {parts[0].Timeline}")
                : string.Join(" + ", parts.Select(p => Say($"{p.Count} on timeline {p.Timeline}", $"{p.Count} quân ở timeline {p.Timeline}")));
        }

        /// <summary>What there is to see when two boards lie over each other.</summary>
        public static string Of(Overlay overlay)
        {
            var found = overlay.Win is Line win ? new[] { Say($"{win.Side} wins, 3 stones joined to 2", $"{win.Side} thắng, 3 quân nối 2 quân") }
                : overlay.Rows.GroupBy(r => r.Side).OrderBy(g => g.Key).Select(g => g.Min(r => r.Missing.Count) == 1
                        ? Say($"{g.Key} needs 1 more stone", $"{g.Key} thiếu 1 quân")
                        : Say($"{g.Key} needs 2 more stones, one on each", $"{g.Key} thiếu 2 quân, mỗi bên một quân"))
                    .Concat(overlay.Waiting.GroupBy(r => r.Side).OrderBy(g => g.Key).Select(g => Needs(g.OrderBy(r => r.Missing.Count).ThenBy(r => r.Due).First())))
                    .DefaultIfEmpty(Say("no row between these two yet", "chưa có hàng nào nối hai bàn này"));
            var (lower, upper) = (Timeline(overlay.Lower), Timeline(overlay.Upper));
            var text = $"{Say($"Timelines {lower} and {upper}", $"Soi timeline {lower} và {upper}")}: {string.Join("; ", found)}.";
            return overlay.Five is Five five ? $"{text} {Of(five)}" : text;
        }

        static string Of(Five five)
        {
            var enemy = five.Side.Opponent();
            return Say($"5 {five.Side} in a row, but ", $"Có 5 quân {five.Side} thẳng hàng, nhưng ") + five.Obstacle switch
            {
                Obstacle.Blocked => Say($"{enemy} has a stone in the same cells.", $"{enemy} có quân ở cùng các ô đó."),
                Obstacle.Inherited => Say("thin stones do not count here.", "quân mảnh không được tính ở đây."),
                _ => Say("not 3 side by side on one board and 2 on the other.", "không phải 3 quân liền nhau ở bàn này rồi 2 quân ở bàn kia."),
            };
        }

        /// <summary>The name of a sheet on the light table.</summary>
        public static string Sheet(int timeline) => Say($"stones of timeline {Timeline(timeline)}", $"quân của timeline {Timeline(timeline)}");

        /// <summary>What to do in the lesson after this many stones.</summary>
        /// <param name="played">How many moves of the lesson are played, or were before the one that O thinks about.</param>
        public static string OfLesson(int played, bool isPreview) => played switch
        {
            0 => Say("You are X, and 5 in a row wins. Put a stone on the marked cell.", "Bạn là X, 5 quân liền một hàng là thắng. Đánh vào ô được đánh dấu."),
            2 => Say("Every stone made a new board, and the old ones are all still there. Now the marked cell again.",
                "Mỗi quân tạo ra một bàn mới, các bàn cũ vẫn còn đó. Đánh tiếp vào ô được đánh dấu."),
            4 when isPreview => Say("Only a preview so far: your stone starts a new timeline, +1. The thin stones are copies from the old one. Confirm it.",
                "Đây mới là xem trước: quân này mở ra timeline mới, +1. Quân mảnh là bản chép từ timeline cũ. Bấm Xác nhận."),
            4 => Say("Now the trick: go back in time. You can go back to the boards with a white frame. Click the marked cell on board 2.",
                "Giờ tới chiêu chính: về quá khứ. Bàn có khung trắng là bàn bạn về được. Bấm vào ô được đánh dấu trên bàn số 2."),
            6 => Say("O stopped that row. Two boards are NOW, so you play both. Fill both cells.",
                "O chặn hàng đó rồi. Có hai bàn ở cột Hiện tại nên bạn đánh cả hai. Đánh vào cả hai ô."),
            7 => Say("Now the other board.", "Giờ tới bàn kia."),
            10 when isPreview => Say("You keep one timeline of your own. This one takes the place of +1, and +1 drifts away. Confirm it.",
                "Bạn chỉ giữ một timeline của riêng mình. Cái mới thế chỗ, còn +1 trôi đi. Bấm Xác nhận."),
            10 => Say("Go back once more. Those without a white frame are older than your last jump, or not yours. Click the marked cell on board 4.",
                "Về quá khứ lần nữa. Bàn không có khung trắng là bàn cũ hơn lần nhảy trước, hoặc của O. Bấm vào ô được đánh dấu trên bàn số 4."),
            12 => Say("3 on one timeline and 2 more in the same row on the other make five. Fill both cells.",
                "3 quân ở timeline này nối 2 quân cùng hàng ở timeline kia là đủ năm. Đánh vào cả hai ô."),
            13 => Say("Look: the row goes on from one board to the other. Fill the last cell.", "Để ý: hàng này đi tiếp từ bàn này sang bàn kia. Đánh nốt ô cuối."),
            14 => Say("Five in a row over two timelines! That is why you go back: O had to watch both boards at once, and could not.",
                "Năm quân liền qua hai timeline! Về quá khứ là để làm việc này: O phải canh hai bàn cùng lúc, và không canh nổi."),
            _ => Say("O is playing.", "O đang đánh."),
        };

        public static string Title => "Caro 5D";
        public static string Subtitle => Say("Five in a row, across time and timelines", "Năm quân liền một hàng, xuyên thời gian và vũ trụ");
        public static string Learn => Say("Learn it (2 minutes)", "Học chơi (2 phút)");
        public static string LessonHint => Say("Click the marked cell.", "Bấm vào ô được đánh dấu.");
        public static string Undo => Say("Undo", "Đi lại");
        public static string FirstGame => Say("First game (no cards)", "Ván đầu (không thẻ)");
        public static string FullGame => Say("Full game", "Đầy đủ");
        public static string TwoTimelines => Say("Start with two timelines", "Mở đầu bằng 2 timeline");
        public static string Play => Say("Play", "Chơi");
        public static string Change => Say("Change", "Đổi");

        /// <summary>In one line: the game that the start screen begins.</summary>
        /// <param name="computer">The side that the computer plays, or null for two people.</param>
        public static string Summary(GameSetup setup, Side? computer, Level level) => string.Join(" · ", new[]
        {
            computer is Side side ? $"{AgainstComputer(side.Opponent())} · {NameOf(level)}" : TwoPlayers,
            setup.X.ExpandCards > 0 ? FullGame : FirstGame,
        }.Concat(setup.Timelines > 1 ? new[] { TwoTimelines } : new string[0]).Concat(setup.Echoes ? new[] { Interference } : new string[0]));

        /// <summary>The rule on trial that is called <see cref="GameSetup.Echoes"/> in the code.</summary>
        public static string Interference => Say("Interference (trial)", "Giao thoa (thử)");

        /// <summary>At the start of a game with that rule.</summary>
        public static string AboutInterference => Say(
            "Interference: when you go back in time, the later moves happen again on the new timeline and count there. A stone whose cell is taken vanishes. If your stones then join the timeline beside it, 3 and 2, you win.",
            "Giao thoa: khi về quá khứ, các nước sau đó tự diễn lại trên timeline mới và là quân đậm ở đó. Quân nào trùng ô thì biến mất. Nếu nhờ đó quân bạn nối đủ 3 và 2 với timeline kề thì bạn thắng.");

        public static string TwoPlayers => Say("Two players", "2 người");
        public static string AgainstComputer(Side player) => Say($"You play {player}", $"Bạn cầm {player}");

        public static string Puzzles => Say("Puzzles", "Câu đố");
        public static string Puzzle(int number, int turns) => turns == 1
            ? Say($"Puzzle {number}: win in this turn", $"Câu {number}: thắng ngay lượt này")
            : Say($"Puzzle {number}: win in {turns} turns", $"Câu {number}: thắng trong {turns} lượt");
        public static string Solved => Say("Solved!", "Giải xong!");
        public static string Refuted => Say("O gets out of it. Two threats at once are needed.", "O thoát được. Cần hai chỗ dọa thắng cùng lúc.");
        public static string NoTurnLeft => Say("No turn left. The row has to be finished in this turn.", "Hết lượt. Phải xong hàng ngay trong lượt này.");
        public static string OWinsFirst => Say("O finishes a row first.", "O xong hàng trước.");
        public static string HintWith(Card card) => Say($"Play it with the card {Of(card)}.", $"Đánh kèm thẻ {Of(card)}.");
        public static string Retry => Say("Try again", "Thử lại");
        public static string NextPuzzle => Say("Next puzzle", "Câu tiếp theo");
        public static string SolvedCount(int solved, int all) => Say($"{solved} of {all} solved", $"{solved}/{all} đã giải");

        public static string NameOf(PuzzleGroup group) =>
            group == PuzzleGroup.Join ? Say("Join two boards", "Nối hai bàn")
            : group == PuzzleGroup.Force ? Say("Force the win", "Ép thắng")
            : group == PuzzleGroup.Past ? Say("Go back in time", "Về quá khứ")
            : Say("Play a card", "Dùng thẻ");

        /// <summary>What the puzzles of a group ask for, in a few words.</summary>
        public static string About(PuzzleGroup group) =>
            group == PuzzleGroup.Join ? Say("win in 1 turn", "thắng trong 1 lượt")
            : group == PuzzleGroup.Force ? Say("win in 2 turns", "thắng trong 2 lượt")
            : group == PuzzleGroup.Past ? Say("only going back wins in time", "phải về quá khứ mới thắng kịp")
            : Say("expand or rotate", "mở rộng hoặc xoay");

        public static string BackTo(int board) => Say($"Back to board {board}", $"Về lại bàn {board}");
        public static string Slipped(int board) => Say($"From board {board} on the computer could force the win. Try something else.",
            $"Từ bàn {board} máy ép thắng được. Thử nước khác.");
        public static string Hint => Say("Hint", "Gợi ý");
        public static string PlayAgain => Say("Play again", "Chơi lại");
        public static string PlayFirstGame => Say("Play the first game", "Chơi ván đầu");
        public static string Practice => Say("Practice game, not counted", "Ván tập, không tính");
        public static string Try(Level level) => Say($"Try {NameOf(level)}", $"Thử mức {NameOf(level)}");

        /// <summary>What the player has won and lost against this level.</summary>
        public static string Of(Level level, Tally tally) => Say(
            $"{NameOf(level)} · won {tally.Wins}, lost {tally.Losses} · streak {tally.Streak}",
            $"{NameOf(level)} · thắng {tally.Wins}, thua {tally.Losses} · chuỗi thắng {tally.Streak}");

        public static string NameOf(Level level) =>
            level == Level.Easy ? Say("Easy", "Dễ") : level == Level.Normal ? Say("Normal", "Thường") : Say("Hard", "Khó");

        public static string Expand => Say("Expand", "Mở rộng");
        public static string Rotate => Say("Rotate", "Xoay");
        public static string Flip => Say("Flip", "Lật");
        public static string ClickACell => Say("Click a cell to preview the move with this card.", "Bấm một ô để xem trước nước đi với thẻ này.");
        public static string TurnByHand => IsTouch ? Say("Tap View again for the next angle.", "Chạm Góc nhìn lần nữa để đổi góc.")
            : Say("Hold the right button and drag to turn the view.", "Giữ chuột phải rồi kéo để xoay tự do.");
        public static string OnlyPreviewed => Say("This board is only a preview. Confirm, cancel, or choose another cell on an old board.",
            "Bàn này chỉ là xem trước. Xác nhận, huỷ, hoặc chọn ô khác trên bàn cũ.");
        public static string Present => Say("NOW", "HIỆN TẠI");
        public static string BoardsToPlay => Say("To play", "Cần đánh");
        /// <summary>After Overview showed only the boards that can be read.</summary>
        public static string AgainForAll => Say("Only the latest boards. Overview once more shows the whole game.", "Mới là các bàn gần đây. Bấm Toàn cảnh lần nữa để thấy cả ván.");
        public static string Everything => Say("Overview", "Toàn cảnh");
        public static string NextLook => Say("View", "Góc nhìn");
        public static string LightTable => Say("Light table", "Soi đèn");
        public static string NothingToLayOver => Say("The light table needs two timelines.", "Cần ít nhất hai timeline để soi.");
        public static string MarkNearWins => Say("Near wins", "Sắp thành");
        public static string ShowRules => Say("Rules", "Luật");
        public static string Sound => Say("Sound", "Âm thanh");
        public static string Music => Say("Music", "Nhạc");
        public static string MusicIs(bool isOn) => isOn ? Say("Music: on", "Nhạc: bật") : Say("Music: off", "Nhạc: tắt");
        public static string NewGame => Say("New game", "Ván mới");

        public static string PreviewTitle => Say("Preview", "Xem trước");
        public static string Confirm => Say("Confirm", "Xác nhận");
        public static string Cancel => Say("Cancel", "Huỷ");

        public static string RulesTitle => Say("Rules", "Luật");
        public static string Close => Say("Close", "Đóng");
        public static string LeaveGame => Say("Leave this game?", "Bỏ ván đang chơi?");
        public static string KeepPlaying => Say("Keep playing", "Chơi tiếp");
        public static string NotSaved => Say("This game could not be saved.", "Không lưu được ván này.");

        /// <summary>The page with the rules, part by part.</summary>
        public static IReadOnlyList<(string Title, IReadOnlyList<string> Lines)> RuleParts =>
            Rules.Split(new[] { "\n\n" }, StringSplitOptions.None).Select(p => p.Split('\n')).Select(p => (p[0], (IReadOnlyList<string>)p.Skip(1).ToList())).ToList();

        /// <summary>The first line of each part is its name, and the parts have an empty line between them.</summary>
        public static string Rules => Say(
            "Win\n" +
            "5 of your stones in a row on one board.\n" +
            "Or 3 side by side on one timeline and the next 2 of the same row on the timeline beside it. All 5 must be bold, and no enemy stone may be on those 5 cells of either board.\n\n" +
            "Your turn\n" +
            "Play a stone on every board with a frame in your color. Each stone makes a new board to the right.\n" +
            "When several boards are due you play them all, or everybody would walk away from the board they are losing.\n\n" +
            "Back in time\n" +
            "Click an old board with a white frame. Your stone starts a new timeline there, with thin copies of the older stones. The old timeline waits, and so do the threats on it.\n" +
            "Go back as often as you like, but only to boards that came after your last jump. The others are too old, or not yours.\n" +
            "You keep one timeline of your own. When you start another, the one before drifts away with everything on it.\n\n" +
            "Cards\n" +
            "At most one with a stone.\n" +
            "Expand: the new board gets one more ring of cells.\n" +
            "Rotate: the new board is rotated or flipped, and its rows to other timelines change.\n\n" +
            "Controls\n" +
            (IsTouch
                ? "Tap a cell to see your stone there, and tap it again to play it. Drag with one finger to move, with two to zoom.\n" +
                  "Light table lays two boards over each other, to see the rows between them. Undo takes your stone back."
                : "Drag to move, scroll to zoom, right-click to cancel. Hold the right button and drag to turn the view.\n" +
                  "S opens the light table: two boards over each other, to see the rows between them. Z takes your stone back.") + "\n\n" +
            "Points and runs\n" +
            "Against the computer, good turns pay points: stopping a row, threatening one, going back in time. Pass up a win, and from then on only the win pays.\n" +
            "In a run you meet eight opponents, each harder than the one before, and your points buy things in the shop. Lose once, and the run is over.",

            "Thắng\n" +
            "5 quân liền một hàng trên một bàn.\n" +
            "Hoặc 3 quân liền nhau ở một timeline nối 2 quân tiếp theo của hàng đó ở timeline kề. Cả 5 phải là quân đậm, và không có quân địch ở 5 ô đó trên cả hai bàn.\n\n" +
            "Tới lượt\n" +
            "Đánh một quân vào mỗi bàn có viền màu của bạn. Mỗi quân tạo ra một bàn mới ở bên phải.\n" +
            "Nhiều bàn cùng tới lượt thì đánh hết, không thì ai cũng bỏ mặc bàn mình đang thua.\n\n" +
            "Về quá khứ\n" +
            "Bấm vào một bàn cũ có khung trắng. Quân đó mở ra timeline mới, các quân có trước là bản chép, vẽ mảnh. Timeline cũ đứng chờ, đòn dọa ở đó cũng vậy.\n" +
            "Về bao nhiêu lần cũng được, nhưng chỉ về được bàn có sau lần nhảy trước của bạn. Các bàn khác là bàn cũ quá, hoặc không phải của bạn.\n" +
            "Bạn chỉ giữ một timeline của riêng mình. Mở cái mới thì cái trước trôi đi, cùng mọi thứ trên đó.\n\n" +
            "Thẻ\n" +
            "Mỗi quân tối đa một thẻ.\n" +
            "Mở rộng: bàn mới rộng thêm một vòng ô.\n" +
            "Xoay: bàn mới bị xoay hoặc lật, hàng nối sang timeline khác thay đổi theo.\n\n" +
            "Điều khiển\n" +
            (IsTouch
                ? "Chạm một ô để thấy quân của bạn ở đó, chạm lần nữa để đánh. Kéo một ngón để di chuyển, hai ngón để phóng to thu nhỏ.\n" +
                  "Soi đèn áp hai bàn lên nhau để thấy hàng nối. Đi lại lấy quân về."
                : "Kéo để di chuyển, cuộn để phóng to thu nhỏ, bấm chuột phải để huỷ. Giữ chuột phải rồi kéo để xoay góc nhìn.\n" +
                  "Phím S soi đèn: áp hai bàn lên nhau để thấy hàng nối. Phím Z lấy quân về.") + "\n\n" +
            "Điểm và Vượt ải\n" +
            "Đấu với máy, lượt đi hay thì được điểm: chặn một hàng, dọa thắng, về quá khứ. Bỏ lỡ nước thắng thì từ đó chỉ còn nước thắng là được điểm.\n" +
            "Vượt ải là gặp tám đối thủ, người sau mạnh hơn người trước, và điểm mua được đồ trong cửa hàng. Thua một ván là dừng.");
    }
}
