using System.Collections.Generic;

using Backgammon.Server.Services.Contracts;
using Backgammon.Server.Services.Data.Lobby;

namespace Backgammon.Server.SupportServices
{
    internal class LobbySession
    {
        public Lobby RoomData { get; set; }

        public IPreinitiationCallback HostCallback { get; set; }
        
        public IPreinitiationCallback GuestCallback { get; set; }

        public IChatCallback HostChatCallback { get; set; }

        public IChatCallback GuestChatCallback { get; set; }

        public List<ChatMessage> ChatMessages { get; } = new List<ChatMessage>();

        public HashSet<int> KickedPlayerIds { get; } = new HashSet<int>();
        public Entrance Queue { get; } = new Entrance();
    }
}
