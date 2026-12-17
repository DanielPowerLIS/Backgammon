using System.Runtime.Serialization;


namespace Backgammon.Server.Services.Data.Friends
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
