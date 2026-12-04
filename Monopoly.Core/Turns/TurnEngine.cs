using System;
using System.Collections.Generic;
using Monopoly.Core.Cards;
using Monopoly.Core.Config;
using Monopoly.Core.Economy;
using Monopoly.Core.Events;
using Monopoly.Core.Spaces;
using Monopoly.Core.Validation;

namespace Monopoly.Core.Turns
{
    /// <summary>
    /// Runs one turn at a time: dice, movement, doubles, Start bonus and jail.
    /// Every action returns the domain events it caused. Invalid actions throw InvalidOperationException,
    /// so the server can reject them. Handles dice, movement, jail, purchases, rent, tax, building,
    /// selling, bankruptcy, the end of the game and Chance cards (when a CardDeck is given).
    /// Trading is NOT handled here yet.
    /// </summary>
    public class TurnEngine
    {
        private readonly GameState _state;
        private readonly IDice _dice;
        private readonly GameRules _rules;
        private readonly PropertyManager _properties;
        private readonly RentCalculator _rent;
        private readonly AssetLiquidator _liquidator;
        private readonly CardDeck? _deck;
        private readonly CardDeck? _fundDeck;

        private int? _pendingPurchaseSpace;
        private TurnPhase _phase = TurnPhase.AwaitingRoll;
        private int _doublesInRow;
        private bool _jailedThisTurn;
        private bool _soldThisTurn;
        private bool _gameOver;
        private Player? _winner;
        private AuctionState? _auction;
        private TurnPhase _phaseAfterAuction = TurnPhase.AwaitingEndTurn;

        /// <summary>Engine without cards: landing on a Chance space does nothing.</summary>
        public TurnEngine(GameState state, IDice dice, GameRules rules) : this(state, dice, rules, null)
        {
        }

        /// <summary>Engine with a Chance deck (shuffle it first with CardDeck.Shuffle or CardDeck.CreateShuffled).</summary>
        public TurnEngine(GameState state, IDice dice, GameRules rules, CardDeck? deck) : this(state, dice, rules, deck, null)
        {
        }

        /// <summary>Engine with a Chance deck and a Fund deck (either may be null). Spaces with deck "fund" draw from the Fund deck.</summary>
        public TurnEngine(GameState state, IDice dice, GameRules rules, CardDeck? deck, CardDeck? fundDeck)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }
            if (dice == null)
            {
                throw new ArgumentNullException(nameof(dice));
            }
            if (rules == null)
            {
                throw new ArgumentNullException(nameof(rules));
            }
            if (state.Players.Count == 0)
            {
                throw new InvalidOperationException("The game needs at least one player before a turn can start.");
            }

            GameSetupValidator.Validate(state.Board, rules);

            _state = state;
            _dice = dice;
            _rules = rules;
            _properties = new PropertyManager(state, rules);
            _rent = new RentCalculator(state, rules);
            _liquidator = new AssetLiquidator(state, _properties);

            if (deck != null)
            {
                CardSetupValidator.Validate(deck.AllCards, state.Board);
                _deck = deck;
            }
            if (fundDeck != null)
            {
                CardSetupValidator.Validate(fundDeck.AllCards, state.Board);
                _fundDeck = fundDeck;
            }
        }

        public TurnPhase Phase
        {
            get { return _phase; }
        }

        /// <summary>
        /// When true, declining to buy a space starts an auction, and rolling or ending the turn with a space still on offer
        /// is refused. Off by default (the server turns it on from rules.json).
        /// </summary>
        public bool AuctionsEnabled { get; set; }

        /// <summary>
        /// When true, the turn ends by itself after the roll once nothing is left to decide (no space on offer, no auction,
        /// no extra roll) and the player's cash is not negative. Off by default (the server turns it on from rules.json).
        /// </summary>
        public bool AutoEndTurn { get; set; }

        /// <summary>The auction in progress, or null.</summary>
        public AuctionState? Auction
        {
            get { return _auction; }
        }

        public Player CurrentPlayer
        {
            get { return _state.Players[_state.CurrentPlayerIndex]; }
        }

        /// <summary>The Chance deck, or null when the engine runs without cards.</summary>
        public CardDeck? Deck
        {
            get { return _deck; }
        }

        /// <summary>The Fund deck, or null when the engine has none.</summary>
        public CardDeck? FundDeck
        {
            get { return _fundDeck; }
        }

        public bool IsGameOver
        {
            get { return _gameOver; }
        }

        /// <summary>The winner once the game is over, otherwise null.</summary>
        public Player? Winner
        {
            get { return _winner; }
        }

        /// <summary>Index of the free space the current player stands on and may still buy, or null.</summary>
        public int? PendingPurchaseSpaceIndex
        {
            get { return _pendingPurchaseSpace; }
        }

        /// <summary>Rolls two dice for the current player and applies the result.</summary>
        public IReadOnlyList<GameEvent> Roll()
        {
            List<GameEvent> events = new List<GameEvent>(RollCore());
            FinishTurnIfDone(events);
            return events;
        }

        private IReadOnlyList<GameEvent> RollCore()
        {
            RequireGameNotOver();
            RequirePhase(TurnPhase.AwaitingRoll, "roll the dice");
            if (AuctionsEnabled && _pendingPurchaseSpace.HasValue)
            {
                throw new InvalidOperationException("Decide whether to buy the space on offer before rolling again.");
            }

            // Rolling again without buying means declining the offer.
            _pendingPurchaseSpace = null;

            List<GameEvent> events = new List<GameEvent>();
            Player player = CurrentPlayer;

            int die1 = _dice.Roll(_rules.DiceSides);
            int die2 = _dice.Roll(_rules.DiceSides);
            bool isDouble = die1 == die2;
            int total = die1 + die2;
            events.Add(new DiceRolled(player.Id, die1, die2));

            if (player.IsInJail)
            {
                RollInJail(player, isDouble, total, events);
                return events;
            }

            if (isDouble)
            {
                _doublesInRow++;
            }
            else
            {
                _doublesInRow = 0;
            }

            if (isDouble && _doublesInRow >= _rules.TripleDoubleLimit)
            {
                // Too many doubles: no movement, straight to jail.
                SendToJail(player, _rules.JailTurnsFromTripleDouble, JailReason.TooManyDoubles, events);
                _phase = TurnPhase.AwaitingEndTurn;
                return events;
            }

            MoveBy(player, total, events);

            if (player.IsInJail)
            {
                // Landed on the GoToJail space: the turn is over even after a double.
                _phase = TurnPhase.AwaitingEndTurn;
                return events;
            }

            if (isDouble)
            {
                events.Add(new ExtraRollGranted(player.Id, _doublesInRow));
                _phase = TurnPhase.AwaitingRoll;
            }
            else
            {
                _phase = TurnPhase.AwaitingEndTurn;
            }
            return events;
        }

        /// <summary>Jailed player pays the fine before rolling. They stay in the same turn and roll normally afterwards.</summary>
        public IReadOnlyList<GameEvent> PayJailFine()
        {
            RequireGameNotOver();
            RequirePhase(TurnPhase.AwaitingRoll, "pay the jail fine");

            Player player = CurrentPlayer;
            if (!player.IsInJail)
            {
                throw new InvalidOperationException("Player " + player.Id + " is not in jail.");
            }
            if (player.Cash < _rules.JailFine)
            {
                throw new InvalidOperationException("Player " + player.Id + " has " + player.Cash +
                    " but the jail fine is " + _rules.JailFine + ".");
            }

            List<GameEvent> events = new List<GameEvent>();
            player.Cash -= _rules.JailFine;
            events.Add(new JailFinePaid(player.Id, _rules.JailFine));
            Release(player, JailReleaseReason.PaidFine, events);
            return events;
        }

        /// <summary>
        /// Uses a get-out-of-jail card. Allowed ONLY in the turn in which the player was sent to jail.
        /// The player is free immediately, but the turn is over (no further roll).
        /// </summary>
        public IReadOnlyList<GameEvent> UseGetOutOfJailCard()
        {
            RequireGameNotOver();
            Player player = CurrentPlayer;
            if (!player.IsInJail)
            {
                throw new InvalidOperationException("Player " + player.Id + " is not in jail.");
            }
            if (!_jailedThisTurn)
            {
                throw new InvalidOperationException(
                    "A get-out-of-jail card can only be used in the turn in which the player was sent to jail.");
            }
            if (player.GetOutOfJailCards <= 0)
            {
                throw new InvalidOperationException("Player " + player.Id + " has no get-out-of-jail card.");
            }

            List<GameEvent> events = new List<GameEvent>();
            player.GetOutOfJailCards--;
            ReturnOneHeldCard();
            events.Add(new JailCardUsed(player.Id, player.GetOutOfJailCards));
            Release(player, JailReleaseReason.Card, events);
            FinishTurnIfDone(events);
            return events;
        }

        /// <summary>Buys the free space the current player is standing on. Declining needs no call.</summary>
        public IReadOnlyList<GameEvent> BuyCurrentSpace()
        {
            RequireGameNotOver();
            if (!_pendingPurchaseSpace.HasValue)
            {
                throw new InvalidOperationException("There is no space on offer to buy.");
            }

            int spaceIndex = _pendingPurchaseSpace.Value;
            List<GameEvent> events = new List<GameEvent>(_properties.Buy(CurrentPlayer, spaceIndex));
            _pendingPurchaseSpace = null;
            FinishTurnIfDone(events);
            return events;
        }

        /// <summary>The current player says no to the space on offer. With auctions enabled the space goes to auction.</summary>
        public IReadOnlyList<GameEvent> DeclinePurchase()
        {
            RequireGameNotOver();
            if (!_pendingPurchaseSpace.HasValue)
            {
                throw new InvalidOperationException("There is no space on offer to decline.");
            }

            int spaceIndex = _pendingPurchaseSpace.Value;
            _pendingPurchaseSpace = null;
            List<GameEvent> events = new List<GameEvent>();
            events.Add(new PurchaseDeclined(CurrentPlayer.Id, spaceIndex));
            if (AuctionsEnabled)
            {
                StartAuction(spaceIndex, events);
            }
            else
            {
                FinishTurnIfDone(events);
            }
            return events;
        }

        /// <summary>Builds the next house (or the hotel) on one of the current player's properties.</summary>
        public IReadOnlyList<GameEvent> Build(int spaceIndex)
        {
            RequireGameNotOver();
            return _properties.Build(CurrentPlayer, spaceIndex);
        }

        /// <summary>The current player sells one building step (house, or the hotel back to houses) to the bank.</summary>
        public IReadOnlyList<GameEvent> SellBuilding(int spaceIndex)
        {
            RequireGameNotOver();
            IReadOnlyList<GameEvent> events = _properties.SellBuilding(CurrentPlayer, spaceIndex, false);
            _soldThisTurn = true;
            return events;
        }

        /// <summary>The current player mortgages one of their spaces (no buildings in its country) and gets the mortgage value.</summary>
        public IReadOnlyList<GameEvent> Mortgage(int spaceIndex)
        {
            RequireGameNotOver();
            IReadOnlyList<GameEvent> events = _properties.Mortgage(CurrentPlayer, spaceIndex);
            _soldThisTurn = true;
            return events;
        }

        /// <summary>The current player pays off the mortgage of one of their spaces (value plus interest).</summary>
        public IReadOnlyList<GameEvent> Redeem(int spaceIndex)
        {
            RequireGameNotOver();
            return _properties.Redeem(CurrentPlayer, spaceIndex);
        }

        /// <summary>The current player sells a property without buildings back to the bank.</summary>
        public IReadOnlyList<GameEvent> SellProperty(int spaceIndex)
        {
            RequireGameNotOver();
            IReadOnlyList<GameEvent> events = _properties.SellProperty(CurrentPlayer, spaceIndex, false);
            _soldThisTurn = true;
            return events;
        }

        /// <summary>
        /// The bankruptcy button: the player loses immediately, at any moment and even outside their own turn.
        /// Their assets go back to the bank. If it was their turn, play passes to the next active player.
        /// </summary>
        public IReadOnlyList<GameEvent> DeclareBankruptcy(string playerId)
        {
            RequireGameNotOver();

            Player? player = _state.FindPlayer(playerId);
            if (player == null)
            {
                throw new InvalidOperationException("There is no player '" + playerId + "'.");
            }
            if (player.IsBankrupt)
            {
                throw new InvalidOperationException("Player " + playerId + " has already lost.");
            }

            bool wasCurrent = player == CurrentPlayer;
            List<GameEvent> events = new List<GameEvent>();
            Eliminate(player, BankruptcyReason.Declared, events);
            RemoveFromAuction(player, wasCurrent, events);

            if (CheckGameOver(events))
            {
                return events;
            }
            if (wasCurrent)
            {
                events.Add(new TurnEnded(player.Id));
                AdvanceToNextActivePlayer();
                events.Add(new TurnStarted(CurrentPlayer.Id));
            }
            return events;
        }

        /// <summary>
        /// Ends the current turn. If the player's cash is negative and they sold nothing this turn,
        /// the game sells their assets automatically; if the balance is still negative afterwards they lose.
        /// Then play passes to the next player who is still in the game.
        /// </summary>
        public IReadOnlyList<GameEvent> EndTurn()
        {
            RequireGameNotOver();
            RequirePhase(TurnPhase.AwaitingEndTurn, "end the turn");
            if (AuctionsEnabled && _pendingPurchaseSpace.HasValue)
            {
                throw new InvalidOperationException("Decide whether to buy the space on offer before ending the turn.");
            }

            List<GameEvent> events = new List<GameEvent>();
            Player player = CurrentPlayer;

            bool eliminated = false;
            if (player.Cash < 0)
            {
                events.AddRange(_liquidator.SellUntilNotNegative(player));
            }

            // At the end of the turn a player who is still in debt (whatever they sold by hand) gets the automatic sale.
            // Negative cash and nothing left to sell means losing.
            if (player.Cash < 0 && player.OwnedSpaces.Count == 0)
            {
                Eliminate(player, BankruptcyReason.CouldNotCoverDebt, events);
                eliminated = true;
            }

            events.Add(new TurnEnded(player.Id));

            if (eliminated && CheckGameOver(events))
            {
                return events;
            }

            AdvanceToNextActivePlayer();
            events.Add(new TurnStarted(CurrentPlayer.Id));
            return events;
        }

        /// <summary>
        /// What the player on turn can do right now (the buttons of the UI). Empty when the game is over or an auction
        /// is running. Selling, building, mortgaging, trading and bankruptcy are not listed: they are possible at any time.
        /// </summary>
        public IReadOnlyList<TurnAction> GetAvailableActions()
        {
            List<TurnAction> actions = new List<TurnAction>();
            if (_gameOver || _phase == TurnPhase.Auction)
            {
                return actions;
            }

            Player player = CurrentPlayer;
            bool offerOpen = _pendingPurchaseSpace.HasValue;
            if (offerOpen)
            {
                actions.Add(TurnAction.Buy);
                actions.Add(TurnAction.DeclineBuy);
            }
            if (_phase == TurnPhase.AwaitingRoll && !offerOpen)
            {
                actions.Add(TurnAction.Roll);
            }
            if (_phase == TurnPhase.AwaitingRoll && player.IsInJail && player.Cash >= _rules.JailFine)
            {
                actions.Add(TurnAction.PayJailFine);
            }
            if (player.IsInJail && _jailedThisTurn && player.GetOutOfJailCards > 0)
            {
                actions.Add(TurnAction.UseJailCard);
            }
            if (_phase == TurnPhase.AwaitingEndTurn && !offerOpen)
            {
                actions.Add(TurnAction.EndTurn);
            }
            return actions;
        }

        /// <summary>Copies the engine's private turn state so the game can be saved.</summary>
        public TurnEngineSnapshot CreateSnapshot()
        {
            TurnEngineSnapshot snapshot = new TurnEngineSnapshot();
            snapshot.Phase = _phase;
            snapshot.DoublesInRow = _doublesInRow;
            snapshot.JailedThisTurn = _jailedThisTurn;
            snapshot.SoldThisTurn = _soldThisTurn;
            snapshot.PendingPurchaseSpaceIndex = _pendingPurchaseSpace;
            snapshot.IsGameOver = _gameOver;
            snapshot.WinnerId = _winner != null ? _winner.Id : null;
            snapshot.PhaseAfterAuction = _phaseAfterAuction;
            if (_auction != null)
            {
                AuctionSnapshot saved = new AuctionSnapshot();
                saved.SpaceIndex = _auction.SpaceIndex;
                saved.MinBid = _auction.MinBid;
                saved.MinIncrement = _auction.MinIncrement;
                saved.HighBid = _auction.HighBid;
                saved.HighBidderId = _auction.HighBidderId;
                saved.ParticipantIds = new List<string>(_auction.ParticipantIds);
                saved.PassedIds = new List<string>(_auction.PassedIds);
                snapshot.Auction = saved;
            }
            return snapshot;
        }

        /// <summary>Puts a saved turn state back. The GameState (players, positions, owners) must already be restored.</summary>
        public void RestoreSnapshot(TurnEngineSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }
            if (!Enum.IsDefined(typeof(TurnPhase), snapshot.Phase))
            {
                throw new InvalidOperationException("Unknown turn phase in the saved game: " + snapshot.Phase);
            }
            if (snapshot.PendingPurchaseSpaceIndex.HasValue &&
                (snapshot.PendingPurchaseSpaceIndex.Value < 0 || snapshot.PendingPurchaseSpaceIndex.Value >= _state.Board.Count))
            {
                throw new InvalidOperationException("The saved purchase offer points outside the board.");
            }

            Player? winner = null;
            if (snapshot.IsGameOver)
            {
                if (snapshot.WinnerId == null)
                {
                    throw new InvalidOperationException("The saved game is over but has no winner.");
                }
                winner = _state.FindPlayer(snapshot.WinnerId);
                if (winner == null)
                {
                    throw new InvalidOperationException("The saved winner '" + snapshot.WinnerId + "' is not a player.");
                }
            }

            AuctionState? restoredAuction = null;
            if (snapshot.Auction != null)
            {
                AuctionSnapshot saved = snapshot.Auction;
                if (saved.SpaceIndex < 0 || saved.SpaceIndex >= _state.Board.Count)
                {
                    throw new InvalidOperationException("The saved auction points outside the board.");
                }
                restoredAuction = new AuctionState(saved.SpaceIndex, saved.MinBid, saved.MinIncrement, saved.ParticipantIds);
                restoredAuction.HighBid = saved.HighBid;
                restoredAuction.HighBidderId = saved.HighBidderId;
                foreach (string passedId in saved.PassedIds)
                {
                    restoredAuction.PassedIds.Add(passedId);
                }
            }
            if (snapshot.Phase == TurnPhase.Auction && restoredAuction == null)
            {
                throw new InvalidOperationException("The saved game is in an auction phase but has no auction.");
            }

            _auction = restoredAuction;
            _phaseAfterAuction = snapshot.PhaseAfterAuction;
            _phase = snapshot.Phase;
            _doublesInRow = snapshot.DoublesInRow;
            _jailedThisTurn = snapshot.JailedThisTurn;
            _soldThisTurn = snapshot.SoldThisTurn;
            _pendingPurchaseSpace = snapshot.PendingPurchaseSpaceIndex;
            _gameOver = snapshot.IsGameOver;
            _winner = winner;
        }

        /// <summary>Takes a player out of the game: assets, cards and cash return to the bank.</summary>
        private void Eliminate(Player player, BankruptcyReason reason, List<GameEvent> events)
        {
            List<int> released = new List<int>(player.OwnedSpaces);
            foreach (int spaceIndex in released)
            {
                player.RemoveOwnedSpace(spaceIndex);
                _state.SetBuildingLevel(spaceIndex, 0);
                _state.SetMortgaged(spaceIndex, false);
            }

            for (int card = 0; card < player.GetOutOfJailCards; card++)
            {
                ReturnOneHeldCard();
            }
            player.GetOutOfJailCards = 0;
            player.IsInJail = false;
            player.JailTurnsRemaining = 0;
            player.Cash = 0;
            player.IsBankrupt = true;

            if (player == CurrentPlayer)
            {
                _pendingPurchaseSpace = null;
            }
            events.Add(new PlayerBankrupt(player.Id, reason, released));
        }

        /// <summary>Ends the game when exactly one player is left. Returns true when the game is over.</summary>
        private bool CheckGameOver(List<GameEvent> events)
        {
            IReadOnlyList<Player> active = _state.GetActivePlayers();
            if (active.Count != 1)
            {
                return false;
            }

            _gameOver = true;
            _winner = active[0];
            events.Add(new GameOver(_winner.Id));
            return true;
        }

        /// <summary>Moves the turn to the next player who has not lost and resets the per-turn state.</summary>
        private void AdvanceToNextActivePlayer()
        {
            int count = _state.Players.Count;
            int next = _state.CurrentPlayerIndex;
            for (int step = 0; step < count; step++)
            {
                next = (next + 1) % count;
                if (!_state.Players[next].IsBankrupt)
                {
                    _state.CurrentPlayerIndex = next;
                    _doublesInRow = 0;
                    _jailedThisTurn = false;
                    _soldThisTurn = false;
                    _pendingPurchaseSpace = null;
                    _phase = TurnPhase.AwaitingRoll;
                    return;
                }
            }
            throw new InvalidOperationException("There is no player left to take the turn.");
        }

        // ---------------------------------------------------------------- auctions and the turn clock

        private void StartAuction(int spaceIndex, List<GameEvent> events)
        {
            List<string> participants = new List<string>();
            foreach (Player candidate in _state.GetActivePlayers())
            {
                participants.Add(candidate.Id);
            }

            _auction = new AuctionState(spaceIndex, _rules.AuctionMinBid, _rules.AuctionMinIncrement, participants);
            _phaseAfterAuction = _phase;
            _phase = TurnPhase.Auction;
            events.Add(new AuctionStarted(CurrentPlayer.Id, spaceIndex, _rules.AuctionMinBid));
        }

        /// <summary>A player (any active player, not only the one whose turn it is) bids in the running auction.</summary>
        public IReadOnlyList<GameEvent> PlaceBid(string playerId, int amount)
        {
            RequireGameNotOver();
            AuctionState auction = RequireAuction();
            Player player = RequireBidder(auction, playerId);

            if (amount < auction.NextMinimumBid)
            {
                throw new InvalidOperationException("The bid must be at least " + auction.NextMinimumBid + ".");
            }
            if (player.Cash < amount)
            {
                throw new InvalidOperationException("Player " + playerId + " has " + player.Cash + " and cannot bid " + amount + ".");
            }

            List<GameEvent> events = new List<GameEvent>();
            auction.HighBid = amount;
            auction.HighBidderId = playerId;
            events.Add(new AuctionBidPlaced(playerId, auction.SpaceIndex, amount));
            ResolveAuctionIfDecided(events);
            return events;
        }

        /// <summary>A player gives up bidding. They cannot bid again in this auction.</summary>
        public IReadOnlyList<GameEvent> PassAuction(string playerId)
        {
            RequireGameNotOver();
            AuctionState auction = RequireAuction();
            RequireBidder(auction, playerId);

            List<GameEvent> events = new List<GameEvent>();
            auction.PassedIds.Add(playerId);
            events.Add(new AuctionPassed(playerId, auction.SpaceIndex));
            ResolveAuctionIfDecided(events);
            return events;
        }

        /// <summary>The auction clock ran out: the highest bidder wins, or nobody does when there was no bid.</summary>
        public IReadOnlyList<GameEvent> ExpireAuction()
        {
            RequireGameNotOver();
            AuctionState auction = RequireAuction();

            List<GameEvent> events = new List<GameEvent>();
            CloseAuction(auction, events);
            return events;
        }

        /// <summary>
        /// The turn clock ran out. Settles an open auction and an unanswered offer (declined), then ends the turn,
        /// whatever phase it was in. Does nothing harmful when the turn already moved on.
        /// </summary>
        public IReadOnlyList<GameEvent> ForceEndTurn()
        {
            RequireGameNotOver();
            List<GameEvent> events = new List<GameEvent>();
            Player player = CurrentPlayer;

            if (_phase == TurnPhase.Auction && _auction != null)
            {
                CloseAuction(_auction, events);
                if (_gameOver || CurrentPlayer != player)
                {
                    return events;
                }
            }

            if (_pendingPurchaseSpace.HasValue)
            {
                int spaceIndex = _pendingPurchaseSpace.Value;
                _pendingPurchaseSpace = null;
                events.Add(new PurchaseDeclined(player.Id, spaceIndex));
                if (AuctionsEnabled)
                {
                    StartAuction(spaceIndex, events);
                    // The auction needs its own clock; the turn ends when it is over.
                    return events;
                }
            }

            if (_phase == TurnPhase.Auction)
            {
                return events;
            }
            if (_phase == TurnPhase.AwaitingRoll)
            {
                _phase = TurnPhase.AwaitingEndTurn;
            }
            events.AddRange(EndTurn());
            return events;
        }

        private AuctionState RequireAuction()
        {
            if (_phase != TurnPhase.Auction || _auction == null)
            {
                throw new InvalidOperationException("There is no auction in progress.");
            }
            return _auction;
        }

        private Player RequireBidder(AuctionState auction, string playerId)
        {
            Player? player = _state.FindPlayer(playerId);
            if (player == null || player.IsBankrupt || !auction.ParticipantIds.Contains(playerId))
            {
                throw new InvalidOperationException("Player " + playerId + " cannot take part in this auction.");
            }
            if (auction.PassedIds.Contains(playerId))
            {
                throw new InvalidOperationException("Player " + playerId + " has already given up this auction.");
            }
            return player;
        }

        private int CountRemainingBidders(AuctionState auction)
        {
            int count = 0;
            foreach (string id in auction.ParticipantIds)
            {
                Player? candidate = _state.FindPlayer(id);
                if (candidate != null && !candidate.IsBankrupt && !auction.PassedIds.Contains(id))
                {
                    count++;
                }
            }
            return count;
        }

        /// <summary>The auction ends by itself when only the high bidder is left, or when everybody passed.</summary>
        private void ResolveAuctionIfDecided(List<GameEvent> events)
        {
            if (_auction == null)
            {
                return;
            }

            int remaining = CountRemainingBidders(_auction);
            bool hasBid = _auction.HighBidderId != null;
            if ((hasBid && remaining <= 1) || (!hasBid && remaining == 0))
            {
                CloseAuction(_auction, events);
            }
        }

        private void CloseAuction(AuctionState auction, List<GameEvent> events)
        {
            Player? winner = null;
            if (auction.HighBidderId != null)
            {
                winner = _state.FindPlayer(auction.HighBidderId);
            }

            if (winner != null && !winner.IsBankrupt && winner.Cash >= auction.HighBid)
            {
                winner.Cash -= auction.HighBid;
                winner.AddOwnedSpace(auction.SpaceIndex);
                events.Add(new AuctionWon(winner.Id, auction.SpaceIndex, auction.HighBid));
            }
            else
            {
                events.Add(new AuctionEndedWithoutSale(CurrentPlayer.Id, auction.SpaceIndex));
            }

            _auction = null;
            _phase = _phaseAfterAuction;
            FinishTurnIfDone(events);
        }

        /// <summary>A player who lost leaves the auction. If it was their own turn the auction is dropped.</summary>
        private void RemoveFromAuction(Player player, bool wasCurrent, List<GameEvent> events)
        {
            if (_auction == null)
            {
                return;
            }
            if (wasCurrent)
            {
                _auction = null;
                return;
            }

            _auction.PassedIds.Add(player.Id);
            if (_auction.HighBidderId == player.Id)
            {
                _auction.HighBid = 0;
                _auction.HighBidderId = null;
            }
            ResolveAuctionIfDecided(events);
        }

        /// <summary>
        /// Ends the turn by itself once the roll is done and nothing is left to decide. Does not end it while a space is on offer,
        /// an auction runs, an extra roll is due, the cash is negative or a jail card could still be used.
        /// </summary>
        private void FinishTurnIfDone(List<GameEvent> events)
        {
            if (!AutoEndTurn || _gameOver || _phase != TurnPhase.AwaitingEndTurn || _pendingPurchaseSpace.HasValue)
            {
                return;
            }

            Player player = CurrentPlayer;
            if (player.IsBankrupt || player.Cash < 0)
            {
                return;
            }
            if (_jailedThisTurn && player.IsInJail && player.GetOutOfJailCards > 0)
            {
                return;
            }

            events.AddRange(EndTurn());
        }

        private void RequireGameNotOver()
        {
            if (_gameOver)
            {
                throw new InvalidOperationException("The game is over.");
            }
        }

        private void RollInJail(Player player, bool isDouble, int total, List<GameEvent> events)
        {
            if (isDouble)
            {
                // A double frees the player, who moves by the roll. No extra roll for this double.
                Release(player, JailReleaseReason.Doubles, events);
                MoveBy(player, total, events);
                _phase = TurnPhase.AwaitingEndTurn;
                return;
            }

            player.JailTurnsRemaining--;
            int remaining = player.JailTurnsRemaining;
            if (remaining < 0)
            {
                remaining = 0;
            }
            events.Add(new JailTurnServed(player.Id, remaining));

            if (player.JailTurnsRemaining <= 0)
            {
                Release(player, JailReleaseReason.ServedSentence, events);
            }
            _phase = TurnPhase.AwaitingEndTurn;
        }

        private void MoveBy(Player player, int steps, List<GameEvent> events)
        {
            int count = _state.Board.Count;
            int startIndex = GetCornerIndex(SpaceTypeNames.Start);
            int from = player.Position;
            int to = (from + steps) % count;

            bool passedStart = false;
            for (int step = 1; step <= steps; step++)
            {
                if ((from + step) % count == startIndex)
                {
                    passedStart = true;
                }
            }

            player.Position = to;
            events.Add(new PlayerMoved(player.Id, from, to, steps));

            if (passedStart)
            {
                player.Cash += _rules.StartBonus;
                events.Add(new PassedStart(player.Id, _rules.StartBonus, to == startIndex));
            }

            HandleLanding(player, events);
        }

        /// <summary>What happens on the space the player landed on. New space types get their branch here.</summary>
        private void HandleLanding(Player player, List<GameEvent> events)
        {
            Space space = _state.Board[player.Position];

            if (space is GoToJailSpace)
            {
                SendToJail(player, _rules.JailTurnsFromGoToJailSpace, JailReason.LandedOnGoToJail, events);
                return;
            }

            TaxSpace? tax = space as TaxSpace;
            if (tax != null)
            {
                PayTax(player, tax, events);
                return;
            }

            if (space is ChanceSpace)
            {
                DrawCard(player, events);
                return;
            }

            OwnableSpace? ownable = space as OwnableSpace;
            if (ownable != null)
            {
                ResolveOwnableSpace(player, ownable, events);
            }
        }

        /// <summary>A kept card goes back to the bottom of the deck it came from (the Chance deck is checked first).</summary>
        private void ReturnOneHeldCard()
        {
            if (_deck != null && _deck.HeldCards.Count > 0)
            {
                _deck.ReturnHeldCard();
            }
            else if (_fundDeck != null && _fundDeck.HeldCards.Count > 0)
            {
                _fundDeck.ReturnHeldCard();
            }
        }

        /// <summary>Draws the top card of the deck of the space the player stands on and applies it. Does nothing without that deck or when every card is held.</summary>
        private void DrawCard(Player player, List<GameEvent> events)
        {
            ChanceSpace? chanceSpace = _state.Board[player.Position] as ChanceSpace;
            string deckName = chanceSpace != null ? chanceSpace.DeckName : DeckNames.Chance;
            CardDeck? source = deckName == DeckNames.Fund ? _fundDeck : _deck;
            if (source == null)
            {
                return;
            }
            Card? card = source.Draw();
            if (card == null)
            {
                return;
            }

            events.Add(new CardDrawn(player.Id, card.Id, card.Text, deckName));
            CardContext context = new CardContext(_state, _rules, player, events,
                target => MoveForwardTo(player, target, events));
            card.Effect.Apply(context);
        }

        /// <summary>Moves a player forward to a space (used by cards). Standing on it already means no move.</summary>
        private void MoveForwardTo(Player player, int spaceIndex, List<GameEvent> events)
        {
            int count = _state.Board.Count;
            if (spaceIndex < 0 || spaceIndex >= count)
            {
                throw new InvalidOperationException("There is no space with index " + spaceIndex + ".");
            }

            int steps = ((spaceIndex - player.Position) % count + count) % count;
            if (steps == 0)
            {
                return;
            }
            MoveBy(player, steps, events);
        }

        private void PayTax(Player player, TaxSpace tax, List<GameEvent> events)
        {
            int amount = TaxCalculator.Calculate(player.Cash, tax.Percent, _rules.TaxRounding);
            player.Cash -= amount;
            events.Add(new TaxPaid(player.Id, tax.Index, amount));
        }

        private void ResolveOwnableSpace(Player player, OwnableSpace space, List<GameEvent> events)
        {
            Player? owner = _state.FindOwner(space.Index);

            if (owner == null)
            {
                _pendingPurchaseSpace = space.Index;
                events.Add(new PurchaseOffered(player.Id, space.Index, space.Price));
                return;
            }
            if (owner == player)
            {
                return;
            }
            if (owner.IsInJail)
            {
                events.Add(new RentWaived(player.Id, owner.Id, space.Index, RentWaivedReason.OwnerInJail));
                return;
            }
            if (_state.IsMortgaged(space.Index))
            {
                events.Add(new RentWaived(player.Id, owner.Id, space.Index, RentWaivedReason.Mortgaged));
                return;
            }

            // The payer's cash may go negative. Settling debts is a later rule; nothing is thrown here.
            int rent = _rent.Calculate(space.Index);
            player.Cash -= rent;
            owner.Cash += rent;
            events.Add(new RentPaid(player.Id, owner.Id, space.Index, rent));
        }

        private void SendToJail(Player player, int turns, JailReason reason, List<GameEvent> events)
        {
            int jailIndex = GetCornerIndex(SpaceTypeNames.Jail);
            int from = player.Position;

            player.Position = jailIndex;
            player.IsInJail = true;
            player.JailTurnsRemaining = turns;
            _jailedThisTurn = true;

            events.Add(new SentToJail(player.Id, reason, from, jailIndex, turns));
        }

        private static void Release(Player player, JailReleaseReason reason, List<GameEvent> events)
        {
            player.IsInJail = false;
            player.JailTurnsRemaining = 0;
            events.Add(new ReleasedFromJail(player.Id, reason));
        }

        private int GetCornerIndex(string typeName)
        {
            int index;
            if (!_state.Board.Layout.CornerIndices.TryGetValue(typeName, out index))
            {
                throw new InvalidOperationException("Board layout has no corner of type '" + typeName + "'.");
            }
            return index;
        }

        private void RequirePhase(TurnPhase expected, string action)
        {
            if (_phase != expected)
            {
                throw new InvalidOperationException("Cannot " + action + " now: the turn is in phase " + _phase +
                    " (expected " + expected + ").");
            }
        }
    }
}
