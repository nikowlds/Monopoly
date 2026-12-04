using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Monopoly.Client.ViewModels
{
    /// <summary>One line of the event log: the text and, when a player did it, that player's colored icon.</summary>
    public sealed class LogEntryViewModel
    {
        public LogEntryViewModel(string text, PlayerViewModel? actor)
        {
            Text = text;
            HasIcon = actor != null;
            Initial = actor != null ? actor.Initial : string.Empty;
            IconBrush = actor != null ? actor.Brush : null;
            Avatar = actor != null ? actor.Avatar : null;
        }

        public Bitmap? Avatar { get; }
        public bool HasAvatar
        {
            get { return Avatar != null; }
        }

        public bool HasNoAvatar
        {
            get { return Avatar == null; }
        }

        public string Text { get; }
        public bool HasIcon { get; }
        public string Initial { get; }
        public IBrush? IconBrush { get; }
    }
}
