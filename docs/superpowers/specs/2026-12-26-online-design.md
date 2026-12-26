# Caro 5D: playing over the internet. Design

Date: 2026-12-26. Status: approved by you on 2026-12-26, both steps of section 6. Where the public server runs is decided later (section 8).

Adds to the [main design](2026-12-24-caro-5d-design.md), which left out "online play through our own server", and builds on the branch `feat/run`. **[You chose]** marks what you decided in the conversation. Everything else is my proposal, and you can change it.

## 1. Why

Two people can only play Caro 5D on one device today. Playing over the internet gives the game human opponents, and it is the easiest way to let friends try this version.

## 2. Goals

1. Play a friend with a room code, or a stranger with "Find an opponent". **[You chose]**
2. A small server of our own, in Go or Rust. **[You chose]**
3. Mac and Android play each other. Windows later needs no change to the server.
4. A lost connection or a closed app never loses a game with a friend.

**Not doing:** accounts, names, chat, ranking, spectators, notifications outside the app, several online games at once, looking for the mistake after a lost online game, items of a run in an online game.

**Must not happen:**
- Waiting for a stranger who has gone away, without an end.
- Two apps that show two different games.
- A second copy of the rules of the game, in another language.
- A server that keeps anything about a person.

## 3. Approaches

### The language of the server

| | What it gives | What it costs |
|---|---|---|
| **Go (my pick)** | the standard library has everything the server needs, so no outside packages; one file to run; already installed here | cannot run our rules, which are C# |
| Rust | as fast and as small, stricter compiler | needs outside packages for HTTP; more code for the same thing; cannot run our rules either |
| C# (not asked for) | could run our rules, so the server itself could refuse a wrong move | a bigger program to install |

**What this choice means:** a server in Go or Rust does not know whether a move is allowed. It passes turns on, and each app checks every turn it receives with the same rules it uses today. A cheater can only spoil a game, not win one with a wrong move. That is enough as long as nothing is at stake. A public ranking would need a server that checks the moves, so the C# rules would have to run next to it then.

### How the apps and the server talk

| | What it gives | What it costs |
|---|---|---|
| **Plain HTTP requests that wait (my pick)** | a request is answered when there is news, or after 25 seconds; a lost connection needs no special case, the app just asks again; no outside packages on either side | one open request for each player who waits |
| WebSocket | less traffic | an outside package in Go, and our own code for reconnecting |
| Direct between the two apps | no traffic through the server | often blocked by home routers, and needs a server anyway to find each other |

A turn of this game takes many seconds, so the speed of a WebSocket would not be noticed.

## 4. What the player sees

One new button on the start page, **Play online**, opens this page:

```
  Play online

  [ Find an opponent ]          full game, 2 minutes for each turn

  With a friend
  [ Make a room ]               First game | Full game
  Code [ ______ ]  [ Join ]

  [ Close ]
```

- **Make a room** shows a code of six letters and digits, without those that look alike (0 O, 1 I L), and a button that copies it.
- **Join** starts the game at once on both sides. The code works for one friend only.
- **Find an opponent** shows how long it has been looking. The player can go on playing the computer or a run meanwhile. When somebody is found, ten seconds are counted down, then the online game opens. A run is kept as always. A single game against the computer is given up and does not count.
- Who plays X is drawn by lot. **Play again** needs both players, and swaps the sides.
- During the game the boxes say "You" and "Friend" or "Opponent", and against a stranger the time left for the turn. When the other app has not been heard from for 40 seconds, the strip says so.
- **Give up** ends the game as a loss. It asks first.
- With a friend, both can close the app. The start page then offers **Continue online game**.

### Turns

- A turn is sent when it is complete, all its stones together. The other app shows them one by one, as it does for the computer now.
- Inside a turn that is not complete, stones can be taken back as today. **The last stone completes the turn and cannot be taken back**, because the other player may have seen it. A turn is often one stone, so a wrong click counts. Jumps and cards still show a preview first.

### Time

- With a friend: no limit. A room is deleted seven days after its last turn.
- With a stranger: two minutes for each turn. When they are over, that player has lost. The server measures the time. Two minutes is a first guess, one number on the server, to be changed after people have played.

### What it leaves behind

Won and lost games against strangers are counted on the device, like those against the computer. No points. Online games are saved as files, like the others.

## 5. How it works

### The room is a list of lines

The server keeps one thing for each room: a list of lines that only grows.

```
game 1 full 48213377 0      the number of the game, which game, the seed of its first stones, the seat that plays X
turn 1 <moves>              odd turns are X, even turns O
turn 2 <moves>
last 3 <moves>              the same, for the turn that ended the game
resign 1  /  timeout 1      this seat gave up, or its time was over
stop 0                      this seat read a turn that the rules do not allow
again 0                     this seat wants another game
again 1
game 2 full 90211845 1      sides swapped
left 0                      this seat has gone and does not come back
```

A seat is 0 for whoever made the room and 1 for whoever joined.

- Both apps build the game from these lines with `GameState.TryApply` and `Opening.On`. The seed comes from the server, so neither player can choose the first stones.
- Coming back after a lost connection means reading the list again. There is no other state that could differ.
- The server checks only what it can know: whose turn number is next, that the seat may write it, sizes, and the time.
- An app that reads a turn the rules do not allow stops the game and says "The other app sent a move that is not allowed." Nobody wins, nothing is counted.

### Requests

| Request | Answer |
|---|---|
| `POST /rooms` with the rules version, which game and a secret | the code |
| `POST /rooms/{code}/join` with the rules version and a secret | accepted, or why not |
| `POST /find` with the rules version and a secret | the code and the seat: in a room where a stranger waits right now, or in a new one to wait in |
| `GET /rooms/{code}?from=N` | the lines from N on; waits up to 25 seconds for a new one |
| `POST /rooms/{code}` with one line | accepted, or why not |

The secret is 128 random bits that the app chooses. It goes with every later request and is what a seat belongs to. Asking twice for a seat, or sending the same turn twice, changes nothing, so an app that did not hear the answer simply asks again.

**Rules version:** a number that goes up whenever the same moves could lead to a different game. Only apps with the same number meet, and otherwise the player reads "One of you has an older version." A test fixes the first stones of a few seeds and the end of a few games, and tells whoever breaks it to raise the number.

### Safety

- The server listens on this machine only. The outside reaches it over HTTPS, through what stands in front of it.
- Limits: 4 KB for a request, 400 bytes for a line, 1,000 lines for a room before a new game is refused, 10,000 rooms, 10 new rooms and 30 wrong codes a minute from one address.
- No names, no accounts, no addresses in files. A room holds moves and two secrets, and is deleted after seven days.
- Everything an app reads from the server is checked like a file somebody else wrote.

### Where the code goes

| Place | What |
|---|---|
| `server/` (new, Go) | rooms, the queue, the time, one file for each room so that a restart loses nothing |
| `rules/Caro5D.Play/OnlineRoom.cs` (new) | from lines to a game, and from a turn to a line; no network, so it is tested like the rest |
| `rules/Caro5D.Play/OnlineClient.cs` (new) | the requests |
| `rules/Caro5D.Play/OnlinePlay.cs` (new) | keeps asking, keeps sending, tries again after a failure; the app and the lab use the same code |
| `rules/Caro5D.Play/Session.cs` | a side that is played from elsewhere, next to the side the computer plays |
| `game/Assets/Scripts/` | the page, the texts in both languages, the remote side in the place where the computer moves now |

## 6. Steps

1. **A friend by code.** Server, page, rooms, Play again, coming back. Runs on this Mac behind the Tailscale link that the downloads use, so it works between your own devices at once.
2. **Strangers.** Queue, clock, giving up, counting, playing on while waiting. Needs a public server, see section 8.

Each step ends with builds for Mac and Android behind the same link.

## 7. Checks

- Go tests: order of turns, a third player, the same turn twice, a restart in the middle of a game, time that runs out, every limit.
- C# tests: lines to a game, broken and unfair lines, the rules version.
- Two computer players play 100 whole games through the real server, with connections cut at random. Both sides must end with the same game.
- App checks against a server on this machine: make, join, a whole game, close and continue, play again.
- Not possible here: a real Android device, and two real people on two networks. That test is yours.

## 8. Open

**Where the public server runs** has to be decided before step 2, not before step 1:

| | What it gives | What it costs |
|---|---|---|
| **A small rented server (my pick)** | always on | a few dollars a month, an account and an address name that you set up |
| This Mac through Tailscale Funnel | no rent | only while this Mac is on; Funnel is not turned on in your Tailscale network now; the public address shows the name of this Mac |

**An empty queue:** with few players, "Find an opponent" will often find nobody. That is why it lets you play on while it looks.

## 9. Built on 2026-12-26

Both steps of section 6. What turned out differently, or was decided on the way:

- **The app chooses the secret of its seat,** not the server. Otherwise a lost answer to "Join" would take the seat, and nobody could sit on it.
- **The code is typed on the page itself,** with the keyboard, with "Paste", and on a phone with a pad of letters. "Paste" also finds the code inside a sentence.
- **A game with a stranger counts only after both have played.** Somebody may stop looking in the very moment when another one is found.
- **Leaving a room tells the other side.** "Play again" is gone then.
- A room takes no further game after 1,000 lines, which is about fifty games.

What was checked, on this machine only: 175 whole games between computer players through the real server, with one request in ten cut before it arrived and one answer in ten lost, and the server killed twice in the middle; both sides had the same game every time. The app was driven by mouse and by fingers through a room of a friend, a search, running out of time on both sides, closing the app in the middle of a turn, and a run that waits meanwhile.

**Not checked by anybody:** two people on two networks, a phone, a phone that sleeps in the middle of a game.
