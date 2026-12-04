using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Monopoly.Core.Config
{
    /// <summary>
    /// One card as written in cards.json. Id, Type and Text are fixed; every other JSON field
    /// (amount, targetSpace, or anything a future effect needs) lands in Parameters,
    /// so a new effect never requires editing this class.
    /// </summary>
    public class CardData
    {
        public string Id { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public string Text { get; set; } = string.Empty;
        public string? Status { get; set; }

        /// <summary>Which deck the card belongs to: "chance" (default) or "fund".</summary>
        public string? Deck { get; set; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Parameters { get; set; }

        /// <summary>Whole-number parameter, or null when the card does not have it. The name is case-insensitive.</summary>
        public int? GetInt(string name)
        {
            if (Parameters == null)
            {
                return null;
            }
            foreach (KeyValuePair<string, JsonElement> pair in Parameters)
            {
                if (!string.Equals(pair.Key, name, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                int value;
                if (pair.Value.ValueKind == JsonValueKind.Number && pair.Value.TryGetInt32(out value))
                {
                    return value;
                }
                throw new CardLoadException("Card '" + Id + "': parameter '" + name + "' must be a whole number.");
            }
            return null;
        }

        public int RequireInt(string name)
        {
            int? value = GetInt(name);
            if (!value.HasValue)
            {
                throw new CardLoadException("Card '" + Id + "' (" + Type + ") requires the parameter '" + name + "'.");
            }
            return value.Value;
        }
    }
}
