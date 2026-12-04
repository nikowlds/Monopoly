namespace Monopoly.Core.Events
{
    /// <summary>Only one player is left. PlayerId (also WinnerId) is the winner.</summary>
    public sealed class GameOver : GameEvent
    {
        public GameOver(string winnerId) : base(winnerId)
        {
        }

        public string WinnerId
        {
            get { return PlayerId; }
        }
    }
}
