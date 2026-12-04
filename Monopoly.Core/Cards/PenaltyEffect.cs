using Monopoly.Core.Config;
using Monopoly.Core.Events;

namespace Monopoly.Core.Cards
{
    /// <summary>The player pays "amount" to the bank. The balance may become negative (settled at the end of the turn).</summary>
    [CardEffectType(CardEffectNames.Penalty)]
    public class PenaltyEffect : CardEffect
    {
        public PenaltyEffect(CardData data)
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
            context.Player.Cash -= Amount;
            context.AddEvent(new CardCashPaid(context.Player.Id, Amount));
        }
    }
}
