using Avalonia;
using Avalonia.Controls;

namespace Monopoly.Client.Controls
{
    /// <summary>
    /// Places the child with number i on space i of the square board (see BoardMetrics).
    /// The panel has a fixed design size; wrap it in a Viewbox to scale it with the window.
    /// </summary>
    public class BoardPanel : Panel
    {
        protected override Size MeasureOverride(Size availableSize)
        {
            for (int i = 0; i < Children.Count; i++)
            {
                Rect cell = BoardMetrics.GetCell(i);
                Children[i].Measure(new Size(cell.Width, cell.Height));
            }
            return new Size(BoardMetrics.BoardSize, BoardMetrics.BoardSize);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            for (int i = 0; i < Children.Count; i++)
            {
                Children[i].Arrange(BoardMetrics.GetCell(i));
            }
            return finalSize;
        }
    }
}
