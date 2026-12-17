using System;
using System.Runtime.Serialization;

namespace Backgammon.Server.Services.Data.Invitations
{
    [DataContract]
    public class Invitation
    {
        [DataMember]
        public string InvitationId { get; set; }

        [DataMember]
        public string HostUsername { get; set; }

        [DataMember]
        public DateTime ExpiresAtUtc { get; set; }
    }
}
