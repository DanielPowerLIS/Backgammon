using System.Runtime.Serialization;

namespace Backgammon.Server.Services.Data.Accounts
{
    [DataContract]
    public class SocialMediaLink
    {
        [DataMember]
        public int SocialMediaLinkId { get; set; }

        [DataMember]
        public int SocialMediaTypeId { get; set; }

        [DataMember]
        public string Url { get; set; }
    }
}