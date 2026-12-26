using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>The recorded games that the checks of the app play again.</summary>
    public class CheckGamesTests
    {
        static string Folder([CallerFilePath] string here = "") => Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "game", "Checks");

        static string[] Games => Directory.GetFiles(Folder(), "*.txt").Select(file => Path.GetFileNameWithoutExtension(file)!).ToArray();

        [TestCaseSource(nameof(Games))]
        public void EveryGame_IsAllowedByTheRules(string name)
        {
            var text = File.ReadAllText(Path.Combine(Folder(), name + ".txt"));
            Assert.That(GameRecord.Write(GameRecord.Read(text)), Is.EqualTo(text));
        }
    }
}
