using System;
using System.IO;

namespace Monopoly.Server
{
    /// <summary>
    /// Server settings, read from the "Monopoly" configuration section (appsettings.json, environment, command line).
    /// Example: --Monopoly:DatabasePath=/data/monopoly.db. No secrets live here.
    /// </summary>
    public class ServerOptions
    {
        public const string SectionName = "Monopoly";

        /// <summary>Folder with board.json, cards.json and rules.json. Empty = the "config" folder next to the server.</summary>
        public string ConfigDirectory { get; set; } = string.Empty;

        /// <summary>SQLite database file.</summary>
        public string DatabasePath { get; set; } = "monopoly.db";

        public string GetConfigDirectory()
        {
            if (string.IsNullOrWhiteSpace(ConfigDirectory))
            {
                return Path.Combine(AppContext.BaseDirectory, "config");
            }
            return ConfigDirectory;
        }
    }
}
