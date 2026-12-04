using System;
using System.Collections.Generic;
using System.Linq;
using Monopoly.Core;
using Monopoly.Core.Cards;
using Monopoly.Core.Config;
using Monopoly.Core.Trading;
using Monopoly.Core.Turns;
using Monopoly.Server.Persistence;
using Monopoly.Server.Services;

namespace Monopoly.Server.Game
{
    /// <summary>
    /// One running game: just the Core objects glued together, plus save/restore.
    /// No rules here: every decision is made by Monopoly.Core.
    /// </summary>
    public sealed class GameSession
    {
        private GameSession(GameContent content, GameState state, CardDeck deck, CardDeck fundDeck, TurnEngine engine, TradeService trades)
        {
            Content = content;
            State = state;
            Deck = deck;
            FundDeck = fundDeck;
            Engine = engine;
            Trades = trades;
        }

        public GameContent Content { get; }
        public GameState State { get; }
        public CardDeck Deck { get; }
        public CardDeck FundDeck { get; }
        public TurnEngine Engine { get; }
        public TradeService Trades { get; }

        /// <summary>A new game; players sit in the order of the members list.</summary>
        public static GameSession StartNew(GameContent content, IEnumerable<RoomMember> members, IDice dice)
        {
            GameState state = new GameState(content.Board);
            foreach (RoomMember member in members)
            {
                state.AddPlayer(new Player(member.PlayerId, member.Name, content.Rules.StartingCash));
            }
            CardDeck deck = CardDeck.CreateShuffled(content.CardsOfDeck(DeckNames.Chance), dice);
            CardDeck fundDeck = CardDeck.CreateShuffled(content.CardsOfDeck(DeckNames.Fund), dice);
            TurnEngine engine = CreateEngine(state, dice, content, deck, fundDeck);
            return new GameSession(content, state, deck, fundDeck, engine, new TradeService(state));
        }

        private static TurnEngine CreateEngine(GameState state, IDice dice, GameContent content, CardDeck deck, CardDeck fundDeck)
        {
            TurnEngine engine = new TurnEngine(state, dice, content.Rules, deck, fundDeck.AllCards.Count > 0 ? fundDeck : null);
            engine.AuctionsEnabled = content.Rules.AuctionsEnabled;
            engine.AutoEndTurn = content.Rules.AutoEndTurn;
            return engine;
        }

        /// <summary>Rebuilds a game from a saved snapshot. Open trade offers are not saved, so they are gone after a restart.</summary>
        public static GameSession Restore(GameContent content, GameSnapshot snapshot, IDice dice)
        {
            GameState state = new GameState(content.Board);
            foreach (PlayerSnapshot saved in snapshot.Players)
            {
                Player player = new Player(saved.Id, saved.Name, saved.Cash);
                player.Position = saved.Position;
                player.GetOutOfJailCards = saved.GetOutOfJailCards;
                player.IsInJail = saved.IsInJail;
                player.JailTurnsRemaining = saved.JailTurnsRemaining;
                player.IsBankrupt = saved.IsBankrupt;
                foreach (int spaceIndex in saved.OwnedSpaces)
                {
                    player.AddOwnedSpace(spaceIndex);
                }
                state.AddPlayer(player);
            }
            foreach (BuildingSnapshot building in snapshot.Buildings)
            {
                state.SetBuildingLevel(building.SpaceIndex, building.Level);
            }
            foreach (int mortgaged in snapshot.MortgagedSpaces)
            {
                state.SetMortgaged(mortgaged, true);
            }
            if (snapshot.CurrentPlayerIndex < 0 || snapshot.CurrentPlayerIndex >= state.Players.Count)
            {
                throw new InvalidOperationException("The saved game has an invalid current player.");
            }
            state.CurrentPlayerIndex = snapshot.CurrentPlayerIndex;

            CardDeck deck = new CardDeck(content.CardsOfDeck(DeckNames.Chance), dice);
            deck.RestoreOrder(snapshot.DeckPile, snapshot.DeckHeld);
            CardDeck fundDeck = new CardDeck(content.CardsOfDeck(DeckNames.Fund), dice);
            if (snapshot.FundPile.Count > 0 || snapshot.FundHeld.Count > 0)
            {
                fundDeck.RestoreOrder(snapshot.FundPile, snapshot.FundHeld);
            }
            TurnEngine engine = CreateEngine(state, dice, content, deck, fundDeck);
            engine.RestoreSnapshot(snapshot.Engine);
            return new GameSession(content, state, deck, fundDeck, engine, new TradeService(state));
        }

        public GameSnapshot CreateSnapshot()
        {
            GameSnapshot snapshot = new GameSnapshot();
            snapshot.CurrentPlayerIndex = State.CurrentPlayerIndex;

            foreach (Player player in State.Players)
            {
                PlayerSnapshot saved = new PlayerSnapshot();
                saved.Id = player.Id;
                saved.Name = player.Name;
                saved.Cash = player.Cash;
                saved.Position = player.Position;
                saved.GetOutOfJailCards = player.GetOutOfJailCards;
                saved.IsInJail = player.IsInJail;
                saved.JailTurnsRemaining = player.JailTurnsRemaining;
                saved.IsBankrupt = player.IsBankrupt;
                saved.OwnedSpaces = new List<int>(player.OwnedSpaces);
                snapshot.Players.Add(saved);
            }

            for (int spaceIndex = 0; spaceIndex < State.Board.Count; spaceIndex++)
            {
                int level = State.GetBuildingLevel(spaceIndex);
                if (level > 0)
                {
                    BuildingSnapshot building = new BuildingSnapshot();
                    building.SpaceIndex = spaceIndex;
                    building.Level = level;
                    snapshot.Buildings.Add(building);
                }
            }

            snapshot.MortgagedSpaces = new List<int>(State.GetMortgagedSpaces());
            snapshot.DeckPile = Deck.DrawPile.Select(card => card.Id).ToList();
            snapshot.DeckHeld = Deck.HeldCards.Select(card => card.Id).ToList();
            snapshot.FundPile = FundDeck.DrawPile.Select(card => card.Id).ToList();
            snapshot.FundHeld = FundDeck.HeldCards.Select(card => card.Id).ToList();
            snapshot.Engine = Engine.CreateSnapshot();
            return snapshot;
        }
    }
}
