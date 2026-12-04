using Monopoly.Core.Config;
using Monopoly.Core.Events;

namespace Monopoly.Core.Cards
{
    /// <summary>What a card effect may use while it is applied. The turn engine provides the implementation.</summary>
    public interface ICardContext
    {
        GameState State { get; }

        GameRules Rules { get; }

        /// <summary>The player who drew the card.</summary>
        Player Player { get; }

        void AddEvent(GameEvent gameEvent);

        /// <summary>
        /// Moves the player forward along the board to the space (collecting the Start bonus when passing Start)
        /// and resolves the landing exactly as after a dice roll. Does nothing when the player is already there.
        /// </summary>
        void MoveForwardTo(int spaceIndex);
    }
}
