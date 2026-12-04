using System.Collections.Generic;
using Monopoly.Core.Config;
using Monopoly.Core.Events;

namespace Monopoly.Core.Cards
{
    /// <summary>
    /// The player pays "amount" to every other player who is still in the game.
    /// The payer's balance may become negative; recipients always get the full amount.
    /// </summary>
    [CardEffectType(CardEffectNames.PayOtherPlayers)]
    public class PayOtherPlayersEffect : CardEffect
    {
        public PayOtherPlayersEffect(CardData data)
        {
            Amount = data.RequireInt("amount");
            if (Amount < 0)
            {
                throw new CardLoadException("Card '" + data.Id + "': 'amount' must not be negative.");
            }
        }

        public int Amount { get; }

        public override void Apply(ICardContext context)
        {
            List<string> recipientIds = new List<string>();
            foreach (Player other in context.State.GetActivePlayers())
            {
                if (other == context.Player)
                {
                    continue;
                }
                other.Cash += Amount;
                context.Player.Cash -= Amount;
                recipientIds.Add(other.Id);
            }
            context.AddEvent(new CardPaidToPlayers(context.Player.Id, Amount, recipientIds));
        }
    }
}
