using Avalonia.Media;

namespace Monopoly.Client.ViewModels
{
    /// <summary>One small square on a space: a house (green) or the hotel (red, bigger).</summary>
    public sealed class BuildingMarker
    {
        public BuildingMarker(IBrush brush, double size)
        {
            Brush = brush;
            Size = size;
        }

        public IBrush Brush { get; }
        public double Size { get; }
    }
}
