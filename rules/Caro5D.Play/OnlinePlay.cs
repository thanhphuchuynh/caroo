using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>Why there is no room.</summary>
    public enum OnlineError { None, NoRoom, Full, Version, Busy }

    /// <summary>
    /// One seat in a room on the server: keeps asking for news, sends what the player does, and tries again until it gets
    /// through. That goes on next to the drawing. What has arrived is only handed over by <see cref="Tick"/>, so whoever
    /// calls it sees nothing change in between.
    /// </summary>
    public sealed class OnlinePlay : IDisposable
    {
        const string CodeShape = "[ABCDEFGHJKMNPQRSTUVWXYZ23456789]{6}";
        static readonly string version = OnlineRoom.RulesVersion.ToString(CultureInfo.InvariantCulture);

        readonly HttpClient http;
        readonly CancellationTokenSource listening = new CancellationTokenSource(), over = new CancellationTokenSource();
        readonly ConcurrentQueue<Action> arrived = new ConcurrentQueue<Action>();
        readonly Stopwatch clock = Stopwatch.StartNew();

        /// <summary>The seat belongs to whoever knows this. It is chosen here, so asking for a seat twice gives the same one.</summary>
        string secret = NewSecret();

        /// <summary>The room as the requests see it. The properties follow with the next tick.</summary>
        (string Code, int Seat) place = ("", 0);

        Task entering = Task.CompletedTask, sending = Task.CompletedTask;
        volatile CancellationTokenSource? reading;
        (int Index, TaskCompletionSource<Move?> Move)? awaited;
        (TimeSpan At, int? Left, int Away) heard;

        /// <param name="handler">Something that answers instead of the internet, for a check.</param>
        public OnlinePlay(Uri server, HttpMessageHandler? handler = null)
        {
            http = handler == null ? new HttpClient() : new HttpClient(handler);
            http.BaseAddress = server;
            // A read is answered after 25 seconds, also without news.
            http.Timeout = TimeSpan.FromSeconds(40);
            http.MaxResponseContentBufferSize = 1 << 20;
        }

        /// <summary>What the friend types in, once there is a room.</summary>
        public string Code { get; private set; } = "";

        public bool IsStranger { get; private set; }

        /// <summary>Null until there is a seat.</summary>
        public OnlineRoom? Room { get; private set; }

        public OnlineError Error { get; private set; }

        /// <summary>True while the server cannot be reached. It is tried again all the time.</summary>
        public bool IsCut { get; private set; }

        /// <summary>What went wrong last, for the log.</summary>
        public string Problem { get; private set; } = "";

        /// <summary>For the turn that goes on, or null when no clock runs.</summary>
        public int? SecondsLeft => heard.Left is int left ? Math.Max(0, left - Since) : (int?)null;

        /// <summary>For how long the other app has not been heard from.</summary>
        public int SecondsAway => heard.Away == 0 ? 0 : heard.Away + Since;

        int Since => (int)(clock.Elapsed - heard.At).TotalSeconds;

        /// <summary>How long to wait after the first failure. After every other one it is twice as long, up to eight times.</summary>
        public TimeSpan FirstPause { get; set; } = TimeSpan.FromSeconds(1);

        /// <summary>Makes a room for a friend.</summary>
        public void Make(bool full) => Enter("rooms", $"{version} {(full ? "full" : "first")} {secret}", text => (text, 0));

        /// <summary>Takes the second seat in the room of a friend.</summary>
        public void Join(string code)
        {
            code = string.Concat(code.Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();
            if (!Regex.IsMatch(code, $"^{CodeShape}$")) arrived.Enqueue(() => Error = OnlineError.NoRoom);
            else Enter($"rooms/{code}/join", $"{version} {secret}", _ => (code, 1));
        }

        /// <summary>Looks for a stranger.</summary>
        public void Find()
        {
            IsStranger = true;
            Enter("find", $"{version} {secret}", text => (text.Split(' ')[0], text.EndsWith(" 1", StringComparison.Ordinal) ? 1 : 0));
        }

        /// <summary>What to keep for <see cref="GoOn"/>, or nothing when there is no room any more.</summary>
        public string Write() => Room == null || Error != OnlineError.None || listening.IsCancellationRequested ? ""
            : $"{(IsStranger ? "stranger" : "friend")} {place.Code} {secret} {place.Seat}";

        /// <summary>Back into a room after the app was closed.</summary>
        /// <exception cref="FormatException">That is no room.</exception>
        public void GoOn(string kept)
        {
            var parts = Regex.Match(kept, $"^(friend|stranger) ({CodeShape}) ([a-zA-Z0-9]{{20,64}}) ([01])$");
            if (!parts.Success) throw new FormatException($"\"{kept}\" is no room.");
            (IsStranger, secret) = (parts.Groups[1].Value == "stranger", parts.Groups[3].Value);
            Sit((parts.Groups[2].Value, parts.Groups[4].Value == "1" ? 1 : 0));
            Tick();
            _ = Task.Run(Listen);
        }

        /// <summary>Hands over what has arrived.</summary>
        public void Tick()
        {
            while (arrived.TryDequeue(out var news)) news();
            if (awaited is (int Index, TaskCompletionSource<Move?> Move) wanted && Room != null && Room.State.History.Count > wanted.Index)
            {
                awaited = null;
                wanted.Move.SetResult(Room.State.History[wanted.Index]);
            }
        }

        /// <summary>The move with this place in the history, once it is known. Only the last one that was asked for comes.</summary>
        public Task<Move?> MoveAt(int index)
        {
            var move = new TaskCompletionSource<Move?>();
            awaited = (index, move);
            Tick();
            return move.Task;
        }

        /// <summary>Sends the turn, when it is complete.</summary>
        public void Play(GameState state)
        {
            if (Room!.Turn(state) is string line) Send(line);
        }

        public void Resign() => Send("resign");

        /// <summary>Asks for another game. It begins when the other side wants it too.</summary>
        public void Again() => Send("again");

        /// <summary>
        /// Leaves for good: gives up a game that goes on, and tells the server that this seat is empty. That may still take a
        /// moment, but nothing changes here any more.
        /// </summary>
        public void Leave()
        {
            listening.Cancel();
            var before = sending;
            sending = Task.Run(async () =>
            {
                // A seat that was asked for just now would stay taken, with somebody waiting on the other side.
                over.CancelAfter(TimeSpan.FromSeconds(20));
                await entering.ConfigureAwait(false);
                await before.ConfigureAwait(false);
                if (place.Code != "" && await Deliver("left").ConfigureAwait(false) == "going-on")
                {
                    await Deliver("resign").ConfigureAwait(false);
                    await Deliver("left").ConfigureAwait(false);
                }
                Dispose();
            });
        }

        /// <summary>Asks again at once: a phone that slept may still wait for an answer that never comes.</summary>
        public void Hurry()
        {
            try
            {
                reading?.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // It was answered just now.
            }
        }

        public void Dispose()
        {
            listening.Cancel();
            over.Cancel();
            http.Dispose();
        }

        static string NewSecret()
        {
            var bytes = new byte[16];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(bytes);
            return string.Concat(bytes.Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
        }

        void Sit((string Code, int Seat) seat)
        {
            place = seat;
            arrived.Enqueue(() => (Code, Room) = (seat.Code, new OnlineRoom(seat.Seat)));
        }

        void Enter(string path, string body, Func<string, (string Code, int Seat)> read) => entering = Task.Run(async () =>
        {
            for (var pause = FirstPause; !over.IsCancellationRequested; pause = Longer(pause))
            {
                var answer = await Ask(HttpMethod.Post, path, body, over.Token).ConfigureAwait(false);
                var seat = answer.Status == 200 ? read(answer.Text) : ("", 0);
                if (Regex.IsMatch(seat.Item1, $"^{CodeShape}$"))
                {
                    Sit(seat);
                    _ = Task.Run(Listen);
                    return;
                }
                var error = answer.Status switch
                {
                    404 => OnlineError.NoRoom,
                    409 => answer.Text == "version" ? OnlineError.Version : OnlineError.Full,
                    429 => OnlineError.Busy,
                    _ => OnlineError.None,
                };
                if (error != OnlineError.None)
                {
                    arrived.Enqueue(() => Error = error);
                    return;
                }
                await Pause(pause, listening.Token).ConfigureAwait(false);
                if (listening.IsCancellationRequested) return;
            }
        });

        async Task Listen()
        {
            var (from, pause) = (0, FirstPause);
            while (!listening.IsCancellationRequested)
            {
                using var hurry = CancellationTokenSource.CreateLinkedTokenSource(listening.Token);
                reading = hurry;
                var answer = await Ask(HttpMethod.Get, $"rooms/{place.Code}?from={from}", "", hurry.Token).ConfigureAwait(false);
                reading = null;
                if (hurry.IsCancellationRequested && answer.Status == 0) continue;
                switch (answer.Status)
                {
                    case 200:
                        var lines = answer.Text == "" ? new string[0] : answer.Text.Split('\n');
                        from += lines.Length;
                        pause = FirstPause;
                        var now = (clock.Elapsed, answer.Left, answer.Away ?? 0);
                        arrived.Enqueue(() =>
                        {
                            heard = now;
                            foreach (var line in lines) Read(line);
                        });
                        continue;
                    case 403:
                    case 404:
                        arrived.Enqueue(() => Error = OnlineError.NoRoom);
                        return;
                    case 400 when from > 0:
                        // The server knows less than it did. What it still has counts for both sides.
                        from = 0;
                        var seat = place.Seat;
                        arrived.Enqueue(() => Room = new OnlineRoom(seat));
                        continue;
                }
                await Pause(pause, listening.Token).ConfigureAwait(false);
                pause = Longer(pause);
            }
        }

        void Read(string line)
        {
            if (Room!.IsBroken) return;
            try
            {
                Room.Read(line);
            }
            catch (FormatException error)
            {
                Problem = error.Message;
                Room.Break();
                Send("stop");
            }
        }

        void Send(string line)
        {
            var before = sending;
            sending = Task.Run(async () =>
            {
                await before.ConfigureAwait(false);
                await Deliver(line).ConfigureAwait(false);
            });
        }

        /// <summary>Sends a line until the server has answered. Gives the word with which it said no, or nothing.</summary>
        async Task<string> Deliver(string line)
        {
            for (var pause = FirstPause; !over.IsCancellationRequested; pause = Longer(pause))
            {
                var answer = await Ask(HttpMethod.Post, $"rooms/{place.Code}", line, over.Token).ConfigureAwait(false);
                if (answer.Status == 200) return "";
                if (answer.Status >= 400 && answer.Status < 429) return answer.Text;
                await Pause(pause, over.Token).ConfigureAwait(false);
            }
            return "";
        }

        TimeSpan Longer(TimeSpan pause) => TimeSpan.FromTicks(Math.Min(pause.Ticks * 2, FirstPause.Ticks * 8));

        static Task Pause(TimeSpan pause, CancellationToken token) => Task.Delay(pause, token).ContinueWith(_ => { }, TaskScheduler.Default);

        /// <summary>One request. The status is 0 when there was no answer.</summary>
        async Task<(int Status, string Text, int? Left, int? Away)> Ask(HttpMethod method, string path, string body, CancellationToken token)
        {
            try
            {
                using var request = new HttpRequestMessage(method, path);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secret);
                if (body != "") request.Content = new StringContent(body, Encoding.UTF8, "text/plain");
                using var answer = await http.SendAsync(request, token).ConfigureAwait(false);
                var text = (await answer.Content.ReadAsStringAsync().ConfigureAwait(false)).Trim();
                var status = (int)answer.StatusCode;
                arrived.Enqueue(() => IsCut = status >= 500);
                return (status, text, Number("X-Left"), Number("X-Away"));

                int? Number(string name) => answer.Headers.TryGetValues(name, out var values)
                    && int.TryParse(values.First(), NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : (int?)null;
            }
            // Whatever keeps a request from its answer is the same for the player: no connection.
            catch (Exception error)
            {
                if (!token.IsCancellationRequested) arrived.Enqueue(() => (IsCut, Problem) = (true, $"{method} {path.Split('?')[0]}: {error.GetBaseException().Message}"));
                return (0, "", null, null);
            }
        }
    }
}
