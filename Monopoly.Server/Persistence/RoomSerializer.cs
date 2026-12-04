using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using Monopoly.Contracts;
using Monopoly.Core;
using Monopoly.Server.Game;
using Monopoly.Server.Services;

namespace Monopoly.Server.Persistence
{
    /// <summary>Room to JSON and back (for SQLite).</summary>
    public static class RoomSerializer
    {
        private static readonly JsonSerializerOptions Options = CreateOptions();

        private static JsonSerializerOptions CreateOptions()
        {
            JsonSerializerOptions options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
            options.Converters.Add(new JsonStringEnumConverter());
            return options;
        }

        public static string Serialize(Room room)
        {
            RoomSnapshot snapshot = new RoomSnapshot();
            snapshot.Code = room.Code;
            snapshot.HostPlayerId = room.HostPlayerId;
            snapshot.Status = room.Status;
            snapshot.Version = room.Version;
            foreach (RoomMember member in room.Members)
            {
                MemberSnapshot saved = new MemberSnapshot();
                saved.PlayerId = member.PlayerId;
                saved.Name = member.Name;
                snapshot.Members.Add(saved);
            }
            snapshot.ConfigVersion = room.ConfigVersion;
            if (room.CustomConfig != null)
            {
                snapshot.CustomBoardJson = room.CustomConfig.BoardJson;
                snapshot.CustomCardsJson = room.CustomConfig.CardsJson;
                snapshot.CustomRulesJson = room.CustomConfig.RulesJson;
            }
            if (room.Game != null)
            {
                snapshot.Game = room.Game.CreateSnapshot();
            }
            return JsonSerializer.Serialize(snapshot, Options);
        }

        public static Room Deserialize(string json, GameContent content, IDice dice)
        {
            RoomSnapshot? snapshot = JsonSerializer.Deserialize<RoomSnapshot>(json, Options);
            if (snapshot == null)
            {
                throw new InvalidOperationException("The saved room is empty.");
            }

            Room room = new Room(snapshot.Code, snapshot.HostPlayerId);
            room.Status = snapshot.Status;
            room.Version = snapshot.Version;
            foreach (MemberSnapshot saved in snapshot.Members)
            {
                room.Members.Add(new RoomMember(saved.PlayerId, saved.Name));
            }
            room.ConfigVersion = snapshot.ConfigVersion;
            GameContent roomContent = content;
            if (snapshot.CustomBoardJson != null && snapshot.CustomCardsJson != null && snapshot.CustomRulesJson != null)
            {
                RoomConfigDto custom = new RoomConfigDto();
                custom.BoardJson = snapshot.CustomBoardJson;
                custom.CardsJson = snapshot.CustomCardsJson;
                custom.RulesJson = snapshot.CustomRulesJson;
                room.CustomConfig = custom;
                room.CustomContent = GameContent.FromJson(custom.BoardJson, custom.CardsJson, custom.RulesJson);
                roomContent = room.CustomContent;
            }
            if (snapshot.Game != null)
            {
                room.Game = GameSession.Restore(roomContent, snapshot.Game, dice);
            }
            return room;
        }
    }
}
