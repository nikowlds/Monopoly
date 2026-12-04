using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Monopoly.Client.ViewModels
{
    /// <summary>One simple setting of rules.json (a number, a yes/no switch or a short text) shown as a row of the table editor.</summary>
    public sealed class RuleRowViewModel : ObservableObject
    {
        private static readonly Dictionary<string, string> Labels = new Dictionary<string, string>
        {
            { "minPlayers", "Najmniej graczy" },
            { "maxPlayers", "Najwięcej graczy" },
            { "startingCash", "Gotówka na start" },
            { "startBonus", "Premia za Start" },
            { "jailFine", "Kara za wyjście z więzienia" },
            { "jailTurnsFromGoToJailSpace", "Tury w więzieniu (pole Areszt)" },
            { "jailTurnsFromTripleDouble", "Tury w więzieniu (3 dublety)" },
            { "tripleDoubleLimit", "Dublet z rzędu, który wsadza do więzienia" },
            { "diceSides", "Oczka kostki" },
            { "maxHousesPerProperty", "Domki na miejscowości (przed hotelem)" },
            { "taxRounding", "Zaokrąglanie podatku (Down/Up/Nearest)" },
            { "sellRefundPercent", "Zwrot przy sprzedaży do banku (%)" },
            { "mortgagePercent", "Zastaw: wypłata (% ceny)" },
            { "mortgageInterestPercent", "Wykup zastawu: odsetki (%)" },
            { "hotelCostMultiplier", "Hotel kosztuje tyle razy więcej niż domek" },
            { "autoEndTurn", "Tura kończy się sama po rzucie" },
            { "auctionsEnabled", "Licytacje włączone" },
            { "auctionMinBid", "Licytacja: najniższa oferta" },
            { "auctionMinIncrement", "Licytacja: minimalne podbicie" },
            { "auctionSeconds", "Licytacja: sekundy bez oferty" },
            { "turnTimeLimitSeconds", "Czas na turę (s, 0 = bez limitu)" },
            { "disconnectedEliminationSeconds", "Rozłączony gracz: sekundy do wyrzucenia z gry (0 = nigdy)" },
            { "disconnectedGraceSeconds", "Rozłączony gracz: sekundy do pominięcia tury (0 = wyłączone)" }
        };

        private readonly Action<RuleRowViewModel> _changed;
        private string _text;
        private bool _flag;
        private bool _loading = true;

        public RuleRowViewModel(string key, bool isFlag, string text, bool flag, Action<RuleRowViewModel> changed)
        {
            Key = key;
            IsFlag = isFlag;
            _text = text;
            _flag = flag;
            _changed = changed;
            _loading = false;
        }

        /// <summary>The name in rules.json.</summary>
        public string Key { get; }

        /// <summary>Polish description (the key itself when there is none).</summary>
        public string Label
        {
            get
            {
                string? label;
                return Labels.TryGetValue(Key, out label) ? label + "  (" + Key + ")" : Key;
            }
        }

        /// <summary>True for a yes/no switch.</summary>
        public bool IsFlag { get; }

        public bool IsTextEditor
        {
            get { return !IsFlag; }
        }

        /// <summary>Number or text, as typed.</summary>
        public string Text
        {
            get { return _text; }
            set
            {
                if (SetProperty(ref _text, value) && !_loading)
                {
                    _changed(this);
                }
            }
        }

        public bool Flag
        {
            get { return _flag; }
            set
            {
                if (SetProperty(ref _flag, value) && !_loading)
                {
                    _changed(this);
                }
            }
        }
    }
}
