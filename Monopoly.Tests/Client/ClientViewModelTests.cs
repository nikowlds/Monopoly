using System;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Monopoly.Client.ViewModels;
using Xunit;

namespace Monopoly.Tests.Client
{
    /// <summary>View model logic that needs no Avalonia platform: clock colors, money and plural texts, pawn sizes and the rules table.</summary>
    public class ClientViewModelTests
    {
        private sealed class FakeHost : IGameHost
        {
            public Task<bool> TrySendAsync(string command, params object[] args)
            {
                return Task.FromResult(true);
            }

            public Task<T?> RequestAsync<T>(string command, params object[] args) where T : class
            {
                return Task.FromResult<T?>(null);
            }

            public void ReportError(string message)
            {
            }
        }

        private const string SampleRules = "{ \"_comment\": \"opis\", \"startingCash\": 1500, \"autoEndTurn\": true, \"taxRounding\": \"Down\", "
            + "\"railroadRents\": [ 25, 50 ], \"utilityRent\": { \"single\": 4 }, \"status\": \"TODO\" }";

        private static LobbyViewModel NewLobby()
        {
            return new LobbyViewModel(new FakeHost(), () => { });
        }

        // ---------- turn clock colors ----------

        [Theory]
        [InlineData(90)]
        [InlineData(30)]
        [InlineData(11)]
        public void TurnClock_ForThePlayerOnTurn_IsGreenUntilTenSeconds(int seconds)
        {
            Assert.Equal(TurnClockStyle.Green, TurnClockStyle.ColorFor(true, seconds));
        }

        [Theory]
        [InlineData(10)]
        [InlineData(5)]
        [InlineData(0)]
        public void TurnClock_ForThePlayerOnTurn_IsRedFromTenSeconds(int seconds)
        {
            Assert.Equal(TurnClockStyle.Red, TurnClockStyle.ColorFor(true, seconds));
        }

        [Fact]
        public void TurnClock_ForEverybodyElse_IsBlackThenRedFromTenSeconds()
        {
            Assert.Equal(TurnClockStyle.Black, TurnClockStyle.ColorFor(false, 60));
            Assert.Equal(TurnClockStyle.Black, TurnClockStyle.ColorFor(false, 11));
            Assert.Equal(TurnClockStyle.Red, TurnClockStyle.ColorFor(false, 10));
            Assert.Equal(TurnClockStyle.Red, TurnClockStyle.ColorFor(false, 1));
        }

        [Fact]
        public void TurnClock_TextShowsSeconds()
        {
            Assert.Equal("45 s", TurnClockStyle.TextFor(45));
        }

        // ---------- texts and sizes ----------

        [Fact]
        public void Money_GroupsThousandsAndKeepsTheMinusSign()
        {
            Assert.Equal("1 500 zł", PolishText.Money(1500));
            Assert.Equal("-250 zł", PolishText.Money(-250));
            Assert.Equal("1 000 000 zł", PolishText.Money(1000000));
        }

        [Fact]
        public void Plural_FollowsPolishRules()
        {
            Assert.Equal("domek", PolishText.Plural(1, "domek", "domki", "domków"));
            Assert.Equal("domki", PolishText.Plural(2, "domek", "domki", "domków"));
            Assert.Equal("domków", PolishText.Plural(5, "domek", "domki", "domków"));
            Assert.Equal("domków", PolishText.Plural(12, "domek", "domki", "domków"));
            Assert.Equal("domki", PolishText.Plural(22, "domek", "domki", "domków"));
        }

        [Fact]
        public void PawnSizes_ShrinkWhenPawnsShareASpace()
        {
            Assert.True(PawnSizes.ForCount(1) > PawnSizes.ForCount(2));
            Assert.True(PawnSizes.ForCount(2) > PawnSizes.ForCount(3));
            Assert.True(PawnSizes.ForCount(4) > PawnSizes.ForCount(5));
        }

        // ---------- board and cards tables in the lobby ----------

        private const string SampleBoard = "{ \"layout\": { \"x\": 1 }, \"spaces\": [ "
            + "{ \"index\": 0, \"type\": \"Start\", \"name\": \"Start\" }, "
            + "{ \"index\": 1, \"type\": \"Property\", \"name\": \"Miejscowość 1\", \"country\": \"Kraj 1\", \"price\": 60, "
            + "\"rentByOwnedProperties\": [6, 12], \"rentByBuildings\": [60, 90, 120, 150, 300], \"buildCost\": 30 } ] }";

        private const string SampleCards = "{ \"cards\": [ { \"id\": \"c1\", \"type\": \"Reward\", \"text\": \"Nagroda\", \"amount\": 100 }, "
            + "{ \"id\": \"c2\", \"type\": \"MoveToSpace\", \"text\": \"Idź\", \"targetSpace\": 5, \"deck\": \"fund\" } ] }";

        [Fact]
        public void BoardTable_HasARowPerSpaceWithItsEditableBoxes()
        {
            LobbyViewModel lobby = NewLobby();

            lobby.BoardJson = SampleBoard;

            Assert.Equal(2, lobby.BoardRows.Count);
            Assert.Equal("1 · Property", lobby.BoardRows[1].Title);
            Assert.Equal(new string[] { "name" }, lobby.BoardRows[0].Cells.Select(c => c.Key).ToArray());
            ConfigRowViewModel property = lobby.BoardRows[1];
            Assert.Equal("60", property.Cells.Single(c => c.Key == "price").Text);
            Assert.Equal("60, 90, 120, 150, 300", property.Cells.Single(c => c.Key == "rentByBuildings").Text);
        }

        [Fact]
        public void EditingAPriceInTheBoardTable_ChangesTheBoardText()
        {
            LobbyViewModel lobby = NewLobby();
            lobby.BoardJson = SampleBoard;

            lobby.BoardRows[1].Cells.Single(c => c.Key == "price").Text = "45";

            JsonObject root = (JsonObject)JsonNode.Parse(lobby.BoardJson)!;
            JsonObject space = (JsonObject)((JsonArray)root["spaces"]!)[1]!;
            Assert.Equal(45, (int)space["price"]!);
            Assert.Equal("Kraj 1", (string)space["country"]!);
            Assert.NotNull(root["layout"]);
        }

        [Fact]
        public void EditingARentList_ReadsNumbersSeparatedByCommas()
        {
            LobbyViewModel lobby = NewLobby();
            lobby.BoardJson = SampleBoard;

            lobby.BoardRows[1].Cells.Single(c => c.Key == "rentByOwnedProperties").Text = "5, 10";

            JsonObject root = (JsonObject)JsonNode.Parse(lobby.BoardJson)!;
            JsonArray rents = (JsonArray)((JsonObject)((JsonArray)root["spaces"]!)[1]!)["rentByOwnedProperties"]!;
            Assert.Equal(new int[] { 5, 10 }, rents.Select(n => (int)n!).ToArray());
        }

        [Fact]
        public void ARentListWithAWord_IsIgnored()
        {
            LobbyViewModel lobby = NewLobby();
            lobby.BoardJson = SampleBoard;
            string before = lobby.BoardJson;

            lobby.BoardRows[1].Cells.Single(c => c.Key == "rentByOwnedProperties").Text = "5, dużo";

            Assert.Equal(before, lobby.BoardJson);
        }

        [Fact]
        public void EditingTheBoardTable_DoesNotRebuildTheRowsUnderTheCursor()
        {
            LobbyViewModel lobby = NewLobby();
            lobby.BoardJson = SampleBoard;
            ConfigRowViewModel row = lobby.BoardRows[1];

            row.Cells.Single(c => c.Key == "name").Text = "Nowa nazwa";

            Assert.Same(row, lobby.BoardRows[1]);
        }

        [Fact]
        public void CardsTable_ShowsTextAmountTargetAndDeck()
        {
            LobbyViewModel lobby = NewLobby();

            lobby.CardsJson = SampleCards;

            Assert.Equal(2, lobby.CardRows.Count);
            Assert.Equal("c1 · Reward", lobby.CardRows[0].Title);
            Assert.Equal(new string[] { "text", "amount" }, lobby.CardRows[0].Cells.Select(c => c.Key).ToArray());
            Assert.Equal(new string[] { "text", "targetSpace", "deck" }, lobby.CardRows[1].Cells.Select(c => c.Key).ToArray());
        }

        [Fact]
        public void EditingACardAmount_ChangesTheCardsText()
        {
            LobbyViewModel lobby = NewLobby();
            lobby.CardsJson = SampleCards;

            lobby.CardRows[0].Cells.Single(c => c.Key == "amount").Text = "250";

            JsonObject root = (JsonObject)JsonNode.Parse(lobby.CardsJson)!;
            Assert.Equal(250, (int)((JsonObject)((JsonArray)root["cards"]!)[0]!)["amount"]!);
        }

        [Fact]
        public void BrokenBoardJson_GivesNoRows()
        {
            LobbyViewModel lobby = NewLobby();

            lobby.BoardJson = "{ nope";

            Assert.Empty(lobby.BoardRows);
        }

        // ---------- rules table in the lobby ----------

        [Fact]
        public void RulesTable_ShowsOnlySimpleSettings()
        {
            LobbyViewModel lobby = NewLobby();

            lobby.RulesJson = SampleRules;

            string[] keys = lobby.RuleRows.Select(r => r.Key).ToArray();
            Assert.Equal(new string[] { "startingCash", "autoEndTurn", "taxRounding" }, keys);
            Assert.True(lobby.RuleRows.Single(r => r.Key == "autoEndTurn").IsFlag);
            Assert.True(lobby.RuleRows.Single(r => r.Key == "autoEndTurn").Flag);
            Assert.Equal("1500", lobby.RuleRows.Single(r => r.Key == "startingCash").Text);
        }

        [Fact]
        public void EditingANumber_ChangesTheRulesText()
        {
            LobbyViewModel lobby = NewLobby();
            lobby.RulesJson = SampleRules;

            lobby.RuleRows.Single(r => r.Key == "startingCash").Text = "2500";

            JsonObject root = (JsonObject)JsonNode.Parse(lobby.RulesJson)!;
            Assert.Equal(2500, (int)root["startingCash"]!);
            Assert.Equal("opis", (string)root["_comment"]!);
            Assert.Equal(2, ((JsonArray)root["railroadRents"]!).Count);
        }

        [Fact]
        public void EditingASwitch_ChangesTheRulesText()
        {
            LobbyViewModel lobby = NewLobby();
            lobby.RulesJson = SampleRules;

            lobby.RuleRows.Single(r => r.Key == "autoEndTurn").Flag = false;

            JsonObject root = (JsonObject)JsonNode.Parse(lobby.RulesJson)!;
            Assert.False((bool)root["autoEndTurn"]!);
        }

        [Fact]
        public void ANumberThatCannotBeRead_IsIgnored()
        {
            LobbyViewModel lobby = NewLobby();
            lobby.RulesJson = SampleRules;
            string before = lobby.RulesJson;

            lobby.RuleRows.Single(r => r.Key == "startingCash").Text = "abc";

            Assert.Equal(before, lobby.RulesJson);
        }

        [Fact]
        public void ChangingTheJsonText_RebuildsTheTable()
        {
            LobbyViewModel lobby = NewLobby();
            lobby.RulesJson = SampleRules;

            lobby.RulesJson = "{ \"startBonus\": 300 }";

            Assert.Equal(new string[] { "startBonus" }, lobby.RuleRows.Select(r => r.Key).ToArray());
        }

        [Fact]
        public void BrokenJson_GivesAnEmptyTable()
        {
            LobbyViewModel lobby = NewLobby();
            lobby.RulesJson = SampleRules;

            lobby.RulesJson = "{ not json";

            Assert.Empty(lobby.RuleRows);
        }
    }
}
