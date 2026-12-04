using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Monopoly.Client.ViewModels
{
    /// <summary>One card container in the middle of the board: the name of the deck and the last card drawn from it.</summary>
    public sealed class CardSlotViewModel : ObservableObject
    {
        private string _cardText = string.Empty;
        private string _drawnBy = string.Empty;

        public CardSlotViewModel(string title, Bitmap? image)
        {
            Title = title;
            Image = image;
        }

        /// <summary>Picture of the deck (from client.json), or null.</summary>
        public Bitmap? Image { get; }

        public bool HasImage
        {
            get { return Image != null; }
        }

        public string Title { get; }

        public string CardText
        {
            get { return _cardText; }
            private set
            {
                if (SetProperty(ref _cardText, value))
                {
                    OnPropertyChanged(nameof(HasCard));
                    OnPropertyChanged(nameof(HasNoCard));
                }
            }
        }

        /// <summary>"Wylosował(a): Ala".</summary>
        public string DrawnBy
        {
            get { return _drawnBy; }
            private set { SetProperty(ref _drawnBy, value); }
        }

        public bool HasCard
        {
            get { return _cardText.Length > 0; }
        }

        public bool HasNoCard
        {
            get { return _cardText.Length == 0; }
        }

        public void Show(string text, string playerName)
        {
            CardText = text;
            DrawnBy = "Wylosował(a): " + playerName;
        }
    }
}
