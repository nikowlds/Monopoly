using System;
using System.Collections.Generic;
using Monopoly.Core.Config;
using Monopoly.Core.Events;
using Monopoly.Core.Spaces;

namespace Monopoly.Core.Economy
{
    /// <summary>
    /// Buying properties and building houses/hotels. Voluntary payments here never put a player into debt.
    /// Violations throw InvalidOperationException with a readable message.
    /// </summary>
    public class PropertyManager
    {
        private readonly GameState _state;
        private readonly GameRules _rules;

        public PropertyManager(GameState state, GameRules rules)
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

        /// <summary>Highest building level: all houses plus one for the hotel.</summary>
        public int MaxBuildingLevel
        {
            get { return _rules.MaxHousesPerProperty + 1; }
        }

        /// <summary>What it costs to build the given level: a house costs BuildCost, the hotel HotelCostMultiplier times more.</summary>
        public int GetBuildCost(PropertySpace property, int level)
        {
            if (level >= MaxBuildingLevel)
            {
                return property.BuildCost * _rules.HotelCostMultiplier;
            }
            return property.BuildCost;
        }

        /// <summary>What the bank pays for mortgaging the space.</summary>
        public int GetMortgageValue(OwnableSpace space)
        {
            return SaleCalculator.Refund(space.Price, _rules.MortgagePercent);
        }

        /// <summary>What it costs to redeem the space: the mortgage value plus interest.</summary>
        public int GetRedeemCost(OwnableSpace space)
        {
            int value = GetMortgageValue(space);
            return value + SaleCalculator.Refund(value, _rules.MortgageInterestPercent);
        }

        /// <summary>Returns null when the space can be mortgaged now, otherwise the reason why not.</summary>
        public string? GetMortgageProblem(Player player, int spaceIndex)
        {
            OwnableSpace? space = GetSpace(spaceIndex) as OwnableSpace;
            if (space == null)
            {
                return "Space " + spaceIndex + " cannot be owned, so it cannot be mortgaged.";
            }
            if (_state.FindOwner(spaceIndex) != player)
            {
                return "Player " + player.Id + " does not own '" + space.Name + "'.";
            }
            if (_state.IsMortgaged(spaceIndex))
            {
                return "'" + space.Name + "' is already mortgaged.";
            }
            PropertySpace? property = space as PropertySpace;
            if (property != null)
            {
                foreach (PropertySpace sibling in _state.Board.GetPropertiesOfCountry(property.Country))
                {
                    if (_state.GetBuildingLevel(sibling.Index) > 0)
                    {
                        return "'" + space.Name + "' cannot be mortgaged while '" + sibling.Name + "' in the same country has buildings; sell the buildings first.";
                    }
                }
            }
            return null;
        }

        public IReadOnlyList<GameEvent> Mortgage(Player player, int spaceIndex)
        {
            string? problem = GetMortgageProblem(player, spaceIndex);
            if (problem != null)
            {
                throw new InvalidOperationException(problem);
            }

            OwnableSpace space = (OwnableSpace)_state.Board[spaceIndex];
            int value = GetMortgageValue(space);
            player.Cash += value;
            _state.SetMortgaged(spaceIndex, true);

            List<GameEvent> events = new List<GameEvent>();
            events.Add(new PropertyMortgaged(player.Id, spaceIndex, value));
            return events;
        }

        /// <summary>Returns null when the mortgage can be paid off now, otherwise the reason why not.</summary>
        public string? GetRedeemProblem(Player player, int spaceIndex)
        {
            OwnableSpace? space = GetSpace(spaceIndex) as OwnableSpace;
            if (space == null)
            {
                return "Space " + spaceIndex + " cannot be owned.";
            }
            if (_state.FindOwner(spaceIndex) != player)
            {
                return "Player " + player.Id + " does not own '" + space.Name + "'.";
            }
            if (!_state.IsMortgaged(spaceIndex))
            {
                return "'" + space.Name + "' is not mortgaged.";
            }
            int cost = GetRedeemCost(space);
            if (player.Cash < cost)
            {
                return "Player " + player.Id + " has " + player.Cash + " but redeeming '" + space.Name + "' costs " + cost + ".";
            }
            return null;
        }

        public IReadOnlyList<GameEvent> Redeem(Player player, int spaceIndex)
        {
            string? problem = GetRedeemProblem(player, spaceIndex);
            if (problem != null)
            {
                throw new InvalidOperationException(problem);
            }

            OwnableSpace space = (OwnableSpace)_state.Board[spaceIndex];
            int cost = GetRedeemCost(space);
            player.Cash -= cost;
            _state.SetMortgaged(spaceIndex, false);

            List<GameEvent> events = new List<GameEvent>();
            events.Add(new PropertyRedeemed(player.Id, spaceIndex, cost));
            return events;
        }

        public bool OwnsWholeCountry(Player player, string country)
        {
            IReadOnlyList<PropertySpace> properties = _state.Board.GetPropertiesOfCountry(country);
            if (properties.Count == 0)
            {
                return false;
            }
            foreach (PropertySpace property in properties)
            {
                if (_state.FindOwner(property.Index) != player)
                {
                    return false;
                }
            }
            return true;
        }

        public IReadOnlyList<GameEvent> Buy(Player player, int spaceIndex)
        {
            OwnableSpace? space = GetSpace(spaceIndex) as OwnableSpace;
            if (space == null)
            {
                throw new InvalidOperationException("Space " + spaceIndex + " cannot be bought.");
            }
            if (_state.FindOwner(spaceIndex) != null)
            {
                throw new InvalidOperationException("Space " + spaceIndex + " ('" + space.Name + "') already has an owner.");
            }
            if (player.Cash < space.Price)
            {
                throw new InvalidOperationException("Player " + player.Id + " has " + player.Cash +
                    " but '" + space.Name + "' costs " + space.Price + ".");
            }

            player.Cash -= space.Price;
            player.AddOwnedSpace(spaceIndex);

            List<GameEvent> events = new List<GameEvent>();
            events.Add(new PropertyPurchased(player.Id, spaceIndex, space.Price));
            return events;
        }

        /// <summary>Returns null when the player may build on the property now, otherwise the reason why not.</summary>
        public string? GetBuildProblem(Player player, int spaceIndex)
        {
            PropertySpace? property = GetSpace(spaceIndex) as PropertySpace;
            if (property == null)
            {
                return "Space " + spaceIndex + " is not a property, so nothing can be built on it.";
            }
            if (_state.FindOwner(spaceIndex) != player)
            {
                return "Player " + player.Id + " does not own '" + property.Name + "'.";
            }
            if (!OwnsWholeCountry(player, property.Country))
            {
                return "Player " + player.Id + " must own all properties of country '" + property.Country +
                    "' before building on '" + property.Name + "'.";
            }
            foreach (PropertySpace sibling in _state.Board.GetPropertiesOfCountry(property.Country))
            {
                if (_state.IsMortgaged(sibling.Index))
                {
                    return "'" + sibling.Name + "' is mortgaged; redeem it before building in country '" + property.Country + "'.";
                }
            }
            if (_state.GetBuildingLevel(spaceIndex) >= MaxBuildingLevel)
            {
                return "'" + property.Name + "' already has a hotel.";
            }
            int cost = GetBuildCost(property, _state.GetBuildingLevel(spaceIndex) + 1);
            if (player.Cash < cost)
            {
                return "Player " + player.Id + " has " + player.Cash + " but building on '" +
                    property.Name + "' costs " + cost + ".";
            }
            return null;
        }

        /// <summary>Builds the next step on a property: a house, or the hotel after the last house.</summary>
        public IReadOnlyList<GameEvent> Build(Player player, int spaceIndex)
        {
            string? problem = GetBuildProblem(player, spaceIndex);
            if (problem != null)
            {
                throw new InvalidOperationException(problem);
            }

            PropertySpace property = (PropertySpace)_state.Board[spaceIndex];
            int newLevel = _state.GetBuildingLevel(spaceIndex) + 1;

            int buildCost = GetBuildCost(property, newLevel);
            player.Cash -= buildCost;
            _state.SetBuildingLevel(spaceIndex, newLevel);

            List<GameEvent> events = new List<GameEvent>();
            events.Add(new BuildingBuilt(player.Id, spaceIndex, newLevel, buildCost, newLevel == MaxBuildingLevel));
            return events;
        }

        /// <summary>Returns null when one building step can be sold now, otherwise the reason why not.</summary>
        public string? GetSellBuildingProblem(Player player, int spaceIndex)
        {
            PropertySpace? property = GetSpace(spaceIndex) as PropertySpace;
            if (property == null)
            {
                return "Space " + spaceIndex + " is not a property, so it has no buildings.";
            }
            if (_state.FindOwner(spaceIndex) != player)
            {
                return "Player " + player.Id + " does not own '" + property.Name + "'.";
            }
            if (_state.GetBuildingLevel(spaceIndex) <= 0)
            {
                return "'" + property.Name + "' has no buildings to sell.";
            }
            return null;
        }

        /// <summary>Sells one building step (the hotel goes back to the highest house level) to the bank.</summary>
        public IReadOnlyList<GameEvent> SellBuilding(Player player, int spaceIndex, bool automatic)
        {
            string? problem = GetSellBuildingProblem(player, spaceIndex);
            if (problem != null)
            {
                throw new InvalidOperationException(problem);
            }

            PropertySpace property = (PropertySpace)_state.Board[spaceIndex];
            int oldLevel = _state.GetBuildingLevel(spaceIndex);
            int newLevel = oldLevel - 1;
            int refund = SaleCalculator.Refund(GetBuildCost(property, oldLevel), _rules.SellRefundPercent);

            player.Cash += refund;
            _state.SetBuildingLevel(spaceIndex, newLevel);

            List<GameEvent> events = new List<GameEvent>();
            events.Add(new BuildingSold(player.Id, spaceIndex, newLevel, refund, automatic));
            return events;
        }

        /// <summary>Returns null when the space can be sold now, otherwise the reason why not.</summary>
        public string? GetSellPropertyProblem(Player player, int spaceIndex)
        {
            OwnableSpace? space = GetSpace(spaceIndex) as OwnableSpace;
            if (space == null)
            {
                return "Space " + spaceIndex + " cannot be owned, so it cannot be sold.";
            }
            if (_state.FindOwner(spaceIndex) != player)
            {
                return "Player " + player.Id + " does not own '" + space.Name + "'.";
            }
            if (_state.GetBuildingLevel(spaceIndex) > 0)
            {
                return "'" + space.Name + "' has buildings; sell them first.";
            }

            // Buildings are allowed only while the owner holds the whole country, so a property cannot leave the
            // owner while another property of the same country still has houses or a hotel.
            PropertySpace? property = space as PropertySpace;
            if (property != null)
            {
                foreach (PropertySpace sibling in _state.Board.GetPropertiesOfCountry(property.Country))
                {
                    if (_state.GetBuildingLevel(sibling.Index) > 0)
                    {
                        return "'" + space.Name + "' belongs to country '" + property.Country +
                            "' where '" + sibling.Name + "' has buildings; sell the buildings first.";
                    }
                }
            }
            return null;
        }

        /// <summary>Sells a property (railroad, utility) back to the bank. Buildings must be sold first.</summary>
        public IReadOnlyList<GameEvent> SellProperty(Player player, int spaceIndex, bool automatic)
        {
            string? problem = GetSellPropertyProblem(player, spaceIndex);
            if (problem != null)
            {
                throw new InvalidOperationException(problem);
            }

            OwnableSpace space = (OwnableSpace)_state.Board[spaceIndex];
            int refund = SaleCalculator.Refund(space.Price, _rules.SellRefundPercent);
            if (_state.IsMortgaged(spaceIndex))
            {
                // The bank already paid the mortgage value, so the sale pays only the rest (never below zero).
                refund = Math.Max(0, refund - GetMortgageValue(space));
                _state.SetMortgaged(spaceIndex, false);
            }

            player.Cash += refund;
            player.RemoveOwnedSpace(spaceIndex);

            List<GameEvent> events = new List<GameEvent>();
            events.Add(new PropertySold(player.Id, spaceIndex, refund, automatic));
            return events;
        }

        private Space GetSpace(int spaceIndex)
        {
            if (spaceIndex < 0 || spaceIndex >= _state.Board.Count)
            {
                throw new InvalidOperationException("There is no space with index " + spaceIndex + ".");
            }
            return _state.Board[spaceIndex];
        }
    }
}
