
namespace Backgammon.Server.Services.Data
{
    internal class LobbyPlayer
    {
        public PlayerSession Session { get; set; }

        public byte[] AvatarBytes { get; set; }
    }
}
