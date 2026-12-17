using Backgammon.Server.Services.Data.Accounts;

namespace Backgammon.Server.Services.Data.Lobby
{
    internal class LobbyPlayer
    {
        public PlayerSession Session { get; set; }

        public byte[] AvatarBytes { get; set; }
    }
}
