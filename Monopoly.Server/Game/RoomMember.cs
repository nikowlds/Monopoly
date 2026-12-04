namespace Monopoly.Server.Game
{
    /// <summary>A player sitting in a room. The seat number is the position in the member list (= turn order).</summary>
    public sealed class RoomMember
    {
        public RoomMember(string playerId, string name)
        {
            PlayerId = playerId;
            Name = name;
        }

        public string PlayerId { get; }
        public string Name { get; }
    }
}
