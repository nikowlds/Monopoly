using Monopoly.Core.Config;
using Monopoly.Core.Events;

namespace Monopoly.Core.Cards
{
    /// <summary>The bank pays the player "amount" (e.g. a prize for winning a contest).</summary>
    [CardEffectType(CardEffectNames.Reward)]
    public class RewardEffect : CardEffect
    {
        public RewardEffect(CardData data)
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
            context.Player.Cash += Amount;
            context.AddEvent(new CardCashReceived(context.Player.Id, Amount));
        }
    }
}
