using System;
using Monopoly.Core.Config;
using Monopoly.Core.Spaces;

namespace Monopoly.Core.Economy
{
    /// <summary>
    /// Computes the rent due for landing on an owned space. Pure calculation:
    /// it does not move money and does not know about jail (the engine decides whether rent is due).
    /// </summary>
    public class RentCalculator
    {
        private readonly GameState _state;
        private readonly GameRules _rules;

        public RentCalculator(GameState state, GameRules rules)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }
            if (rules == null)
            {
                throw new ArgumentNullException(nameof(rules));
            }
            _state = state;
            _rules = rules;
        }

        public int Calculate(int spaceIndex)
        {
            Space space = _state.Board[spaceIndex];
            Player? owner = _state.FindOwner(spaceIndex);
            if (owner == null)
            {
                throw new InvalidOperationException("Space " + spaceIndex + " has no owner, so there is no rent.");
            }

            PropertySpace? property = space as PropertySpace;
            if (property != null)
            {
                return PropertyRent(property, owner);
            }
            if (space is RailroadSpace)
            {
                return RailroadRent(owner);
            }
            if (space is UtilitySpace)
            {
                return UtilityRent(owner);
            }
            throw new InvalidOperationException("Space " + spaceIndex + " (" + space.TypeName + ") cannot charge rent.");
        }

        private int PropertyRent(PropertySpace property, Player owner)
        {
            int level = _state.GetBuildingLevel(property.Index);
            if (level > 0)
            {
                if (level > property.RentByBuildings.Count)
                {
                    throw new InvalidOperationException("Property " + property.Index + " has building level " + level +
                        " but rentByBuildings has only " + property.RentByBuildings.Count + " entries.");
                }
                return property.RentByBuildings[level - 1];
            }

            int owned = 0;
            foreach (PropertySpace sibling in _state.Board.GetPropertiesOfCountry(property.Country))
            {
                if (_state.FindOwner(sibling.Index) == owner)
                {
                    owned++;
                }
            }
            if (owned < 1 || owned > property.RentByOwnedProperties.Count)
            {
                throw new InvalidOperationException("Property " + property.Index + " has no rent for " + owned +
                    " owned properties of country '" + property.Country + "'.");
            }
            return property.RentByOwnedProperties[owned - 1];
        }

        private int RailroadRent(Player owner)
        {
            int owned = 0;
            foreach (int index in owner.OwnedSpaces)
            {
                if (_state.Board[index] is RailroadSpace)
                {
                    owned++;
                }
            }
            if (owned < 1 || owned > _rules.RailroadRents.Count)
            {
                throw new InvalidOperationException("rules.railroadRents has no rent for " + owned + " owned railroads.");
            }
            return _rules.RailroadRents[owned - 1];
        }

        private int UtilityRent(Player owner)
        {
            int totalUtilities = 0;
            foreach (Space space in _state.Board.Spaces)
            {
                if (space is UtilitySpace)
                {
                    totalUtilities++;
                }
            }

            int utilities = 0;
            int properties = 0;
            int houses = 0;
            int hotels = 0;
            foreach (int index in owner.OwnedSpaces)
            {
                Space owned = _state.Board[index];
                if (owned is UtilitySpace)
                {
                    utilities++;
                }
                else if (owned is PropertySpace)
                {
                    properties++;
                    int level = _state.GetBuildingLevel(index);
                    if (level > _rules.MaxHousesPerProperty)
                    {
                        hotels++;
                    }
                    else
                    {
                        houses += level;
                    }
                }
            }

            UtilityRentRules formula = _rules.UtilityRent;
            int baseRent = utilities >= totalUtilities ? formula.BothOwned : formula.OneOwned;
            return baseRent
                + formula.PerProperty * properties
                + formula.PerHouse * houses
                + formula.PerHotel * hotels;
        }
    }
}
