using System;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Monopoly.Client.Services;
using Monopoly.Contracts;
using Monopoly.Core;
using Monopoly.Core.Economy;
using Monopoly.Core.Spaces;

namespace Monopoly.Client.ViewModels
{
    /// <summary>One line of the price table ("2 domki", "540 zł").</summary>
    public sealed class PriceLine
    {
        public PriceLine(string label, string value)
        {
            Label = label;
            Value = value;
        }

        public string Label { get; }
        public string Value { get; }
    }

    /// <summary>
    /// The window that opens after clicking a space on the board: rents, prices and, for my own space, the build and sell buttons.
    /// The numbers come from config/board.json and rules.json. The buttons are only a hint (the server decides).
    /// </summary>
    public sealed class SpaceDetailsViewModel : ObservableObject
    {
        private readonly IGameHost _host;
        private readonly GameConfiguration _config;
        private readonly AsyncRelayCommand _build;
        private readonly AsyncRelayCommand _sellHouse;
        private readonly AsyncRelayCommand _sellProperty;
        private readonly AsyncRelayCommand _mortgage;
        private readonly AsyncRelayCommand _redeem;
        private readonly RelayCommand _close;

        private RoomStateDto? _room;
        private string _myId = string.Empty;
        private int _spaceIndex = -1;
        private bool _isOpen;
        private string _title = string.Empty;
        private string _subtitle = string.Empty;
        private string _ownerText = string.Empty;
        private string _buildingsText = string.Empty;
        private string _hintText = string.Empty;
        private string _buildCostText = string.Empty;
        private string _salePriceText = string.Empty;
        private bool _canBuild;
        private bool _canSellHouse;
        private bool _canSellProperty;
        private bool _isMine;
        private bool _canMortgage;
        private bool _canRedeem;
        private string _mortgageText = string.Empty;

        public SpaceDetailsViewModel(IGameHost host, GameConfiguration config)
        {
            _host = host;
            _config = config;
            _build = new AsyncRelayCommand(() => _host.TrySendAsync(ContractNames.BuildHouse, _spaceIndex), () => _canBuild);
            _sellHouse = new AsyncRelayCommand(() => _host.TrySendAsync(ContractNames.SellHouse, _spaceIndex), () => _canSellHouse);
            _sellProperty = new AsyncRelayCommand(() => _host.TrySendAsync(ContractNames.SellProperty, _spaceIndex), () => _canSellProperty);
            _mortgage = new AsyncRelayCommand(() => _host.TrySendAsync(ContractNames.MortgageProperty, _spaceIndex), () => _canMortgage);
            _redeem = new AsyncRelayCommand(() => _host.TrySendAsync(ContractNames.RedeemProperty, _spaceIndex), () => _canRedeem);
            _close = new RelayCommand(() => { IsOpen = false; });
        }

        public IAsyncRelayCommand MortgageCommand { get { return _mortgage; } }
        public IAsyncRelayCommand RedeemCommand { get { return _redeem; } }

        /// <summary>"Zastaw: 90 zł (50% ceny). Wykup: 99 zł (z odsetkami 10%)."</summary>
        public string MortgageText
        {
            get { return _mortgageText; }
            private set { SetProperty(ref _mortgageText, value); }
        }

        private int MortgageValue(int price)
        {
            return SaleCalculator.Refund(price, _config.Rules.MortgagePercent);
        }

        private int RedeemCost(int price)
        {
            int value = MortgageValue(price);
            return value + SaleCalculator.Refund(value, _config.Rules.MortgageInterestPercent);
        }

        public ObservableCollection<PriceLine> Lines { get; } = new ObservableCollection<PriceLine>();

        public IAsyncRelayCommand BuildCommand { get { return _build; } }
        public IAsyncRelayCommand SellHouseCommand { get { return _sellHouse; } }
        public IAsyncRelayCommand SellPropertyCommand { get { return _sellProperty; } }
        public IRelayCommand CloseCommand { get { return _close; } }

        public bool IsOpen
        {
            get { return _isOpen; }
            private set { SetProperty(ref _isOpen, value); }
        }

        public string Title
        {
            get { return _title; }
            private set { SetProperty(ref _title, value); }
        }

        public string Subtitle
        {
            get { return _subtitle; }
            private set { SetProperty(ref _subtitle, value); }
        }

        public string OwnerText
        {
            get { return _ownerText; }
            private set { SetProperty(ref _ownerText, value); }
        }

        public string BuildingsText
        {
            get { return _buildingsText; }
            private set { SetProperty(ref _buildingsText, value); }
        }

        /// <summary>Why building is blocked (for example the country is not complete).</summary>
        public string HintText
        {
            get { return _hintText; }
            private set
            {
                if (SetProperty(ref _hintText, value))
                {
                    OnPropertyChanged(nameof(HasHint));
                }
            }
        }

        public bool HasHint
        {
            get { return _hintText.Length > 0; }
        }

        public string BuildCostText
        {
            get { return _buildCostText; }
            private set { SetProperty(ref _buildCostText, value); }
        }

        public string SalePriceText
        {
            get { return _salePriceText; }
            private set { SetProperty(ref _salePriceText, value); }
        }

        /// <summary>The build and sell buttons show only for a space that is mine.</summary>
        public bool IsMine
        {
            get { return _isMine; }
            private set { SetProperty(ref _isMine, value); }
        }

        public bool IsProperty
        {
            get { return _spaceIndex >= 0 && _config.Board[_spaceIndex] is PropertySpace; }
        }

        /// <summary>Opens the window for a space of the board.</summary>
        public void Open(int spaceIndex)
        {
            if (spaceIndex < 0 || spaceIndex >= _config.Board.Count)
            {
                return;
            }
            _spaceIndex = spaceIndex;
            BuildStaticInfo();
            Refresh();
            IsOpen = true;
            OnPropertyChanged(nameof(IsProperty));
        }

        /// <summary>Called with every new state: the owner, the buildings and the buttons change.</summary>
        public void Apply(RoomStateDto room, string myPlayerId)
        {
            _room = room;
            _myId = myPlayerId;
            if (_spaceIndex >= 0)
            {
                Refresh();
            }
        }

        private void BuildStaticInfo()
        {
            Space space = _config.Board[_spaceIndex];
            Lines.Clear();
            Title = space.Name;
            Subtitle = string.Empty;
            BuildCostText = string.Empty;
            SalePriceText = string.Empty;
            MortgageText = string.Empty;
            OwnableSpace? priced = space as OwnableSpace;
            if (priced != null)
            {
                MortgageText = "Zastaw: " + PolishText.Money(MortgageValue(priced.Price)) + " (" + _config.Rules.MortgagePercent + "% ceny). Wykup: " +
                               PolishText.Money(RedeemCost(priced.Price)) + " (z odsetkami " + _config.Rules.MortgageInterestPercent + "%). Zastawiona posiadłość nie daje czynszu.";
            }

            PropertySpace? property = space as PropertySpace;
            if (property != null)
            {
                Subtitle = "Miejscowość, kraj: " + property.Country + ". Cena: " + PolishText.Money(property.Price);
                Lines.Add(new PriceLine("Czynsz bez domku", PolishText.Money(property.RentByOwnedProperties[0])));
                if (property.RentByOwnedProperties.Count > 1)
                {
                    Lines.Add(new PriceLine("Czynsz z całym krajem", PolishText.Money(property.RentByOwnedProperties[property.RentByOwnedProperties.Count - 1])));
                }
                int maxHouses = _config.Rules.MaxHousesPerProperty;
                for (int level = 1; level <= maxHouses + 1 && level <= property.RentByBuildings.Count; level++)
                {
                    string label = level > maxHouses ? "Hotel" : level + " " + PolishText.Plural(level, "domek", "domki", "domków");
                    Lines.Add(new PriceLine(label, PolishText.Money(property.RentByBuildings[level - 1])));
                }
                BuildCostText = "Koszt budowy jednego domku (i hotelu): " + PolishText.Money(property.BuildCost);
                SalePriceText = "Sprzedaż do banku: " + PolishText.Money(SaleCalculator.Refund(property.Price, _config.Rules.SellRefundPercent)) +
                                " (" + _config.Rules.SellRefundPercent + "% ceny)";
                return;
            }

            RailroadSpace? railroad = space as RailroadSpace;
            if (railroad != null)
            {
                Subtitle = "Kolej. Cena: " + PolishText.Money(railroad.Price);
                for (int count = 1; count <= _config.Rules.RailroadRents.Count; count++)
                {
                    Lines.Add(new PriceLine(count + " " + PolishText.Plural(count, "kolej", "koleje", "kolei") + " właściciela", PolishText.Money(_config.Rules.RailroadRents[count - 1])));
                }
                SalePriceText = "Sprzedaż do banku: " + PolishText.Money(SaleCalculator.Refund(railroad.Price, _config.Rules.SellRefundPercent)) +
                                " (" + _config.Rules.SellRefundPercent + "% ceny)";
                return;
            }

            UtilitySpace? utility = space as UtilitySpace;
            if (utility != null)
            {
                Subtitle = "Zakład użyteczności publicznej. Cena: " + PolishText.Money(utility.Price);
                Lines.Add(new PriceLine("Jeden zakład", PolishText.Money(_config.Rules.UtilityRent.OneOwned)));
                Lines.Add(new PriceLine("Oba zakłady", PolishText.Money(_config.Rules.UtilityRent.BothOwned)));
                Lines.Add(new PriceLine("Dopłata za każdą miejscowość właściciela", PolishText.Money(_config.Rules.UtilityRent.PerProperty)));
                Lines.Add(new PriceLine("Dopłata za każdy domek właściciela", PolishText.Money(_config.Rules.UtilityRent.PerHouse)));
                Lines.Add(new PriceLine("Dopłata za każdy hotel właściciela", PolishText.Money(_config.Rules.UtilityRent.PerHotel)));
                SalePriceText = "Sprzedaż do banku: " + PolishText.Money(SaleCalculator.Refund(utility.Price, _config.Rules.SellRefundPercent)) +
                                " (" + _config.Rules.SellRefundPercent + "% ceny)";
                return;
            }

            TaxSpace? tax = space as TaxSpace;
            if (tax != null)
            {
                Subtitle = "Podatek: " + tax.Percent + "% twojej gotówki.";
                return;
            }
            Subtitle = space.TypeName;
        }

        private void Refresh()
        {
            _canBuild = false;
            _canSellHouse = false;
            _canSellProperty = false;
            _canMortgage = false;
            _canRedeem = false;
            IsMine = false;
            OwnerText = string.Empty;
            BuildingsText = string.Empty;
            HintText = string.Empty;

            GameStateDto? game = _room != null ? _room.Game : null;
            OwnableSpace? ownable = _config.Board[_spaceIndex] as OwnableSpace;
            if (game == null || ownable == null)
            {
                NotifyCommands();
                return;
            }

            PlayerStateDto? owner = FindOwner(game, _spaceIndex);
            if (owner == null)
            {
                OwnerText = "Wolne (bank)";
                NotifyCommands();
                return;
            }
            OwnerText = "Właściciel: " + (owner.Id == _myId ? owner.Name + " (Ty)" : owner.Name);

            int level = FindLevel(game, _spaceIndex);
            int maxHouses = _config.Rules.MaxHousesPerProperty;
            if (level > maxHouses)
            {
                BuildingsText = "Hotel";
            }
            else if (level > 0)
            {
                BuildingsText = level + " " + PolishText.Plural(level, "domek", "domki", "domków");
            }

            if (owner.Id != _myId)
            {
                NotifyCommands();
                return;
            }
            IsMine = true;

            bool isMortgaged = game.MortgagedSpaces.Contains(_spaceIndex);
            if (isMortgaged)
            {
                BuildingsText = "ZASTAWIONE (brak czynszu)";
            }
            bool myTurn = game.CurrentPlayerId == _myId && !game.IsGameOver && !owner.IsBankrupt;
            PropertySpace? property = ownable as PropertySpace;
            if (property != null)
            {
                bool wholeCountry = OwnsWholeCountry(game, owner, property.Country);
                bool anyBuildingsInCountry = false;
                bool anyMortgagedInCountry = false;
                foreach (PropertySpace sibling in _config.Board.GetPropertiesOfCountry(property.Country))
                {
                    if (FindLevel(game, sibling.Index) > 0)
                    {
                        anyBuildingsInCountry = true;
                    }
                    if (game.MortgagedSpaces.Contains(sibling.Index))
                    {
                        anyMortgagedInCountry = true;
                    }
                }

                if (!wholeCountry)
                {
                    HintText = "Budowanie jest zablokowane: musisz mieć wszystkie miejscowości kraju \"" + property.Country + "\".";
                }
                else if (anyMortgagedInCountry)
                {
                    HintText = "Budowanie jest zablokowane: któraś miejscowość tego kraju jest zastawiona. Wykup ją.";
                }
                else if (level > maxHouses)
                {
                    HintText = "Na tej miejscowości stoi już hotel.";
                }
                _canBuild = myTurn && wholeCountry && !anyMortgagedInCountry && level <= maxHouses && !game.PendingPurchaseSpaceIndex.HasValue;
                _canMortgage = myTurn && !isMortgaged && !anyBuildingsInCountry;
                _canSellHouse = myTurn && level > 0;
                _canSellProperty = myTurn && level == 0 && !anyBuildingsInCountry;
            }
            else
            {
                _canSellProperty = myTurn;
                _canMortgage = myTurn && !isMortgaged;
            }
            _canRedeem = myTurn && isMortgaged && owner.Cash >= RedeemCost(ownable.Price);
            NotifyCommands();
        }

        private void NotifyCommands()
        {
            _build.NotifyCanExecuteChanged();
            _sellHouse.NotifyCanExecuteChanged();
            _sellProperty.NotifyCanExecuteChanged();
            _mortgage.NotifyCanExecuteChanged();
            _redeem.NotifyCanExecuteChanged();
        }

        private static PlayerStateDto? FindOwner(GameStateDto game, int spaceIndex)
        {
            foreach (PlayerStateDto player in game.Players)
            {
                if (!player.IsBankrupt && player.OwnedSpaces.Contains(spaceIndex))
                {
                    return player;
                }
            }
            return null;
        }

        private static int FindLevel(GameStateDto game, int spaceIndex)
        {
            foreach (BuildingDto building in game.Buildings)
            {
                if (building.SpaceIndex == spaceIndex)
                {
                    return building.Level;
                }
            }
            return 0;
        }

        private bool OwnsWholeCountry(GameStateDto game, PlayerStateDto player, string country)
        {
            foreach (PropertySpace sibling in _config.Board.GetPropertiesOfCountry(country))
            {
                if (!player.OwnedSpaces.Contains(sibling.Index))
                {
                    return false;
                }
            }
            return true;
        }
    }
}
