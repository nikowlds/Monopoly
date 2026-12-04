using System;
using System.Collections.Generic;
using Monopoly.Core.Events;
using Monopoly.Core.Spaces;

namespace Monopoly.Core.Economy
{
    /// <summary>
    /// Automatic sale for a player with negative cash: first every house/hotel (one step at a time),
    /// then properties from the cheapest purchase price to the most expensive.
    /// It stops right after the balance reaches zero or more, so it never sells more than needed.
    /// </summary>
    public class AssetLiquidator
    {
        private readonly GameState _state;
        private readonly PropertyManager _properties;

        public AssetLiquidator(GameState state, PropertyManager properties)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }
            if (properties == null)
            {
                throw new ArgumentNullException(nameof(properties));
            }
            _state = state;
            _properties = properties;
        }

        /// <summary>Sells assets until the player's cash is >= 0 or nothing is left. Returns the sale events.</summary>
        public IReadOnlyList<GameEvent> SellUntilNotNegative(Player player)
        {
            List<GameEvent> events = new List<GameEvent>();

            // Stage 1: buildings. Each step sells one level from the most built-up property
            // (ties: the lower board index), so the hotel goes before houses.
            while (player.Cash < 0)
            {
                PropertySpace? target = FindMostBuiltProperty(player);
                if (target == null)
                {
                    break;
                }
                events.AddRange(_properties.SellBuilding(player, target.Index, true));
            }

            // Stage 2: properties, cheapest purchase price first (ties: the lower board index).
            if (player.Cash < 0)
            {
                List<OwnableSpace> owned = new List<OwnableSpace>();
                foreach (int index in player.OwnedSpaces)
                {
                    OwnableSpace? space = _state.Board[index] as OwnableSpace;
                    if (space != null)
                    {
                        owned.Add(space);
                    }
                }
                owned.Sort(CompareByPriceThenIndex);

                foreach (OwnableSpace space in owned)
                {
                    if (player.Cash >= 0)
                    {
                        break;
                    }
                    events.AddRange(_properties.SellProperty(player, space.Index, true));
                }
            }

            return events;
        }

        private PropertySpace? FindMostBuiltProperty(Player player)
        {
            PropertySpace? best = null;
            int bestLevel = 0;
            foreach (int index in player.OwnedSpaces)
            {
                PropertySpace? property = _state.Board[index] as PropertySpace;
                if (property == null)
                {
                    continue;
                }
                int level = _state.GetBuildingLevel(index);
                if (level > bestLevel || (level == bestLevel && level > 0 && best != null && index < best.Index))
                {
                    best = property;
                    bestLevel = level;
                }
            }
            return best;
        }

        private static int CompareByPriceThenIndex(OwnableSpace a, OwnableSpace b)
        {
            int byPrice = a.Price.CompareTo(b.Price);
            if (byPrice != 0)
            {
                return byPrice;
            }
            return a.Index.CompareTo(b.Index);
        }
    }
}
