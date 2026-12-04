using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Monopoly.Client.ViewModels
{
    public enum CellKind
    {
        Text,
        Number,
        NumberList
    }

    /// <summary>One editable box of a row of the board or cards table (one property of one space or card).</summary>
    public sealed class ConfigCellViewModel : ObservableObject
    {
        private readonly Action<ConfigCellViewModel> _changed;
        private string _text;
        private bool _loading = true;

        public ConfigCellViewModel(string key, string label, CellKind kind, double width, string text, Action<ConfigCellViewModel> changed)
        {
            Key = key;
            Label = label;
            Kind = kind;
            Width = width;
            _text = text;
            _changed = changed;
            _loading = false;
        }

        /// <summary>The property name in the JSON.</summary>
        public string Key { get; }

        public string Label { get; }
        public CellKind Kind { get; }
        public double Width { get; }

        public string Text
        {
            get { return _text; }
            set
            {
                if (SetProperty(ref _text, value) && !_loading)
                {
                    _changed(this);
                }
            }
        }
    }

    /// <summary>One space of the board or one card, with its editable boxes.</summary>
    public sealed class ConfigRowViewModel
    {
        public ConfigRowViewModel(int position, string title)
        {
            Position = position;
            Title = title;
        }

        /// <summary>Place in the JSON array (not the space index).</summary>
        public int Position { get; }

        public string Title { get; }
        public List<ConfigCellViewModel> Cells { get; } = new List<ConfigCellViewModel>();
    }

    /// <summary>Reads a board.json or cards.json text into table rows and writes an edited box back into the text. No UI types.</summary>
    public static class ConfigTables
    {
        private sealed class CellDefinition
        {
            public CellDefinition(string key, string label, CellKind kind, double width)
            {
                Key = key;
                Label = label;
                Kind = kind;
                Width = width;
            }

            public string Key { get; }
            public string Label { get; }
            public CellKind Kind { get; }
            public double Width { get; }
        }

        private static readonly CellDefinition[] SpaceCells = new CellDefinition[]
        {
            new CellDefinition("name", "Nazwa", CellKind.Text, 150),
            new CellDefinition("country", "Kraj", CellKind.Text, 90),
            new CellDefinition("price", "Cena", CellKind.Number, 70),
            new CellDefinition("buildCost", "Cena domku", CellKind.Number, 80),
            new CellDefinition("taxPercent", "Podatek %", CellKind.Number, 80),
            new CellDefinition("rentByOwnedProperties", "Czynsz: ile pól kraju (po przecinku)", CellKind.NumberList, 170),
            new CellDefinition("rentByBuildings", "Czynsz: domki i hotel (po przecinku)", CellKind.NumberList, 200)
        };

        private static readonly CellDefinition[] CardCells = new CellDefinition[]
        {
            new CellDefinition("text", "Treść karty", CellKind.Text, 340),
            new CellDefinition("amount", "Kwota", CellKind.Number, 70),
            new CellDefinition("targetSpace", "Pole docelowe", CellKind.Number, 90),
            new CellDefinition("deck", "Talia (chance/fund)", CellKind.Text, 110)
        };

        public static readonly string SpacesArray = "spaces";
        public static readonly string CardsArray = "cards";

        public static IReadOnlyList<ConfigRowViewModel> BuildSpaceRows(string json, Action<ConfigRowViewModel, ConfigCellViewModel> changed)
        {
            return BuildRows(json, SpacesArray, SpaceCells, changed);
        }

        public static IReadOnlyList<ConfigRowViewModel> BuildCardRows(string json, Action<ConfigRowViewModel, ConfigCellViewModel> changed)
        {
            return BuildRows(json, CardsArray, CardCells, changed);
        }

        private static IReadOnlyList<ConfigRowViewModel> BuildRows(string json, string arrayName, CellDefinition[] definitions, Action<ConfigRowViewModel, ConfigCellViewModel> changed)
        {
            List<ConfigRowViewModel> rows = new List<ConfigRowViewModel>();
            JsonArray? array = ReadArray(json, arrayName);
            if (array == null)
            {
                return rows;
            }

            for (int position = 0; position < array.Count; position++)
            {
                JsonObject? item = array[position] as JsonObject;
                if (item == null)
                {
                    continue;
                }

                string type = ReadText(item, "type");
                string title = arrayName == SpacesArray ? ReadText(item, "index") + " · " + type : ReadText(item, "id") + " · " + type;
                ConfigRowViewModel row = new ConfigRowViewModel(position, title);
                foreach (CellDefinition definition in definitions)
                {
                    if (!item.ContainsKey(definition.Key))
                    {
                        continue;
                    }
                    string text = CellText(item[definition.Key], definition.Kind);
                    ConfigRowViewModel owner = row;
                    row.Cells.Add(new ConfigCellViewModel(definition.Key, definition.Label, definition.Kind, definition.Width, text,
                        cell => changed(owner, cell)));
                }
                rows.Add(row);
            }
            return rows;
        }

        /// <summary>
        /// The new JSON text with one box changed, or null when the text is not valid JSON, the item does not exist
        /// or the typed number (list) cannot be read. The rest of the file stays as it was (only the layout is rewritten).
        /// </summary>
        public static string? ApplyEdit(string json, string arrayName, int position, string key, CellKind kind, string text)
        {
            JsonNode? rootNode;
            try
            {
                rootNode = JsonNode.Parse(json);
            }
            catch (JsonException)
            {
                return null;
            }
            JsonObject? root = rootNode as JsonObject;
            JsonArray? array = root != null ? root[arrayName] as JsonArray : null;
            if (root == null || array == null || position < 0 || position >= array.Count)
            {
                return null;
            }
            JsonObject? item = array[position] as JsonObject;
            if (item == null)
            {
                return null;
            }

            if (kind == CellKind.Text)
            {
                item[key] = JsonValue.Create(text);
            }
            else if (kind == CellKind.Number)
            {
                JsonNode? number = ParseNumber(text);
                if (number == null)
                {
                    return null;
                }
                item[key] = number;
            }
            else
            {
                JsonArray list = new JsonArray();
                string[] parts = text.Split(new char[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string part in parts)
                {
                    JsonNode? number = ParseNumber(part);
                    if (number == null)
                    {
                        return null;
                    }
                    list.Add(number);
                }
                item[key] = list;
            }

            JsonSerializerOptions options = new JsonSerializerOptions();
            options.WriteIndented = true;
            options.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
            return root.ToJsonString(options);
        }

        private static JsonArray? ReadArray(string json, string arrayName)
        {
            try
            {
                JsonObject? root = JsonNode.Parse(json) as JsonObject;
                return root != null ? root[arrayName] as JsonArray : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static JsonNode? ParseNumber(string text)
        {
            string typed = text.Trim();
            long whole;
            double fraction;
            if (long.TryParse(typed, NumberStyles.Integer, CultureInfo.InvariantCulture, out whole))
            {
                return JsonValue.Create(whole);
            }
            if (double.TryParse(typed, NumberStyles.Float, CultureInfo.InvariantCulture, out fraction))
            {
                return JsonValue.Create(fraction);
            }
            return null;
        }

        private static string ReadText(JsonObject item, string key)
        {
            JsonNode? node = item[key];
            if (node == null)
            {
                return string.Empty;
            }
            JsonValue? value = node as JsonValue;
            if (value != null && value.GetValueKind() == JsonValueKind.String)
            {
                return value.GetValue<string>();
            }
            return node.ToJsonString();
        }

        private static string CellText(JsonNode? node, CellKind kind)
        {
            if (node == null)
            {
                return string.Empty;
            }
            if (kind == CellKind.NumberList)
            {
                JsonArray? array = node as JsonArray;
                if (array == null)
                {
                    return string.Empty;
                }
                StringBuilder builder = new StringBuilder();
                foreach (JsonNode? entry in array)
                {
                    if (builder.Length > 0)
                    {
                        builder.Append(", ");
                    }
                    builder.Append(entry != null ? entry.ToJsonString() : string.Empty);
                }
                return builder.ToString();
            }
            JsonValue? value = node as JsonValue;
            if (value != null && value.GetValueKind() == JsonValueKind.String)
            {
                return value.GetValue<string>();
            }
            return node.ToJsonString();
        }
    }
}
