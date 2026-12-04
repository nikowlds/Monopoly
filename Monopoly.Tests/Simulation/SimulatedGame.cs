using System;
using System.Collections.Generic;
using Monopoly.Core;
using Monopoly.Core.Cards;
using Monopoly.Core.Config;
using Monopoly.Core.Events;
using Monopoly.Core.Economy;
using Monopoly.Core.Spaces;
using Monopoly.Core.Trading;
using Monopoly.Core.Turns;

namespace Monopoly.Tests.Simulation
{
    /// <summary>
    /// One game of four bots. The bots choose randomly among LEGAL actions (they ask the game's own checks first),
    /// so any rejected action, exception or broken invariant is a finding. The game stops at the first finding;
    /// the seed reproduces it exactly.
    /// </summary>
    public sealed class SimulatedGame
    {
        public const int PlayerCount = 4;
        public const int MaxActions = 100000;
        public const int MaxStepsPerTurn = 80;

        // A very long game is ended by bots pressing the bankruptcy button, more and more often after this many own turns.
        public const int AttritionStartTurn = 60;
        private const double AttritionStep = 0.02;
        private const double AttritionMax = 0.6;
        private const double RandomBankruptcyChance = 0.0005;

        private readonly int _seed;
        private readonly Board _board;
        private readonly GameRules _rules;
        private readonly Random _bot;
        private readonly GameState _state;
        private readonly TurnEngine _engine;
        private readonly TradeService _trades;
        private readonly PropertyManager _properties;
        private readonly InvariantChecker _checker;
        private readonly SimulationResult _result = new SimulationResult();
        private readonly Dictionary<string, int> _ownTurns = new Dictionary<string, int>();

        private bool _aborted;
        private bool _soldByHand;

        public SimulatedGame(int seed, Board board, GameRules rules, IReadOnlyList<Card> cards)
        {
            _seed = seed;
            _board = board;
            _rules = rules;
            _bot = new Random(unchecked(seed * 7919 + 13));
            IDice dice = new SystemDice(new Random(seed));

            _state = new GameState(board);
            for (int i = 1; i <= PlayerCount; i++)
            {
                _state.AddPlayer(new Player("p" + i, "Bot " + i, rules.StartingCash));
                _ownTurns["p" + i] = 0;
            }
            List<Card> chanceCards = new List<Card>();
            List<Card> fundCards = new List<Card>();
            foreach (Card card in cards)
            {
                if (card.DeckName == DeckNames.Fund)
                {
                    fundCards.Add(card);
                }
                else
                {
                    chanceCards.Add(card);
                }
            }
            CardDeck deck = CardDeck.CreateShuffled(chanceCards, dice);
            CardDeck fundDeck = CardDeck.CreateShuffled(fundCards, dice);
            _engine = new TurnEngine(_state, dice, rules, deck, fundCards.Count > 0 ? fundDeck : null);
            _trades = new TradeService(_state);
            _properties = new PropertyManager(_state, rules);
            _checker = new InvariantChecker(_state, rules, _engine, deck, fundDeck);
            _result.Seed = seed;
        }

        public SimulationResult Run()
        {
            try
            {
                List<string> problems = new List<string>();
                _checker.CheckState(problems);
                foreach (string problem in problems)
                {
                    AddFinding("start", problem);
                }

                while (!_aborted && !_engine.IsGameOver)
                {
                    if (_result.Actions > MaxActions)
                    {
                        AddFinding("loop", "the game did not end within " + MaxActions + " actions (possible hang)");
                        break;
                    }
                    TakeTurn();
                }
            }
            catch (Exception ex)
            {
                AddFinding("simulator", "unexpected exception " + ex.GetType().Name + ": " + ex.Message);
            }

            _result.Finished = _engine.IsGameOver;
            if (_engine.Winner != null)
            {
                _result.WinnerId = _engine.Winner.Id;
            }
            return _result;
        }

        // ---------- one turn of one bot ----------

        private void TakeTurn()
        {
            Player me = _engine.CurrentPlayer;
            _ownTurns[me.Id] = _ownTurns[me.Id] + 1;
            int turnNumber = _ownTurns[me.Id];
            _result.Turns++;
            _soldByHand = false;

            if (ShouldPressBankruptcy(turnNumber))
            {
                Do("DeclareBankruptcy " + me.Id, delegate { return _engine.DeclareBankruptcy(me.Id); });
                return;
            }

            bool justJailed = false;
            bool first = true;
            for (int step = 0; step < MaxStepsPerTurn && !_aborted; step++)
            {
                if (_engine.IsGameOver || _engine.CurrentPlayer != me)
                {
                    return;
                }

                if (first)
                {
                    first = false;
                    MaybeTrade(me);
                    if (_aborted)
                    {
                        return;
                    }
                }

                if (_engine.Phase == TurnPhase.AwaitingRoll)
                {
                    if (me.IsInJail && me.Cash >= _rules.JailFine && Coin(0.3))
                    {
                        Do("PayJailFine " + me.Id, delegate { return _engine.PayJailFine(); });
                        continue;
                    }

                    IReadOnlyList<GameEvent>? rolled = Do("Roll " + me.Id, delegate { return _engine.Roll(); });
                    if (rolled == null)
                    {
                        return;
                    }
                    if (SentToJailInside(rolled, me.Id))
                    {
                        justJailed = true;
                    }
                    DecidePurchase(me);
                    continue;
                }

                // The turn is in the phase "awaiting end of turn".
                DecidePurchase(me);
                if (_aborted)
                {
                    return;
                }
                if (justJailed && me.IsInJail && me.GetOutOfJailCards > 0 && Coin(0.7))
                {
                    Do("UseGetOutOfJailCard " + me.Id, delegate { return _engine.UseGetOutOfJailCard(); });
                    justJailed = false;
                }
                OptionalActions(me);
                if (_aborted || _engine.IsGameOver)
                {
                    return;
                }
                if (me.Cash < 0 && Coin(0.5))
                {
                    SellUntilNotNegative(me);
                }
                if (_aborted)
                {
                    return;
                }

                IReadOnlyList<GameEvent>? ended = Do("EndTurn " + me.Id, delegate { return _engine.EndTurn(); });
                if (ended != null)
                {
                    CheckCashAfterEndTurn(me);
                }
                return;
            }

            if (!_aborted && !_engine.IsGameOver && _engine.CurrentPlayer == me)
            {
                AddFinding("turn", me.Id + " did not finish the turn in " + MaxStepsPerTurn + " steps (possible hang)");
            }
        }

        private bool ShouldPressBankruptcy(int turnNumber)
        {
            if (turnNumber > AttritionStartTurn)
            {
                double chance = Math.Min(AttritionMax, (turnNumber - AttritionStartTurn) * AttritionStep);
                if (Coin(chance))
                {
                    _result.EndedByAttrition = true;
                    Bump("BankruptcyButton:attrition");
                    return true;
                }
                return false;
            }
            if (Coin(RandomBankruptcyChance))
            {
                Bump("BankruptcyButton:random");
                return true;
            }
            return false;
        }

        private void CheckCashAfterEndTurn(Player me)
        {
            if (me.IsBankrupt || me.Cash >= 0)
            {
                return;
            }
            if (_soldByHand)
            {
                // Literal wording of spec point 8 ("nic nie zrobił"): no automatic sale ran. A decision for the owner of the rules.
                Bump("Note:negativeCashAfterManualSale");
                if (_result.Notes.Count < 3)
                {
                    _result.Notes.Add("seed " + _seed + ": " + me.Id + " ended the turn with cash " + me.Cash +
                        " after selling something by hand; no automatic sale ran (spec point 8).");
                }
                return;
            }
            AddFinding("EndTurn " + me.Id, me.Id + " ended the turn with negative cash " + me.Cash + " and did not lose");
        }

        // ---------- decisions ----------

        private void DecidePurchase(Player me)
        {
            int? pending = _engine.PendingPurchaseSpaceIndex;
            if (!pending.HasValue || _aborted || _engine.IsGameOver)
            {
                return;
            }
            OwnableSpace space = (OwnableSpace)_board[pending.Value];
            if (me.Cash >= space.Price && Coin(0.85))
            {
                Do("BuyCurrentSpace " + me.Id + " space " + space.Index, delegate { return _engine.BuyCurrentSpace(); });
            }
            else if (Coin(0.7))
            {
                Do("DeclinePurchase " + me.Id, delegate { return _engine.DeclinePurchase(); });
            }
        }

        private void OptionalActions(Player me)
        {
            for (int i = 0; i < 4 && !_aborted && !_engine.IsGameOver; i++)
            {
                double roll = _bot.NextDouble();
                if (roll < 0.45)
                {
                    TryBuild(me);
                }
                else if (roll < 0.50)
                {
                    TrySellBuilding(me);
                }
                else if (roll < 0.54)
                {
                    TrySellProperty(me);
                }
                else if (roll < 0.64)
                {
                    MaybeTrade(me);
                }
            }
        }

        private void TryBuild(Player me)
        {
            List<int> candidates = new List<int>();
            foreach (int index in me.OwnedSpaces)
            {
                if (_properties.GetBuildProblem(me, index) == null)
                {
                    candidates.Add(index);
                }
            }
            if (candidates.Count == 0)
            {
                return;
            }
            int chosen = candidates[_bot.Next(candidates.Count)];
            Do("Build " + me.Id + " space " + chosen, delegate { return _engine.Build(chosen); });
        }

        private bool TrySellBuilding(Player me)
        {
            List<int> candidates = new List<int>();
            foreach (int index in me.OwnedSpaces)
            {
                if (_properties.GetSellBuildingProblem(me, index) == null)
                {
                    candidates.Add(index);
                }
            }
            if (candidates.Count == 0)
            {
                return false;
            }
            int chosen = candidates[_bot.Next(candidates.Count)];
            IReadOnlyList<GameEvent>? events = Do("SellBuilding " + me.Id + " space " + chosen, delegate { return _engine.SellBuilding(chosen); });
            if (events != null)
            {
                _soldByHand = true;
            }
            return events != null;
        }

        private bool TrySellProperty(Player me)
        {
            List<int> candidates = new List<int>();
            foreach (int index in me.OwnedSpaces)
            {
                if (_properties.GetSellPropertyProblem(me, index) == null)
                {
                    candidates.Add(index);
                }
            }
            if (candidates.Count == 0)
            {
                return false;
            }
            int chosen = candidates[_bot.Next(candidates.Count)];
            IReadOnlyList<GameEvent>? events = Do("SellProperty " + me.Id + " space " + chosen, delegate { return _engine.SellProperty(chosen); });
            if (events != null)
            {
                _soldByHand = true;
            }
            return events != null;
        }

        private void SellUntilNotNegative(Player me)
        {
            for (int i = 0; i < 100 && me.Cash < 0 && !_aborted; i++)
            {
                if (!TrySellBuilding(me) && !TrySellProperty(me))
                {
                    return;
                }
            }
        }

        // ---------- trading ----------

        private void MaybeTrade(Player me)
        {
            if (_aborted || _engine.IsGameOver || !Coin(0.25))
            {
                return;
            }
            List<Player> others = new List<Player>();
            foreach (Player player in _state.Players)
            {
                if (player != me && !player.IsBankrupt)
                {
                    others.Add(player);
                }
            }
            if (others.Count == 0)
            {
                return;
            }
            Player target = others[_bot.Next(others.Count)];

            TradeSide offered = RandomSide(me);
            TradeSide requested = RandomSide(target);
            if (offered.IsEmpty && requested.IsEmpty)
            {
                return;
            }
            TradeOffer probe = new TradeOffer(0, me.Id, target.Id, offered, requested, null);
            if (_trades.GetProblems(probe).Count > 0)
            {
                return;
            }

            TradeOffer? created = null;
            IReadOnlyList<GameEvent>? proposed = Do("ProposeTrade " + me.Id + "->" + target.Id,
                delegate { return _trades.Propose(me.Id, target.Id, offered, requested, out created); });
            if (proposed == null || created == null)
            {
                return;
            }

            TradeOffer offer = created;
            double answer = _bot.NextDouble();
            if (answer < 0.10)
            {
                Do("CancelTrade " + me.Id, delegate { return _trades.Cancel(offer.Id, me.Id); });
            }
            else if (answer < 0.55)
            {
                Do("AcceptTrade " + target.Id, delegate { return _trades.Accept(offer.Id, target.Id); });
            }
            else
            {
                Do("RejectTrade " + target.Id, delegate { return _trades.Reject(offer.Id, target.Id); });
            }
        }

        private TradeSide RandomSide(Player giver)
        {
            int cash = 0;
            if (giver.Cash > 0 && Coin(0.6))
            {
                int tens = Math.Min(giver.Cash, 300) / 10;
                cash = 10 * _bot.Next(0, tens + 1);
            }

            List<int> spaces = new List<int>();
            if (Coin(0.5))
            {
                List<int> tradable = new List<int>();
                foreach (int index in giver.OwnedSpaces)
                {
                    if (!CountryHasBuildings(index))
                    {
                        tradable.Add(index);
                    }
                }
                if (tradable.Count > 0)
                {
                    spaces.Add(tradable[_bot.Next(tradable.Count)]);
                }
            }

            int jailCards = (giver.GetOutOfJailCards > 0 && Coin(0.15)) ? 1 : 0;
            return new TradeSide(cash, spaces, jailCards);
        }

        private bool CountryHasBuildings(int spaceIndex)
        {
            PropertySpace? property = _board[spaceIndex] as PropertySpace;
            if (property == null)
            {
                return false;
            }
            foreach (PropertySpace sibling in _board.GetPropertiesOfCountry(property.Country))
            {
                if (_state.GetBuildingLevel(sibling.Index) > 0)
                {
                    return true;
                }
            }
            return false;
        }

        // ---------- running one action and checking everything ----------

        /// <summary>
        /// Runs an action the bot believes is legal. A rejection or exception is a finding. After a successful action
        /// the money/property flow and all invariants are checked. Returns null when the action failed.
        /// </summary>
        private IReadOnlyList<GameEvent>? Do(string description, Func<IReadOnlyList<GameEvent>> action)
        {
            if (_aborted)
            {
                return null;
            }
            _result.Actions++;
            WorldSnapshot before = WorldSnapshot.Capture(_state);

            IReadOnlyList<GameEvent> events;
            try
            {
                events = action();
            }
            catch (Exception ex)
            {
                AddFinding(description, "a legal action was rejected or crashed: " + ex.GetType().Name + ": " + ex.Message);
                return null;
            }

            CountEvents(events);

            List<string> problems = new List<string>();
            WorldSnapshot expected = before.Clone();
            expected.Apply(events, problems);
            expected.Compare(WorldSnapshot.Capture(_state), problems);
            _checker.CheckState(problems);
            if (problems.Count > 0)
            {
                AddFinding(description, string.Join(" | ", problems));
                return null;
            }
            return events;
        }

        private void AddFinding(string description, string message)
        {
            _result.Findings.Add("seed " + _seed + ", action " + _result.Actions + " [" + description + "]: " + message);
            _aborted = true;
        }

        private bool Coin(double chance)
        {
            return _bot.NextDouble() < chance;
        }

        private static bool SentToJailInside(IReadOnlyList<GameEvent> events, string playerId)
        {
            foreach (GameEvent gameEvent in events)
            {
                if (gameEvent is SentToJail && gameEvent.PlayerId == playerId)
                {
                    return true;
                }
            }
            return false;
        }

        // ---------- coverage counters ----------

        private void CountEvents(IReadOnlyList<GameEvent> events)
        {
            foreach (GameEvent gameEvent in events)
            {
                Bump(gameEvent.GetType().Name);

                BuildingSold? buildingSold = gameEvent as BuildingSold;
                if (buildingSold != null && buildingSold.Automatic)
                {
                    Bump("AutomaticSale");
                }
                PropertySold? propertySold = gameEvent as PropertySold;
                if (propertySold != null && propertySold.Automatic)
                {
                    Bump("AutomaticSale");
                }
                PlayerBankrupt? bankrupt = gameEvent as PlayerBankrupt;
                if (bankrupt != null)
                {
                    Bump("PlayerBankrupt:" + bankrupt.Reason);
                }
                SentToJail? jailed = gameEvent as SentToJail;
                if (jailed != null)
                {
                    Bump("SentToJail:" + jailed.Reason);
                }
                ReleasedFromJail? released = gameEvent as ReleasedFromJail;
                if (released != null)
                {
                    Bump("ReleasedFromJail:" + released.Reason);
                }
                CardDrawn? drawn = gameEvent as CardDrawn;
                if (drawn != null)
                {
                    Bump("CardDrawn:" + drawn.CardId);
                }
            }
        }

        private void Bump(string key)
        {
            int count;
            _result.Counters.TryGetValue(key, out count);
            _result.Counters[key] = count + 1;
        }
    }
}
