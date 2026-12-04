using System.Collections.Generic;
using Monopoly.Core;
using Monopoly.Core.Config;
using Monopoly.Core.Events;
using Monopoly.Core.Turns;

namespace Monopoly.Tests.Helpers
{
    /// <summary>Real board.json and rules.json, scripted dice, players p1..pN. Board indices used in tests come from config/board.json.</summary>
    public class TurnTestContext
    {
        private TurnTestContext(GameRules rules, GameState state, FakeDice dice, TurnEngine engine)
        {
            Rules = rules;
            State = state;
            Dice = dice;
            Engine = engine;
        }

        public GameRules Rules { get; }
        public GameState State { get; }
        public FakeDice Dice { get; }
        public TurnEngine Engine { get; }

        public Player P1
        {
            get { return State.Players[0]; }
        }

        public Player P2
        {
            get { return State.Players[1]; }
        }

        public static TurnTestContext Create(int playerCount)
        {
            Board board = BoardLoader.LoadFromFile(TestBoards.BoardJsonPath);
            GameRules rules = GameRulesLoader.LoadFromFile(TestBoards.RulesJsonPath);
            GameState state = new GameState(board);
            for (int i = 1; i <= playerCount; i++)
            {
                state.AddPlayer(new Player("p" + i, "Gracz " + i, rules.StartingCash));
            }
            FakeDice dice = new FakeDice();
            TurnEngine engine = new TurnEngine(state, dice, rules);
            return new TurnTestContext(rules, state, dice, engine);
        }

        /// <summary>Queues the dice and rolls for the current player.</summary>
        public IReadOnlyList<GameEvent> Roll(int die1, int die2)
        {
            Dice.Enqueue(die1, die2);
            return Engine.Roll();
        }

        /// <summary>Current player rolls a harmless non-double (1+2) and ends the turn.</summary>
        public void PlayFillerTurn()
        {
            Roll(1, 2);
            Engine.EndTurn();
        }

        /// <summary>Gives the listed spaces to a player without paying (test setup).</summary>
        public void Give(Player player, params int[] spaceIndices)
        {
            foreach (int spaceIndex in spaceIndices)
            {
                player.AddOwnedSpace(spaceIndex);
            }
        }

        /// <summary>Puts a player straight into jail, as if sent there in an earlier turn.</summary>
        public void PutInJail(Player player, int turns)
        {
            player.Position = 10;
            player.IsInJail = true;
            player.JailTurnsRemaining = turns;
        }
    }
}
