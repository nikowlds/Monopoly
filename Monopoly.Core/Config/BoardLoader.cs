using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Monopoly.Core.Spaces;
using Monopoly.Core.Validation;

namespace Monopoly.Core.Config
{
    /// <summary>Reads board.json and builds a validated Board.</summary>
    public static class BoardLoader
    {
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        /// <summary>Loads, builds and validates the board. Throws BoardLoadException or BoardValidationException.</summary>
        public static Board LoadFromFile(string path)
        {
            return LoadFromFile(path, SpaceTypeRegistry.Default);
        }

        public static Board LoadFromFile(string path, SpaceTypeRegistry registry)
        {
            Board board = Build(ReadConfigFromFile(path), registry);
            BoardValidator.Validate(board);
            return board;
        }

        public static Board LoadFromJson(string json)
        {
            return LoadFromJson(json, true);
        }

        /// <param name="enforcePriceOrder">False for a room's own settings: the host may set any prices (spec point 2 is only the default).</param>
        public static Board LoadFromJson(string json, bool enforcePriceOrder)
        {
            Board board = Build(ReadConfigFromJson(json), SpaceTypeRegistry.Default);
            BoardValidator.Validate(board, enforcePriceOrder);
            return board;
        }

        public static BoardConfig ReadConfigFromFile(string path)
        {
            if (!File.Exists(path))
            {
                throw new BoardLoadException("Board file not found: " + path);
            }
            return ReadConfigFromJson(File.ReadAllText(path));
        }

        public static BoardConfig ReadConfigFromJson(string json)
        {
            try
            {
                BoardConfig? config = JsonSerializer.Deserialize<BoardConfig>(json, JsonOptions);
                if (config == null)
                {
                    throw new BoardLoadException("Board JSON is empty.");
                }
                return config;
            }
            catch (JsonException ex)
            {
                throw new BoardLoadException("Board JSON is invalid: " + ex.Message, ex);
            }
        }

        /// <summary>Creates spaces from config WITHOUT validating the result.</summary>
        public static Board Build(BoardConfig config, SpaceTypeRegistry registry)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }
            if (registry == null)
            {
                throw new ArgumentNullException(nameof(registry));
            }

            List<Space> spaces = new List<Space>();
            foreach (SpaceData data in config.Spaces)
            {
                spaces.Add(registry.Create(data));
            }
            return new Board(spaces, config.Layout);
        }

        public static Board Build(BoardConfig config)
        {
            return Build(config, SpaceTypeRegistry.Default);
        }
    }
}
