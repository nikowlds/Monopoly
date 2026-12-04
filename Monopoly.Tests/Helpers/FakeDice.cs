using System;
using System.Collections.Generic;
using Monopoly.Core;

namespace Monopoly.Tests.Helpers
{
    /// <summary>Scripted dice: returns queued values in order and records the requested number of sides.</summary>
    public class FakeDice : IDice
    {
        private readonly Queue<int> _values = new Queue<int>();
        private readonly List<int> _sidesRequested = new List<int>();

        public IReadOnlyList<int> SidesRequested
        {
            get { return _sidesRequested; }
        }

        public int Remaining
        {
            get { return _values.Count; }
        }

        public void Enqueue(int die1, int die2)
        {
            _values.Enqueue(die1);
            _values.Enqueue(die2);
        }

        /// <summary>Queues single values (for shuffling, which asks for one number at a time).</summary>
        public void EnqueueValues(params int[] values)
        {
            foreach (int value in values)
            {
                _values.Enqueue(value);
            }
        }

        public int Roll(int sides)
        {
            _sidesRequested.Add(sides);
            if (_values.Count == 0)
            {
                throw new InvalidOperationException("FakeDice script exhausted: the test did not queue enough rolls.");
            }
            return _values.Dequeue();
        }
    }
}
