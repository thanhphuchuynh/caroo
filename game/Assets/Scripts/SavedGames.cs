using System;
using System.IO;
using Caro5D.Rules;

namespace Caro5D.Game
{
    /// <summary>Keeps one game in a file of its own, for looking at after a playtest. Nothing leaves the machine.</summary>
    public sealed class SavedGames
    {
        readonly string folder;
        string? file;
        bool failed;

        public SavedGames(string folder) => this.folder = folder;

        /// <summary>False when the game could not be saved, but only the first time: playing goes on without a file.</summary>
        public bool Save(GameState state)
        {
            if (failed) return true;
            try
            {
                file ??= NewFile();
                File.WriteAllText(file, GameRecord.Write(state));
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                failed = true;
                return false;
            }
        }

        string NewFile()
        {
            Directory.CreateDirectory(folder);
            var name = Path.Combine(folder, DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"));
            var path = name + ".txt";
            for (var i = 2; File.Exists(path); i++) path = $"{name}_{i}.txt";
            return path;
        }
    }
}
