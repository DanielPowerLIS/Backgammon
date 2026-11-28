using System.Runtime.Serialization;


namespace Backgammon.Server.Services.Data
{
    [DataContract]
    public enum FriendStatus
    {
        [EnumMember]
        Offline,
        [EnumMember]
        Available,
        [EnumMember]
        Busy
    }
}
