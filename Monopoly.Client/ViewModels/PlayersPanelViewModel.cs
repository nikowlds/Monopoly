using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Monopoly.Contracts;

namespace Monopoly.Client.ViewModels
{
    /// <summary>The list of players next to the board.</summary>
    public sealed class PlayersPanelViewModel : ObservableObject
    {
        private string _turnText = string.Empty;
        private string _currentPlayerId = string.Empty;

        public ObservableCollection<PlayerViewModel> Players { get; } = new ObservableCollection<PlayerViewModel>();

        public string TurnText
        {
            get { return _turnText; }
            private set { SetProperty(ref _turnText, value); }
        }

        /// <summary>Shows the given room state: new players are added in seat order, known ones are updated.</summary>
        public void Apply(RoomStateDto room, string myPlayerId)
        {
            GameStateDto? game = room.Game;
            if (game == null)
            {
                return;
            }

            string turnName = string.Empty;
            for (int seat = 0; seat < game.Players.Count; seat++)
            {
                PlayerStateDto player = game.Players[seat];
                PlayerViewModel? view = Find(player.Id);
                if (view == null)
                {
                    view = new PlayerViewModel(player.Id, player.Name, Palettes.PlayerBrush(seat));
                    Players.Add(view);
                }

                bool isCurrent = player.Id == game.CurrentPlayerId && !game.IsGameOver;
                bool isConnected = true;
                foreach (MemberDto member in room.Members)
                {
                    if (member.PlayerId == player.Id)
                    {
                        isConnected = member.Connected;
                    }
                }
                view.Apply(player, isCurrent, isConnected, player.Id == myPlayerId);
                if (isCurrent)
                {
                    turnName = player.Name;
                }
            }
            TurnText = turnName.Length > 0 ? "Tura gracza: " + turnName : string.Empty;
            _currentPlayerId = game.IsGameOver ? string.Empty : game.CurrentPlayerId;
        }

        /// <summary>
        /// Shows the turn clock next to the player on turn only. iAmOnTurn decides the color: green then red for the player
        /// on turn, black then red for everybody else. Pass null seconds when no clock runs.
        /// </summary>
        public void ApplyTurnClock(int? secondsLeft, bool iAmOnTurn)
        {
            foreach (PlayerViewModel player in Players)
            {
                if (secondsLeft.HasValue && player.Id == _currentPlayerId)
                {
                    player.SetTurnClock(TurnClockStyle.TextFor(secondsLeft.Value), TurnClockStyle.ColorFor(iAmOnTurn, secondsLeft.Value));
                }
                else
                {
                    player.SetTurnClock(string.Empty, TurnClockStyle.Black);
                }
            }
        }

        public PlayerViewModel? Find(string id)
        {
            foreach (PlayerViewModel player in Players)
            {
                if (player.Id == id)
                {
                    return player;
                }
            }
            return null;
        }
    }
}
