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
            MoveError.NotEnoughEnergy => NotEnough(state.JumpCost(move.Timeline, move.Board), state.Energy(GameState.MoverOf(move.Board))),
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

        static string NotEnough(int? cost, int energy) => Say($"Costs {cost} energy, you have {energy}.", $"Cần {cost} năng lượng, còn {energy}.");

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
            var (timeline, neighbour) = (Timeline(step.Stone.Timeline), Timeline(step.Stone.Timeline + (step.Side == Side.X ? -1 : 1)));
            var board = Say($"New board: timeline {timeline}, board {step.Stone.Board}", $"Bàn mới: timeline {timeline}, bàn {step.Stone.Board}");
            if (step.IsJump) board += Say($", next to timeline {neighbour}", $", kề timeline {neighbour}");
            var energy = Say($"Energy of {step.Side}: {before.Energy(step.Side)}, then {after.Energy(step.Side)}",
                $"Năng lượng {step.Side}: {before.Energy(step.Side)} còn {after.Energy(step.Side)}");
            if (after.Result == GameResult.Draw) return new[] { board, energy, Status(after) };
            var lines = new List<string>
            {
                board,
                energy,
                Say($"Next to move: {after.ToMove}", $"Đi tiếp: {after.ToMove}"),
                Say("Near wins", "Hàng sắp thành") + $": X {NearWins.Of(after, Side.X).Count}, O {NearWins.Of(after, Side.O).Count}",
            };
            var (x, o) = (NearWins.Waiting(after, Side.X).Count, NearWins.Waiting(after, Side.O).Count);
            if (x + o > 0) lines.Add(Say("On waiting boards", "Ở bàn đang chờ") + $": X {x}, O {o}");
            return lines;
        }

        /// <summary>On the label of a player.</summary>
        public static string JumpsLeft(int left) => left > 0
            ? Say($"Back in time: {left} left", $"Về quá khứ: còn {left} lần") : Say("Back in time: used", "Về quá khứ: đã dùng");

        static string OnlySoOften(int jumps) => jumps == 1 ? Say("You can go back in time once in a game.", "Mỗi ván chỉ được về quá khứ một lần.")
            : Say($"You can go back in time {jumps} times in a game.", $"Mỗi ván chỉ được về quá khứ {jumps} lần.");

        /// <summary>What a jump to this board costs, or null when it is not an old board of the side to move.</summary>
        public static string? Price(GameState state, int timeline, int board)
        {
            if (!(state.ToMove is Side side) || GameState.MoverOf(board) != side) return null;
            if (!(state.JumpCost(timeline, board) is int cost) || cost == 0) return null;
            if (state.JumpsLeft(side) == 0) return Say("already went back", "đã về quá khứ rồi");
            var energy = state.Energy(side);
            return cost <= energy ? Say($"{cost} energy", $"{cost} năng lượng") : Say($"costs {cost}, you have {energy}", $"cần {cost}, còn {energy}");
        }

        /// <summary>What there is to know about a board before clicking on it, or null for a board to play.</summary>
        public static string? Tip(GameState state, int timeline, int board)
        {
            if (!(state.ToMove is Side side) || state.JumpCost(timeline, board) == null) return null;
            if (IsWaiting(state, timeline, board)) return Say("waiting for NOW", "đang chờ");
            return GameState.MoverOf(board) == side ? Price(state, timeline, board) : Say($"only {side.Opponent()} can go back here", $"chỉ {side.Opponent()} về lại được bàn này");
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

        public static string Spent(int energy) => Say($"back, {energy} energy", $"về lại, tốn {energy}");

        /// <summary>How many boards the side to move still has to play, when it is more than one.</summary>
        public static string Todo(GameState state)
        {
            var count = state.PlayableTimelines.Count;
            return count > 1 ? Say($"{count} boards to play", $"Còn {count} bàn phải đánh") : "";
        }

        /// <param name="computer">The side that the computer plays, or null for two people.</param>
        public static string Status(GameState state, Side? computer = null)
        {
            if (state.Result == GameResult.Draw) return Say("Draw", "Hoà");
            if (state.ToMove is Side mover)
                return computer == null ? Say($"{mover} to move", $"{mover} tới lượt")
                    : mover == computer ? Say("The computer is thinking", "Máy đang nghĩ") : Say("Your turn", "Tới lượt bạn");
            var winner = state.Result == GameResult.XWins ? Side.X : Side.O;
            return computer == null ? Say($"{winner} wins", $"{winner} thắng")
                : winner == computer ? Say("The computer wins", "Máy thắng") : Say("You win", "Bạn thắng");
        }

        /// <summary>Who plays this side, or nothing when both are people.</summary>
        public static string Who(Side side, Side? computer) => computer == null ? "" : side == computer ? Say("Computer", "Máy") : Say("You", "Bạn");

        /// <summary>What a move of the computer did besides putting a stone on a board to play, or nothing.</summary>
        public static string OfComputer(GameState before, GameState after)
        {
            var (step, said) = (new Step(before, after), new List<string>());
            var energy = before.Energy(step.Side) - after.Energy(step.Side);
            if (step.IsJump)
            {
                // Why it went back, when that can be seen: the player learns the trick from it.
                var why = !Threats.MadeWith(after, step.Side) ? ""
                    : Say($", to threaten on timeline {Timeline(step.Stone.Timeline)}", $", để dọa thắng ở timeline {Timeline(step.Stone.Timeline)}");
                said.Add(Say($"The computer went back to board {step.Move.Board} of timeline {Timeline(step.Move.Timeline)}, for {energy} energy{why}.",
                    $"Máy về lại bàn {step.Move.Board} của timeline {Timeline(step.Move.Timeline)}, tốn {energy} năng lượng{why}."));
            }
            var card = after.ExpandCards(step.Side) < before.ExpandCards(step.Side) ? Card.Expand : step.Turn;
            if (card != Card.None)
                said.Add(Say($"{(step.IsJump ? "It" : "The computer")} played the card {Of(card)}.", $"Máy dùng thẻ {Of(card)}."));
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
                _ => Say("not 3 side by side on one sheet and 2 on the other.", "không phải 3 quân liền nhau ở tờ này rồi 2 quân ở tờ kia."),
            };
        }

        /// <summary>The name of a sheet on the light table.</summary>
        public static string Sheet(int timeline) => Say($"stones of timeline {Timeline(timeline)}", $"quân của timeline {Timeline(timeline)}");

        /// <summary>What to do in the lesson after this many stones.</summary>
        public static string OfLesson(int played, bool isPreview) => played switch
        {
            0 => Say("You are X, and 5 in a row wins. Put a stone on the marked cell.", "Bạn là X, 5 quân liền một hàng là thắng. Đánh vào ô được đánh dấu."),
            2 => Say("Every stone made a new board, and the old ones are all still there. Now the marked cell again.",
                "Mỗi quân tạo ra một bàn mới, các bàn cũ vẫn còn đó. Đánh tiếp vào ô được đánh dấu."),
            4 when isPreview => Say("Only a preview so far: your stone starts a new timeline, +1, for 1 energy. The thin stones are copies from the old one. Confirm it.",
                "Đây mới là xem trước: quân này mở ra timeline mới, +1, tốn 1 năng lượng. Quân mảnh là bản chép từ timeline cũ. Bấm Xác nhận."),
            4 => Say("Now the trick: go back in time. Click the marked cell on the old board 2.", "Giờ tới chiêu chính: về quá khứ. Bấm vào ô được đánh dấu trên bàn cũ số 2."),
            6 => Say("Two boards are NOW, and you play both. 3 on one timeline and 2 more in the same row on the other make five. Fill both cells.",
                "Có hai bàn ở cột Hiện tại, bạn đánh cả hai. 3 quân ở timeline này nối 2 quân cùng hàng ở timeline kia là đủ năm. Đánh vào cả hai ô."),
            7 => Say("Now the other board. Look: the row goes on from one board to the other.", "Giờ tới bàn kia. Để ý: hàng này đi tiếp từ bàn này sang bàn kia."),
            8 => Say("Five in a row over two timelines! That is why you go back: O had to watch both boards at once, and could not.",
                "Năm quân liền qua hai timeline! Về quá khứ là để làm việc này: O phải canh hai bàn cùng lúc, và không canh nổi."),
            _ => Say("O is playing.", "O đang đánh."),
        };

        public static string Title => "Caro 5D";
        public static string Energy => Say("Energy", "Năng lượng");
        public static string Subtitle => Say("Five in a row, across time and timelines", "Năm quân liền một hàng, xuyên thời gian và vũ trụ");
        public static string Learn => Say("Learn it (1 minute)", "Học chơi (1 phút)");
        public static string LessonHint => Say("Click the marked cell.", "Bấm vào ô được đánh dấu.");
        public static string Undo => Say("Undo", "Đi lại");
        public static string FirstGame => Say("First game (no cards)", "Ván đầu (không thẻ)");
        public static string FullGame => Say("Full game", "Đầy đủ");
        public static string TwoTimelines => Say("Start with two timelines", "Mở đầu bằng 2 timeline");
        public static string Play => Say("Play", "Chơi");
        public static string TwoPlayers => Say("Two players", "2 người");
        public static string AgainstComputer(Side player) => Say($"Computer, I play {player}", $"Đấu máy, tôi cầm {player}");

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
        public static string Everything => Say("Overview", "Toàn cảnh");
        public static string NextLook => Say("View", "Góc nhìn");
        public static string LightTable => Say("Light table", "Soi đèn");
        public static string NothingToLayOver => Say("The light table needs two timelines.", "Cần ít nhất hai timeline để soi.");
        public static string MarkNearWins => Say("Near wins", "Sắp thành");
        public static string ShowRules => Say("Rules", "Luật");
        public static string Sound => Say("Sound", "Âm thanh");
        public static string NewGame => Say("New game", "Ván mới");

        public static string PreviewTitle => Say("Preview", "Xem trước");
        public static string Confirm => Say("Confirm", "Xác nhận");
        public static string Cancel => Say("Cancel", "Huỷ");

        public static string RulesTitle => Say("Rules", "Luật");
        public static string Close => Say("Close", "Đóng");
        public static string LeaveGame => Say("Leave this game?", "Bỏ ván đang chơi?");
        public static string KeepPlaying => Say("Keep playing", "Chơi tiếp");
        public static string NotSaved => Say("This game could not be saved.", "Không lưu được ván này.");

        public static string Rules => Say(
            "You win with 5 stones in a row on one board. Or with 3 side by side on one timeline and the next 2 of the same row on the timeline beside it: " +
            "all 5 must be bold, and no enemy stone may be on those 5 cells of either board.\n\n" +
            "Every move makes a new board on the right. The boards along one line are a timeline. " +
            "A game begins with one board. Once somebody goes back in time there are more timelines, " +
            "and when several boards are due you play all of them in that turn. Otherwise everybody would leave the board alone where they are losing.\n\n" +
            "On your turn, play every board with a frame in your color, in the NOW column. Gray boards are waiting.\n\n" +
            "Back in time: click an old board of your own turn. Each player can go back once in a game. Each turn back costs 1 energy. " +
            "The stone starts a new timeline, and the old one stays as it is. Do it to start a row that ends on the other timeline. Threats do not go away, they only wait. " +
            "Energy does not come back.\n\n" +
            "Cards: take a card, click a cell, look at the preview, then confirm. At most one card per move.\n\n" +
            "Expand: the new board gets one more ring of cells. Your opponent can play on the new ring first.\n\n" +
            "Rotate: after your stone, the new board is rotated or flipped. Rows on that board stay the same, rows to other timelines change. " +
            "The axes x, y and z at the corner turn with the board. A flip turns z to the back: its dot becomes a cross.\n\n" +
            "Bold stones were played on their timeline. Thin ones were inherited from an older timeline: " +
            "they count for a row on one board, but not for a row over two timelines.\n\n" +
            (IsTouch
                ? "Tap a cell to see your stone there, and tap it again to play it. Drag with one finger to move, with two to zoom. " +
                  "Light table lays the latest boards of two timelines over each other, to see the rows between them. " +
                  "Undo takes your stone back until your opponent plays, and against the computer as often as you like. View changes the angle."
                : "S opens the light table: the latest boards of two timelines over each other, to see the rows between them. " +
                  "Z takes your stone back until your opponent plays, and against the computer as often as you like. Drag to move, scroll to zoom, right-click to cancel. " +
                  "Hold the right button and drag to turn the view. T goes back to the fixed views.") + "\n\n" +
            $"Points: against the computer a good turn pays. Stopping a row +{Scoring.Block}, a row that the next stone finishes +{Scoring.Threat}, " +
            $"two such rows that cannot both be stopped +{Scoring.DoubleThreat}, going back in time +{Scoring.BackInTime}, a card +{Scoring.Card}. " +
            $"A win pays {Scoring.Win}, a row over two timelines {Scoring.WinAcross}, and a fast win more. Pass up a win, and from then on only the win pays.\n\n" +
            "A run: eight opponents, each harder than the one before. A win turns the points into coins for the shop, " +
            "where things from the pencil case change the games that follow. Lose once, and the run is over.",

            "Thắng khi có 5 quân liền một hàng trên một bàn. Hoặc 3 quân liền nhau ở một timeline nối 2 quân tiếp theo của hàng đó ở timeline kề: " +
            "cả 5 phải là quân đậm, và không có quân địch nào nằm ở 5 ô đó trên cả hai bàn.\n\n" +
            "Mỗi nước đi tạo ra một bàn mới ở bên phải. Các bàn trên cùng một dải là một timeline. " +
            "Ván đấu mở đầu bằng một bàn. Khi có người nhảy về quá khứ thì có thêm timeline, " +
            "và nhiều bàn cùng tới lượt thì phải đánh hết trong lượt đó. Nếu không, ai cũng sẽ bỏ mặc bàn mình đang thua.\n\n" +
            "Tới lượt, đánh vào mọi bàn có viền màu của bạn, ở cột Hiện tại. Bàn xám đang chờ.\n\n" +
            "Nhảy về quá khứ: bấm vào một bàn cũ của lượt mình. Mỗi người chỉ được về một lần mỗi ván. Lùi 1 lượt tốn 1 năng lượng. " +
            "Quân đó mở ra một timeline mới, timeline cũ giữ nguyên. Làm vậy để mở một hàng nối sang timeline kia. Đòn của đối thủ không mất, chỉ phải chờ. " +
            "Năng lượng không hồi.\n\n" +
            "Dùng thẻ: bấm thẻ, bấm ô, xem trước rồi xác nhận. Mỗi nước tối đa một thẻ.\n\n" +
            "Thẻ mở rộng: bàn mới rộng thêm một vòng ô. Đối thủ được đánh vào vòng mới trước.\n\n" +
            "Thẻ xoay: đánh xong thì xoay hoặc lật bàn mới. Hàng trên bàn đó không đổi, hàng nối sang timeline khác thì đổi. " +
            "Trục x, y, z ở góc bàn xoay theo bàn. Lật bàn thì z quay ra sau: dấu chấm thành dấu chéo.\n\n" +
            "Quân đậm được đánh ngay trên timeline đó. Quân mảnh là quân có sẵn từ timeline cũ: " +
            "tính cho hàng trên một bàn, không tính cho hàng nối hai timeline.\n\n" +
            (IsTouch
                ? "Chạm một ô để thấy quân của bạn ở đó, chạm lần nữa để đánh. Kéo một ngón để di chuyển, hai ngón để phóng to thu nhỏ. " +
                  "Soi đèn áp bàn mới nhất của hai timeline kề nhau để thấy hàng nối. " +
                  "Đi lại lấy quân về, tới khi đối thủ đánh. Đấu với máy thì đi lại bao nhiêu nước cũng được. Góc nhìn để đổi góc."
                : "Phím S soi đèn: áp bàn mới nhất của hai timeline kề nhau để thấy hàng nối. " +
                  "Phím Z đi lại, tới khi đối thủ đánh. Đấu với máy thì đi lại bao nhiêu nước cũng được. Kéo để di chuyển, cuộn để phóng to thu nhỏ, bấm chuột phải để huỷ. " +
                  "Giữ chuột phải rồi kéo để xoay góc nhìn, phím T về góc có sẵn.") + "\n\n" +
            $"Điểm: khi đấu với máy, lượt đi hay thì được điểm. Chặn một hàng +{Scoring.Block}, tạo hàng chỉ thiếu một quân +{Scoring.Threat}, " +
            $"hai hàng như vậy mà đối thủ không chặn được cả hai +{Scoring.DoubleThreat}, nhảy về quá khứ +{Scoring.BackInTime}, dùng thẻ +{Scoring.Card}. " +
            $"Thắng được {Scoring.Win}, thắng bằng hàng nối hai timeline được {Scoring.WinAcross}, thắng nhanh được thêm. " +
            "Bỏ lỡ nước thắng thì từ đó chỉ còn nước thắng là được điểm.\n\n" +
            "Vượt ải: tám đối thủ, người sau mạnh hơn người trước. Thắng thì điểm thành xu để tiêu trong cửa hàng, " +
            "nơi những món trong hộp bút làm các ván sau khác đi. Thua một ván là dừng.");
    }
}
