using System;
using Avalonia.Threading;

namespace Monopoly.Client.Services
{
    /// <summary>Runs an action on the UI thread. Server messages arrive on other threads.</summary>
    public interface IUiScheduler
    {
        void Post(Action action);
    }

    public sealed class AvaloniaUiScheduler : IUiScheduler
    {
        public void Post(Action action)
        {
            Dispatcher.UIThread.Post(action);
        }
    }
}
