using System;
using System.Collections.Generic;
using System.Text.Json;
using Monopoly.Contracts;

namespace Monopoly.Client.ViewModels
{
    /// <summary>
    /// Turns a domain event from the server into one Polish line of the event log.
    /// Only wording: the numbers and names come from the event. Unknown event types give null (not shown).
    /// Gender-dependent verbs are written with "(a)" because the client does not know the player's gender.
    /// </summary>
    public sealed class EventLogFormatter
    {
        private readonly Func<string, string> _playerName;
        private readonly Func<int, string> _spaceName;

        public EventLogFormatter(Func<string, string> playerName, Func<int, string> spaceName)
        {
            _playerName = playerName;
            _spaceName = spaceName;
        }

        public string? Format(EventDto dto)
        {
            JsonElement data = dto.Data;
            string player = Name(Text(data, "playerId"));

            switch (dto.Type)
            {
                case "TurnStarted":
                    return "--- Tura gracza " + player + " ---";
                case "TurnEnded":
                    return player + " kończy turę.";
                case "DiceRolled":
                    return player + ": rzut kostkami " + Number(data, "die1") + " + " + Number(data, "die2") + " = " + (Number(data, "die1") + Number(data, "die2")) + ".";
                case "ExtraRollGranted":
                    return player + " wyrzucił(a) dubla i rzuca ponownie (dublów z rzędu: " + Number(data, "consecutiveDoubles") + ").";
                case "PlayerMoved":
                    return player + ": z pola \"" + Space(Number(data, "fromIndex")) + "\" na pole \"" + Space(Number(data, "toIndex")) + "\" (o " + Number(data, "steps") + ").";
                case "PassedStart":
                    return player + " dostaje " + PolishText.Money(Number(data, "amount")) + (Flag(data, "landedExactly") ? " za stanięcie na Starcie." : " za przejście przez Start.");
                case "PurchaseOffered":
                    return player + " może kupić \"" + Space(Number(data, "spaceIndex")) + "\" za " + PolishText.Money(Number(data, "price")) + ".";
                case "PurchaseDeclined":
                    return player + " nie kupuje pola \"" + Space(Number(data, "spaceIndex")) + "\".";
                case "PropertyPurchased":
                    return player + " kupuje \"" + Space(Number(data, "spaceIndex")) + "\" za " + PolishText.Money(Number(data, "price")) + ".";
                case "RentPaid":
                    return player + " płaci graczowi " + Name(Text(data, "ownerId")) + " " + PolishText.Money(Number(data, "amount")) + " czynszu za \"" + Space(Number(data, "spaceIndex")) + "\".";
                case "RentWaived":
                    if (Text(data, "reason") == "Mortgaged")
                    {
                        return player + " nie płaci czynszu za \"" + Space(Number(data, "spaceIndex")) + "\": pole jest zastawione.";
                    }
                    return player + " nie płaci czynszu za \"" + Space(Number(data, "spaceIndex")) + "\": właściciel (" + Name(Text(data, "ownerId")) + ") siedzi w więzieniu.";
                case "PropertyMortgaged":
                    return player + " zastawia \"" + Space(Number(data, "spaceIndex")) + "\" i dostaje " + PolishText.Money(Number(data, "amount")) + ".";
                case "PropertyRedeemed":
                    return player + " wykupuje \"" + Space(Number(data, "spaceIndex")) + "\" z zastawu za " + PolishText.Money(Number(data, "cost")) + ".";
                case "TaxPaid":
                    return player + " płaci podatek " + PolishText.Money(Number(data, "amount")) + ".";
                case "BuildingBuilt":
                    return player + (Flag(data, "isHotel") ? " buduje hotel na polu \"" : " buduje domek na polu \"") + Space(Number(data, "spaceIndex")) + "\" za " + PolishText.Money(Number(data, "cost")) + ".";
                case "BuildingSold":
                    return Automatic(data) + player + " sprzedaje budynek na polu \"" + Space(Number(data, "spaceIndex")) + "\" i dostaje " + PolishText.Money(Number(data, "refund")) + ".";
                case "PropertySold":
                    return Automatic(data) + player + " sprzedaje pole \"" + Space(Number(data, "spaceIndex")) + "\" i dostaje " + PolishText.Money(Number(data, "refund")) + ".";
                case "CardDrawn":
                    return player + " ciągnie kartę: " + Text(data, "text");
                case "CardCashPaid":
                    return player + " płaci " + PolishText.Money(Number(data, "amount")) + " (karta).";
                case "CardCashReceived":
                    return player + " dostaje " + PolishText.Money(Number(data, "amount")) + " (karta).";
                case "CardPaidToPlayers":
                    return player + " płaci po " + PolishText.Money(Number(data, "amountPerPlayer")) + " graczom: " + Names(data, "recipientIds") + " (karta).";
                case "JailCardReceived":
                    return player + " dostaje kartę wyjścia z więzienia (ma ich: " + Number(data, "cardsHeld") + ").";
                case "JailCardUsed":
                    return player + " używa karty wyjścia z więzienia (zostało: " + Number(data, "cardsLeft") + ").";
                case "SentToJail":
                    return player + " idzie do więzienia na " + Number(data, "turnsToServe") + " " + PolishText.Plural(Number(data, "turnsToServe"), "turę", "tury", "tur") + (Text(data, "reason") == "TooManyDoubles" ? " (trzeci dubel z rzędu)." : " (Areszt).");
                case "JailTurnServed":
                    return player + " czeka w więzieniu (zostało tur: " + Number(data, "turnsRemaining") + ").";
                case "JailFinePaid":
                    return player + " płaci " + PolishText.Money(Number(data, "amount")) + " za wyjście z więzienia.";
                case "ReleasedFromJail":
                    return player + " wychodzi z więzienia: " + ReleaseReason(Text(data, "reason")) + ".";
                case "PlayerBankrupt":
                    return player + (Text(data, "reason") == "Declared" ? " ogłasza bankructwo i przegrywa." : " nie jest w stanie zapłacić należności i przegrywa.");
                case "GameOver":
                    return "Koniec gry! Wygrywa " + Name(Text(data, "winnerId")) + ".";
                case "AuctionStarted":
                    return "Licytacja pola \"" + Space(Number(data, "spaceIndex")) + "\" (od " + PolishText.Money(Number(data, "minBid")) + ").";
                case "AuctionBidPlaced":
                    return player + " oferuje " + PolishText.Money(Number(data, "amount")) + " za \"" + Space(Number(data, "spaceIndex")) + "\".";
                case "AuctionPassed":
                    return player + " pasuje w licytacji.";
                case "AuctionWon":
                    return player + " wygrywa licytację i kupuje \"" + Space(Number(data, "spaceIndex")) + "\" za " + PolishText.Money(Number(data, "amount")) + ".";
                case "AuctionEndedWithoutSale":
                    return "Licytacja pola \"" + Space(Number(data, "spaceIndex")) + "\" zakończona bez sprzedaży.";
                case "TradeProposed":
                    return player + " proponuje wymianę graczowi " + Name(Text(data, "targetId")) + ".";
                case "TradeAccepted":
                    return Name(Text(data, "targetId")) + " akceptuje wymianę z graczem " + player + ".";
                case "TradeRejected":
                    return player + " odrzuca wymianę zaproponowaną przez " + Name(Text(data, "proposerId")) + ".";
                case "TradeCancelled":
                    return "Wymiana gracza " + player + " została anulowana" + (Text(data, "details").Length > 0 ? ": " + Text(data, "details") : ".");
                default:
                    return null;
            }
        }

        /// <summary>"500 zł, Paryż, Rzym, 1 karta wyjścia z więzienia" or "nic".</summary>
        public string DescribeSide(TradeSideDto side)
        {
            List<string> parts = new List<string>();
            if (side.Cash > 0)
            {
                parts.Add(PolishText.Money(side.Cash));
            }
            foreach (int index in side.SpaceIndices)
            {
                parts.Add(Space(index));
            }
            if (side.JailCards > 0)
            {
                parts.Add(side.JailCards + " " + PolishText.Plural(side.JailCards, "karta wyjścia z więzienia", "karty wyjścia z więzienia", "kart wyjścia z więzienia"));
            }
            return parts.Count == 0 ? "nic" : string.Join(", ", parts);
        }

        private string Name(string playerId)
        {
            return _playerName(playerId);
        }

        private string Space(int index)
        {
            return _spaceName(index);
        }

        private static string Automatic(JsonElement data)
        {
            return Flag(data, "automatic") ? "[sprzedaż automatyczna] " : string.Empty;
        }

        private static string ReleaseReason(string reason)
        {
            switch (reason)
            {
                case "Card":
                    return "karta wyjścia";
                case "Doubles":
                    return "wyrzucił(a) dubla";
                case "ServedSentence":
                    return "odsiedział(a) karę";
                case "PaidFine":
                    return "zapłacił(a) karę";
                default:
                    return reason;
            }
        }

        private string Names(JsonElement data, string property)
        {
            List<string> names = new List<string>();
            JsonElement array;
            if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty(property, out array) && array.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in array.EnumerateArray())
                {
                    string? id = item.GetString();
                    names.Add(Name(id ?? string.Empty));
                }
            }
            return string.Join(", ", names);
        }

        private static string Text(JsonElement data, string property)
        {
            JsonElement value;
            if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty(property, out value) && value.ValueKind == JsonValueKind.String)
            {
                return value.GetString() ?? string.Empty;
            }
            return string.Empty;
        }

        private static int Number(JsonElement data, string property)
        {
            JsonElement value;
            int result;
            if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty(property, out value) &&
                value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out result))
            {
                return result;
            }
            return 0;
        }

        private static bool Flag(JsonElement data, string property)
        {
            JsonElement value;
            return data.ValueKind == JsonValueKind.Object && data.TryGetProperty(property, out value) && value.ValueKind == JsonValueKind.True;
        }
    }
}
