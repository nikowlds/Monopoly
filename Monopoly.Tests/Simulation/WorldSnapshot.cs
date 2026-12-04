using System;
using System.Collections.Generic;
using Monopoly.Core;
using Monopoly.Core.Events;

namespace Monopoly.Tests.Simulation
{
    /// <summary>
    /// Everything that can change in a game, copied at one moment: cash, position, jail cards, owned spaces, building
    /// levels. Apply(events) turns the "before" snapshot into what the events say should be true "after";
    /// Compare then finds every difference to the real state. This is the money and property flow check.
    /// </summary>
    public sealed class WorldSnapshot
    {
        private string[] _ids = new string[0];
        public int[] Cash = new int[0];
        public int[] Position = new int[0];
        public int[] JailCards = new int[0];
        public bool[] Bankrupt = new bool[0];
        public HashSet<int>[] Owned = new HashSet<int>[0];
        public int[] Levels = new int[0];

        public static WorldSnapshot Capture(GameState state)
        {
            WorldSnapshot snapshot = new WorldSnapshot();
            int players = state.Players.Count;
            snapshot._ids = new string[players];
            snapshot.Cash = new int[players];
            snapshot.Position = new int[players];
            snapshot.JailCards = new int[players];
            snapshot.Bankrupt = new bool[players];
            snapshot.Owned = new HashSet<int>[players];
            for (int i = 0; i < players; i++)
            {
                Player player = state.Players[i];
                snapshot._ids[i] = player.Id;
                snapshot.Cash[i] = player.Cash;
                snapshot.Position[i] = player.Position;
                snapshot.JailCards[i] = player.GetOutOfJailCards;
                snapshot.Bankrupt[i] = player.IsBankrupt;
                snapshot.Owned[i] = new HashSet<int>(player.OwnedSpaces);
            }
            snapshot.Levels = new int[state.Board.Count];
            for (int i = 0; i < snapshot.Levels.Length; i++)
            {
                snapshot.Levels[i] = state.GetBuildingLevel(i);
            }
            return snapshot;
        }

        public WorldSnapshot Clone()
        {
            WorldSnapshot copy = new WorldSnapshot();
            copy._ids = (string[])_ids.Clone();
            copy.Cash = (int[])Cash.Clone();
            copy.Position = (int[])Position.Clone();
            copy.JailCards = (int[])JailCards.Clone();
            copy.Bankrupt = (bool[])Bankrupt.Clone();
            copy.Levels = (int[])Levels.Clone();
            copy.Owned = new HashSet<int>[Owned.Length];
            for (int i = 0; i < Owned.Length; i++)
            {
                copy.Owned[i] = new HashSet<int>(Owned[i]);
            }
            return copy;
        }

        /// <summary>Changes this snapshot the way the events describe. Only events that move money or property matter.</summary>
        public void Apply(IReadOnlyList<GameEvent> events, List<string> problems)
        {
            foreach (GameEvent gameEvent in events)
            {
                ApplyOne(gameEvent, problems);
            }
        }

        /// <summary>Compares this (expected) snapshot with the real one. Cash of a player who lost is not compared.</summary>
        public void Compare(WorldSnapshot actual, List<string> problems)
        {
            for (int i = 0; i < _ids.Length; i++)
            {
                string id = _ids[i];
                if (Bankrupt[i] != actual.Bankrupt[i])
                {
                    problems.Add(id + ": bankrupt flag is " + actual.Bankrupt[i] + " but the events say " + Bankrupt[i] + ".");
                }
                if (!actual.Bankrupt[i] && Cash[i] != actual.Cash[i])
                {
                    problems.Add(id + ": cash is " + actual.Cash[i] + " but the events explain " + Cash[i] +
                        " (difference " + (actual.Cash[i] - Cash[i]) + ").");
                }
                if (Position[i] != actual.Position[i])
                {
                    problems.Add(id + ": position is " + actual.Position[i] + " but the events say " + Position[i] + ".");
                }
                if (JailCards[i] != actual.JailCards[i])
                {
                    problems.Add(id + ": jail cards are " + actual.JailCards[i] + " but the events say " + JailCards[i] + ".");
                }
                if (!Owned[i].SetEquals(actual.Owned[i]))
                {
                    problems.Add(id + ": owned spaces [" + Join(actual.Owned[i]) + "] differ from the events [" + Join(Owned[i]) + "].");
                }
            }
            for (int space = 0; space < Levels.Length; space++)
            {
                if (Levels[space] != actual.Levels[space])
                {
                    problems.Add("space " + space + ": building level is " + actual.Levels[space] + " but the events say " + Levels[space] + ".");
                }
            }
        }

        private void ApplyOne(GameEvent gameEvent, List<string> problems)
        {
            PassedStart? passedStart = gameEvent as PassedStart;
            if (passedStart != null)
            {
                AddCash(passedStart.PlayerId, passedStart.Amount, problems);
                return;
            }
            PlayerMoved? moved = gameEvent as PlayerMoved;
            if (moved != null)
            {
                SetPosition(moved.PlayerId, moved.ToIndex, problems);
                return;
            }
            SentToJail? jailed = gameEvent as SentToJail;
            if (jailed != null)
            {
                SetPosition(jailed.PlayerId, jailed.JailIndex, problems);
                return;
            }
            PropertyPurchased? purchased = gameEvent as PropertyPurchased;
            if (purchased != null)
            {
                AddCash(purchased.PlayerId, -purchased.Price, problems);
                AddSpace(purchased.PlayerId, purchased.SpaceIndex, problems);
                return;
            }
            PropertySold? sold = gameEvent as PropertySold;
            if (sold != null)
            {
                AddCash(sold.PlayerId, sold.Refund, problems);
                RemoveSpace(sold.PlayerId, sold.SpaceIndex, problems);
                return;
            }
            BuildingBuilt? built = gameEvent as BuildingBuilt;
            if (built != null)
            {
                AddCash(built.PlayerId, -built.Cost, problems);
                SetLevel(built.SpaceIndex, built.NewLevel, problems);
                return;
            }
            BuildingSold? buildingSold = gameEvent as BuildingSold;
            if (buildingSold != null)
            {
                AddCash(buildingSold.PlayerId, buildingSold.Refund, problems);
                SetLevel(buildingSold.SpaceIndex, buildingSold.NewLevel, problems);
                return;
            }
            RentPaid? rent = gameEvent as RentPaid;
            if (rent != null)
            {
                AddCash(rent.PlayerId, -rent.Amount, problems);
                AddCash(rent.OwnerId, rent.Amount, problems);
                return;
            }
            TaxPaid? tax = gameEvent as TaxPaid;
            if (tax != null)
            {
                AddCash(tax.PlayerId, -tax.Amount, problems);
                return;
            }
            JailFinePaid? fine = gameEvent as JailFinePaid;
            if (fine != null)
            {
                AddCash(fine.PlayerId, -fine.Amount, problems);
                return;
            }
            CardCashPaid? cardPaid = gameEvent as CardCashPaid;
            if (cardPaid != null)
            {
                AddCash(cardPaid.PlayerId, -cardPaid.Amount, problems);
                return;
            }
            CardCashReceived? cardReceived = gameEvent as CardCashReceived;
            if (cardReceived != null)
            {
                AddCash(cardReceived.PlayerId, cardReceived.Amount, problems);
                return;
            }
            CardPaidToPlayers? cardPaidToPlayers = gameEvent as CardPaidToPlayers;
            if (cardPaidToPlayers != null)
            {
                foreach (string recipient in cardPaidToPlayers.RecipientIds)
                {
                    AddCash(cardPaidToPlayers.PlayerId, -cardPaidToPlayers.AmountPerPlayer, problems);
                    AddCash(recipient, cardPaidToPlayers.AmountPerPlayer, problems);
                }
                return;
            }
            JailCardReceived? cardGot = gameEvent as JailCardReceived;
            if (cardGot != null)
            {
                int index = IndexOf(cardGot.PlayerId, problems);
                if (index >= 0)
                {
                    JailCards[index]++;
                }
                return;
            }
            JailCardUsed? cardUsed = gameEvent as JailCardUsed;
            if (cardUsed != null)
            {
                int index = IndexOf(cardUsed.PlayerId, problems);
                if (index >= 0)
                {
                    JailCards[index]--;
                }
                return;
            }
            TradeAccepted? trade = gameEvent as TradeAccepted;
            if (trade != null)
            {
                MoveBetween(trade.PlayerId, trade.TargetId, trade.Offered.Cash, trade.Offered.JailCards, trade.Offered.SpaceIndices, problems);
                MoveBetween(trade.TargetId, trade.PlayerId, trade.Requested.Cash, trade.Requested.JailCards, trade.Requested.SpaceIndices, problems);
                return;
            }
            PlayerBankrupt? bankrupt = gameEvent as PlayerBankrupt;
            if (bankrupt != null)
            {
                int index = IndexOf(bankrupt.PlayerId, problems);
                if (index >= 0)
                {
                    Bankrupt[index] = true;
                    Cash[index] = 0;
                    JailCards[index] = 0;
                    Owned[index].Clear();
                }
                foreach (int released in bankrupt.ReleasedSpaces)
                {
                    SetLevel(released, 0, problems);
                }
            }
        }

        private void MoveBetween(string fromId, string toId, int cash, int jailCards, IReadOnlyList<int> spaces, List<string> problems)
        {
            AddCash(fromId, -cash, problems);
            AddCash(toId, cash, problems);
            int from = IndexOf(fromId, problems);
            int to = IndexOf(toId, problems);
            if (from < 0 || to < 0)
            {
                return;
            }
            JailCards[from] -= jailCards;
            JailCards[to] += jailCards;
            foreach (int space in spaces)
            {
                RemoveSpace(fromId, space, problems);
                AddSpace(toId, space, problems);
            }
        }

        private void AddCash(string playerId, int amount, List<string> problems)
        {
            int index = IndexOf(playerId, problems);
            if (index >= 0)
            {
                Cash[index] += amount;
            }
        }

        private void SetPosition(string playerId, int position, List<string> problems)
        {
            int index = IndexOf(playerId, problems);
            if (index >= 0)
            {
                Position[index] = position;
            }
        }

        private void AddSpace(string playerId, int space, List<string> problems)
        {
            int index = IndexOf(playerId, problems);
            if (index >= 0)
            {
                Owned[index].Add(space);
            }
        }

        private void RemoveSpace(string playerId, int space, List<string> problems)
        {
            int index = IndexOf(playerId, problems);
            if (index >= 0 && !Owned[index].Remove(space))
            {
                problems.Add("an event takes space " + space + " from " + playerId + " who did not own it.");
            }
        }

        private void SetLevel(int space, int level, List<string> problems)
        {
            if (space < 0 || space >= Levels.Length)
            {
                problems.Add("an event mentions space " + space + ", which is not on the board.");
                return;
            }
            Levels[space] = level;
        }

        private int IndexOf(string playerId, List<string> problems)
        {
            for (int i = 0; i < _ids.Length; i++)
            {
                if (_ids[i] == playerId)
                {
                    return i;
                }
            }
            problems.Add("an event mentions an unknown player '" + playerId + "'.");
            return -1;
        }

        private static string Join(HashSet<int> values)
        {
            List<int> sorted = new List<int>(values);
            sorted.Sort();
            return string.Join(",", sorted);
        }
    }
}
