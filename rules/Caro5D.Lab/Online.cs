using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Caro5D.Play;
using Caro5D.Rules;

namespace Caro5D.Lab
{
    /// <summary>Computer players that meet through the real server, with the code that the app uses.</summary>
    static class Online
    {
        /// <summary>As many rooms as one address may open in a minute: four for friends, and three where six strangers meet.</summary>
        const int Friends = 4, Strangers = 6;

        static readonly TimeSpan longest = TimeSpan.FromMinutes(4);

        /// <summary>One request in ten never arrives, and the answer to another one gets lost.</summary>
        sealed class BadConnection : DelegatingHandler
        {
            public static int Cuts;
            readonly Random dice;

            public BadConnection(int seed) : base(new SocketsHttpHandler()) => dice = new Random(seed);

            bool IsCut()
            {
                lock (dice) if (dice.Next(10) > 0) return false;
                Interlocked.Increment(ref Cuts);
                return true;
            }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            {
                if (IsCut()) throw new HttpRequestException("cut before the server heard it");
                var answer = await base.SendAsync(request, token);
                if (!IsCut()) return answer;
                answer.Dispose();
                throw new HttpRequestException("cut before the answer came");
            }
        }

        /// <summary>How a game looked at its end from one side.</summary>
        sealed record Seen(string Code, int Number, string Game, OnlineEnd End, Side? Winner, Side Mine);

        public static (string Summary, bool IsGood) Play(int games, Uri server)
        {
            var watch = Stopwatch.StartNew();
            var seed = 0;
            OnlinePlay New() => new OnlinePlay(server, new BadConnection(++seed)) { FirstPause = TimeSpan.FromMilliseconds(20) };
            var players = new List<Task<List<Seen>>>();
            for (var i = 0; i < Friends; i++)
            {
                var (host, guest) = (New(), New());
                var code = new TaskCompletionSource<string>();
                host.Make(i % 2 == 0);
                players.Add(Follow(host, games, seed, code));
                players.Add(Task.Run(async () =>
                {
                    guest.Join((await code.Task).ToLowerInvariant());
                    return await Follow(guest, games, 100 + seed);
                }));
            }
            for (var i = 0; i < Strangers; i++)
            {
                var stranger = New();
                stranger.Find();
                players.Add(Follow(stranger, games, seed));
            }
            var seen = Task.WhenAll(players).GetAwaiter().GetResult().SelectMany(s => s).ToList();

            var expected = (Friends + Strangers / 2) * games;
            var met = seen.GroupBy(s => (s.Code, s.Number)).ToList();
            var different = met.Where(g => g.Count() != 2 || g.Select(s => (s.Game, s.End, s.Winner)).Distinct().Count() != 1 || g.First().Mine == g.Last().Mine).ToList();
            var isGood = met.Count == expected && different.Count == 0 && met.All(g => g.First().End == OnlineEnd.Played || g.First().End == OnlineEnd.Resigned);
            foreach (var game in different.Take(3)) Console.WriteLine($"{game.Key}:\n{string.Join("\n", game)}");
            return ($"{met.Count} of {expected} games, {different.Count} not the same on both sides, {string.Join(", ", met.GroupBy(g => g.First().End).Select(g => $"{g.Key} {g.Count()}"))}, "
                + $"{met.Sum(g => g.First().Game.Split('\n').Length - 4)} stones, {BadConnection.Cuts} cuts, {watch.Elapsed.TotalSeconds:0} seconds", isGood);
        }

        static async Task<List<Seen>> Follow(OnlinePlay play, int games, int seed, TaskCompletionSource<string>? code = null)
        {
            var (seen, bot, dice, watch) = (new List<Seen>(), new Bot(seed, Level.Easy), new Random(seed), Stopwatch.StartNew());
            var (number, gaveUp) = (0, false);
            GameState state = GameState.Start(GameSetup.Default);
            while (seen.Count < games)
            {
                await Task.Delay(1);
                play.Tick();
                if (play.Error != OnlineError.None || watch.Elapsed > longest)
                {
                    Console.WriteLine($"{play.Code}: stopped in game {number} with {play.Error}, {play.Problem}");
                    break;
                }
                if (!(play.Room is OnlineRoom room)) continue;
                code?.TrySetResult(play.Code);
                if (room.Number != number) (number, gaveUp, state) = (room.Number, false, room.State);
                if (room.End != OnlineEnd.None && seen.Count < number)
                {
                    seen.Add(new Seen(play.Code, number, GameRecord.Write(room.State), room.End, room.Winner, room.Mine));
                    if (number < games) play.Again();
                }
                if (!room.IsGoingOn) continue;

                if (room.State.History.Count > state.History.Count) state = room.State;
                if (state.ToMove != room.Mine || gaveUp) continue;
                gaveUp = dice.Next(150) == 0;
                if (gaveUp) play.Resign();
                else play.Play(state = state.TryApply(bot.Choose(state)).State);
            }
            play.Leave();
            return seen;
        }
    }
}
