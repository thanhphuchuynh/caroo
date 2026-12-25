# Caro 5D: a run with items. Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Reward at three speeds without changing what a game is: points that pop during a game, a shop between the games of a run, and records and unlocked items after a run.

**Architecture:** Everything that decides lives in `Caro5D.Play` (pure C#, NUnit): `Scoring` works the points out from a game, `Run` is an immutable run (opponents, coins, items, shop), `RunBook` is what stays after runs. `Caro5D.Rules` gets four small setup changes. `Caro5D.Lab` plays whole runs to balance them. Unity draws, plays sounds and stores two texts.

**Tech Stack:** C# 9 and netstandard2.1 for the libraries, net8.0 for Lab and tests (NUnit 4), Unity 6000.6.3f1 with UI Toolkit.

**Spec:** `docs/superpowers/specs/2026-12-25-run-with-items-design.md` (approved 2026-12-25, all three steps).

**Branch:** `feat/run`, on top of `feat/worth-replaying`. Local commits, no push, no merge into `main` without the user.

**Execution:** the user asked for several agents in parallel. Lanes R, P and H start at once, each in its own git worktree. Lane M starts when R is merged. Lane L starts when R, P, H and M are merged. The screens (lane U) are built in the main checkout by the coordinator, because `App.cs` and `Hud.cs` are shared by every screen.

**Status, 2026-12-25:** all lanes are done and merged on `feat/run`. The agent for lane L, the one for `Review.Better` and the final reviewer were stopped before they reported. Their work was finished by the coordinator: the tuning from the measurements that were there, the review search from the code that was there, and the final review by reading. That review was not done by a fresh pair of eyes.

## Global Constraints

- All dotnet commands go through `rules/dotnet.sh`.
- No copy of move legality outside `GameState.TryApply`.
- Every text a player reads is in `Texts` (a `partial` class; each lane adds its own file `Texts.<Lane>.cs`), through `Say(english, vietnamese)`. English is the default.
- Unity code holds no game state and no run state: it reads `Session`, `Scorer`, `Run`, `RunBook`.
- Every check of the app runs with `-batchmode`. No window, no sound. Batch mode never reads or writes `PlayerPrefs`.
- Agents in worktrees do not touch `game/`, do not run `game/build.sh`, and do not create `.meta` files. The coordinator makes them with `game/build.sh` when a lane is merged, and commits them.
- A test or check is seen failing before the code that makes it pass.
- Commit messages end with `Co-Authored-By: Claude Fable 5.2 <noreply@anthropic.com>`.
- Tests of one class: `rules/dotnet.sh build rules/Caro5D.Rules.Tests -c Release -v q`, then `rules/dotnet.sh vstest rules/artifacts/bin/Caro5D.Rules.Tests/release/Caro5D.Rules.Tests.dll --TestCaseFilter:"FullyQualifiedName~<Class>"`. The whole suite once per lane, at its end.

## Review Focus

1. A stone taken back after points popped: the total goes down by exactly those points, and nothing pops twice when the stone is played again.
2. The app closed in the shop and opened again: the same three items, the same prices, the same coins; nothing bought twice.
3. Five items held and a sixth bought: it cannot be bought until one is dropped, and the dropped one can come back in a later shop.
4. A run game left through "New game" or by closing the app in the middle: the run is neither lost nor advanced, and the game is continued where it was, with the Eraser and the Magnifier as used as they were.
5. A boss where the player moves second: points, the pops, the result strip and the review all speak about the right side.

---

## Lane R: rule changes (worktree agent)

Brief given to the agent: spec section 10 "Rules, small and exact".

**Produces:**
- `PlayerSetup(int energy, int expandCards, int rotateCards, bool flatJumps = false)`: cards 0 to 3; `bool FlatJumps`.
- `GameSetup(PlayerSetup x, PlayerSetup o, int timelines = 1, int radius = 3)`: timelines 1 to 3, radius 3 or 4; `int Radius`.
- `MoveError.BoardAtMax`, after `NoCardLeft`. Text: `"The board cannot grow any more."` / `"Bàn không to thêm được nữa."`
- `GameState.JumpCost` is the only place that knows what going back costs; `Threats.Past` asks it.
- `GameRecord` writes and reads the new values; a game without them is written byte for byte as before.

## Lane P: the points of a game (worktree agent)

Brief given to the agent: spec section 4, with the exact table below.

**Produces** (`rules/Caro5D.Play/Scoring.cs`, `Texts.Points.cs`, two sounds):

```csharp
public enum PointKind { Block, Threat, DoubleThreat, BackInTime, Card, Win, WinAcross, FastWin, CleanSheet }
public readonly struct Payment { public PointKind Kind { get; } public int Points { get; } public int Turn { get; } }
public sealed class Scorer { public Scorer(Side player, IReadOnlyCollection<Item>? items = null); public IReadOnlyList<Payment> Look(GameState game); }
public static class Scoring
{
    public static IReadOnlyList<Payment> Of(GameState game, Side player, IReadOnlyCollection<Item>? items = null);
    public static int Total(IReadOnlyList<Payment> payments);
}
```

- Block 5 (3 per turn, 6 per game), Threat 10 (2 per turn, 6 per game, each row once per game), DoubleThreat 50, BackInTime 30 (3 per game), Card 20, Win 100, WinAcross 250, FastWin 10 per turn under 12, CleanSheet 60 (item). A game that is over and not won by the player pays nothing.
- A turn that began with a win at hand (`Threats.WinningMove(start, allowJumps: false) != null`) and did not win pays nothing, and a row made in it is not paid later.
- Items: Highlighter (threat across two timelines 20, WinAcross 500), TimeCard (BackInTime 70), RedPen (DoubleThreat 100), Stopwatch (FastWin three times), CleanSheet.
- `Texts.Of(PointKind)`, `Texts.Pop(Payment)` (`"+10 Threat"`), `Texts.Score(score, best)` (`"Score 340 · best 520"` / `"Điểm 340 · cao nhất 520"`).
- `Sound.Coin`, `Sound.Purchase`, at the end of the enum.

## Lane H: help in a run (worktree agent)

**Files:** modify `rules/Caro5D.Play/Session.cs`; create `Advice.cs`, `Texts.Help.cs`; tests `RunSessionTests.cs`, `AdviceTests.cs`.

**Produces:**

```csharp
public sealed class Session
{
    public Session(GameState start, Side? computer = null, IReadOnlyCollection<Item>? items = null);   // items != null: a game of a run
    public bool IsRun { get; }
    public bool CanErase { get; }          // the Eraser, once per game, also after the computer's answer won
    public void Erase();                   // back to the start of the player's last turn that the computer answered
    public bool CanAdvise { get; }         // the Magnifier, once per game
    public GameState? TakeAdvice();        // marks it used and gives the game to look at
    public string Write();                 // one line: the stones and the help that was used
    public static Session Read(string line, GameSetup setup, Side? computer, IReadOnlyCollection<Item>? items);   // FormatException
}

public enum AdviceKind { Wins, Holds, Unsure }
public sealed class Advice
{
    public AdviceKind Kind { get; }
    public IReadOnlyList<Move> Moves { get; }     // the rest of the turn of the side to move
    public static Advice For(GameState state, long budget = 600_000);
}
```

- In a run a stone comes back only inside the turn that goes on.
- `Texts.Of(Advice)`, `Texts.Erased`.

## Lane M: the run (worktree agent, after R)

**Files:** create `rules/Caro5D.Play/Run.cs`, `RunBook.cs`, `Texts.Run.cs`; tests `RunTests.cs`, `RunBookTests.cs`, `RunTextTests.cs`.

**Consumes:** lane R's constructors, `Item`, `Level`, `Bot`, `Threats.WinningMove`. Not lane P: the coins of a game are handed in as a number. Not lane H: the game that goes on is kept as a line of text that `Session` writes.

**Produces:**

```csharp
public enum Twist { None, NobodyHasCards, YouMoveSecond }

public sealed class Opponent
{
    public int Number { get; }            // 1 to 8
    public Level Level { get; }
    public double Slips { get; }          // the chance that a stone is a random one
    public PlayerSetup Hand { get; }      // what the computer holds
    public Twist Twist { get; }
    public bool IsBoss { get; }
    /// The computer's stone: a win at once is always taken, then a slip with this chance, else the bot of the level.
    public Move Choose(GameState state, int seed);
}

public enum RunPhase { Game, Shop, Over, Cleared }

/// A run at one moment. Never changes; every step gives a new one.
public sealed class Run
{
    public const int MostItems = 5;
    public static IReadOnlyList<Opponent> Ladder { get; }
    public static int PriceOf(Item item);

    public static Run Start(int seed, IReadOnlyCollection<Item> unlocked);
    public RunPhase Phase { get; }
    public int Stage { get; }                       // how many opponents are beaten, 0 to 8
    public int Coins { get; }
    public int Score { get; }                       // every coin earned in the run
    public IReadOnlyList<Item> Items { get; }
    public Opponent? Opponent { get; }              // the one to play now, null when the run has ended
    public Side Player { get; }                     // X, or O when the opponent's twist says so
    public GameSetup Setup { get; }                 // the game against Opponent, with what the items change

    public IReadOnlyList<Item?> Offers { get; }     // in the shop: three places, null where one was bought or none was left
    public int Price(int offer);                    // with the Sticker, the first place costs half
    public int RerollPrice { get; }                 // 50, then 100, 150 in the same shop
    public bool CanBuy(int offer);                  // enough coins, and room for it

    public Run AfterGame(GameResult result, int points);   // won: coins and score grow, shop (or Cleared after the last); lost: Over; drawn: the same game again
    public Run Buy(int offer);
    public Run Drop(Item item);
    public Run Reroll();
    public Run LeaveShop();                         // the next opponent; the Piggy bank pays here
    public Run GiveUp();                            // Over, where it stood

    public string Game { get; }                     // the game against Opponent as far as it was played (a line of Session.Write), "" before its first stone
    public Run Playing(string game);                // remembers it; AfterGame and LeaveShop forget it

    public string Write();
    public static Run Read(string text, IReadOnlyCollection<Item> unlocked);   // FormatException for anything that is not a run
}

/// What stays after runs: records and unlocked items.
public sealed class RunBook
{
    public static RunBook New { get; }              // the eight items of the start, no records
    public IReadOnlyCollection<Item> Unlocked { get; }
    public int Best { get; }
    public int Furthest { get; }                    // the highest opponent number that was reached
    public int Cleared { get; }
    public RunBook After(Run ended, out IReadOnlyList<Item> newItems);
    public string Write();
    public static RunBook Read(string text);
}

```

**The ladder:**

| # | Level | Slips | Computer holds | Player's base hand | Twist |
|---|---|---|---|---|---|
| 1 | Easy | 0.25 | 6,0,0 | 6,0,0 | NobodyHasCards |
| 2 | Easy | 0.10 | 6,1,1 | 6,1,1 | |
| 3 | Normal | 0 | 3,0,0 | 6,1,1 | |
| 4 | Normal | 0 | 6,1,1 | 6,1,1 | YouMoveSecond, boss |
| 5 | Normal | 0 | 6,1,1 | 6,1,1 | |
| 6 | Hard | 0 | 6,0,0 | 6,1,1 | |
| 7 | Hard | 0 | 6,1,1 | 6,1,1 | |
| 8 | Hard | 0 | 9,2,2 | 6,1,1 | boss |

- Every game of a run starts with two timelines and boards of 7 by 7, unless an item says otherwise.
- **Items in `Setup`:** Battery +2 energy for the player. Tape +1 Expand, Compass +1 Rotate (not against opponent 1). OldPhoto: the computer has 2 energy less, not below 0. Hourglass: `flatJumps` for the player. BigSheet: radius 4. ThirdNotebook: three timelines.
- **Prices (to be tuned by lane L):** Battery 250, Tape 200, Compass 200, OldPhoto 300, Highlighter 200, TimeCard 150, RedPen 200, Stopwatch 150, CleanSheet 150, PiggyBank 250, Sticker 200, Eraser 250, Magnifier 150, Hourglass 400, BigSheet 300, ThirdNotebook 350.
- **The shop:** three different items the player does not hold, from the unlocked ones, chosen from the run's seed, the stage and the number of rerolls, so that `Read(Write())` gives the same offers. Fewer than three when not enough are left.
- **PiggyBank:** in `LeaveShop`, +1 coin for every 10 held, at most 30. It does not count for `Score`.
- **Slips:** a slipped stone is a random free cell next to a stone on a board to play (any free cell when there is none). A stone that wins at once is never slipped. Every opponent has a `Slips` number; lane L tunes them.
- **Unlocks**, two each, by the run that just ended: opponent 4 reached (`Stage >= 3`): OldPhoto, CleanSheet. Boss 4 beaten (`Stage >= 4`): PiggyBank, Sticker. Opponent 8 reached (`Stage >= 7`): Magnifier, Hourglass. Cleared: BigSheet, ThirdNotebook. Start: Battery, Tape, Compass, Highlighter, TimeCard, RedPen, Stopwatch, Eraser.
- **Texts** (`Texts.Run.cs`): `NameOf(Item)`, `About(Item)`, `Run`, `ContinueRun(run)`, `OpponentOf(run)`, `About(Opponent)`, `Boss`, `Shop`, `Coins(n)`, `OtherThree(price)`, `NextOpponent`, `Yours(held, most)`, `Drop`, `RunOver(opponent)`, `RunCleared`, `RunScore(score, best)`, `Furthest(opponent)`, `RunsCleared(n)`, `NewItem(item)`, `NewRun`. Wording as in the spec's sketches (sections 5 to 8); Vietnamese: "Vượt ải" for the run, "xu" for coins, "TRÙM" for boss, "Cửa hàng" for the shop.

**Tests first.** Every transition of `Run` (won, lost, drawn, the last opponent, buying, not enough coins, the sixth item, dropping, rerolling and its rising price, leaving); `Setup` for every item and every opponent, played as a whole game by `Bot` against `Opponent.Choose` without an exception; the same offers after `Read(Write())` at every point of a scripted run; a broken text throws `FormatException`; `RunBook.After` for runs that ended at each milestone, a run that was given up, and that an item is unlocked once; `Opponent.Choose` takes a win at once, slips about as often as it says over many seeds, and is the same for the same seed; `Playing` survives `Read(Write())`, also with every character a line of moves can hold.

## Lane L: the lab plays runs (worktree agent, after R, P and M)

**Files:** `rules/Caro5D.Lab/Program.cs`, `Match.cs` or a new `Runs.cs`; tests in `LabTests.cs`.

**Produces:** command `run <runs> <level of the player>`. The player is `Bot` at that level; it buys the first offer it can afford, repeats, never rerolls, never drops. One summary: how many runs ended at each stage, the share cleared, the mean coins of a won game by opponent, and for every item how often it was bought out of the shops where it was offered and affordable.

**Then tune** the ladder (how often each opponent slips, what it holds), the prices and the points until the targets of spec section 9 hold, changing only constants and the ladder table. Every change is one commit with the numbers before and after in its message. What cannot be reached is reported with numbers, not hidden.

## Lane U: the screens (coordinator, main checkout)

**Step 1, after P:** points in every game against the computer.
- `App` keeps a `Scorer` for the game. After every `Act`, `Undo` and rewind: `Look`, then the payments that are new since the last look pop next to the strip (`Texts.Pop`), each with `Sound.Coin`, 0.09 s apart. Payments that went away with a take-back just lower the total.
- The player's label shows the total. The result strip shows `Texts.Score(score, best)`; the best per level is remembered (`best-{level}`), only for games that count.
- Check `-points`: a scripted game with the mouse; the total on the label equals `Scoring.Total`; pops and coins heard for a threat and for the win; Z lowers the total and replaying does not pop twice; nothing in the lesson, in a puzzle, between two people.

**Step 2, after M:** the run.
- Start screen: main button `run` (`Texts.Run`, or `Texts.ContinueRun`). `App.StartRun()`, `App.Run`, `App.RunBook`; the run and the book are remembered as text under `run` and `run-book`, never in batch mode.
- In a game of a run: the strip under the turn shows `Texts.OpponentOf(run)` and the twist; the player's label shows coins and the items as small drawings with their names. The computer plays `Opponent.Choose`. Taking back only inside the turn. No tally, no "Back to board", no saved game file. After every stone the run remembers the game (`run.Playing(Session.Write())`), and "Continue run" reads it again; a line that cannot be read starts the game fresh.
- A win is given to the run at once (`AfterGame`), a loss when the player leaves the lost game or has no Eraser left. "New game" in a game of a run leads to the start screen without a question: the run waits. The start screen has "Give up" next to "Continue run", asked twice.
- After a win the shop page: three slips with name, text and price, the coins, the items held with `Drop`, `OtherThree`, `NextOpponent`. After the end of a run its page: `RunOver` or `RunCleared`, score and best, furthest, new items, `NewRun`.
- Check `-run`: the mouse wins two games against a computer that plays the first free cell, buys in the shop, drops, rerolls; the app is "closed and opened" (the texts read again) in the shop and in the middle of a game; then loses on purpose and sees the page of the end. In both languages and in the small window. Pictures of the shop and of the end.

**Step 3:** Eraser and Magnifier as buttons on the player's label (once per game), the boss where the player moves second, unlocks shown at the end of a run. Checks for each.

## The end

- The targets of spec section 9, measured, in the spec.
- The whole suite, `game/check.sh`, `game/shots.sh`, the playtest guide and the zip.
- One review of the whole branch by a fresh reviewer, one fix pass.
