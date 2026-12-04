using System;
using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Monopoly.Client.Controls;
using Monopoly.Core.Cards;
using Monopoly.Core.Spaces;

namespace Monopoly.Client.ViewModels
{
    public enum SpaceKind
    {
        Start,
        Jail,
        FreeParking,
        GoToJail,
        Property,
        Railroad,
        Utility,
        Tax,
        Chance,
        Other
    }

    /// <summary>One space of the board: the data from board.json plus what currently stands on it. No game rules.</summary>
    public sealed class SpaceViewModel : ObservableObject
    {
        private static readonly IBrush HouseBrush = Palettes.Brush("#2E9E55");
        private static readonly IBrush HotelBrush = Palettes.Brush("#C62828");
        private const double HouseSize = 16;
        private const double HotelSize = 24;

        private PlayerViewModel? _owner;
        private string _buildingsText = string.Empty;

        public SpaceViewModel(Space space, int utilityOrdinal, IBrush? countryBrush)
        {
            Index = space.Index;
            Name = space.Name;
            ChanceSpace? chanceSpace = space as ChanceSpace;
            IsFund = chanceSpace != null && chanceSpace.DeckName == DeckNames.Fund;
            Side = BoardMetrics.GetSide(space.Index);
            Kind = DetermineKind(space);
            UtilityOrdinal = utilityOrdinal;

            OwnableSpace? ownable = space as OwnableSpace;
            PriceText = ownable != null ? PolishText.Money(ownable.Price) : string.Empty;

            TaxSpace? tax = space as TaxSpace;
            TaxText = tax != null ? tax.Percent + "% gotówki" : string.Empty;

            PropertySpace? property = space as PropertySpace;
            CountryName = property != null ? property.Country : string.Empty;
            CountryBrush = Kind == SpaceKind.Property ? countryBrush : null;
        }

        /// <summary>Picture shown on a Szansa space (from client.json), or null.</summary>
        public Avalonia.Media.Imaging.Bitmap? DeckImage { get; set; }

        public bool HasDeckImage
        {
            get { return DeckImage != null; }
        }

        private bool _isMortgaged;

        /// <summary>A mortgaged space is dimmed and marked "ZASTAW" on the board.</summary>
        public bool IsMortgaged
        {
            get { return _isMortgaged; }
            set
            {
                if (SetProperty(ref _isMortgaged, value))
                {
                    OnPropertyChanged(nameof(MortgageOpacity));
                }
            }
        }

        public double MortgageOpacity
        {
            get { return _isMortgaged ? 0.55 : 1.0; }
        }

        public int Index { get; }
        public string Name { get; }

        /// <summary>Set by the board: called when the player clicks the space (opens its price window).</summary>
        public Action<int>? OpenRequested { get; set; }

        public void Open()
        {
            Action<int>? handler = OpenRequested;
            if (handler != null)
            {
                handler(Index);
            }
        }
        public BoardSide Side { get; }
        public SpaceKind Kind { get; }
        public int UtilityOrdinal { get; }
        public string PriceText { get; }
        public string TaxText { get; }
        public string CountryName { get; }
        public IBrush? CountryBrush { get; }

        public ObservableCollection<BuildingMarker> BuildingMarkers { get; } = new ObservableCollection<BuildingMarker>();

        /// <summary>Players standing here. (In the Jail corner: only visitors.)</summary>
        public ObservableCollection<PlayerViewModel> Pawns { get; } = new ObservableCollection<PlayerViewModel>();

        /// <summary>Players locked up. Only the Jail corner shows this zone.</summary>
        public ObservableCollection<PlayerViewModel> JailedPawns { get; } = new ObservableCollection<PlayerViewModel>();

        // ----- what kind of space -----

        public bool IsCorner
        {
            get { return Side == BoardSide.Corner; }
        }

        public bool IsNotCorner
        {
            get { return Side != BoardSide.Corner; }
        }

        public bool IsJail
        {
            get { return Kind == SpaceKind.Jail; }
        }

        public bool IsRailroad
        {
            get { return Kind == SpaceKind.Railroad; }
        }

        // The first utility on the board is drawn as the power plant, the second as the waterworks.
        public bool IsElectricity
        {
            get { return Kind == SpaceKind.Utility && UtilityOrdinal % 2 == 0; }
        }

        public bool IsWater
        {
            get { return Kind == SpaceKind.Utility && UtilityOrdinal % 2 == 1; }
        }

        public bool HasIcon
        {
            get { return IsRailroad || IsElectricity || IsWater; }
        }

        /// <summary>A Chance-type space that draws from the Fund deck.</summary>
        public bool IsFund { get; }

        /// <summary>A Chance-type space that draws from the Chance deck.</summary>
        public bool IsChance
        {
            get { return Kind == SpaceKind.Chance && !IsFund; }
        }

        public bool HasPrice
        {
            get { return PriceText.Length > 0; }
        }

        public bool HasTaxText
        {
            get { return TaxText.Length > 0; }
        }

        public bool HasCountry
        {
            get { return CountryBrush != null; }
        }

        // The country color strip lies on the edge facing the middle of the board.
        public bool ShowBottomStrip
        {
            get { return HasCountry && Side == BoardSide.Top; }
        }

        public bool ShowTopStrip
        {
            get { return HasCountry && Side == BoardSide.Bottom; }
        }

        public bool ShowLeftStrip
        {
            get { return HasCountry && Side == BoardSide.Right; }
        }

        public bool ShowRightStrip
        {
            get { return HasCountry && Side == BoardSide.Left; }
        }

        /// <summary>A short Polish caption under the name of a corner.</summary>
        public string Caption
        {
            get
            {
                switch (Kind)
                {
                    case SpaceKind.Start:
                        return "Początek okrążenia";
                    case SpaceKind.Jail:
                        return "Odwiedzający";
                    case SpaceKind.FreeParking:
                        return "Odpoczynek";
                    case SpaceKind.GoToJail:
                        return "Idź do więzienia";
                    default:
                        return string.Empty;
                }
            }
        }

        // ----- owner and buildings -----

        public bool HasOwner
        {
            get { return _owner != null; }
        }

        public string OwnerName
        {
            get { return _owner != null ? _owner.Name : string.Empty; }
        }

        public IBrush? OwnerBrush
        {
            get { return _owner != null ? _owner.Brush : null; }
        }

        public bool HasBuildings
        {
            get { return BuildingMarkers.Count > 0; }
        }

        public string BuildingsText
        {
            get { return _buildingsText; }
            private set { SetProperty(ref _buildingsText, value); }
        }

        public void SetOwner(PlayerViewModel? owner)
        {
            _owner = owner;
            OnPropertyChanged(nameof(HasOwner));
            OnPropertyChanged(nameof(OwnerName));
            OnPropertyChanged(nameof(OwnerBrush));
        }

        /// <summary>Level 0 = nothing, 1..maxHouses = houses, above maxHouses = the hotel.</summary>
        public void SetBuildings(int level, int maxHouses)
        {
            BuildingMarkers.Clear();
            if (level <= 0)
            {
                BuildingsText = string.Empty;
            }
            else if (level > maxHouses)
            {
                BuildingMarkers.Add(new BuildingMarker(HotelBrush, HotelSize));
                BuildingsText = "Hotel";
            }
            else
            {
                for (int house = 0; house < level; house++)
                {
                    BuildingMarkers.Add(new BuildingMarker(HouseBrush, HouseSize));
                }
                BuildingsText = level + " " + PolishText.Plural(level, "domek", "domki", "domków");
            }
            OnPropertyChanged(nameof(HasBuildings));
        }

        public void ClearPawns()
        {
            Pawns.Clear();
            JailedPawns.Clear();
        }

        private static SpaceKind DetermineKind(Space space)
        {
            switch (space.TypeName)
            {
                case SpaceTypeNames.Start:
                    return SpaceKind.Start;
                case SpaceTypeNames.Jail:
                    return SpaceKind.Jail;
                case SpaceTypeNames.FreeParking:
                    return SpaceKind.FreeParking;
                case SpaceTypeNames.GoToJail:
                    return SpaceKind.GoToJail;
                case SpaceTypeNames.Property:
                    return SpaceKind.Property;
                case SpaceTypeNames.Railroad:
                    return SpaceKind.Railroad;
                case SpaceTypeNames.Utility:
                    return SpaceKind.Utility;
                case SpaceTypeNames.Tax:
                    return SpaceKind.Tax;
                case SpaceTypeNames.Chance:
                    return SpaceKind.Chance;
                default:
                    return SpaceKind.Other;
            }
        }
    }
}
