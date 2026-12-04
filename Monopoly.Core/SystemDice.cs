using System;

namespace Monopoly.Core
{
    /// <summary>Production dice backed by System.Random. Tests use a scripted IDice instead.</summary>
    public class SystemDice : IDice
    {
        private readonly Random _random;

        public SystemDice() : this(new Random())
        {
        }

        public SystemDice(Random random)
        {
            _random = random;
        }

        public int Roll(int sides)
        {
            return _random.Next(1, sides + 1);
        }
    }
}
