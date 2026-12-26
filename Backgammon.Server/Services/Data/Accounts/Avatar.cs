using System.Runtime.Serialization;

namespace Backgammon.Server.Services.Data.Accounts
{
    [DataContract]
    public class Avatar
    {
        [DataMember]
        public int AvatarId { get; set; }

        [DataMember]
        public byte[] ImageBytes { get; set; }
    }
}
