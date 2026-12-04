using Avalonia.Controls;
using Avalonia.Input;
using Monopoly.Client.ViewModels;

namespace Monopoly.Client.Views
{
    /// <summary>One space of the board. All content comes from SpaceViewModel. Clicking it opens the price window.</summary>
    public partial class SpaceView : UserControl
    {
        public SpaceView()
        {
            InitializeComponent();
            PointerPressed += OnPointerPressed;
            Cursor = new Cursor(StandardCursorType.Hand);
        }

        private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
        {
            SpaceViewModel? space = DataContext as SpaceViewModel;
            if (space != null)
            {
                space.Open();
            }
        }
    }
}
