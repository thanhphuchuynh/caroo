# Caro 5D: a run with items. Design

Date: 2026-12-25. Status: approved by you on 2026-12-25, all three steps of section 10.

Adds to the [main design](2026-12-24-caro-5d-design.md) and builds on the branch `feat/worth-replaying` ([opponent, next game, sound](2026-12-25-hay-va-muon-choi-lai-design.md), [puzzles](2026-12-25-cau-do-design.md)). **[You chose]** marks what you decided in the conversation. Everything else is my proposal, and you can change it.

## 1. Why

The game gives one reward per game: a win or a loss after about five minutes (13 turns). Between the first stone and the last there is tension but nothing to enjoy, and nothing that a player keeps for the next game except a tally. You said it plainly: the addictive part, the dopamine, is missing.

Balatro, which the project has pointed at from the start, rewards at three speeds: every hand (numbers go up), every round (a shop), every run (cleared or lost, something unlocked). This design gives Caro 5D the same three speeds without changing what a game is.

## 2. Goals

1. **Seconds:** during a game against the computer, good moves pay points that are seen and heard, several times per game.
2. **Minutes:** between games the player spends those points on items that change the next games.
3. **Half an hour:** a run of eight opponents has an end, cleared or lost, and leaves something behind: a record, and items unlocked for later runs.
4. The points push the player towards what is special about this game: rows across two boards, going back in time, cards.

**Not doing:** changing the rule that five in a row wins. Items that change which rows count ("4+1 counts", "inherited stones count across boards"). Online play, leaderboards, Steam achievements. Characters and story. Sound recordings.

**Must not happen:**
- A run decided by which items the shop happened to offer. It must be possible to clear a run with any items, and no item may make it automatic.
- Points for stalling. A player must never earn more by not finishing a game.
- The computer holding something the player cannot see.
- A newcomer losing the first game of a run most of the time.
- A shop that takes longer than a game.

## 3. Approaches

| Approach | What it gives | What it costs |
|---|---|---|
| **A. A run with items [You chose]** | reward at all three speeds; keeps the game that measures well (13 turns, no draws, three levels of computer) | a real project; items that bend rules need rule work one by one |
| B. Rows score points and the game goes on | closest to a hand of Balatro, a big number every 30 seconds | replaces the core: the computer, the search for forced wins and the 12 puzzles all assume that a row ends the game; nobody knows whether it plays well |
| C. Feedback only: callouts, a score after each game | about a day of work, better feel | no new reason to come back |

Inside A, what points are for:

| | What it gives | What it costs |
|---|---|---|
| **Coins for a shop [You chose]** | items that raise points pay for stronger items, which is where builds come from | prices and a second kind of item to balance |
| Score only, one free item after each win | simple | items that raise points hardly matter |

## 4. Points in a game

Points appear in every game against the computer. In free play they add up to a score for that game. In a run they are coins.

They are worked out when a turn of the player ends, from the game before and after that turn:

| What the player did | Points | Limit |
|---|---|---|
| Stopped a row of the computer that it could have finished next turn | +5 | 3 per turn, 6 per game |
| Made a row that can be finished next turn (what the app marks as a near win) | +10 | 2 per turn, 6 per game; each row once per game |
| Made a double threat: ordinary stones cannot stop every row | +50 | once per turn |
| Went back in time | +30 | 2 per game |
| Played a card | +20 | per card |
| Won with a row on one board | +100 | |
| Won with a row across two boards | +250 | |
| Won fast | +10 for every turn under 12 | |

- A lost game pays nothing.
- **Once a win is passed up, only the win pays.** When a stone would have won at the start of a turn, an ordinary one or one that goes back, and the player did not win in that turn, that turn and every later one pay nothing for blocks, threats, double threats, going back or cards. The win itself still pays, with its bonus for speed.
- That rule, "each row once per game" and the limits per game are what keeps stalling from paying. Without them a new double threat every turn (+50) would beat finishing the game (10 lost for a slower win). The builder check found this, and the builder of the points found three ways around a weaker rule; with this one, in all three, stalling pays less than winning at once (210 against 240, 340 against 360, 230 against 240).
- **Exactly, as built:**
  - A turn is every run of the player's stones with no stone of the other side between them. A win in turn N under 12 pays 10 x (12 - N).
  - A threat is a row of five cells with no enemy stone that needs one more stone on one board, or one on each of two neighbouring boards, on boards the player can play next turn. The same five cells on the same timelines are one row, whatever the board numbers.
  - A block is a stone on the board that follows one of the row's boards, on one of the cells the computer still needed.
  - The Clean sheet is decided from the hand: as many cards at the end as at the start.
  - Bot against bot, the side that won earned 265 to 515 points in a game.
- The numbers are a starting point. The lab tunes them (section 9).
- **What the player sees:** each payment pops next to the strip that says whose turn it is, for example `+10 Threat`, `+50 Double threat`, `+30 Back in time`, with a tick that rises in pitch when several come together. The player's label shows the total.
- **Taking a stone back** takes its points back: the score is always what the game on the table is worth.
- **Free play:** the result strip adds the score and the best score against that level, for example `Score 340 · best 520`. A practice game shows its score but does not set a best.
- No points in the lesson, in puzzles, or between two people.

## 5. The run

```
RUN · opponent 3 of 8                                   coins 240

 1 ✓        2 ✓       3          4 BOSS      5         6          7         8 BOSS
 Easy       Easy      Normal     Normal      Normal    Hard       Hard      Hard
 slips      slips     slips      slips now   slips now slips      slips     slips now
 a lot,     now and   a lot,     and then,   and then  a lot,     a lot     and then,
 no cards   then      no cards   you move              no cards             two of each
 for anybody                     second                                     card
```

- **Eight opponents**, harder each time, with a boss at 4 and at 8. Each is a level of the computer, the hand it gets, and at most one twist. Everything about the opponent is shown before the game.
- Opponents 1 and 2 are the easy level with slips: about every third, then every tenth stone is a random one next to the stones on the board. Without that, a newcomer modelled by the easy level would lose the first game 4 times out of 10. A stone that wins at once is never slipped.
- Any opponent may slip, and its card says how often. The lab sets these numbers (section 9): the sketch above shows the levels, not the final strength.
- The player's hand is the usual one (back in time once, one Expand, one Rotate; no cards against opponent 1), with two stones of each side on the board, plus what the items add.
- **Win:** the points of that game become coins, and the shop opens.
- **Lose once: the run is over.** The run's score is every coin earned in it.
- **Taking back** works only inside the turn that goes on, as between two people. Otherwise no game of a run could be lost.
- **Saved** after every stone and every purchase, so a run survives closing the app. A game that was going on is continued where it was, with the help that was already used. Leaving a game for the start screen does the same: the run waits. (Starting the game again would be a free second try, which "lose once" forbids.)
- A run can be given up from the start screen. It ends where it stood and counts for the records.
- The tally of free play does not count games of a run.

## 6. The shop

```
SHOP · before opponent 4 (BOSS: you move second)          coins 240

 ┌ Stamp ──────────┐  ┌ Highlighter ────┐  ┌ Hourglass ──────┐
 │ You start with  │  │ Rows across two │  │ Go back in time │
 │ one more stone  │  │ boards pay x2   │  │ to any board    │
 │        300 coins│  │        200 coins│  │        400 coins│
 └─────────────────┘  └─────────────────┘  └─────────────────┘

 Yours (2 of 5):  [Tape]  [Time card]          [ Other three: 50 ]

                        [ Next opponent ]
```

- Three items, drawn from the unlocked ones the player does not hold. The player buys any number they can afford. Coins that are left carry over.
- "Other three" costs 50 coins, and 50 more each time in the same shop.
- **Five items at most.** With five, buying means dropping one, without getting coins back. That is what makes the choice a choice.
- What the shop offers comes from a seed saved with the run, so closing the app does not give other items.

## 7. Items

Sixteen to begin with, in the language of the desk: things from a pencil case. Eight are there from the first run; the other eight are unlocked (section 8).

| Item | What it does | Kind |
|---|---|---|
| Stamp | you start with one more stone on the board | hand |
| Tape | one more Expand card | hand |
| Compass | one more Rotate card | hand |
| Correction pen | the opponent starts with one stone less | hand |
| Highlighter | rows across two boards pay double, as threats and as wins | points |
| Time card | going back in time pays 40 more | points |
| Red pen | a double threat pays +100 | points |
| Stopwatch | the bonus for a fast win counts three times | points |
| Clean sheet | +60 for a win without playing a card | points |
| Piggy bank | when a game starts, +1 coin for every 10 you hold, at most +30 | points |
| Sticker | the first item of every shop costs half | points |
| Eraser | once per game, take back your last turn after the computer has answered, also when that answer won the game | help |
| Magnifier | once per game, a hint: a stone that wins by force, or else one that holds | help |
| Hourglass | go back to any board, also before the last jump | rule |
| Big sheet | games start on boards of 9 by 9, for both sides | rule |
| Second notebook | games start with two timelines, for both sides | rule |

- "Points" items need no change to the rules, and of the "hand" items only Tape and Compass do: a second card of a kind (section 10). "Help" items reuse the hint and the take-back that exist. "Rule" items need the small rule changes of section 10.
- The Eraser is a second chance in every game. It does not save a game that was lost two turns before, and it is priced at the top of the range.
- The first eight: Stamp, Tape, Compass, Highlighter, Time card, Red pen, Stopwatch, Eraser.
- Prices between 150 and 450 coins. A game pays roughly 250 to 450, so a win buys about one item, and items that raise points buy more later. The lab sets the prices.

## 8. What stays after a run

```
RUN OVER at opponent 5                    RUN CLEARED
score 1,180 · best 1,640                  score 2,310 · new best
furthest: opponent 6                      runs cleared: 1
New item for later runs: Hourglass        New item for later runs: Third notebook

        [ New run ]                               [ New run ]
```

- Records: best score, furthest opponent, runs cleared.
- Items are unlocked by getting somewhere for the first time, two each: reaching opponent 4, beating the boss at 4, reaching opponent 8, clearing a run.
- The start screen shows a run that is going on: `Continue run · opponent 3 of 8 · 240 coins`. "Run" is the main button there. Free play, puzzles and the lesson stay where they are.

## 9. Balance, before a person plays

A new lab command lets the computer play whole runs: `run <runs> <level of the player>`. The player buys the first item it can afford. It prints how far the runs get, how often a run is cleared, coins per game, and which items were bought. Help items do nothing for it.

The targets hold and the ladder moves: how often each opponent slips, and what it holds, is tuned together with the points and the prices until:

| The player is modelled by | Target |
|---|---|
| the easy level | beats opponent 1 at least 75% of the time, opponent 2 at least 60% |
| the normal level | reaches opponent 5 in at least half of its runs; clears 10 to 30% |
| the hard level | clears 40 to 70% |
| any level | after a win the player can afford at least one of the three items in 80% of the shops; a cleared run ends with 4 or 5 items |
| the normal level | holding any one item from the first game on, it clears less than twice as often as with none |

The measured strengths say how far the first ladder is from this: the normal level beats itself 57% of the time when it moves first, and the hard level 34%. For 10% of runs to be cleared, the eight opponents have to be beaten three times out of four on average, so most of them will slip.

An earlier target, "no item is bought in fewer than 3% or more than 40% of shops", is gone: with a buyer that takes the first item it can afford it measures the place in the shop, not the item.

These are stand-ins. No person has played yet, and the first playtest sets the real numbers.

### Measured on 2026-12-26

One board, two stones of each side on it, one jump for each player and no energy. The Easy level goes back in time too. The new Stamp costs 300 and the new Correction pen 350; the other prices of section 7 did not have to change.

| # | Level | Stones that are slips | Holds | |
|---|---|---|---|---|
| 1 | Easy | 30% | no cards | nobody has cards |
| 2 | Easy | 10% | the usual hand | |
| 3 | Normal | 25% | no cards | |
| 4 | Normal | 20% | the usual hand | boss, you move second |
| 5 | Normal | 15% | the usual hand | |
| 6 | Hard | 8% | no cards | |
| 7 | Hard | 22% | the usual hand | |
| 8 | Hard | 12% | two of each card | boss |

| The player is modelled by | Target | Measured |
|---|---|---|
| the easy level (300 runs, first eight items) | beats opponent 1 at least 75%, opponent 2 at least 60% | 87%, 75% |
| the normal level (100 runs) | reaches opponent 5 in at least half; clears 10 to 30% | 59%; 19% |
| the hard level (40 runs) | clears 40 to 70% | 50% |
| any level | can afford an item in 80% of the shops; a cleared run ends with 4 or 5 items | 98%; 5 |

Against each other, on the same start for both colours: Normal beats Easy in 86% of 400 games. Hard beats Normal in about 75% of 160 games, where it was 88% on an empty board: some starts are half decided before the first move, and games are shorter. More trials, more stones to try, and other margins did not change that, and trying only from the twelfth stone on made it worse (63%). Two Easy players no longer draw (18% before), and their longest tenth of games is 25 turns instead of 45.

Held from the first game on, the Stamp clears 27% of 60 runs and the Correction pen 32%, against 19% with neither. The Battery and the Old photo, which they replace, changed nothing.

With so few runs a share of 20% can be off by 4 to 5 points. The items that only pay points, and the Eraser and the Magnifier, do nothing for a computer that plays the player, so only people can say what they are worth. Again with `run 200 normal` and `run-with Stamp 120 normal` in the lab, two to four minutes each.

## 10. How it is built

- **Everything that decides is in `Caro5D.Play`**, pure C# with NUnit tests: the points of a game (worked out from the game itself, so taking back needs no special case), the run (opponents, coins, items, shop, what is unlocked, its saved text), and the advice for the Magnifier. Unity draws, plays sounds and stores text.
- **Rules, small and exact** (`Caro5D.Rules`):
  - A player may hold up to 3 Expand and 3 Rotate cards (now 1 each).
  - A player may go back to any board, also before the last jump.
  - Stones may lie on the board before the first move.
  - A game may start with boards of 9 by 9, and with 3 timelines.
  - A board cannot grow beyond 11 by 11. With more Expand cards and larger boards this can now be tried, so it becomes a move that is not allowed, with its own text.
  - A saved game writes these, and old saved games still read.
- **The app:** the run's strip, coins and items by the player's label, the pops, the shop page, the page for the end of a run, the button on the start screen. All in the paper look that exists. New sounds from the code that makes the others: a coin, a purchase.
- **Three steps, each one playable**, in this order: (1) points and pops in every game against the computer; (2) the run with its shop, the ladder, the eleven hand and points items, saving, and the lab command; (3) the three rule items, the two help items, the twists of the bosses that need them, and the unlocks. The rule changes are all built before step 2, because Tape, Compass and the last boss need a second card of a kind.

## 11. Checks

- Points: every line of the table in section 4 has a test with a game that pays it and one that does not; the limits; a stone taken back; a lost game pays nothing.
- The run: a run played to its end by a script, cleared and lost; coins and purchases; five items and dropping one; the same shop after closing and opening; what is unlocked.
- Rules: each change of section 10 with its own tests, and whole games of the computer with every item, so that the search and the hints agree with the rules.
- In the app, with the simulated mouse: a run from the start screen through two games and a shop; closing in a shop and continuing; losing; the pops and their sounds; both languages; the small window.
- The targets of section 9, measured with the lab command and written into this document.

## 12. Left to whoever builds it

The exact points and prices within the ranges given. How an item is drawn. Where the pops sit and how long they stay. The names of the opponents, if any. How the saved run looks as text.

## 13. My calls, for you to check

- Losing once ends the run.
- Points also show in free play, as a score per game.
- Five items at most, and dropping one gives nothing back.
- Opponents 1 and 2 make mistakes on purpose.
- Items are things from a pencil case.
- "Big sheet" and "Third notebook" change the game for both sides.
- The three steps of section 10, in that order.

After the builder check (2026-12-25), also mine:
- A turn that passes up a win pays nothing, and blocks and threats pay at most 6 times per game.
- The targets of section 9 hold, and the ladder is tuned to them. Any opponent may slip.
- A game of a run is continued after closing the app, not started again.
- The Eraser also takes back the turn that lost the game.
- A run can be given up, and counts.

## 14. As built (2026-12-25)

Everything of sections 4 to 8 is built, in all three steps. Where the result differs from the text above, or fills a gap in it:

- **Pops** sit under the player's own label (left for X, right for O), not beside the strip: in a narrow window the strip has no room beside it. Each pop has a tick one step of the scale higher than the one before. What a win paid comes after the sound of the win.
- **On the labels:** the player's label says the coins and, while the game goes on, what it has paid so far (`240 coins +120`), and shows the things as small drawings. Pressing one says what it does; the Eraser and the Magnifier are used that way, and are marked while they can be. The computer's label says which opponent this is and what is special about it.
- **A win is the run's at once. A loss is not**, until the player presses "End the run": that is where the Eraser is offered, and closing the app instead shows the lost game again.
- **The Magnifier** marks every stone of the turn, not one, and says how sure it is: "wins by force", "holds", or "nothing is certain here, this is what the hard level would play". The last is common in the middle of a game (28 of 108 turns of bot games) and can take several seconds. It is used up when the advice is shown; closing the app while it looks costs nothing.
- **The Sticker** halves the first place of the shop, also after "Other three".
- **"Other three"** shows three others, and cannot be asked for when there are none.
- **The start screen and the end of a run** say what unlocks the next two items ("Reach opponent 4 for two new items"). Not in the design; it gives the next run a reason.
- **A hand with two or three cards of a kind** counts them down on its button ("Expand x2").
- **The shop is left with its button only.** Enter leads into it, and pressed twice it would leave it again unseen.
- **Every game begins with one board**, in a run and outside it. A second one is there when somebody goes back in time. Decided by the user on 2026-12-25, after "why do I have to play two boards at once?". The Second notebook starts a game with two (it was a Third notebook with three until 2026-12-26). The rules page says why all boards that are due have to be played.
- **Taking something back never pops anything.** The points change on the label.
- **A drawn game** of a run is played again.
- **The rules page** has a paragraph on points and one on runs.
- **Kept between sessions:** the run as text under `run` (with the game that goes on as one line, and what help was used), the records and unlocked items under `run-book`. A text that cannot be read counts as none.
- **Not built:** a page that shows all sixteen items with the locked ones. An idea for later.

Checked: 1,118 unit tests, and 67 runs of the app without a window, among them a run from the start screen through two games and two shops, closing the app in a game and in a shop, losing, giving up, the boss as O, the Eraser after a lost game, the Magnifier, five items, each in English and in Vietnamese in a small window.

Not checked by anybody: how it plays for a person, and how it sounds.
- **No energy, and stones at the start** (2026-12-26, after a review the user agreed to). Two items became new ones: the Battery is the Stamp now and the Old photo the Correction pen, and a saved run that holds the old ones has the new ones. A run that was saved before goes on, but a game that was going on in it starts again, because its stones do not fit the new board. The stones of a game belong to the run: closing the app does not change them.
