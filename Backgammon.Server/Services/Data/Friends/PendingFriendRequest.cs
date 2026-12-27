using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using System.Threading.Tasks;

namespace Backgammon.Server.Services.Data.Friends
{
    [DataContract]
    public class PendingFriendRequest
    {
        [DataMember]
        public int FriendRequestId { get; set; }

        [DataMember]
        public string SenderUsername { get; set; }
    }
}
