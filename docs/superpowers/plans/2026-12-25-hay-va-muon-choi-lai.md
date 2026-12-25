# Caro 5D: worth replaying (opponent, replay loop, sound, puzzles). Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make one game against the computer worth winning, and make the player want the next one: a computer that does not throw games and travels in time for a reason, a result card that leads to the next game, sound, and twelve puzzles.

**Architecture:** Every decision lives in `Caro5D.Play` (pure C#, NUnit): the bot, the search for the turn where a game slipped, the tally, the sound samples, the puzzles and their judge. The Unity project in `game/` only draws, plays clips and stores numbers. `Caro5D.Lab` gets the commands that measure and mine.

**Tech Stack:** C# 9 and netstandard2.1 for `Caro5D.Rules` and `Caro5D.Play`, net8.0 for Lab and tests (NUnit 4), Unity 6000.6.3f1 with UI Toolkit, everything built from code.

**Spec:** `docs/superpowers/specs/2026-12-25-hay-va-muon-choi-lai-design.md` (parts A, B, C) and `docs/superpowers/specs/2026-12-25-cau-do-design.md` (part D). The rules are in `docs/superpowers/specs/2026-12-24-caro-5d-design.md`, section 3.11.

**Branch:** `feat/worth-replaying`. Commits stay local. No push. Merging into `main` waits for the user.

## Global Constraints

- All dotnet commands go through `rules/dotnet.sh`.
- No copy of move legality outside `GameState.TryApply`. The UI asks the rules.
- Every text a player reads is in `rules/Caro5D.Play/Texts.cs`, through `Say(english, vietnamese)`. English is the default.
- Unity code holds no game state. It reads `Session`, and what the new classes of this plan give.
- Every check of the app runs with `-batchmode` (`game/check.sh`, `game/shots.sh`). Never open a window on the user's screen.
- Batch mode never reads or writes the user's `PlayerPrefs`.
- New `.cs` files under `rules/Caro5D.Play` and `rules/Caro5D.Rules` get a `.meta` file from `game/build.sh`. Commit it.
- A test or check is seen failing before the code that makes it pass.
- The app must be quit before `game/build.sh`: `pkill -x "Caro 5D"`.
- Commit messages end with `Co-Authored-By: Claude Fable 5.2 <noreply@anthropic.com>`.

**Commands**

- Tests: `rules/dotnet.sh build rules/Caro5D.Rules.Tests -c Release -v q`, then `rules/dotnet.sh vstest rules/artifacts/bin/Caro5D.Rules.Tests/release/Caro5D.Rules.Tests.dll` with `--TestCaseFilter:"FullyQualifiedName~<Class>"` for one class. The whole suite runs as three such calls in parallel, about 30 s.
- App: `game/build.sh` (about 20 s), `game/check.sh` (about 50 s, prints `ok` or `FAILED` per check), `game/shots.sh`.
- Lab: `rules/dotnet.sh run --project rules/Caro5D.Lab -c Release -- <command>`.

## Review Focus

1. "Play again" pressed while the computer's move is still planned or thinking: the old move must not land in the new game. Test in Task 6.
2. A game that was lost, taken back and then won: the loss stays, the win does not count. Test in Task 6.
3. "Back to board N" when that turn's first state is no longer on the undo stack: nothing happens, nothing throws. Test in Task 7.
4. Five boards played by the computer in a row: sounds do not pile up into clipping, and muting stops all of them. Test in Task 8.
5. A puzzle solved in a way nobody stored: judged right, and never judged before the turn is over. Test in Task 10.

---

## Part A: an opponent worth beating

### Task 1: Lab command `duel`

**Files:**
- Modify: `rules/Caro5D.Lab/Match.cs`, `rules/Caro5D.Lab/Program.cs`
- Test: `rules/Caro5D.Rules.Tests/LabTests.cs`

**Interfaces:**
- Produces: `Match.Duel(GameSetup setup, Level a, Level b, int games, int threads)` returning `DuelResult`, and `DuelResult.Summary` (one line). Command `duel <games> <level A> <level B> [timelines]`, levels by name without case, hands always `6,1,1`, `games` is per colour.
- `DuelResult` counts, over `2 * games` games: A's wins as X and as O, draws, jumps of A and of B, A's wins in which A jumped during its last two turns, games each side lost although a plain block was at hand, and the turns of every game.
- "A plain block was at hand": the mover can win at once at the start of its turn (`Threats.WinningMove`), and at the start of the other side's turn before it `new StrikeSearch(400_000).Hold(earlier, mover, 1) == Verdict.No`.
- Game `i` uses seeds `2 * i + 1` and `2 * i + 2`, so the result does not depend on threads.

- [ ] **Step 1: Write the failing tests** in `LabTests.cs`

```csharp
[Test]
public void Duel_DoesNotDependOnThreads() =>
    Assert.That(Match.Duel(GameSetup.Default, Level.Normal, Level.Easy, 3, 4).Summary,
        Is.EqualTo(Match.Duel(GameSetup.Default, Level.Normal, Level.Easy, 3, 1).Summary));

[Test]
public void Duel_PlaysBothColours()
{
    var duel = Match.Duel(GameSetup.Default, Level.Easy, Level.Easy, 4, 2);
    Assert.That(duel.Turns.Count, Is.EqualTo(8));
    Assert.That(duel.Summary, Does.StartWith("Easy vs Easy | 8 games | A wins "));
}

[TestCase("duel 0 normal easy")]
[TestCase("duel 4 normal king")]
[TestCase("duel 4 normal")]
public void Duel_WithWrongArguments_ShowsTheUsage(string arguments) =>
    Assert.That(Program.Main(arguments.Split(' ')), Is.EqualTo(2));
```

- [ ] **Step 2: Run** `--TestCaseFilter:"FullyQualifiedName~LabTests"`. Expected: build error, `Match.Duel` does not exist.
- [ ] **Step 3: Implement.** Summary format: `{A} vs {B} | {n} games | A wins {p}% (as X {x}%, as O {o}%) | draws {d}% | jumps per game A {ja:F2} B {jb:F2} | A's wins with a jump in its last two turns {l}% | lost with a block at hand: A {ba} B {bb} | turns: median {m}, longest tenth {t}`. Add the line to `Usage`.
- [ ] **Step 4: Run the tests.** Expected: PASS.
- [ ] **Step 5: Measure the start.** `duel 150 normal normal 2` and `duel 150 normal easy 2`. Write both lines into the ledger as the numbers before the change. Expected: "lost with a block at hand" near 50 for each side of Normal against Normal.
- [ ] **Step 6: Commit** `feat: a lab command that lets two levels play each other`.

### Task 2: the bot plays a turn as a whole

**Files:**
- Modify: `rules/Caro5D.Play/Bot.cs`
- Test: `rules/Caro5D.Rules.Tests/BotTests.cs`

**Interfaces:**
- Consumes: `Threats.Of`, `Threats.WinningMove`, `Timeline.FreeCells`.
- Produces: nothing new in public. Normal now never plays a stone that leaves its own turn without a way to stop every win at once, when such a way exists. Easy is unchanged.

- [ ] **Step 1: Write the failing tests**

```csharp
/// <summary>X has four in a row on timeline 1. O plays both boards this turn, and only the stone on timeline 1 can stop it.</summary>
const string FourOnOneOfTwoBoards = "1 0 0 1, 0 0 0 -1, 1 1 0 -1, 0 1 -1 0, 1 2 1 1, 0 2 -2 1, 0 3 -1 1, 1 3 -1 -2, " +
    "1 4 -1 1, 0 4 -2 -1 flipv, 0 5 -1 1, 1 5 2 1, 1 6 -3 1, 0 6 -1 -2";

static GameState AfterTheTurnOf(Bot bot, string moves)
{
    var state = TestGame.Play(GameState.Start(GameSetup.Default), moves.Split(','));
    var side = state.ToMove;
    while (state.ToMove == side) state = state.TryApply(bot.Choose(state)).State;
    return state;
}

[Test]
public void Bot_StopsAFourWithTheBoardItIsOn([Range(0, 7)] int seed) =>
    Assert.That(Threats.WinningMove(AfterTheTurnOf(new Bot(seed), FourOnOneOfTwoBoards), allowJumps: false), Is.Null);

/// <summary>The easy level plays each stone on its own. A threat on the other board gets past it, and a new player finds that out.</summary>
[Test]
public void EasyBot_CanBeBeatenWithAThreatOnTheOtherBoard() =>
    Assert.That(Enumerable.Range(0, 8).Count(seed =>
        Threats.WinningMove(AfterTheTurnOf(new Bot(seed, Level.Easy), FourOnOneOfTwoBoards), allowJumps: false) != null), Is.GreaterThan(0));
```

- [ ] **Step 2: Run** `FullyQualifiedName~BotTests`. Expected: `Bot_StopsAFourWithTheBoardItIsOn` fails for all 8 seeds, the easy one passes.
- [ ] **Step 3: Implement.** In `Choose`, for Normal: when `Threats.Of(state, opponent)` is not empty, an option whose `Next.ToMove` is still the bot is taken only if `CanEndSafely(option.Next, side, ref budget)`; walk the options in order until one passes, else the first. `static bool CanEndSafely(GameState state, Side side, ref int budget)`: true when the game is won by `side`; when the turn is over, true iff `Threats.WinningMove(state) == null`; else try, on each playable board, the free cells that lie on a threat of the opponent (`Threat.Cells`) and one other free cell, depth first, and give up with `true` after 3000 tries.
- [ ] **Step 4: Run** `BotTests`, then the whole suite. Expected: PASS. A test that pinned a seeded game may need its seed range looked at; change no assertion without a ruling.
- [ ] **Step 5: Measure.** `duel 150 normal normal 2`. Expected: "lost with a block at hand" below 15 for each side (5% of 300). Ledger the line.
- [ ] **Step 6: Commit** `fix: the computer stops a win with the board the win is on`.

### Task 3: the computer travels in time for a reason, and says so

**Files:**
- Modify: `rules/Caro5D.Play/Bot.cs`, `rules/Caro5D.Play/Texts.cs`
- Test: `rules/Caro5D.Rules.Tests/BotTests.cs`, `ComputerTests.cs`, `VietnameseTextTests.cs`

**Interfaces:**
- Produces: `Threats.MadeWith(GameState after, Side side)`: true when `side` has a threat that uses the timeline it made last (the last one for X, the first for O). `Texts.OfComputer` adds the reason to a jump.
- Removes: `JumpChance` and its random draw.

- [ ] **Step 1: Write the failing tests**

```csharp
/// <summary>Twenty games of Normal against itself: (state before, move) of every jump.</summary>
static List<(GameState Before, Move Move)> JumpsOfNormal()
{
    var jumps = new System.Collections.Concurrent.ConcurrentBag<(GameState, Move)>();
    Parallel.For(0, 20, seed =>
    {
        var (x, o) = (new Bot(2 * seed + 1), new Bot(2 * seed + 2));
        var state = GameState.Start(GameSetup.Default);
        while (state.Result == GameResult.InProgress)
        {
            var move = (state.ToMove == Side.X ? x : o).Choose(state);
            if (state.JumpCost(move.Timeline, move.Board) > 0) jumps.Add((state, move));
            state = state.TryApply(move).State;
        }
    });
    return jumps.ToList();
}

[Test]
public void Bot_GoesBackOnlyToThreatenOrToWin()
{
    foreach (var (before, move) in JumpsOfNormal())
    {
        var after = before.TryApply(move).State;
        var side = before.ToMove!.Value;
        Assert.That(after.Result != GameResult.InProgress || Threats.MadeWith(after, side)
            || new StrikeSearch(1_000_000).Attack(before, 2) == Verdict.Win, $"{move} after {string.Join(", ", before.History)}");
    }
}

[Test]
public void Bot_StillGoesBackOften() => Assert.That(JumpsOfNormal().Count, Is.GreaterThanOrEqualTo(40));

[Test]
public void Bot_DoesNotGoBackWhenNothingCanBeThreatened([Range(0, 59)] int seed)
{
    var state = TestGame.PlayWith("6,1,1", "6,1,1", string.Join(",", TestGame.Ten));
    var move = new Bot(seed).Choose(state);
    Assert.That(state.JumpCost(move.Timeline, move.Board), Is.EqualTo(0));
}
```

In `ComputerTests.cs`, next to `WhatTheComputerDidBesidesAStone_IsSaid`: a session where the computer is X. After `"0 0 0 0", "0 1 0 1", "0 2 1 0", "0 3 1 1"` the computer plays the lesson's jump `0 2 -2 0`. Assert that `session.Message` is `"The computer went back to board 2 of timeline 0, for 1 energy, to threaten on timeline +1."`. In `VietnameseTextTests.cs` the same game gives `"Máy về lại bàn 2 của timeline 0, tốn 1 năng lượng, để dọa thắng ở timeline +1."`.

- [ ] **Step 2: Run** `BotTests`, `ComputerTests`, `VietnameseTextTests`. Expected: the first and third bot tests fail (random jumps), the text tests fail. `Bot_StillGoesBackOften` may pass already.
- [ ] **Step 3: Implement.** Bot, Normal: after the strike and before cards, when `played >= 7` and energy is left, score every jump (`Threats.Past`); take the best one if its score is above the best plain score, `Threats.MadeWith(next, side)` holds and the usual safety check passes. Texts: when the step is a jump and `Threats.MadeWith(after, side)`, append `, to threaten on timeline {made}` / `, để dọa thắng ở timeline {made}` before the full stop.
- [ ] **Step 4: Run the whole suite.** Expected: PASS.
- [ ] **Step 5: Measure.** `duel 200 normal easy 2`. Expected: Normal's jumps per game 1.5 or more, and A wins 70% or more. Ledger the line. Outside the repo the new Normal beat the old one 63% in 400 games; the old one is gone after this task, so that number goes into the ledger as it is.
- [ ] **Step 6: Commit** `feat: the computer goes back in time only to threaten, and says so`.

### Task 4: the level Hard

**Files:**
- Modify: `rules/Caro5D.Play/Bot.cs`, `rules/Caro5D.Play/Texts.cs`, `game/Assets/Scripts/SelfCheck.cs`, `game/check.sh`
- Test: `rules/Caro5D.Rules.Tests/BotTests.cs`, `TextTests.cs`, `VietnameseTextTests.cs`

**Interfaces:**
- Produces: `Level.Hard`. `Texts.NameOf(Level.Hard)` is `"Hard"` / `"Khó"`. The start screen makes its level buttons from the enum, so the button `level-Hard` appears by itself.
- Hard is Normal with two changes: the noise in `Score` is multiplied by 0.3, and when no option passes the safety check and energy is left it takes the best jump after which the opponent has no win at once and no strike of two turns (the best 12 jumps are tried).

- [ ] **Step 1: Write the failing tests**

```csharp
[Test]
public void HardBot_IsRepeatable() =>
    Assert.That(TestGame.Dump(PlayGame(3, Level.Hard)), Is.EqualTo(TestGame.Dump(PlayGame(3, Level.Hard))));

/// <summary>When every ordinary turn loses at once, going back in time is the only move that does not.</summary>
[Test]
public void HardBot_GoesBackWhenEveryOrdinaryTurnLoses()
{
    var escapes = 0;
    Parallel.For(0, 30, seed =>
    {
        var (hard, other) = (new Bot(seed, Level.Hard), new Bot(seed + 100));
        var state = GameState.Start(GameSetup.Default);
        while (state.Result == GameResult.InProgress)
        {
            var isHard = state.ToMove == Side.O;
            var move = (isHard ? hard : other).Choose(state);
            if (isHard && state.JumpCost(move.Timeline, move.Board) > 0
                && new StrikeSearch(400_000).Hold(state, Side.X, 1) == Verdict.Win) Interlocked.Increment(ref escapes);
            state = state.TryApply(move).State;
        }
    });
    Assert.That(escapes, Is.GreaterThan(0));
}
```

`PlayGame` gets a second parameter `Level level = Level.Normal`. Text tests: `Texts.NameOf(Level.Hard)` in both languages.

- [ ] **Step 2: Run.** Expected: build error, `Level.Hard` does not exist.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run the whole suite.** Expected: PASS.
- [ ] **Step 5: Measure the gate.** `duel 200 hard normal 2`. **Gate: A wins 60% or more.** Below it, try once each: noise 0.15; the escape also when the best option fails the two-turn strike check. Still below: remove `Level.Hard` again, ledger a ruling with the numbers, and skip steps 6 and 7.
- [ ] **Step 6: The app.** `SelfCheck`: `-level` accepts `Hard`. `check.sh`: `check computer-hard -computer X -full -level Hard &`. The start check must still fit three level buttons in the window of 900 by 640: run `game/build.sh` and `game/check.sh`. Expected: every line `ok`.
- [ ] **Step 7: Commit** `feat: a hard level that plays tighter and escapes into the past`.

### Task 5: the first game begins with two timelines

**Files:**
- Modify: `rules/Caro5D.Rules/GameSetup.cs`, `game/Assets/Scripts/Hud.cs`, `game/Assets/Scripts/SelfCheck.cs`, `docs/superpowers/specs/2026-12-24-caro-5d-design.md` (section 3.2), `docs/playtest/huong-dan.md`
- Test: `rules/Caro5D.Rules.Tests/TwoTimelinesTests.cs`

**Interfaces:**
- Produces: `GameSetup.First`: 6 energy, no cards, two timelines. The button `first-game` chooses it, and so does the start screen of somebody new.

- [ ] **Step 1: Failing test** `FirstGame_HasTwoTimelinesAndNoCards`: `GameSetup.First.Timelines == 2`, both hands `(6, 0, 0)`.
- [ ] **Step 2: Failing check.** In `SelfCheck`'s start check: after a click on `first-game`, `app.Hud.Chosen.Timelines` is 2 and the button `two-timelines` has the class `on`. Run `game/build.sh && game/check.sh`. Expected: `FAILED start`.
- [ ] **Step 3: Implement.** `firstGame` calls `Choose(GameSetup.First)`; `MarkChosen` marks it with two timelines; `Choose(App.IsNew ? GameSetup.First : GameSetup.Default)`.
- [ ] **Step 4: Run** tests and `game/check.sh`. Expected: PASS, every line `ok`.
- [ ] **Step 5: Docs.** Section 3.2 of the main design and step 3 of the playtest guide say that the first game has two timelines.
- [ ] **Step 6: Commit** `feat: the first game begins with two timelines`.

---

## Part B: the next game

### Task 6: tally, practice games, and "Play again"

**Files:**
- Create: `rules/Caro5D.Play/Tally.cs`
- Modify: `rules/Caro5D.Play/Session.cs`, `rules/Caro5D.Play/Texts.cs`, `game/Assets/Scripts/App.cs`, `game/Assets/Scripts/Hud.cs`, `game/Assets/Scripts/SelfCheck.cs`, `game/check.sh`, `game/Assets/Resources/Style.uss`
- Test: `rules/Caro5D.Rules.Tests/TallyTests.cs` (new), `ComputerTests.cs`, `TextTests.cs`, `VietnameseTextTests.cs`

**Interfaces:**
- Produces:

```csharp
public readonly struct Tally
{
    public int Wins { get; }
    public int Losses { get; }
    public int Streak { get; }
    public int Best { get; }
    public Tally(int wins, int losses, int streak, int best);
    public Tally After(bool won);   // a loss ends the streak, a win may raise Best
}
```

- `Session.IsPractice`: true once `Undo` took back a stone of the computer, or `RewindTo` was called (Task 7).
- `Session.Counts`: against the computer, both hands equal, not practice.
- `App.TallyOf(Level)`, `App.PlayAgain()`. `App` keeps the tallies in a dictionary, read from `PlayerPrefs` at the start and written at once, never in batch mode. Keys: `tally-{level}-wins`, `-losses`, `-streak`, `-best`.
- A result is written once per game: when the game first ends and `Session.Counts`.
- `Texts.PlayAgain` (`"Play again"` / `"Chơi lại"`), `Texts.PlayFirstGame` (`"Play the first game"` / `"Chơi ván đầu"`), `Texts.Practice` (`"Practice game, not counted"` / `"Ván tập, không tính"`), `Texts.Try(Level)` (`"Try Normal"` / `"Thử mức Thường"`), `Texts.Of(Level, Tally)`: `"Normal · won 12, lost 7 · streak 3"` / `"Thường · thắng 12, thua 7 · chuỗi thắng 3"`.
- Hud: on the result strip the label `tally`, and the buttons `play-again` (main, also Enter), `try-next` (only after a counted win with `Streak >= 3` and a higher level), `again` (New game). After the lesson `play-again` reads `Texts.PlayFirstGame` and starts `GameSetup.First` against the computer on Easy. On the start screen the label `level-tally` under the level buttons.

- [ ] **Step 1: Failing tests.** `TallyTests`: `After(true)` three times gives `(3, 0, 3, 3)`; then `After(false)` gives `(3, 1, 0, 3)`; then `After(true)` gives `(4, 1, 1, 3)`. `ComputerTests`: `Undo_OfTheComputersStone_MakesItAPracticeGame` (undo before the computer answered keeps `IsPractice` false, after it true); `OnlyGamesWithEqualHands_Count`; `AgainstNobody_NothingCounts`. Text tests for the five texts.
- [ ] **Step 2: Run.** Expected: build errors for `Tally`, `IsPractice`, `Counts`.
- [ ] **Step 3: Implement `Tally`, `Session`, `Texts`.** Run the suite. Expected: PASS.
- [ ] **Step 4: Failing check** `tally`. `SelfCheck -tally`: with `app.Think` replaced by a computer that always plays the first free cell of its first board, the mouse wins a full game on the Easy level by playing the moves of `Bot` Normal; then: `TallyOf(Level.Easy)` is `(1, 0, 1, 1)`, the label `tally` shows `Texts.Of(Level.Easy, tally)`, `try-next` is hidden. Click `play-again`: a new game with the same setup, computer and level, no start screen. Win again, press Z once after the end, and win again: the tally is `(2, 0, 2, 2)` and the strip shows `Texts.Practice`. For Review Focus 1: click `play-again` in the frame after the mouse's last stone of a turn, while `IsBusy`; the new game must have an empty history after two more frames. Add `check tally -tally &` to `check.sh`. Run. Expected: `FAILED tally`.
- [ ] **Step 5: Implement `App` and `Hud`.** `PlayAgain` clears `planned` and `thinking` before `StartGame`.
- [ ] **Step 6: Run** `game/build.sh && game/check.sh`. Expected: every line `ok`. Look at one picture of the result strip (`-shot`) in both languages and in the small window.
- [ ] **Step 7: Commit** `feat: the result strip counts wins and starts the next game`.

### Task 7: the turn where the game slipped

**Files:**
- Create: `rules/Caro5D.Play/Review.cs`
- Modify: `rules/Caro5D.Play/Session.cs`, `rules/Caro5D.Play/Texts.cs`, `game/Assets/Scripts/App.cs`, `game/Assets/Scripts/Hud.cs`, `game/Assets/Scripts/SelfCheck.cs`, `game/check.sh`
- Test: `rules/Caro5D.Rules.Tests/ReviewTests.cs` (new), `ComputerTests.cs`, text tests

**Interfaces:**
- Produces:

```csharp
public sealed class Slip
{
    public GameState Before { get; }             // the start of the loser's turn that let the game go
    public IReadOnlyList<Move> Better { get; }   // a whole turn that holds, or empty when none was found
    public int Board => Before.PresentNumber!.Value;
}

public static class Review
{
    /// <summary>Null when nobody won.</summary>
    public static Slip? Find(GameState end, long budget = 600_000);
}
```

- `Find`: play `end.History` again from `GameState.Start(end.Setup)` and keep the states where the loser's turn begins. From the last one back, at most 6: the first state where `new StrikeSearch(budget).Hold(state, winner, 2) != Verdict.Win` is `Before`; when all 6 are lost, the earliest of them. `Better`: stones for every board of that turn, found one at a time: the first plain move, cells on the winner's threats first, after which the winner has no strike of two turns (`Hold` while the loser still moves, `Attack` once the winner moves), within the same budget; empty when the budget runs out.
- `Session.RewindTo(GameState state)`: pops the undo stack until `State == state`, sets `IsPractice`, clears a preview. When `state` is not on the stack nothing changes and it returns false.
- `Texts.BackTo(int board)` (`"Back to board 14"` / `"Về lại bàn 14"`), `Texts.Slipped(int board)` (`"From board 14 on the computer could force the win. Try something else."` / `"Từ bàn 14 máy ép thắng được. Thử nước khác."`), `Texts.Hint` (`"Hint"` / `"Gợi ý"`).
- `App`: after a lost game against the computer, `Review.Find` runs in a `Task`; `App.Slip` is set when it is done and the Hud is refreshed. `App.BackToSlip()`, `App.ShowHint()` (points at the cells of `Slip.Better` with `View.Point`, until the next stone).
- Hud: buttons `back-to-slip` on the result strip, and `hint` next to the message while the note `Texts.Slipped` shows and `Better` is not empty.

- [ ] **Step 1: Failing tests** in `ReviewTests.cs`, over the games of Easy (X) against Normal (O) with seeds 0 to 11 that O wins (at least 4 of them, assert that):

```csharp
[Test]
public void TheSlip_IsATurnOfTheLoser_AndTheGameWasLostAfterIt()
{
    foreach (var end in LostGames())
    {
        var slip = Review.Find(end)!;
        Assert.That(slip.Before.ToMove, Is.EqualTo(Side.X));
        Assert.That(end.History.Take(slip.Before.History.Count), Is.EqualTo(slip.Before.History));
        Assert.That(new StrikeSearch(600_000).Hold(slip.Before, Side.O, 2), Is.Not.EqualTo(Verdict.Win));
    }
}

[Test]
public void TheBetterTurn_IsLegal_AndLeavesNoStrike()
{
    var found = 0;
    foreach (var end in LostGames())
    {
        var slip = Review.Find(end)!;
        if (slip.Better.Count == 0) continue;
        found++;
        var state = slip.Before;
        foreach (var move in slip.Better) state = TestGame.Play(state, move.ToString());
        Assert.That(state.ToMove, Is.EqualTo(Side.O));
        Assert.That(new StrikeSearch(600_000).Attack(state, 2), Is.Not.EqualTo(Verdict.Win));
    }
    Assert.That(found, Is.GreaterThan(0));
}

[Test]
public void WithoutAWinner_ThereIsNoSlip() => Assert.That(Review.Find(GameState.Start(GameSetup.Default)), Is.Null);
```

`ComputerTests`: `RewindTo_GoesBackToThatTurn_AndMakesItPractice`; `RewindTo_AStateThatIsGone_ChangesNothing` (Review Focus 3: a state from another game). Text tests.
- [ ] **Step 2: Run.** Expected: build errors.
- [ ] **Step 3: Implement** `Review`, `Session.RewindTo`, `Texts`. Run the suite. Expected: PASS, and `ReviewTests` under 20 s.
- [ ] **Step 4: Failing check** `review`. `SelfCheck -review`: the real Normal plays O; the mouse plays X with `Bot` Easy seeded by the number of moves, until the computer wins (try seeds until one loses, at most 10 games, fail otherwise). Wait for `app.Slip`. Click `back-to-slip`: `Session.State` is `Slip.Before`, the message is `Texts.Slipped(board)`, `Session.IsPractice`. Click `hint` when it is there: `View.PointedAt` holds the cells of `Slip.Better`. Then `play-again` starts a new game and `app.Slip` is null. Add to `check.sh`. Expected: `FAILED review`.
- [ ] **Step 5: Implement `App` and `Hud`.**
- [ ] **Step 6: Run** `game/build.sh && game/check.sh`. Expected: every line `ok`.
- [ ] **Step 7: Commit** `feat: after a lost game, go back to the turn where it slipped`.

---

## Part C: sound and the moment of winning

### Task 8: sounds made in code

**Files:**
- Create: `rules/Caro5D.Play/Sounds.cs`, `game/Assets/Scripts/Speaker.cs`
- Modify: `rules/Caro5D.Lab/Program.cs`, `rules/Caro5D.Play/Texts.cs`, `game/Assets/Scripts/App.cs`, `game/Assets/Scripts/Hud.cs`, `game/Assets/Scripts/Drawings.cs` (icon), `game/Assets/Scripts/SelfCheck.cs`, `game/check.sh`
- Test: `rules/Caro5D.Rules.Tests/SoundTests.cs` (new), `LabTests.cs`

**Interfaces:**
- Produces:

```csharp
public enum Sound { StoneX, StoneO, Timeline, Card, Erase, Alert, Press, Win, Lose, Note1, Note2, Note3, Note4, Note5 }

public static class Sounds
{
    public const int Rate = 44100;
    public static float[] Samples(Sound sound);          // mono, the same every time
    public static IReadOnlyList<Sound> Of(GameState before, GameState after);
    public static byte[] Wav(float[] samples);           // 16 bit PCM
}
```

- `Of`, in this order: `Timeline` when the move made a timeline; `Card` when it carried a card; `StoneX` or `StoneO`; `Alert` when the game goes on, the turn passed to the other side, and the mover has a near win (`NearWins.Of(after, mover).Count > 0`).
- Recipes, all from one small noise generator with a fixed seed, with 3 ms fades at both ends, peak between 0.2 and 0.6:
  - `StoneX`: two strokes of band-passed noise (about 2 to 5 kHz), 70 ms each, 35 ms apart. `StoneO`: one stroke of 170 ms whose loudness wobbles at 11 Hz.
  - `Timeline`: 260 ms of noise, chopped by a ratchet that speeds up from 30 to 90 Hz. `Card`: 120 ms of low-passed noise falling in pitch, then a knock (damped sine, 520 Hz, 40 ms).
  - `Erase`: three rubs of low-passed noise, 80 ms each. `Alert`: two knocks, damped sine at 170 Hz, 60 ms each, 90 ms apart. `Press`: one knock of 20 ms at 900 Hz, peak 0.2.
  - `Note1` to `Note5`: C5, D5, E5, G5, A5 (523.25, 587.33, 659.25, 783.99, 880.00 Hz), a sine with a fourth harmonic that dies fast, 260 ms, exponential decay. `Win`: C5, E5, G5 and C6 together, 600 ms. `Lose`: E4 then C4 (329.63, 261.63 Hz), 220 ms each, peak 0.3.
- `Speaker` (Unity): `Speaker(GameObject on, bool isOn)`, `bool IsOn { get; set; }`, `void Play(Sound sound)`, `IReadOnlyList<Sound> Heard` (every sound asked for while on, for the checks). One `AudioSource`, `PlayOneShot`, one `AudioClip` per sound made at the start with `AudioClip.Create` and `SetData`. At most 4 sounds may start within 50 ms; more are dropped.
- `App.Speaker`. `App.Act` plays `Sounds.Of(before, after)` when a stone was played, `Undo` plays `Erase`, every button plays `Press` (one static `Hud.Pressed` event raised by the `Button` helper). `App.ToggleSound()`, remembered under the key `sound` (default on).
- Hud: tool `sound` on the ruler with the key M, class `on` while sound is on. `Texts.Sound` (`"Sound"` / `"Âm thanh"`).
- Lab: `sounds <folder>` writes `<name>.wav` for every sound.

- [ ] **Step 1: Failing tests** in `SoundTests.cs`

```csharp
[Test]
public void EverySound_IsShort_NotSilent_AndDoesNotClip([Values] Sound sound)
{
    var samples = Sounds.Samples(sound);
    var peak = samples.Max(Math.Abs);
    Assert.That(samples.Length, Is.InRange(Sounds.Rate / 100, Sounds.Rate));
    Assert.That(peak, Is.InRange(.15f, .65f));
    Assert.That(Math.Abs(samples[0]), Is.LessThan(.01f));
    Assert.That(Math.Abs(samples[samples.Length - 1]), Is.LessThan(.01f));
}

[Test]
public void EverySound_IsTheSameEveryTime([Values] Sound sound) =>
    Assert.That(Sounds.Samples(sound), Is.EqualTo(Sounds.Samples(sound)));

[Test]
public void TheNotes_GoUp()
{
    var notes = new[] { Sound.Note1, Sound.Note2, Sound.Note3, Sound.Note4, Sound.Note5 }.Select(n => Crossings(Sounds.Samples(n))).ToList();
    Assert.That(notes, Is.Ordered.Ascending);
}

[Test]
public void AStone_SoundsLikeItsSide()
{
    var start = GameState.Start(TestGame.OneTimeline);
    var afterX = TestGame.Play(start, "0 0 0 0");
    Assert.That(Sounds.Of(start, afterX), Is.EqualTo(new[] { Sound.StoneX }));
    Assert.That(Sounds.Of(afterX, TestGame.Play(afterX, "0 1 0 1")), Is.EqualTo(new[] { Sound.StoneO }));
}

[Test]
public void AJumpWithACard_SoundsLikeAllThree() { /* TestGame.Ten, then "0 8 2 0 expand": Timeline, Card, StoneX */ }

[Test]
public void AThreatForTheOtherSide_IsHeard() { /* TestGame.FourToBlock without its last move, then the last move: StoneX, Alert */ }

[Test]
public void Wav_HasTheRightHeader() { /* "RIFF", "WAVE", 44 + 2 * samples bytes, rate 44100, mono, 16 bit */ }
```

`Crossings` counts the sign changes in the first 100 ms. `LabTests`: `sounds` into a temporary folder writes 14 files that start with `RIFF`.
- [ ] **Step 2: Run.** Expected: build error.
- [ ] **Step 3: Implement `Sounds` and the Lab command.** Run the suite. Expected: PASS.
- [ ] **Step 4: Listen by numbers.** `sounds game/out/sounds`, then for every file print length, peak and RMS. Expected: no file is all zero, none has peak 1.0.
- [ ] **Step 5: Failing check** `sounds`. `SelfCheck -sounds`: on `cards.txt` cut at 10 moves, play move 11 with the mouse: `Heard` ends with `StoneX`. Press Z: `Erase`. Play `"0 10 1 -1 expand"` through the preview: `Card` then `StoneX` after the presses. Click the tool `sound`: off, play a stone: `Heard` did not grow. For Review Focus 4: call `Speaker.Play` 10 times in one frame: `Heard` grew by 4. Add to `check.sh`. Expected: `FAILED sounds`.
- [ ] **Step 6: Implement `Speaker`, the hooks, the tool and its icon.** Run `game/build.sh && game/check.sh`. Expected: every line `ok`, and the ruler still fits in 900 by 640 (`start-small`, `near-wins-small`).
- [ ] **Step 7: Commit** `feat: pencil, tape and knocks, made in code`.

### Task 9: the winning row is drawn, then the result

**Files:**
- Modify: `game/Assets/Scripts/TableView.cs`, `game/Assets/Scripts/App.cs`, `game/Assets/Scripts/Hud.cs`, `game/Assets/Scripts/SelfCheck.cs`, `game/check.sh`

**Interfaces:**
- Produces: `TableView.WinCells`: how many cells of the winning row are drawn, 0 without a win, 5 at once when `App.IsStill`, when the game was opened already won, and after an undo and redo. One more cell every 0.12 s, and 0.25 s more where the row changes boards. `TableView.IsWinDrawn`.
- `App`: plays `Note1` to `Note5` as the cells appear, then `Win` or `Lose` (`Lose` when the computer won, `Win` otherwise) and refreshes the Hud. `App.IsResultShown`: false between the winning stone and the last cell.
- Hud: while `!app.IsResultShown` the strip keeps what it showed before, and none of the result buttons show.

- [ ] **Step 1: Failing check** `win-drawn`. `SelfCheck -win-drawn -animate`: replay `cross.txt` up to its last move, play the last move with the mouse. In the next frame: `View.WinCells < 5`, the button `again` is hidden. Wait until `IsWinDrawn`, at most 3 s: `WinCells == 5`, `again` shows, and `Speaker.Heard` ends with `Note1, Note2, Note3, Note4, Note5, Win`. A second check without `-animate`: the result shows in the same frame. Add both to `check.sh`. Expected: `FAILED win-drawn`.
- [ ] **Step 2: Implement.** `DrawMarks` draws the band and the gold stones only for the first `WinCells` cells; the curve between boards appears with the first cell of the second board.
- [ ] **Step 3: Run** `game/build.sh && game/check.sh && game/shots.sh`. Expected: every line `ok`; `cross-win.png` looks as before.
- [ ] **Step 4: Commit** `feat: the winning row is drawn cell by cell before the result`.

---

## Part D: twelve puzzles

### Task 10: a puzzle and its judge

**Files:**
- Create: `rules/Caro5D.Play/Puzzle.cs`
- Modify: `rules/Caro5D.Play/Texts.cs`
- Test: `rules/Caro5D.Rules.Tests/PuzzleTests.cs` (new), text tests

**Interfaces:**
- Produces:

```csharp
public enum PuzzleGroup { Join, Force, Past, Cards }
public enum PuzzleState { Solving, Solved, Refuted }

public sealed class Puzzle
{
    public int Number { get; }          // 1 to 12
    public PuzzleGroup Group { get; }
    public int Turns { get; }           // X wins within this many of its turns
    public GameState Start { get; }     // X to move
    public Puzzle(int number, PuzzleGroup group, int turns, GameSetup setup, string moves);
}

public sealed class PuzzleRun
{
    public const long Budget = 2_000_000;
    public PuzzleRun(Puzzle puzzle);
    public Puzzle Puzzle { get; }
    public Session Session { get; }     // the computer plays O
    public PuzzleState State { get; }
    public int TurnsLeft { get; }
    public Move? Reply { get; }         // O's next stone while O is to move and the puzzle is not solved
    public void PlayReply();
    public IReadOnlyList<Spot> Hint();  // the first stone of a win from here, or nothing when refuted
    public void Retry();                // back to the start of the puzzle
    public string Text { get; }
}
```

- The judge looks only when X's turn is over or the game is. X won: `Solved`. No turn left: `Refuted`. Else `new StrikeSearch(Budget, Defence.Full).Hold(state, Side.X, TurnsLeft)`: `Win` means go on, and O's replies are the moves of `Bot` Easy; anything else is `Refuted`, and O's replies are then the first of: the plain moves on the cells of X's threats, then every legal move, after which `Attack(next, TurnsLeft) != Verdict.Win`.
- `Text`: `Texts.Puzzle(number, turnsLeft)` (`"Puzzle 4: win in 2 turns"` / `"Câu 4: thắng trong 2 lượt"`), `Texts.Solved`, `Texts.Refuted` (`"O gets out of it. Two threats at once are needed."` / `"O thoát được. Cần hai chỗ dọa thắng cùng lúc."`), `Texts.NoTurnLeft`.
- `Texts.NameOf(PuzzleGroup)` and `Texts.About(PuzzleGroup)` as in section 3 of the puzzle spec, `Texts.Puzzles`, `Texts.Retry`, `Texts.NextPuzzle`, `Texts.SolvedCount(int solved, int all)`.

- [ ] **Step 1: Failing tests** with two puzzles built in the test file: `Join` from `TestGame.Trick` plus `"1 3 3 3"` (X wins in one turn with `0 4 2 0` and `1 4 -1 0`), and `Force` from `TestGame.Fork` (X wins in two turns starting at `0 8 0 0`):

```csharp
[Test] public void TheRightTurn_SolvesAPuzzleOfOneTurn()
[Test] public void HalfATurn_IsNotJudged()                    // after the first of two stones: still Solving, Reply null
[Test] public void AWrongTurn_IsRefuted_AndOShowsWhy()         // State Refuted, Reply not null, after PlayReply X has no win at once
[Test] public void AfterTheFirstRightTurn_OAnswers_AndThePuzzleGoesOn()
[Test] public void AnotherWinningTurn_CountsToo()              // Review Focus 5: for the fork, every first turn from which Hold says Win is accepted
[Test] public void Retry_StartsAgain()
[Test] public void TheHint_IsTheFirstStoneOfAWin()
[Test] public void TakingBackWithinTheTurn_IsAllowed_AndNothingIsJudgedTwice()
```

- [ ] **Step 2: Run.** Expected: build error.
- [ ] **Step 3: Implement.** Run the suite. Expected: PASS.
- [ ] **Step 4: Commit** `feat: a puzzle is judged by search, so every right answer counts`.

### Task 11: mine, choose and store the twelve

**Files:**
- Create: `rules/Caro5D.Play/Puzzles.cs`
- Modify: `rules/Caro5D.Lab/Program.cs`, `rules/Caro5D.Lab/Match.cs`
- Test: `rules/Caro5D.Rules.Tests/PuzzleTests.cs`, `LabTests.cs`

**Interfaces:**
- Produces: `Puzzles.All` (12, numbers 1 to 12, three per group in the order Join, Force, Past, Cards). Lab command `puzzles <games> <group>`: Easy plays Easy with every fifth stone random, O's hand `0,0,0`, X's hand `0,0,0` for Join and Force, `2,0,0` for Past, `0,1,0` and `0,0,1` for Cards, one or two timelines; prints every position at the start of X's turn with 6 to 16 stones that meets the group's condition, as hands, moves and the number of first turns that win, fewest first.
- The conditions, all with `Defence.Full` and a budget of 2,000,000:
  - Join: `Attack(state, 1)` wins, the win is a row over two boards, and no win on one board exists.
  - Force: `Attack(state, 2)` wins, `Attack(state, 1)` does not, with a hand of `0,0,0`.
  - Past: `Attack(state, 2)` wins with the energy and does not with `mostTimelines` set to the number of timelines.
  - Cards: `Attack(state, 2)` wins with the card and does not when the hand is `0,0,0`.

- [ ] **Step 1: Failing tests** in `PuzzleTests.cs`, for every puzzle of `Puzzles.All` (`[TestCaseSource]`):

```csharp
public void IsSolvableInItsTurns_AndNotSooner(Puzzle puzzle)   // Attack(Start, Turns) == Win; Turns == 1 || Attack(Start, Turns - 1) == No
public void MeetsTheConditionOfItsGroup(Puzzle puzzle)
public void HasFewStones_AndXMoves(Puzzle puzzle)              // at most 16 stones on the latest boards, ToMove == X, O's hand is 0,0,0
public void TheHintLeadsToTheEnd(Puzzle puzzle)                // follow Hint() and PlayReply() until Solved, within Turns
public void NoFirstTurnRunsOutOfBudget(Puzzle puzzle)          // every plain first turn that ends with a threat gets Win or No
```

and `ThereAreTwelve_ThreeOfEachGroup`. `LabTests`: `puzzles 20 join` prints only positions that pass `MeetsTheConditionOfItsGroup`.
- [ ] **Step 2: Run.** Expected: build error, then `ThereAreTwelve` fails.
- [ ] **Step 3: Implement the Lab command.** Run `puzzles 2500 <group>` for the four groups (about 45 s each).
- [ ] **Step 4: Choose.** For each group take three positions: few stones, one or two winning first turns, the idea visible at a glance, from easy to hard, no two alike. Read every candidate as text boards before taking it. Store them in `Puzzles.cs`.
- [ ] **Step 5: Run the suite.** Expected: PASS, `PuzzleTests` under 60 s.
- [ ] **Step 6: Commit** `feat: twelve puzzles, mined from games and checked by search`.

### Task 12: puzzles in the app

**Files:**
- Modify: `game/Assets/Scripts/App.cs`, `game/Assets/Scripts/Hud.cs`, `game/Assets/Scripts/SelfCheck.cs`, `game/check.sh`, `game/shots.sh`, `game/Assets/Resources/Style.uss`, `docs/playtest/huong-dan.md`

**Interfaces:**
- Consumes: `Puzzles.All`, `PuzzleRun`, the texts of Task 10, `App.ShowHint` and the `hint` button of Task 7, `Speaker`.
- Produces: `App.StartPuzzle(int number)`, `App.Puzzle` (the run, or null), `App.IsSolved(int number)`, remembered under the keys `puzzle-{number}`, never in batch mode. In a puzzle: near wins are not marked, the strip does not say who can win, the games folder gets nothing, the tally is not touched, the tool `near-wins` is disabled.
- Hud: button `puzzles` on the start screen; the overlay `puzzle-list` with the four groups, their texts, twelve buttons `puzzle-1` to `puzzle-12` with the class `solved`, the label `solved-count`, and `close-puzzles` (Esc). In a puzzle the strip shows `PuzzleRun.Text`; when refuted the buttons `retry` and `hint`; when solved `next-puzzle` (the list after puzzle 12) and `again`.
- After the player's turn the judge runs in a `Task`, like the computer's move; O's replies are played with the usual pause.

- [ ] **Step 1: Failing check** `puzzles`. `SelfCheck -puzzles`: open the list from the start screen; for every puzzle: click it, follow `Hint()` with the mouse and let O answer until `Solved`; `IsSolved(number)`. In puzzle 4: play a wrong first turn (the first legal pair of cells that `Hold` does not call `Win`): `Refuted`, O plays, the message is `Texts.Refuted`, click `retry`: back at the start. In puzzle 1: after one of two stones nothing is judged and Z takes it back. The list shows `Texts.SolvedCount(12, 12)`. Also with `-vietnamese`. Add to `check.sh`. Expected: `FAILED puzzles`.
- [ ] **Step 2: Implement.**
- [ ] **Step 3: Run** `game/build.sh && game/check.sh`. Expected: every line `ok`.
- [ ] **Step 4: Pictures.** `shots.sh` gets `puzzle-list` and one picture per puzzle at its start. Look at all thirteen: every stone visible, the list fits the small window.
- [ ] **Step 5: The playtest guide** gets the step "after the lesson, solve puzzles 1 to 3, then the first game".
- [ ] **Step 6: Commit** `feat: twelve puzzles in the app`.

---

### Task 13: measure again, write it down, build

**Files:**
- Modify: `docs/superpowers/specs/2026-12-24-caro-5d-design.md` (sections 3.10, 4, 6), `docs/superpowers/specs/2026-12-25-hay-va-muon-choi-lai-design.md` (status, measured numbers), `docs/superpowers/specs/2026-12-25-cau-do-design.md` (status), `docs/playtest/huong-dan.md`

- [ ] **Step 1:** `duel 300 normal normal 2`, `duel 200 normal easy 2`, `duel 200 hard normal 2` when Hard exists. Put the numbers next to the ones of section 1 of the spec.
- [ ] **Step 2:** The whole suite from a clean build, `game/build.sh`, `game/check.sh`, `game/shots.sh`. Expected: all green.
- [ ] **Step 3:** The playtest guide names the new buttons, the levels, the sound key and the puzzles. The zip: `ditto -c -k --keepParent "Caro 5D.app" Caro5D-playtest.zip` in `game/out`, unpack and `diff -r`.
- [ ] **Step 4: Commit** `docs: what changed and how it measures now`.
