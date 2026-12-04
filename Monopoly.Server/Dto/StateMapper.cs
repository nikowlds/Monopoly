using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using Monopoly.Core;
using Monopoly.Contracts;
using Monopoly.Core.Config;
using Monopoly.Core.Events;
using Monopoly.Core.Trading;
using Monopoly.Core.Turns;
using Monopoly.Server.Game;

namespace Monopoly.Server.Dto
{
    /// <summary>Turns server objects into DTOs for clients. Pure copying, no rules.</summary>
    public static class StateMapper
    {
        private static readonly JsonSerializerOptions EventJson = CreateEventOptions();

        private static JsonSerializerOptions CreateEventOptions()
        {
            JsonSerializerOptions options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
            options.Converters.Add(new JsonStringEnumConverter());
            return options;
        }

        public static RoomUpdateDto ToUpdate(Room room, string command, IReadOnlyList<GameEvent> events, GameRules rules, Func<string, bool> isConnected, Func<string, string> avatarHash, DateTime nowUtc)
        {
            RoomUpdateDto update = new RoomUpdateDto();
            update.Command = command;
            update.RoomCode = room.Code;
            update.Version = room.Version;
            foreach (GameEvent gameEvent in events)
            {
                update.Events.Add(ToEvent(gameEvent));
            }
            update.State = ToRoomState(room, rules, isConnected, avatarHash, nowUtc);
            return update;
        }

        public static EventDto ToEvent(GameEvent gameEvent)
        {
            EventDto dto = new EventDto();
            dto.Type = gameEvent.GetType().Name;
            dto.Data = JsonSerializer.SerializeToElement((object)gameEvent, gameEvent.GetType(), EventJson);
            return dto;
        }

        public static RoomStateDto ToRoomState(Room room, GameRules rules, Func<string, bool> isConnected, Func<string, string> avatarHash, DateTime nowUtc)
        {
            RoomStateDto dto = new RoomStateDto();
            dto.RoomCode = room.Code;
            dto.Status = room.Status.ToString();
            dto.HostPlayerId = room.HostPlayerId;
            dto.MinPlayers = rules.MinPlayers;
            dto.MaxPlayers = rules.MaxPlayers;
            dto.ConfigVersion = room.ConfigVersion;
            for (int seat = 0; seat < room.Members.Count; seat++)
            {
                RoomMember member = room.Members[seat];
                MemberDto memberDto = new MemberDto();
                memberDto.PlayerId = member.PlayerId;
                memberDto.Name = member.Name;
                memberDto.Seat = seat;
                memberDto.Connected = isConnected(member.PlayerId);
                memberDto.AvatarHash = avatarHash(member.PlayerId);
                dto.Members.Add(memberDto);
            }
            if (room.Game != null)
            {
                dto.Game = ToGameState(room.Game, room, nowUtc);
            }
            return dto;
        }

        private static string CommandNameOf(TurnAction action)
        {
            switch (action)
            {
                case TurnAction.Roll:
                    return ContractNames.RollDice;
                case TurnAction.Buy:
                    return ContractNames.BuyProperty;
                case TurnAction.DeclineBuy:
                    return ContractNames.DeclineBuy;
                case TurnAction.PayJailFine:
                    return ContractNames.PayJailFine;
                case TurnAction.UseJailCard:
                    return ContractNames.UseJailCard;
                default:
                    return ContractNames.EndTurn;
            }
        }

        public static GameStateDto ToGameState(GameSession game, Room room, DateTime nowUtc)
        {
            GameStateDto dto = new GameStateDto();
            TurnEngine engine = game.Engine;
            dto.CurrentPlayerId = engine.CurrentPlayer.Id;
            dto.Phase = engine.Phase.ToString();
            dto.PendingPurchaseSpaceIndex = engine.PendingPurchaseSpaceIndex;
            dto.IsGameOver = engine.IsGameOver;
            foreach (TurnAction action in engine.GetAvailableActions())
            {
                dto.AllowedCommands.Add(CommandNameOf(action));
            }
            dto.WinnerId = engine.Winner != null ? engine.Winner.Id : null;

            foreach (Player player in game.State.Players)
            {
                PlayerStateDto playerDto = new PlayerStateDto();
                playerDto.Id = player.Id;
                playerDto.Name = player.Name;
                playerDto.Cash = player.Cash;
                playerDto.Position = player.Position;
                playerDto.OwnedSpaces = new List<int>(player.OwnedSpaces);
                playerDto.JailCards = player.GetOutOfJailCards;
                playerDto.IsInJail = player.IsInJail;
                playerDto.JailTurnsRemaining = player.JailTurnsRemaining;
                playerDto.IsBankrupt = player.IsBankrupt;
                dto.Players.Add(playerDto);
            }

            for (int spaceIndex = 0; spaceIndex < game.State.Board.Count; spaceIndex++)
            {
                int level = game.State.GetBuildingLevel(spaceIndex);
                if (level > 0)
                {
                    BuildingDto building = new BuildingDto();
                    building.SpaceIndex = spaceIndex;
                    building.Level = level;
                    dto.Buildings.Add(building);
                }
            }

            dto.MortgagedSpaces = new List<int>(game.State.GetMortgagedSpaces());

            AuctionState? auction = engine.Auction;
            if (auction != null)
            {
                AuctionDto auctionDto = new AuctionDto();
                auctionDto.SpaceIndex = auction.SpaceIndex;
                auctionDto.HighBid = auction.HighBid;
                auctionDto.HighBidderId = auction.HighBidderId;
                auctionDto.NextMinimumBid = auction.NextMinimumBid;
                auctionDto.ParticipantIds = new List<string>(auction.ParticipantIds);
                auctionDto.PassedIds = new List<string>(auction.PassedIds);
                auctionDto.SecondsLeft = SecondsUntil(room.AuctionDeadlineUtc, nowUtc);
                dto.Auction = auctionDto;
            }
            if (room.TurnDeadlineUtc.HasValue && !engine.IsGameOver)
            {
                dto.TurnSecondsLeft = SecondsUntil(room.TurnDeadlineUtc, nowUtc);
            }

            foreach (TradeOffer offer in game.Trades.Offers)
            {
                if (offer.Status == TradeStatus.Proposed)
                {
                    dto.OpenTrades.Add(ToTradeOffer(offer));
                }
            }
            return dto;
        }

        private static int SecondsUntil(DateTime? deadlineUtc, DateTime nowUtc)
        {
            if (!deadlineUtc.HasValue)
            {
                return 0;
            }
            double seconds = (deadlineUtc.Value - nowUtc).TotalSeconds;
            if (seconds <= 0)
            {
                return 0;
            }
            return (int)Math.Ceiling(seconds);
        }

        public static TradeOfferDto ToTradeOffer(TradeOffer offer)
        {
            TradeOfferDto dto = new TradeOfferDto();
            dto.Id = offer.Id;
            dto.ProposerId = offer.ProposerId;
            dto.TargetId = offer.TargetId;
            dto.Offered = ToTradeSide(offer.Offered);
            dto.Requested = ToTradeSide(offer.Requested);
            dto.CounterToOfferId = offer.CounterToOfferId;
            return dto;
        }

        public static TradeSideDto ToTradeSide(TradeSide side)
        {
            TradeSideDto dto = new TradeSideDto();
            dto.Cash = side.Cash;
            dto.SpaceIndices = new List<int>(side.SpaceIndices);
            dto.JailCards = side.JailCards;
            return dto;
        }

        public static TradeSide FromDto(TradeSideDto? dto)
        {
            if (dto == null)
            {
                return TradeSide.Nothing;
            }
            return new TradeSide(dto.Cash, dto.SpaceIndices, dto.JailCards);
        }
    }
}
