using System.Collections.Generic;
using Monopoly.Core.Config;
using Monopoly.Core.Spaces;

namespace Monopoly.Core.Cards
{
    /// <summary>
    /// The player moves forward to "targetSpace" (passing Start pays the bonus) and the landing is resolved
    /// like after a roll: rent, purchase offer, tax, jail. The target must not be a Chance space
    /// (that would draw another card).
    /// </summary>
    [CardEffectType(CardEffectNames.MoveToSpace)]
    public class MoveToSpaceEffect : CardEffect
    {
        private readonly string _cardId;

        public MoveToSpaceEffect(CardData data)
        {
            _cardId = data.Id;
            TargetSpace = data.RequireInt("targetSpace");
        }

        public int TargetSpace { get; }

        public override void Apply(ICardContext context)
        {
            context.MoveForwardTo(TargetSpace);
        }

        public override IReadOnlyList<string> Validate(Board board)
        {
            List<string> problems = new List<string>();
            if (TargetSpace < 0 || TargetSpace >= board.Count)
            {
                problems.Add("Card '" + _cardId + "': targetSpace " + TargetSpace + " is outside the board.");
            }
            else if (board[TargetSpace] is ChanceSpace)
            {
                problems.Add("Card '" + _cardId + "': targetSpace " + TargetSpace + " is a Chance space, which would draw another card.");
            }
            return problems;
        }
    }
}
