namespace Monopoly.Core.Turns
{
    /// <summary>A decision the player on turn can make right now (see TurnEngine.GetAvailableActions).</summary>
    public enum TurnAction
    {
        Roll,
        Buy,
        DeclineBuy,
        PayJailFine,
        UseJailCard,
        EndTurn
    }
}
