using Monopoly.Core.Config;
using Monopoly.Core.Events;

namespace Monopoly.Core.Cards
{
    /// <summary>
    /// The player keeps the card. It works only in the turn in which the player is sent to jail
    /// (enforced by TurnEngine.UseGetOutOfJailCard) and can be handed over in a trade later.
    /// </summary>
    [CardEffectType(CardEffectNames.GetOutOfJailFree)]
    public class GetOutOfJailFreeEffect : CardEffect
    {
        public GetOutOfJailFreeEffect(CardData data)
        {
        }

        public override bool IsHeldByPlayer
        {
            get { return true; }
        }

        public override void Apply(ICardContext context)
        {
            context.Player.GetOutOfJailCards++;
            context.AddEvent(new JailCardReceived(context.Player.Id, context.Player.GetOutOfJailCards));
        }
    }
}
