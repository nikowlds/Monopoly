using System;
using System.Collections.Generic;
using Monopoly.Core.Config;
using Monopoly.Core.Events;

namespace Monopoly.Core.Cards
{
    /// <summary>Plain implementation of ICardContext. The engine passes the movement logic as a delegate.</summary>
    public class CardContext : ICardContext
    {
        private readonly List<GameEvent> _events;
        private readonly Action<int> _moveForwardTo;

        public CardContext(GameState state, GameRules rules, Player player, List<GameEvent> events, Action<int> moveForwardTo)
        {
            State = state;
            Rules = rules;
            Player = player;
            _events = events;
            _moveForwardTo = moveForwardTo;
        }

        public GameState State { get; }

        public GameRules Rules { get; }

        public Player Player { get; }

        public void AddEvent(GameEvent gameEvent)
        {
            _events.Add(gameEvent);
        }

        public void MoveForwardTo(int spaceIndex)
        {
            _moveForwardTo(spaceIndex);
        }
    }
}
