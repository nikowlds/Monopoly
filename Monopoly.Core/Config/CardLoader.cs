using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Monopoly.Core.Cards;

namespace Monopoly.Core.Config
{
    /// <summary>Reads cards.json and builds the cards (in file order, not shuffled).</summary>
    public static class CardLoader
    {
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        public static IReadOnlyList<Card> LoadFromFile(string path)
        {
            return LoadFromFile(path, CardEffectRegistry.Default);
        }

        public static IReadOnlyList<Card> LoadFromFile(string path, CardEffectRegistry registry)
        {
            if (!File.Exists(path))
            {
                throw new CardLoadException("Cards file not found: " + path);
            }
            return LoadFromJson(File.ReadAllText(path), registry);
        }

        public static IReadOnlyList<Card> LoadFromJson(string json)
        {
            return LoadFromJson(json, CardEffectRegistry.Default);
        }

        public static IReadOnlyList<Card> LoadFromJson(string json, CardEffectRegistry registry)
        {
            return Build(ReadConfigFromJson(json), registry);
        }

        public static CardsConfig ReadConfigFromJson(string json)
        {
            try
            {
                CardsConfig? config = JsonSerializer.Deserialize<CardsConfig>(json, JsonOptions);
                if (config == null)
                {
                    throw new CardLoadException("Cards JSON is empty.");
                }
                return config;
            }
            catch (JsonException ex)
            {
                throw new CardLoadException("Cards JSON is invalid: " + ex.Message, ex);
            }
        }

        public static IReadOnlyList<Card> Build(CardsConfig config, CardEffectRegistry registry)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }
            if (registry == null)
            {
                throw new ArgumentNullException(nameof(registry));
            }

            List<Card> cards = new List<Card>();
            foreach (CardData data in config.Cards)
            {
                if (string.IsNullOrWhiteSpace(data.Id))
                {
                    throw new CardLoadException("A card in cards.json has no 'id'.");
                }
                cards.Add(new Card(data, registry.Create(data)));
            }
            return cards;
        }
    }
}
