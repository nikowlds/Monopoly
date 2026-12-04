using System.Collections.Generic;
using Avalonia.Media;

namespace Monopoly.Client.ViewModels
{
    /// <summary>Colors used by the board view. They are only looks, not game data.</summary>
    public static class Palettes
    {
        // Classic order: brown, light blue, pink, orange, red, yellow, green, dark blue. Countries take them in board order.
        private static readonly string[] CountryColors = new string[]
        {
            "#8D5524", "#7EC8E3", "#E57CB4", "#F5921E", "#D32F2F", "#F4D03F", "#2E9E55", "#1F4E9C"
        };

        private static readonly string[] PlayerColors = new string[]
        {
            "#D32F2F", "#1976D2", "#388E3C", "#F57C00", "#7B1FA2", "#00838F"
        };

        public static IBrush Brush(string hex)
        {
            return new SolidColorBrush(Color.Parse(hex));
        }

        public static IBrush CountryBrush(int countryOrder)
        {
            return Brush(CountryColors[countryOrder % CountryColors.Length]);
        }

        public static IBrush PlayerBrush(int seat)
        {
            return Brush(PlayerColors[seat % PlayerColors.Length]);
        }

        public static IReadOnlyList<string> PlayerColorList
        {
            get { return PlayerColors; }
        }
    }
}
