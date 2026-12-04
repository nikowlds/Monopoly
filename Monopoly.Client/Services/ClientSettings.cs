using System;
using System.IO;
using System.Text.Json;

namespace Monopoly.Client.Services
{
    /// <summary>Client settings from config/client.json. The server address is never written in the code.</summary>
    public sealed class ClientSettings
    {
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        /// <summary>Default server address shown on the start screen. Empty when the file is missing.</summary>
        public string ServerUrl { get; set; } = string.Empty;

        /// <summary>Sound of a dice roll (WAV, path relative to the config folder). Empty or missing file = silence.</summary>
        public string DiceSound { get; set; } = string.Empty;

        /// <summary>Sound of one step of a pawn (WAV, relative to the config folder).</summary>
        public string StepSound { get; set; } = string.Empty;

        /// <summary>Sound of buying a space (WAV or MP3, relative to the config folder).</summary>
        public string PurchaseSound { get; set; } = string.Empty;

        /// <summary>Sound of winning an auction (relative to the config folder).</summary>
        public string AuctionWonSound { get; set; } = string.Empty;

        /// <summary>Picture of the Szansa deck (PNG/JPG, relative to the config folder): shown on the Szansa spaces and in the card container.</summary>
        public string ChanceImage { get; set; } = string.Empty;

        /// <summary>Picture of the Fundusz deck: shown in the card container (and on Fundusz spaces once they exist).</summary>
        public string FundImage { get; set; } = string.Empty;

        /// <summary>How long the dice animation lasts at least (milliseconds). The pawn starts walking after it.</summary>
        public int DiceAnimationMilliseconds { get; set; } = 1200;

        /// <summary>How long a pawn stays on a space while it walks (client.json says 500). Only used when the file has no value.</summary>
        public int MoveStepMilliseconds { get; set; } = 500;

        /// <summary>A missing or broken file gives empty settings: the player simply types the address.</summary>
        public static ClientSettings Load(string path)
        {
            try
            {
                if (!File.Exists(path))
                {
                    return new ClientSettings();
                }
                ClientSettings? settings = JsonSerializer.Deserialize<ClientSettings>(File.ReadAllText(path), JsonOptions);
                return settings ?? new ClientSettings();
            }
            catch (Exception ex) when (ex is IOException || ex is JsonException || ex is UnauthorizedAccessException)
            {
                return new ClientSettings();
            }
        }
    }
}
