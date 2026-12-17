using System.Runtime.Serialization;

namespace Backgammon.Server.Services.Data.Invitations
{
    [DataContract]
    public class InvitationFault
    {
        [DataMember]
        public string ErrorCode { get; set; }
    }
}
