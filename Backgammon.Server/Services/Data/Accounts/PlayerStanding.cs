using System.Runtime.Serialization;

namespace Backgammon.Server.Services.Data.Accounts
{
    [DataContract]
    public class PlayerStanding
    {
        [DataMember]
        public string Username { get; set; }

        [DataMember]
        public int Wins { get; set; }

        [DataMember]
        public int Points { get; set; }

        [DataMember]
        public int IdAvatar { get; set; }
    }
}
