# Caro 5D bước 1a: Bộ luật. Kế hoạch thực hiện

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Bộ luật Caro 5D bằng C# thuần, chạy và kiểm thử được mà không mở Unity, có lưu và chạy lại ván.

**Architecture:** `GameState` không bao giờ bị sửa. `TryApply(Move)` trả về trạng thái mới, hoặc một `MoveError` cùng trạng thái cũ. Quân bị xoay được đổi toạ độ ngay lúc sinh bàn, nên phần tìm hàng thắng chỉ so ô có cùng `(x, y)`. Ván lưu thành thiết lập ban đầu cộng danh sách nước đi.

**Tech Stack:** C# 9, netstandard2.1 cho bộ luật, net8.0 và NUnit cho kiểm thử, .NET SDK 8.0.318 đi kèm Unity 6000.6.3f1.

**Spec:** `docs/superpowers/specs/2026-12-24-caro-5d-design.md`. Mục 3.11 là chuẩn cho luật, mục 7 là danh sách kiểm thử.

**Không thuộc bước này:** máy đánh và máy dò nước thắng (1b); giao diện, tô sáng hàng sắp thành, xem trước, giải thích vì sao hàng chưa tính (1c).

## Global Constraints

- Bộ luật không tham chiếu UnityEngine và không dùng package nào.
- Bộ luật chỉ dùng tính năng Unity 6000.6 biên dịch được: C# 9, không `record`, không `init`.
- Bàn đầu 7x7 (`r = 3`), tối đa 11x11 (`r = 5`). Mặc định mỗi bên 6 năng lượng, 1 thẻ mở rộng, 1 thẻ xoay.
- x tăng sang phải, y tăng xuống dưới, ô (0,0) ở tâm.
- Tên trong code bằng tiếng Anh, namespace `Caro5D.Rules`.
- Mọi lệnh dotnet chạy qua `rules/dotnet.sh`.
- Commit chỉ ở máy, không push. Cuối mỗi commit có dòng `Co-Authored-By: Claude Opus 5.6 <noreply@anthropic.com>`.

## Review Focus

1. File lưu bị sửa tay hoặc hỏng: `GameRecord.Read` báo `FormatException` có số dòng, không trả về ván dở dang (Task 5).
2. File lưu có xuống dòng kiểu Windows hoặc dòng trống ở cuối: vẫn đọc được như thường (Task 5).
3. Giao diện thử một nước để xem trước rồi bỏ: trạng thái cũ không đổi một ô nào (Task 2 và 4).
4. Nước đi có số vô lý, kể cả `int.MinValue`: trả về lỗi, không ném exception (Task 2).
5. Bấm đánh tiếp sau khi ván đã xong: trả về `GameOver` (Task 3).

## Cấu trúc file

```
.gitignore                         artifacts/
rules/dotnet.sh                    gọi .NET SDK đi kèm Unity, tắt telemetry
rules/Directory.Build.props        thiết lập chung, gom file build vào rules/artifacts
rules/Caro5D.Rules/
  Geometry.cs                      Side, Cell, Card, phép xoay
  Board.cs                         Stone, Board
  Timeline.cs                      Timeline
  Move.cs                          Move, dạng chữ của nước đi
  GameSetup.cs                     PlayerSetup, GameSetup
  GameState.cs                     GameState, MoveResult, MoveError, GameResult
  LineFinder.cs                    Line, LineCell, LineFinder
  GameRecord.cs                    lưu và chạy lại ván
rules/Caro5D.Rules.Tests/          mỗi task một file kiểm thử, cộng TestGame.cs
```

Các ván mẫu trong kế hoạch đã chạy qua một bản luật nháp độc lập và cho đúng kết quả ghi ở đây.

---

### Task 1: Dự án, toạ độ, phép xoay và bàn cờ

**Files:**
- Create: `.gitignore`, `rules/dotnet.sh`, `rules/Directory.Build.props`
- Create: `rules/Caro5D.Rules/Caro5D.Rules.csproj`, `Geometry.cs`, `Board.cs`
- Test: `rules/Caro5D.Rules.Tests/Caro5D.Rules.Tests.csproj`, `GeometryTests.cs`, `BoardTests.cs`

**Interfaces:**
- Produces:

```csharp
public enum Side { X, O }
public static class Sides { public static Side Opponent(this Side side); }
public readonly struct Cell : IEquatable<Cell> { public int X { get; } public int Y { get; } public Cell(int x, int y); }
public enum Card { None, Expand, Rotate90, Rotate180, Rotate270, FlipHorizontal, FlipVertical, FlipMainDiagonal, FlipAntiDiagonal }
public static class Cards {
    public static bool IsRotation(this Card card);
    public static Cell Rotate(this Card card, Cell cell);   // ArgumentOutOfRangeException for None and Expand
}
public readonly struct Stone : IEquatable<Stone> { public Side Side { get; } public int Timeline { get; } public Stone(Side side, int timeline); }
public sealed class Board {
    public static Board Empty(int radius);
    public int Radius { get; }
    public int Number { get; }                              // number of stones
    public bool IsFull { get; }
    public bool Contains(Cell cell);                        // inside the edge
    public Stone? this[Cell cell] { get; }                  // null when empty or outside
    public IEnumerable<KeyValuePair<Cell, Stone>> Stones { get; }   // by Y, then X
    public Board Place(Cell cell, Stone stone, bool expand);        // ArgumentException when occupied or outside
    public Board Rotate(Card card);
}
```

Một enum `Card` duy nhất, nên một nước đi không thể mang hai thẻ.

- [ ] **Step 1: Tạo repo và dự án**

`git init` ở `/Users/tphuc/coding/carro`. `.gitignore` có `artifacts/` và `.DS_Store`. `rules/dotnet.sh` (chmod +x):

```sh
#!/bin/sh
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
exec "/Applications/Unity/Hub/Editor/6000.6.3f1/Unity.app/Contents/Resources/Scripting/DotNetSdk/dotnet" "$@"
```

`Directory.Build.props`: `UseArtifactsOutput=true`, `LangVersion=9.0`, `Nullable=enable`, `TreatWarningsAsErrors=true`. Bộ luật dùng `netstandard2.1`. Dự án kiểm thử dùng `net8.0`, `Microsoft.NET.Test.Sdk` 17.12.0, `NUnit` 4.3.2, `NUnit3TestAdapter` 4.6.0. Bộ phiên bản này đã chạy thử được trên máy.

- [ ] **Step 2: Viết kiểm thử chưa qua**

```csharp
[TestCase(Card.Rotate90, -2, 1)]
[TestCase(Card.Rotate180, -1, -2)]
[TestCase(Card.Rotate270, 2, -1)]
[TestCase(Card.FlipHorizontal, -1, 2)]
[TestCase(Card.FlipVertical, 1, -2)]
[TestCase(Card.FlipMainDiagonal, 2, 1)]
[TestCase(Card.FlipAntiDiagonal, -2, -1)]
public void Rotate_MapsOneTwo(Card card, int x, int y) =>
    Assert.That(card.Rotate(new Cell(1, 2)), Is.EqualTo(new Cell(x, y)));

[Test] public void Rotate_KeepsEveryFiveCellLine([Values(3, 4, 5)] int radius)
// for each of the 7 rotations: the set of all 5-cell lines on the board (4 directions), each line as an
// unordered cell set, equals the same set after rotating every cell

[Test] public void Place_ReturnsNewBoardAndKeepsOld() {
    var empty = Board.Empty(3);
    var next = empty.Place(new Cell(1, 0), new Stone(Side.X, 0), expand: false);
    Assert.That(empty.Number, Is.EqualTo(0));
    Assert.That(next.Number, Is.EqualTo(1));
    Assert.That(next[new Cell(1, 0)], Is.EqualTo(new Stone(Side.X, 0)));
}
[Test] public void Place_WithExpand_AddsOneRingAndKeepsCells()      // radius 3 -> 4, stone still at (1,0), Contains((4,-4)) true
[Test] public void Place_RejectsOccupiedAndOutside()                 // ArgumentException for (1,0) twice and for (4,0) on radius 3
[Test] public void IsFull_At49StonesOnRadius3()                      // false at 48, true at 49
[Test] public void Rotate_MovesStonesAndKeepsOwnerAndTimeline()      // X/timeline 2 at (1,0) -> Rotate90 -> X/timeline 2 at (0,1), (1,0) empty
```

- [ ] **Step 3: Chạy để thấy chưa qua**

Run: `rules/dotnet.sh test rules/Caro5D.Rules.Tests`
Expected: FAIL, lỗi biên dịch vì chưa có `Cell`, `Card`, `Board`.

- [ ] **Step 4: Viết `Geometry.cs` và `Board.cs`** theo Interfaces. Công thức xoay lấy nguyên từ mục 3.11.

- [ ] **Step 5: Chạy lại**

Run: `rules/dotnet.sh test rules/Caro5D.Rules.Tests`
Expected: PASS toàn bộ.

- [ ] **Step 6: Commit** `feat: add rules project with cells, rotations and boards`, gồm cả `docs/`.

---

### Task 2: Lượt đi, đánh quân và nhảy về quá khứ

**Files:**
- Create: `rules/Caro5D.Rules/Timeline.cs`, `Move.cs`, `GameSetup.cs`, `GameState.cs`
- Test: `rules/Caro5D.Rules.Tests/TestGame.cs`, `TurnTests.cs`, `JumpTests.cs`, `MoveTests.cs`

**Interfaces:**
- Consumes: mọi kiểu của Task 1.
- Produces:

```csharp
public sealed class Timeline {
    public int Id { get; }
    public int FirstNumber { get; }                 // a timeline made by jumping to board 4 starts at board 5
    public IReadOnlyList<Board> Boards { get; }
    public Board Latest { get; }
    public bool IsOpen { get; }                     // !Latest.IsFull
    public Board? BoardAt(int number);
}
public sealed class Move {                          // a jump when Board is older than the latest board of Timeline
    public int Timeline { get; } public int Board { get; } public Cell Cell { get; } public Card Card { get; }
    public Move(int timeline, int board, Cell cell, Card card = Card.None);
    public static Move Parse(string text);          // FormatException
    public override string ToString();              // "0 4 -2 0" or "0 4 -2 0 rot90"
}
public sealed class PlayerSetup { public int Energy { get; } public int ExpandCards { get; } public int RotateCards { get; }
    public PlayerSetup(int energy, int expandCards, int rotateCards); }   // energy 0..99, cards 0..1, else ArgumentOutOfRangeException
public sealed class GameSetup { public PlayerSetup X { get; } public PlayerSetup O { get; }
    public GameSetup(PlayerSetup x, PlayerSetup o); public static GameSetup Default { get; } }   // 6, 1, 1 each
public enum GameResult { InProgress, XWins, OWins, Draw }
public enum MoveError { None, GameOver, NoSuchTimeline, NoSuchBoard, OpponentsBoard, BoardWaiting,
    CellOutside, CellOccupied, CellAlreadyPlayed, NotEnoughEnergy }       // checked in this order; Task 4 appends more
public readonly struct MoveResult { public MoveError Error { get; } public GameState State { get; } }  // the same old instance on error
public sealed class GameState {
    public static GameState Start(GameSetup setup);
    public GameSetup Setup { get; }
    public IReadOnlyList<Timeline> Timelines { get; }        // by Id, lowest first
    public int? PresentNumber { get; }                       // "m" in the spec; null when no timeline is open
    public Side? ToMove { get; }                             // null when the game is over
    public IReadOnlyList<int> PlayableTimelines { get; }     // empty when the game is over
    public GameResult Result { get; }
    public IReadOnlyList<Move> History { get; }
    public int Energy(Side side); public int ExpandCards(Side side); public int RotateCards(Side side);
    public MoveResult TryApply(Move move);
}
```

Mã thẻ trong dạng chữ: `expand`, `rot90`, `rot180`, `rot270`, `fliph`, `flipv`, `flipd` (đường chéo chính), `flipa` (đường chéo phụ). `Move.Parse` từ chối thừa hoặc thiếu phần, kể cả hai thẻ.

Mỗi timeline phải nhớ các ô đã được đánh từ từng bàn, theo toạ độ lúc đánh, gồm cả quân của nước nhảy. `CellAlreadyPlayed` dùng danh sách này. Không suy ra từ bàn kế tiếp, vì bàn đó có thể đã bị xoay.

- [ ] **Step 1: Viết `TestGame.cs`**

```csharp
static class TestGame {
    public static readonly string[] Ten = { "0 0 0 0", "0 1 0 1", "0 2 1 0", "0 3 1 1", "0 4 -1 1",
        "0 5 -1 0", "0 6 2 2", "0 7 2 -2", "0 8 -3 3", "0 9 -3 -3" };
    public static GameState Play(params string[] moves) => Play(GameState.Start(GameSetup.Default), moves);
    public static GameState Play(GameState from, params string[] moves);   // Assert Error == None after every move
    public static MoveError Try(GameState state, string move) => state.TryApply(Move.Parse(move)).Error;
    public static string Dump(GameState state);   // full text of all timelines, boards, radii, stones, energy, cards, result
}
```

- [ ] **Step 2: Viết kiểm thử chưa qua**

```csharp
// TurnTests
[Test] public void Start_IsOneEmptySevenBySevenBoardWithXToMove()   // ids [0], radius 3, ToMove X, energy 6/6, cards 1/1
[TestCase("0 3 3 0", MoveError.OpponentsBoard)]
[TestCase("0 4 -1 1", MoveError.CellAlreadyPlayed)]
[TestCase("0 4 0 0", MoveError.CellOccupied)]
[TestCase("0 4 4 0", MoveError.CellOutside)]
[TestCase("0 11 3 0", MoveError.NoSuchBoard)]
[TestCase("0 -1 3 0", MoveError.NoSuchBoard)]
[TestCase("5 0 0 0", MoveError.NoSuchTimeline)]
[TestCase("0 10 0 0", MoveError.CellOccupied)]
public void IllegalMove_ReturnsErrorAndSameState(string move, MoveError expected) {
    var state = TestGame.Play(TestGame.Ten);
    var result = state.TryApply(Move.Parse(move));
    Assert.That(result.Error, Is.EqualTo(expected));
    Assert.That(result.State, Is.SameAs(state));
}
[Test] public void ExtremeNumbers_ReturnErrorsInsteadOfThrowing()
// on Start: cell (int.MinValue, 0) and (0, int.MaxValue) -> CellOutside; board int.MinValue -> NoSuchBoard; timeline int.MaxValue -> NoSuchTimeline
[Test] public void TiedBoards_SamePlayerMustPlayAllOfThem() {
    var s = TestGame.Play(TestGame.Play(TestGame.Ten), "0 4 3 0", "1 5 3 1", "1 6 3 3", "1 7 3 -3", "1 8 -3 1", "1 9 -3 0");
    Assert.That(s.ToMove, Is.EqualTo(Side.X));
    Assert.That(s.PlayableTimelines, Is.EqualTo(new[] { 0, 1 }));
    s = TestGame.Play(s, "0 10 3 0");
    Assert.That(s.ToMove, Is.EqualTo(Side.X));
    Assert.That(s.PlayableTimelines, Is.EqualTo(new[] { 1 }));
    s = TestGame.Play(s, "1 10 0 3");
    Assert.That(s.ToMove, Is.EqualTo(Side.O));
    Assert.That(s.PlayableTimelines, Is.EqualTo(new[] { 0, 1 }));
}

// JumpTests
[Test] public void Jump_CreatesTimelineAndKeepsOldOne()
// Ten + "0 4 3 0": ids [0, 1]; timeline 1 FirstNumber 5; timeline 0 latest still 10; X energy 3; ToMove O; playable [1];
// on timeline 1 the stone at (3,0) has Timeline 1, the inherited stone at (0,0) has Timeline 0
[Test] public void OJump_GoesBelow_AndOddDistanceRoundsUp()
// first 9 moves of Ten + "0 5 3 3": ids [-1, 0], O energy 4, ToMove X;
// then "0 6 3 0" (board 9 back to 6): X energy 4, ids [-1, 0, 1], ToMove still X, playable [-1]
[Test] public void AfterJump_OldTimelineWaits()
// Ten + "0 4 3 0" + "1 5 3 1": "0 10 3 0" -> BoardWaiting; "0 4 3 0" -> CellAlreadyPlayed; "1 4 3 3" -> NoSuchBoard
[Test] public void Jump_NeedsEnoughEnergy()     // X setup (2,1,1), Ten: "0 4 3 0" -> NotEnoughEnergy
[Test] public void TryApply_LeavesOldStateUntouched()   // Dump(Ten state) identical before and after applying "0 4 3 0" and "0 10 3 0" to it

// MoveTests
[TestCase("0 4 -2 0")] [TestCase("-1 12 3 -3 expand")] [TestCase("1 5 0 0 flipa")]   // Parse(text).ToString() == text
[TestCase("")] [TestCase("0 0 0")] [TestCase("0 0 0 x")] [TestCase("0 0 0 0 spin")] [TestCase("0 0 0 0 expand rot90")]   // FormatException
```

- [ ] **Step 3: Chạy để thấy chưa qua**

Run: `rules/dotnet.sh test rules/Caro5D.Rules.Tests`
Expected: FAIL, lỗi biên dịch vì chưa có `GameState`.

- [ ] **Step 4: Viết bốn file** theo Interfaces và mục 3.3, 3.5, 3.11. Ở task này `TryApply` bỏ qua `Card`, và `Result` luôn là `InProgress`. Đọc và ghi số bằng `CultureInfo.InvariantCulture`.

- [ ] **Step 5: Chạy lại**. Expected: PASS toàn bộ.

- [ ] **Step 6: Commit** `feat: add turn order, placing and jumping to past boards`

---

### Task 3: Thắng và hoà

**Files:**
- Create: `rules/Caro5D.Rules/LineFinder.cs`
- Modify: `rules/Caro5D.Rules/GameState.cs`
- Test: `rules/Caro5D.Rules.Tests/WinTests.cs`

**Interfaces:**
- Consumes: `Timeline`, `Board`, `GameState`, `TestGame`.
- Produces:

```csharp
public readonly struct LineCell { public int Timeline { get; } public Cell Cell { get; } }
public sealed class Line { public Side Side { get; } public IReadOnlyList<LineCell> Cells { get; } public bool IsCross { get; } }
public static class LineFinder { public static Line? Find(IReadOnlyList<Timeline> timelines, Side side); }  // latest boards only
// GameState gains:
public Line? WinningLine { get; }
```

Hàng một bàn trả về đủ mọi quân liên tiếp, có thể hơn 5. Hàng xuyên bàn luôn trả về đúng 5 ô, xếp theo thứ tự trên hàng.

- [ ] **Step 1: Viết kiểm thử chưa qua: hàng một bàn**

```csharp
static readonly string[] Four = { "0 0 -2 0", "0 1 -3 3", "0 2 -1 0", "0 3 -1 3", "0 4 0 0", "0 5 1 3", "0 6 1 0", "0 7 3 3" };
[Test] public void FiveInARow_Wins()
// Four + "0 8 2 0": XWins, ToMove null, PlayableTimelines empty, IsCross false, cells (-2,0)..(2,0) on timeline 0; then "0 9 0 -3" -> GameOver
[Test] public void SixInARow_WinsWithAllSixCells()
// "0 0 -3 0","0 1 -3 3","0 2 -2 0","0 3 -1 3","0 4 -1 0","0 5 1 3","0 6 1 0","0 7 3 3","0 8 2 0","0 9 -3 -3","0 10 0 0"
[Test] public void FiveBlockedAtBothEnds_StillWins()
// "0 0 -2 0","0 1 -3 0","0 2 -1 0","0 3 3 0","0 4 0 0","0 5 1 3","0 6 1 0","0 7 3 3","0 8 2 0"
[Test] public void JumpBackToMissedWin_WinsWithInheritedStones()
// Four + "0 8 0 -3","0 9 2 0", then "0 8 2 0": XWins on timeline 1, IsCross false, X energy 5
[Test] public void JumpBackAfterBlockedFour_DoesNotWin()
// "0 0 -3 0","0 1 -3 3","0 2 -2 0","0 3 -1 3","0 4 -1 0","0 5 1 3","0 6 0 0","0 7 1 0", then "0 6 1 0": InProgress
```

- [ ] **Step 2: Viết kiểm thử chưa qua: hàng xuyên bàn**

Hàm dựng ván: `baseIndexes` là các ô X đánh trên timeline 0, `newIndexes` là các ô X đánh trên timeline 1. Ô thứ i của hàng là `((i-2)*dx, (i-2)*dy)`.

```csharp
static readonly string[] Filler = { "-3 -3", "3 -3", "3 3", "-3 3", "-3 0", "3 0" };
static GameState CrossGame(int dx, int dy, int[] baseIndexes, int[] newIndexes) {
    string At(int i) => $"{(i - 2) * dx} {(i - 2) * dy}";
    var moves = new List<string>();
    for (var k = 0; k < baseIndexes.Length; k++) {
        moves.Add($"0 {2 * k} {At(baseIndexes[k])}");
        moves.Add($"0 {2 * k + 1} {Filler[k]}");
    }
    moves.Add($"0 0 {At(newIndexes[0])}");
    for (var k = 1; k < newIndexes.Length; k++) {
        moves.Add($"1 {2 * k - 1} {Filler[k - 1]}");
        moves.Add($"1 {2 * k} {At(newIndexes[k])}");
    }
    return TestGame.Play(moves.ToArray());
}
```

Chạy mọi trường hợp dưới đây với cả bốn hướng `(1,0)`, `(0,1)`, `(1,1)`, `(1,-1)`:

| baseIndexes | newIndexes | Kết quả |
|---|---|---|
| 0,1,2 | 3,4 | `XWins`, `IsCross`, 5 ô đúng timeline |
| 2,3,4 | 0,1 | `XWins`, `IsCross` |
| 0,1 | 2,3,4 | `XWins`, `IsCross` |
| 3,4 | 0,1,2 | `XWins`, `IsCross` |
| 0,1,2,3 | 4 | `InProgress` (4+1) |
| 1,2,3,4 | 0 | `InProgress` (1+4) |
| 0,2,4 | 1,3 | `InProgress` (xen kẽ) |
| 0,1,3 | 2,4 | `InProgress` (xen kẽ) |

```csharp
// Three = "0 0 -2 0","0 1 -3 -3","0 2 -1 0","0 3 3 -3","0 4 0 0"
[Test] public void InheritedStone_DoesNotCount()
// "0 0 1 0","0 1 -3 -3","0 2 -2 0","0 3 3 -3","0 4 -1 0","0 5 3 3","0 6 0 0","0 7 -3 3","0 2 2 0": InProgress
[Test] public void TimelinesTwoApart_DoNotConnect()
// Three + "0 5 3 3","0 0 0 3","1 1 -3 -3","0 0 1 0","2 1 -3 -3","2 2 2 0": InProgress, ids [0, 1, 2]
[Test] public void EnemyOnFirstBoard_Blocks()    // Three + "0 5 2 0","0 0 1 0","1 1 -3 -3","1 2 2 0": InProgress
[Test] public void EnemyOnSecondBoard_Blocks()   // Three + "0 5 3 3","0 0 1 0","1 1 0 0","1 2 2 0": InProgress
[TestCase("0 0", GameResult.InProgress)]         // inherited O stone at (0,0) blocks
[TestCase("3 3", GameResult.XWins)]              // same game with the O stone out of the way
public void InheritedEnemy_Blocks(string oCell, GameResult expected)
// Three + $"0 1 {oCell}","-1 2 0 3","-1 3 0 -3","-1 2 1 0","1 3 -3 3","1 4 2 0"
[Test] public void TwoBoardsInARow_IsNotAForcedWin()
// "0 0 0 0","0 1 0 1","0 2 1 0","0 3 1 1","0 2 -2 0","1 3 -1 0","1 4 -3 0","0 4 -1 0": InProgress, ToMove O
```

- [ ] **Step 3: Viết kiểm thử chưa qua: hoà**

```csharp
// X owns cell (x, y) when (x + 3 + 2 * (y + 3) + 3) % 4 < 2: 25 cells for X, 24 for O, no five in a row.
// Both sides take their cells by y, then x.
internal static string[] FullBoardMoves()       // 49 moves on timeline 0; Task 4 reuses it
[Test] public void FullBoard_IsDrawEvenWithEnergyLeft()   // Draw, ToMove null, PresentNumber null, energy 6/6
```

- [ ] **Step 4: Chạy để thấy chưa qua**. Expected: FAIL, lỗi biên dịch vì chưa có `WinningLine`.

- [ ] **Step 5: Viết `LineFinder.cs`, nối vào `TryApply`**

Sau khi đặt quân, gọi `Find` cho bên vừa đi. Có hàng thì ván kết thúc. Không có, và không còn timeline mở, thì hoà. Xét cả hai thứ tự (A, B) và (B, A) với `k` bằng 2 và 3, đúng mục 3.11.

- [ ] **Step 6: Chạy lại**. Expected: PASS toàn bộ.

- [ ] **Step 7: Commit** `feat: detect single-board and cross-timeline wins and draws`

---

### Task 4: Thẻ mở rộng và thẻ xoay

**Files:**
- Modify: `rules/Caro5D.Rules/GameState.cs`
- Test: `rules/Caro5D.Rules.Tests/CardTests.cs`

**Interfaces:**
- Consumes: `Board.Place(..., expand)`, `Board.Rotate`, `LineFinder.Find`, `WinTests.FullBoardMoves()`.
- Produces: `MoveError` thêm ở cuối, kiểm tra theo thứ tự này: `NoCardLeft`, `RotationMakesLine`, `RotationKeepsTurn`.

- [ ] **Step 1: Viết kiểm thử chưa qua: mở rộng**

```csharp
[Test] public void Expand_GrowsNewBoardOnly_AndOpponentReachesRingFirst()
// "0 0 0 0","0 1 0 1": "0 2 4 0 expand" -> CellOutside; play "0 2 1 0 expand": board radii 3,3,3,4, X has 0 expand cards, ToMove O;
// "0 3 4 0" is legal; after it "0 4 -4 0 expand" -> NoCardLeft
[Test] public void ExpandOnJump_KeepsOldTimelineSize_AndLinesStillMatch()
// "0 0 0 0","0 1 -3 -3","0 2 1 0","0 3 3 -3","0 4 2 0","0 5 3 3","0 0 3 0 expand": radii timeline 0 = 3, timeline 1 = 4;
// + "1 1 -3 -3","1 2 4 0": XWins, IsCross
[Test] public void WaitingBoard_StaysWaitingAfterExpand()
// TiedBoards position of Task 2 (both at 10), then "0 10 3 0 expand": ToMove X, playable [1]; "0 11 4 0" -> OpponentsBoard
[Test] public void ClosedTimeline_IsSkippedButItsPastCanBeReached()
// first 48 FullBoardMoves, then "0 46 1 3 expand","1 47 4 4","0 48 3 3": timeline 0 closed, playable [1];
// + "1 48 -4 4": both at 49, ToMove O, playable [1]; + "1 49 4 -4": ToMove X; + "0 44 0 3": legal, X energy 2, ids [0, 1, 2]
```

- [ ] **Step 2: Viết kiểm thử chưa qua: xoay**

```csharp
[Test] public void Rotate_TurnsNewBoard_AndPastKeepsOldDirection()
// "0 0 1 0 rot90","0 1 3 3": board 1 has X at (0,1), nothing at (1,0); X has 0 rotate cards; "0 2 2 0 rot180" -> NoCardLeft;
// "0 0 1 0" -> CellAlreadyPlayed; "0 0 0 1" is legal
[Test] public void RotateOnJump_TurnsOnlyNewTimeline()
// "0 0 1 0","0 1 0 3","0 2 2 0","0 3 1 3","0 2 3 0 rot90": timeline 1 board 3 = X/0 (0,1), O/0 (-3,0), X/1 (0,3); timeline 0 board 2 unchanged
// Three6 = "0 0 -2 0","0 1 -3 -3","0 2 -1 0","0 3 3 -3","0 4 0 0","0 5 3 3","0 0 0 -2","1 1 -3 -3"
[TestCase("1 2 0 -1 rot90", MoveError.RotationMakesLine)]
[TestCase("1 2 0 -1 rot180", MoveError.None)]
[TestCase("1 2 0 -1", MoveError.None)]
public void Rotation_MayNotCompleteOwnLine(string move, MoveError expected)          // from Three6
[Test] public void Rotation_MayPrepareLine()
// "0 0 -2 0","0 1 -3 -3","0 2 -1 0","0 3 3 -3","0 0 0 -2","1 1 -3 -3","1 2 0 -1 rot90": legal, ToMove O, X/1 stones at (1,0) and (2,0)
[TestCase("1 4 -3 1 rot90", MoveError.RotationMakesLine)]
[TestCase("1 4 -3 1 rot180", MoveError.None)]
public void Rotation_MayNotCompleteOpponentLine(string move, MoveError expected)
// from "0 0 -3 -3","0 1 -2 0","0 2 3 -3","0 3 -1 0","0 4 3 3","0 5 0 0","0 0 -3 3","1 1 0 -2","1 2 3 3","1 3 0 -1"
[Test] public void Rotation_MustHandTurnOver()
// "0 0 0 0","0 1 0 1","0 2 1 0","0 3 1 1","0 2 3 3","1 3 -3 3": "0 4 -3 -3 rot90" -> RotationKeepsTurn;
// after "0 4 -3 -3", "1 4 -3 -3 rot90" is legal
[Test] public void RejectedRotation_ChangesNothing()
// Three6, "1 2 0 -1 rot90": State is the same instance, Dump unchanged, X still has 1 rotate card
```

- [ ] **Step 3: Chạy để thấy chưa qua**. Expected: FAIL ở `CardTests`, vì `TryApply` đang bỏ qua `Card`.

- [ ] **Step 4: Thêm thẻ vào `TryApply`** đúng "Thứ tự xử lý một nước đi" ở mục 3.11: đặt quân và mở rộng, kiểm tra thắng, rồi mới xoay. Sau khi xoay, `Find` cho cả hai bên. Nước đã thắng thì ván kết thúc ngay, không xét điều kiện xoay.

- [ ] **Step 5: Chạy lại**. Expected: PASS toàn bộ.

- [ ] **Step 6: Commit** `feat: add expand and rotate cards`

---

### Task 5: Lưu và chạy lại ván

**Files:**
- Create: `rules/Caro5D.Rules/GameRecord.cs`
- Test: `rules/Caro5D.Rules.Tests/GameRecordTests.cs`

**Interfaces:**
- Consumes: `GameState.Setup`, `GameState.History`, `Move.Parse`, `Move.ToString`.
- Produces:

```csharp
public static class GameRecord {
    public static string Write(GameState state);
    public static GameState Read(string text);   // FormatException, message starts with "Line N: "
}
```

Định dạng, xuống dòng bằng `\n`, mỗi dòng nước đi là `Move.ToString()`:

```
caro5d 1
X 6 1 1
O 6 1 1
0 0 1 0 rot90
0 1 3 3
end
```

Dòng cuối `end` được thêm sau lần đọc lại code: thiếu nó, file bị cắt cụt có thể đọc thành một ván khác.

Dòng `X` và `O` là năng lượng, số thẻ mở rộng, số thẻ xoay lúc bắt đầu.

- [ ] **Step 1: Viết kiểm thử chưa qua**

```csharp
[Test] public void Write_ProducesExactText()     // Play("0 0 1 0 rot90", "0 1 3 3") -> the six lines above, each ending in "\n"
[Test] public void ReadOfWrite_GivesSameGame()
// for: Start with setup X(3,0,1) O(9,1,0); Ten + jump; the expand-on-jump win of Task 4; a rotate-on-jump game: Dump equal
[Test] public void Read_AcceptsWindowsLineEndingsAndTrailingBlankLines()
[TestCase("", 1)]
[TestCase("caro5d 2\nX 6 1 1\nO 6 1 1\n", 1)]
[TestCase("caro5d 1\nX 6 1 1\n", 3)]
[TestCase("caro5d 1\nX 6 2 1\nO 6 1 1\n", 2)]
[TestCase("caro5d 1\nX 6 1 1\nO 6 1 1\n0 0 0 zero\n", 4)]
[TestCase("caro5d 1\nX 6 1 1\nO 6 1 1\n0 0 0 0\n0 1 0 0\n", 5)]      // legal text, illegal move: message also contains "CellOccupied"
[TestCase("caro5d 1\nX 6 1 1\nO 6 1 1\n\n0 0 0 0\n", 4)]              // blank line in the middle
public void Read_ReportsBadLine(string text, int line)                 // FormatException, message starts with $"Line {line}: "
```

- [ ] **Step 2: Chạy để thấy chưa qua**. Expected: FAIL, lỗi biên dịch vì chưa có `GameRecord`.

- [ ] **Step 3: Viết `GameRecord.cs`**. `Read` chạy từng nước qua `TryApply`, không có đường tắt nào khác để dựng ván.

- [ ] **Step 4: Chạy lại**. Expected: PASS toàn bộ.

- [ ] **Step 5: Commit** `feat: save and replay games as text`

---

### Task 6: Liệt kê nước đi và đánh ngẫu nhiên

**Files:**
- Modify: `rules/Caro5D.Rules/GameState.cs`
- Test: `rules/Caro5D.Rules.Tests/RandomPlayTests.cs`

**Interfaces:**
- Consumes: mọi thứ ở trên.
- Produces: `public IEnumerable<Move> LegalMoves()` trên `GameState`. Liệt kê dần, nước đánh thường trước, nước nhảy sau, gồm mọi thẻ còn dùng được. Rỗng khi ván đã xong. Bước 1b dùng hàm này.

- [ ] **Step 1: Viết kiểm thử chưa qua**

```csharp
[Test] public void LegalMoves_AtStart()          // 441 = 49 cells x (no card + expand + 7 rotations)
[Test] public void LegalMoves_AllApply_AndIncludeJumps()   // on Ten: every move gives Error None; at least one has Board < 10
[Test] public void LegalMoves_EmptyWhenOver()    // the FiveInARow game

[Test, Parallelizable(ParallelScope.All)]
public void RandomGames_KeepTheRulesSound([Range(0, 7)] int seed)   // 40 games per seed, new Random(seed)
```

Mỗi bước chọn nước ngẫu nhiên: 12% chọn một bàn cũ của bên đang đi, còn lại chọn trong `PlayableTimelines`; chọn một ô trống; 10% kèm thẻ ngẫu nhiên. Nước không hợp lệ thì chọn lại, sau 200 lần thì lấy `LegalMoves().First()`. Kiểm tra ở mỗi bước:

- `LegalMoves().Any()` đúng khi `Result` là `InProgress`.
- Có tối đa 13 timeline. Các `Id` là dãy số liên tiếp, và timeline mới chỉ thêm ở hai đầu.
- Mọi bàn có bán kính từ 3 đến 5.
- Nước nhảy làm kết thúc ván thì `WinningLine.IsCross` là false.
- Cứ 10 bước: `Dump` của trạng thái trước nước đi không đổi.

Hết ván:

- Ván kết thúc trong tối đa 13 × 121 nước.
- `Dump(Read(Write(state)))` bằng `Dump(state)`.

Thông báo lỗi phải in `GameRecord.Write(state)`, để chạy lại được đúng ván bị lỗi.

- [ ] **Step 2: Chạy để thấy chưa qua**. Expected: FAIL, lỗi biên dịch vì chưa có `LegalMoves`.

- [ ] **Step 3: Viết `LegalMoves()`**. Lọc ứng viên bằng `TryApply`, để chỉ có một nơi quyết định nước nào hợp lệ.

- [ ] **Step 4: Chạy toàn bộ**

Run: `rules/dotnet.sh test rules/Caro5D.Rules.Tests`
Expected: PASS toàn bộ, trong khoảng một phút. Nếu lâu hơn, tìm chỗ chậm trước; không giảm xuống dưới 200 ván.

- [ ] **Step 5: Commit** `feat: list legal moves and check the rules with random games`

---

## Xong bước 1a khi

- Mọi kiểm thử qua. Từng dòng ở mục 7 của tài liệu thiết kế có kiểm thử tương ứng. Riêng "không cho dùng hai thẻ trong một nước" được bảo đảm bằng kiểu `Card`, và `Move.Parse` từ chối dòng có hai thẻ.
- Bước tiếp theo là 1b, có kế hoạch riêng.
