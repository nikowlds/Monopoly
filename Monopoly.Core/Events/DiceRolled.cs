namespace Monopoly.Core.Events
{
    /// <summary>A player rolled two dice.</summary>
    public sealed class DiceRolled : GameEvent
    {
        public DiceRolled(string playerId, int die1, int die2) : base(playerId)
        {
            Die1 = die1;
            Die2 = die2;
        }

        public int Die1 { get; }
        public int Die2 { get; }

        public int Total
        {
            get { return Die1 + Die2; }
        }

        public bool IsDouble
        {
            get { return Die1 == Die2; }
        }
    }
}
