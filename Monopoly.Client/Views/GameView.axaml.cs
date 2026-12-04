using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Avalonia.Controls;
using Avalonia.Threading;
using Monopoly.Client.ViewModels;

namespace Monopoly.Client.Views
{
    /// <summary>The game screen: board, players, buttons, event log and the overlay windows.</summary>
    public partial class GameView : UserControl
    {
        private ObservableCollection<LogEntryViewModel>? _watchedLog;

        public GameView()
        {
            InitializeComponent();
            DataContextChanged += OnDataContextChanged;
        }

        private void OnDataContextChanged(object? sender, System.EventArgs e)
        {
            if (_watchedLog != null)
            {
                _watchedLog.CollectionChanged -= OnLogChanged;
                _watchedLog = null;
            }
            GameViewModel? viewModel = DataContext as GameViewModel;
            if (viewModel != null)
            {
                _watchedLog = viewModel.Log;
                _watchedLog.CollectionChanged += OnLogChanged;
            }
        }

        // Keeps the newest line of the event log visible.
        private void OnLogChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            Dispatcher.UIThread.Post(ScrollLogToEnd);
        }

        private void ScrollLogToEnd()
        {
            ScrollViewer? scroll = this.FindControl<ScrollViewer>("LogScroll");
            if (scroll != null)
            {
                scroll.ScrollToEnd();
            }
        }
    }
}
