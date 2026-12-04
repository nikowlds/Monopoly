using System;
using System.Collections.Generic;
using Monopoly.Core.Events;
using Monopoly.Core.Spaces;

namespace Monopoly.Core.Trading
{
    /// <summary>
    /// Trades between players. Does not touch the turn order or the dice: a trade never changes whose turn it is.
    /// Offers are validated when proposed and again when accepted; execution is all-or-nothing.
    /// Invalid proposals throw InvalidOperationException. An offer that became invalid is cancelled when accepted.
    /// </summary>
    public class TradeService
    {
        private readonly GameState _state;
        private readonly List<TradeOffer> _offers = new List<TradeOffer>();
        private int _nextId = 1;

        public TradeService(GameState state)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }
            _state = state;
        }

        /// <summary>All offers ever made, in order of creation.</summary>
        public IReadOnlyList<TradeOffer> Offers
        {
            get { return _offers; }
        }

        public TradeOffer? GetOffer(int offerId)
        {
            foreach (TradeOffer offer in _offers)
            {
                if (offer.Id == offerId)
                {
                    return offer;
                }
            }
            return null;
        }

        /// <summary>Creates an offer from proposerId to targetId. Throws when the offer is invalid.</summary>
        public IReadOnlyList<GameEvent> Propose(string proposerId, string targetId, TradeSide offered, TradeSide requested, out TradeOffer offer)
        {
            return CreateOffer(proposerId, targetId, offered, requested, null, out offer);
        }

        /// <summary>
        /// The target answers an open offer with a new one in the opposite direction. The original offer is rejected.
        /// </summary>
        public IReadOnlyList<GameEvent> Counter(int originalOfferId, string byPlayerId, TradeSide offered, TradeSide requested, out TradeOffer counterOffer)
        {
            TradeOffer original = RequireOpenOffer(originalOfferId);
            if (original.TargetId != byPlayerId)
            {
                throw new InvalidOperationException("Only the target of an offer can counter it.");
            }

            // Validate the counter first so a bad counter leaves the original untouched.
            List<string> problems = FindProblems(byPlayerId, original.ProposerId, offered, requested);
            ThrowIfAny(problems);

            List<GameEvent> events = new List<GameEvent>();
            original.Status = TradeStatus.Rejected;
            events.Add(new TradeRejected(byPlayerId, original.Id, original.ProposerId));
            events.AddRange(CreateOffer(byPlayerId, original.ProposerId, offered, requested, original.Id, out counterOffer));
            return events;
        }

        /// <summary>Only the target can accept. If the offer is no longer valid it is cancelled instead of executed.</summary>
        public IReadOnlyList<GameEvent> Accept(int offerId, string byPlayerId)
        {
            TradeOffer offer = RequireOpenOffer(offerId);
            if (offer.TargetId != byPlayerId)
            {
                throw new InvalidOperationException("Only the target of an offer can accept it.");
            }

            List<GameEvent> events = new List<GameEvent>();
            List<string> problems = FindProblems(offer.ProposerId, offer.TargetId, offer.Offered, offer.Requested);
            if (problems.Count > 0)
            {
                offer.Status = TradeStatus.Cancelled;
                events.Add(new TradeCancelled(offer.ProposerId, offer.Id, TradeCancelReason.NoLongerValid, string.Join(" ", problems)));
                return events;
            }

            Player proposer = _state.FindPlayer(offer.ProposerId)!;
            Player target = _state.FindPlayer(offer.TargetId)!;
            Execute(proposer, target, offer.Offered, offer.Requested);
            offer.Status = TradeStatus.Accepted;
            events.Add(new TradeAccepted(offer.ProposerId, offer.Id, offer.TargetId, offer.Offered, offer.Requested));
            return events;
        }

        public IReadOnlyList<GameEvent> Reject(int offerId, string byPlayerId)
        {
            TradeOffer offer = RequireOpenOffer(offerId);
            if (offer.TargetId != byPlayerId)
            {
                throw new InvalidOperationException("Only the target of an offer can reject it.");
            }
            offer.Status = TradeStatus.Rejected;
            List<GameEvent> events = new List<GameEvent>();
            events.Add(new TradeRejected(byPlayerId, offer.Id, offer.ProposerId));
            return events;
        }

        public IReadOnlyList<GameEvent> Cancel(int offerId, string byPlayerId)
        {
            TradeOffer offer = RequireOpenOffer(offerId);
            if (offer.ProposerId != byPlayerId)
            {
                throw new InvalidOperationException("Only the proposer of an offer can cancel it.");
            }
            offer.Status = TradeStatus.Cancelled;
            List<GameEvent> events = new List<GameEvent>();
            events.Add(new TradeCancelled(byPlayerId, offer.Id, TradeCancelReason.WithdrawnByProposer, string.Empty));
            return events;
        }

        /// <summary>Readable list of everything wrong with the offer right now. Empty means it can be executed.</summary>
        public IReadOnlyList<string> GetProblems(TradeOffer offer)
        {
            if (offer == null)
            {
                throw new ArgumentNullException(nameof(offer));
            }
            return FindProblems(offer.ProposerId, offer.TargetId, offer.Offered, offer.Requested);
        }

        // ---------- internals ----------

        private IReadOnlyList<GameEvent> CreateOffer(string proposerId, string targetId, TradeSide offered, TradeSide requested, int? counterTo, out TradeOffer offer)
        {
            List<string> problems = FindProblems(proposerId, targetId, offered, requested);
            ThrowIfAny(problems);

            offer = new TradeOffer(_nextId, proposerId, targetId, offered, requested, counterTo);
            _nextId++;
            _offers.Add(offer);

            List<GameEvent> events = new List<GameEvent>();
            events.Add(new TradeProposed(proposerId, offer.Id, targetId, counterTo));
            return events;
        }

        private TradeOffer RequireOpenOffer(int offerId)
        {
            TradeOffer? offer = GetOffer(offerId);
            if (offer == null)
            {
                throw new InvalidOperationException("Trade offer " + offerId + " does not exist.");
            }
            if (offer.Status != TradeStatus.Proposed)
            {
                throw new InvalidOperationException("Trade offer " + offerId + " is already " + offer.Status + ".");
            }
            return offer;
        }

        private static void ThrowIfAny(List<string> problems)
        {
            if (problems.Count > 0)
            {
                throw new InvalidOperationException(string.Join(" ", problems));
            }
        }

        private List<string> FindProblems(string proposerId, string targetId, TradeSide offered, TradeSide requested)
        {
            List<string> problems = new List<string>();
            if (offered == null || requested == null)
            {
                problems.Add("Both sides of a trade are required.");
                return problems;
            }

            Player? proposer = _state.FindPlayer(proposerId);
            Player? target = _state.FindPlayer(targetId);
            if (proposer == null)
            {
                problems.Add("Player '" + proposerId + "' does not exist.");
            }
            if (target == null)
            {
                problems.Add("Player '" + targetId + "' does not exist.");
            }
            if (proposer == null || target == null)
            {
                return problems;
            }
            if (proposer == target)
            {
                problems.Add("A player cannot trade with themselves.");
            }
            if (proposer.IsBankrupt)
            {
                problems.Add("Player '" + proposer.Id + "' has lost and cannot trade.");
            }
            if (target.IsBankrupt)
            {
                problems.Add("Player '" + target.Id + "' has lost and cannot trade.");
            }
            if (offered.IsEmpty && requested.IsEmpty)
            {
                problems.Add("The trade is empty.");
            }

            CheckSide(proposer, offered, problems);
            CheckSide(target, requested, problems);
            return problems;
        }

        /// <summary>Checks that the player really owns everything on their side of the trade.</summary>
        private void CheckSide(Player giver, TradeSide side, List<string> problems)
        {
            if (side.Cash < 0)
            {
                problems.Add("Cash in a trade cannot be negative.");
            }
            else if (side.Cash > giver.Cash)
            {
                problems.Add("Player '" + giver.Id + "' does not have " + side.Cash + " in cash.");
            }

            if (side.JailCards < 0)
            {
                problems.Add("The number of jail cards in a trade cannot be negative.");
            }
            else if (side.JailCards > giver.GetOutOfJailCards)
            {
                problems.Add("Player '" + giver.Id + "' does not have " + side.JailCards + " get-out-of-jail card(s).");
            }

            HashSet<int> seen = new HashSet<int>();
            foreach (int spaceIndex in side.SpaceIndices)
            {
                if (!seen.Add(spaceIndex))
                {
                    problems.Add("Space " + spaceIndex + " is listed twice.");
                    continue;
                }
                if (spaceIndex < 0 || spaceIndex >= _state.Board.Count)
                {
                    problems.Add("Space " + spaceIndex + " is not on the board.");
                    continue;
                }
                if (!(_state.Board[spaceIndex] is OwnableSpace))
                {
                    problems.Add("Space " + spaceIndex + " cannot be owned.");
                    continue;
                }
                if (_state.FindOwner(spaceIndex) != giver)
                {
                    problems.Add("Player '" + giver.Id + "' does not own space " + spaceIndex + ".");
                    continue;
                }
                if (_state.IsMortgaged(spaceIndex))
                {
                    problems.Add("Space " + spaceIndex + " is mortgaged and cannot be traded; redeem it first.");
                    continue;
                }
                PropertySpace? property = _state.Board[spaceIndex] as PropertySpace;
                if (property != null && CountryHasBuildings(property.Country))
                {
                    problems.Add("Space " + spaceIndex + " cannot be traded: there are houses or hotels in country '" + property.Country + "'.");
                }
            }
        }

        // TODO: potwierdzić - assumption from the specification: no trading of properties from a country with buildings.
        private bool CountryHasBuildings(string country)
        {
            IReadOnlyList<PropertySpace> properties = _state.Board.GetPropertiesOfCountry(country);
            foreach (PropertySpace property in properties)
            {
                if (_state.GetBuildingLevel(property.Index) > 0)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Moves everything in both directions. Inputs are already validated; if something still throws,
        /// both players are restored to how they were so the trade is all-or-nothing.
        /// </summary>
        private static void Execute(Player proposer, Player target, TradeSide offered, TradeSide requested)
        {
            PlayerSnapshot proposerBefore = new PlayerSnapshot(proposer);
            PlayerSnapshot targetBefore = new PlayerSnapshot(target);
            try
            {
                Transfer(proposer, target, offered);
                Transfer(target, proposer, requested);
            }
            catch
            {
                proposerBefore.Restore(proposer);
                targetBefore.Restore(target);
                throw;
            }
        }

        private static void Transfer(Player from, Player to, TradeSide side)
        {
            from.Cash -= side.Cash;
            to.Cash += side.Cash;
            from.GetOutOfJailCards -= side.JailCards;
            to.GetOutOfJailCards += side.JailCards;
            foreach (int spaceIndex in side.SpaceIndices)
            {
                if (!from.RemoveOwnedSpace(spaceIndex))
                {
                    throw new InvalidOperationException("Player " + from.Id + " does not own space " + spaceIndex + ".");
                }
                to.AddOwnedSpace(spaceIndex);
            }
        }

        private sealed class PlayerSnapshot
        {
            private readonly int _cash;
            private readonly int _jailCards;
            private readonly List<int> _spaces;

            public PlayerSnapshot(Player player)
            {
                _cash = player.Cash;
                _jailCards = player.GetOutOfJailCards;
                _spaces = new List<int>(player.OwnedSpaces);
            }

            public void Restore(Player player)
            {
                player.Cash = _cash;
                player.GetOutOfJailCards = _jailCards;
                List<int> current = new List<int>(player.OwnedSpaces);
                foreach (int spaceIndex in current)
                {
                    player.RemoveOwnedSpace(spaceIndex);
                }
                foreach (int spaceIndex in _spaces)
                {
                    player.AddOwnedSpace(spaceIndex);
                }
            }
        }
    }
}
