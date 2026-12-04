using System;
using System.Collections.Generic;

namespace Monopoly.Core.Cards
{
    /// <summary>
    /// The deck of Chance cards. The first card of the draw pile is the top.
    /// A drawn card goes straight to the bottom, except cards a player keeps (get-out-of-jail),
    /// which stay out of the pile until ReturnHeldCard is called. Shuffling uses the injected IDice.
    /// </summary>
    public class CardDeck
    {
        private readonly List<Card> _all;
        private readonly List<Card> _pile;
        private readonly List<Card> _held = new List<Card>();
        private readonly IDice _dice;

        /// <summary>Creates the deck in the given order. Call Shuffle() (or use CreateShuffled) to mix it.</summary>
        public CardDeck(IEnumerable<Card> cards, IDice dice)
        {
            if (cards == null)
            {
                throw new ArgumentNullException(nameof(cards));
            }
            if (dice == null)
            {
                throw new ArgumentNullException(nameof(dice));
            }
            _all = new List<Card>(cards);
            _pile = new List<Card>(_all);
            _dice = dice;
        }

        public static CardDeck CreateShuffled(IEnumerable<Card> cards, IDice dice)
        {
            CardDeck deck = new CardDeck(cards, dice);
            deck.Shuffle();
            return deck;
        }

        /// <summary>Every card of the game, in the original order.</summary>
        public IReadOnlyList<Card> AllCards
        {
            get { return _all; }
        }

        /// <summary>Cards still in the deck, top first.</summary>
        public IReadOnlyList<Card> DrawPile
        {
            get { return _pile; }
        }

        /// <summary>Cards players are keeping, oldest first.</summary>
        public IReadOnlyList<Card> HeldCards
        {
            get { return _held; }
        }

        /// <summary>Fisher-Yates shuffle of the draw pile; the random numbers come from IDice. Held cards are not touched.</summary>
        public void Shuffle()
        {
            for (int i = _pile.Count - 1; i >= 1; i--)
            {
                int sides = i + 1;
                int roll = _dice.Roll(sides);
                if (roll < 1 || roll > sides)
                {
                    throw new InvalidOperationException("IDice returned " + roll + " for " + sides + " sides while shuffling.");
                }
                int j = roll - 1;
                Card swap = _pile[i];
                _pile[i] = _pile[j];
                _pile[j] = swap;
            }
        }

        /// <summary>
        /// Puts a saved deck back: the draw pile (top first) and the held cards (oldest first), given by card id.
        /// Every card of the deck must appear exactly once.
        /// </summary>
        public void RestoreOrder(IEnumerable<string> drawPileIds, IEnumerable<string> heldIds)
        {
            if (drawPileIds == null)
            {
                throw new ArgumentNullException(nameof(drawPileIds));
            }
            if (heldIds == null)
            {
                throw new ArgumentNullException(nameof(heldIds));
            }

            Dictionary<string, Card> byId = new Dictionary<string, Card>();
            foreach (Card card in _all)
            {
                if (byId.ContainsKey(card.Id))
                {
                    throw new InvalidOperationException("The deck has two cards with id '" + card.Id + "'.");
                }
                byId[card.Id] = card;
            }

            HashSet<string> used = new HashSet<string>();
            List<Card> pile = new List<Card>();
            List<Card> held = new List<Card>();
            foreach (string id in drawPileIds)
            {
                pile.Add(TakeCard(byId, used, id));
            }
            foreach (string id in heldIds)
            {
                held.Add(TakeCard(byId, used, id));
            }
            if (used.Count != _all.Count)
            {
                throw new InvalidOperationException("The saved deck has " + used.Count + " cards but the game has " + _all.Count + ".");
            }

            _pile.Clear();
            _pile.AddRange(pile);
            _held.Clear();
            _held.AddRange(held);
        }

        private static Card TakeCard(Dictionary<string, Card> byId, HashSet<string> used, string id)
        {
            Card? card;
            if (!byId.TryGetValue(id, out card))
            {
                throw new InvalidOperationException("The saved deck refers to an unknown card '" + id + "'.");
            }
            if (!used.Add(id))
            {
                throw new InvalidOperationException("The saved deck lists card '" + id + "' twice.");
            }
            return card;
        }

        /// <summary>Takes the top card. Returns null when the pile is empty (every card is held).</summary>
        public Card? Draw()
        {
            if (_pile.Count == 0)
            {
                return null;
            }

            Card card = _pile[0];
            _pile.RemoveAt(0);
            if (card.Effect.IsHeldByPlayer)
            {
                _held.Add(card);
            }
            else
            {
                _pile.Add(card);
            }
            return card;
        }

        /// <summary>A held card was used (or its owner lost): the oldest held card goes to the bottom. Does nothing when none is held.</summary>
        public void ReturnHeldCard()
        {
            if (_held.Count == 0)
            {
                return;
            }
            Card card = _held[0];
            _held.RemoveAt(0);
            _pile.Add(card);
        }
    }
}
