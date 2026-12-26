using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    public class OnlinePlayTests
    {
        /// <summary>A server whose answers the test gives. What nobody answers waits, like a read without news.</summary>
        sealed class ByHand : HttpMessageHandler
        {
            public readonly ConcurrentQueue<string> Asked = new ConcurrentQueue<string>();
            public readonly ConcurrentQueue<string> Secrets = new ConcurrentQueue<string>();
            public Func<string, (int Status, string Text)?> Answer = _ => null;
            public string? Left, Away;

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            {
                var body = request.Content == null ? "" : await request.Content.ReadAsStringAsync();
                var secret = request.Headers.Authorization!.Parameter!;
                Secrets.Enqueue(secret);
                var asked = $"{request.Method} {request.RequestUri!.PathAndQuery} {body.Replace(secret, "*")}".Trim();
                Asked.Enqueue(asked);
                var answer = Answer(asked);
                if (answer == null) await Task.Delay(Timeout.Infinite, token);
                if (answer!.Value.Status == 0) throw new HttpRequestException("cut");
                var message = new HttpResponseMessage((HttpStatusCode)answer.Value.Status) { Content = new StringContent(answer.Value.Text) };
                if (Left != null) message.Headers.Add("X-Left", Left);
                if (Away != null) message.Headers.Add("X-Away", Away);
                return message;
            }

            public int Count(string asked) => Asked.Count(a => a == asked);
        }

        ByHand server = null!;
        OnlinePlay play = null!;

        [SetUp]
        public void Open()
        {
            server = new ByHand();
            play = new OnlinePlay(new Uri("http://127.0.0.1:1/"), server) { FirstPause = TimeSpan.FromMilliseconds(5) };
        }

        [TearDown]
        public void Close() => play.Dispose();

        void Until(Func<bool> isThere, string what)
        {
            for (var watch = Stopwatch.StartNew(); !isThere(); Thread.Sleep(1), play.Tick())
                if (watch.Elapsed > TimeSpan.FromSeconds(30)) Assert.Fail($"{what} never came. Asked: {string.Join(" | ", server.Asked)}");
        }

        /// <summary>Seat 0 of the room ABCDEF, with these lines.</summary>
        void Enter(params string[] lines)
        {
            server.Answer = asked => asked == "POST /rooms 2 full *" ? (200, "ABCDEF\n")
                : asked == "GET /rooms/ABCDEF?from=0" && lines.Length > 0 ? (200, string.Join("\n", lines) + "\n")
                : asked.StartsWith("POST /rooms/ABCDEF") ? (200, "") : ((int, string)?)null;
            play.Make(true);
            Until(() => play.Room != null && play.Room.Lines == lines.Length, "the room");
        }

        [Test]
        public void Make_GivesACode_AndTheGameBeginsWithTheOther()
        {
            Enter();
            Assert.That((play.Code, play.IsStranger, play.Room!.Number, play.Error, play.IsCut), Is.EqualTo(("ABCDEF", false, 0, OnlineError.None, false)));
            play.Dispose();
            Open();
            Enter("game 1 full 1 0");
            Assert.That((play.Room!.Number, play.Room.Mine), Is.EqualTo((1, Side.X)));
            Until(() => server.Count("GET /rooms/ABCDEF?from=1") == 1, "the next read");
        }

        [Test]
        public void NothingChanges_BeforeTheNextTick()
        {
            server.Answer = asked => asked.StartsWith("POST") ? (200, "ABCDEF") : ((int, string)?)null;
            play.Make(false);
            for (var watch = Stopwatch.StartNew(); server.Asked.Count < 2 && watch.Elapsed.TotalSeconds < 5;) Thread.Sleep(1);
            Assert.That((server.Asked.First(), play.Room, play.Code), Is.EqualTo(("POST /rooms 2 first *", (OnlineRoom?)null, "")));
            play.Tick();
            Assert.That(play.Code, Is.EqualTo("ABCDEF"));
        }

        [TestCase(404, "no-room", OnlineError.NoRoom)]
        [TestCase(409, "full", OnlineError.Full)]
        [TestCase(409, "version", OnlineError.Version)]
        [TestCase(429, "busy", OnlineError.Busy)]
        public void Join_SaysWhyNot(int status, string word, OnlineError error)
        {
            server.Answer = _ => (status, word + "\n");
            play.Join(" abc def ");
            Until(() => play.Error != OnlineError.None, "the error");
            Assert.That((play.Error, play.Room, play.Write(), string.Join("|", server.Asked)), Is.EqualTo((error, (OnlineRoom?)null, "", "POST /rooms/ABCDEF/join 2 *")));
        }

        [TestCase("")]
        [TestCase("ABCDE")]
        [TestCase("ABCDEFG")]
        [TestCase("../../x")]
        public void Join_WithoutARealCode_AsksNobody(string code)
        {
            play.Join(code);
            play.Tick();
            Assert.That((play.Error, server.Asked.Count), Is.EqualTo((OnlineError.NoRoom, 0)));
        }

        [Test]
        public void Join_IsSeatOne_AndFindSaysWhichSeat()
        {
            server.Answer = asked => asked.StartsWith("POST") ? (200, "") : asked.EndsWith("from=0") ? (200, "game 1 full 1 0") : ((int, string)?)null;
            play.Join("abcdef");
            Until(() => play.Room?.Number == 1, "the game");
            Assert.That((play.Room!.Mine, play.Write().Split(' ')[0]), Is.EqualTo((Side.O, "friend")));
            play.Dispose();
            Open();
            server.Answer = asked => asked == "POST /find 2 *" ? (200, "BCDEFG 1") : asked == "GET /rooms/BCDEFG?from=0" ? (200, "game 1 full 1 0") : ((int, string)?)null;
            play.Find();
            Until(() => play.Room?.Number == 1, "the game");
            Assert.That((play.Room!.Mine, play.IsStranger, play.Code), Is.EqualTo((Side.O, true, "BCDEFG")));
        }

        [Test]
        public void ALostConnection_IsTriedAgain_WithTheSameSecret()
        {
            var isCut = true;
            server.Answer = asked => isCut ? (asked.StartsWith("GET") ? 502 : 0, "") : asked.StartsWith("POST") ? (200, "ABCDEF") : ((int, string)?)null;
            play.Make(true);
            Until(() => play.IsCut && server.Asked.Count >= 3, "three tries");
            isCut = false;
            Until(() => !play.IsCut && play.Room != null, "the connection");
            Assert.That(server.Secrets.Distinct().Count(), Is.EqualTo(1));
            Assert.That(server.Secrets.First(), Does.Match("^[a-zA-Z0-9]{20,64}$"));

            isCut = true;
            play.Hurry();
            Until(() => play.IsCut, "a read that fails");
            isCut = false;
            Until(() => !play.IsCut || server.Asked.Last().StartsWith("GET"), "the next read");
        }

        [Test]
        public void AMove_ComesWithTheTick()
        {
            var news = "";
            Enter("game 1 full 1 1");
            server.Answer = asked => asked.EndsWith("from=1") && news != "" ? (200, news) : ((int, string)?)null;
            var move = play.MoveAt(0);
            play.Hurry();
            Until(() => server.Count("GET /rooms/ABCDEF?from=1") >= 2, "the read");
            Assert.That(move.IsCompleted, Is.False);
            news = "turn 1 0 0 3 3";
            play.Hurry();
            Until(() => play.Room!.Lines == 2, "the turn");
            Assert.That(move.IsCompleted && move.Result!.ToString() == "0 0 3 3");
            Assert.That(play.MoveAt(0).Result!.ToString(), Is.EqualTo("0 0 3 3"));
        }

        [Test]
        public void ATurnThatIsNotAllowed_StopsTheGame()
        {
            Enter("game 1 full 1 1", "turn 1 0 0 3 3", "turn 2 0 1 3 2");
            server.Answer = asked => asked.StartsWith("POST") ? (200, "") : asked.EndsWith("from=3") ? (200, "turn 3 0 2 3 3\nturn 4 0 3 0 0") : ((int, string)?)null;
            play.Hurry();
            Until(() => server.Count("POST /rooms/ABCDEF stop") == 1, "the word to the server");
            Assert.That((play.Room!.End, play.Room.IsOwnEnd, play.Room.Winner, play.Room.State.History.Count), Is.EqualTo((OnlineEnd.Stopped, true, (Side?)null, 2)));
            Assert.That(play.Problem, Does.Contain("0 2 3 3"));
        }

        [Test]
        public void Play_SendsAWholeTurn_UntilItArrives()
        {
            Enter("game 1 full 1 0");
            var tries = 0;
            server.Answer = asked => asked.StartsWith("POST") ? (++tries < 3 ? tries == 1 ? 0 : 500 : 200, "") : ((int, string)?)null;
            play.Play(play.Room!.State);
            play.Play(play.Room.State.TryApply(Move.Parse("0 0 3 3")).State);
            play.Resign();
            Until(() => server.Count("POST /rooms/ABCDEF resign") == 1, "the last line");
            Assert.That(server.Asked.Where(a => a.StartsWith("POST /rooms/")), Is.EqualTo(new[]
                { "POST /rooms/ABCDEF turn 1 0 0 3 3", "POST /rooms/ABCDEF turn 1 0 0 3 3", "POST /rooms/ABCDEF turn 1 0 0 3 3", "POST /rooms/ABCDEF resign" }));
        }

        [Test]
        public void WhatTheServerRefuses_IsNotSentAgain()
        {
            Enter("game 1 full 1 0");
            server.Answer = asked => asked.StartsWith("POST") ? (409, "over") : ((int, string)?)null;
            play.Resign();
            play.Again();
            Until(() => server.Count("POST /rooms/ABCDEF again") == 1, "the second line");
            Assert.That(server.Count("POST /rooms/ABCDEF resign"), Is.EqualTo(1));
        }

        [Test]
        public void GoOn_TakesTheSameSeat()
        {
            Enter("game 1 full 1 0");
            var (kept, secret) = (play.Write(), server.Secrets.First());
            play.Dispose();
            Open();
            server.Answer = asked => asked.EndsWith("from=0") ? (200, "game 1 full 1 0\nturn 1 0 0 3 3") : ((int, string)?)null;
            play.GoOn(kept);
            Assert.That((play.Code, play.Write()), Is.EqualTo(("ABCDEF", kept)));
            Until(() => play.Room!.Lines == 2, "the game");
            Assert.That((play.Room!.Mine, server.Secrets.First(), play.IsStranger), Is.EqualTo((Side.X, secret, false)));
        }

        [TestCase("")]
        [TestCase("friend")]
        [TestCase("friend ABCDEF aaaaaaaaaaaaaaaaaaaaaaaa 2")]
        [TestCase("enemy ABCDEF aaaaaaaaaaaaaaaaaaaaaaaa 0")]
        [TestCase("friend ../../ aaaaaaaaaaaaaaaaaaaaaaaa 0")]
        [TestCase("friend ABCDEF a 0")]
        public void GoOn_WithSomethingElse(string kept) => Assert.That(() => play.GoOn(kept), Throws.TypeOf<FormatException>());

        [TestCase(404)]
        [TestCase(403)]
        public void ARoomThatIsGone_IsForgotten(int status)
        {
            Enter("game 1 full 1 0");
            server.Answer = _ => (status, "");
            play.Hurry();
            Until(() => play.Error == OnlineError.NoRoom, "the error");
            Assert.That(play.Write(), Is.Empty);
        }

        /// <summary>The server lost its last lines, for example when the power went away. What it still has counts for both.</summary>
        [Test]
        public void AServerThatKnowsLess_IsReadFromTheStart()
        {
            Enter("game 1 full 1 0", "turn 1 0 0 3 3");
            server.Answer = asked => asked.EndsWith("from=2") ? (400, "from") : asked.EndsWith("from=0") ? (200, "game 1 full 1 0") : ((int, string)?)null;
            play.Hurry();
            Until(() => play.Room!.Lines == 1, "the shorter room");
            Assert.That(play.Room!.State.History, Is.Empty);
        }

        [Test]
        public void Leave_GivesUpAGameThatHasJustBegun()
        {
            Enter();
            server.Answer = asked => asked.EndsWith(" left") && server.Count("POST /rooms/ABCDEF resign") == 0 ? (409, "going-on") : (200, "");
            play.Leave();
            Until(() => server.Count("POST /rooms/ABCDEF left") == 2, "the end");
            Assert.That(server.Asked.Where(a => a.StartsWith("POST /rooms/")).Select(a => a.Split(' ')[2]), Is.EqualTo(new[] { "left", "resign", "left" }));
            Thread.Sleep(30);
            var count = server.Asked.Count;
            Thread.Sleep(30);
            Assert.That((server.Asked.Count, play.Write()), Is.EqualTo((count, "")));
        }

        [Test]
        public void Seconds_GoOnBetweenTwoAnswers()
        {
            (server.Left, server.Away) = ("2", "50");
            Enter("game 1 full 1 0");
            Assert.That((play.SecondsLeft, play.SecondsAway), Is.EqualTo(((int?)2, 50)));
            Until(() => play.SecondsLeft == 1 && play.SecondsAway == 51, "a second");
            (server.Left, server.Away) = (null, "0");
            server.Answer = asked => asked.EndsWith("from=1") && server.Count(asked) == 2 ? (200, "") : ((int, string)?)null;
            play.Hurry();
            Until(() => play.SecondsLeft == null, "the next answer");
            Assert.That(play.SecondsAway, Is.Zero);
        }
    }
}
