using System;
using System.Collections.Generic;
using System.Linq;
using System.ServiceModel;
using System.Text;
using System.Threading.Tasks;

using Backgammon.Server.Services.Data.Friends;

namespace Backgammon.Server.Services.Contracts
{
    [ServiceContract]
    public interface IFriendService
    {
        [OperationContract]
        [FaultContract(typeof(FriendFault))]
        List<Friend> GetFriends(string sessionId);

        [OperationContract]
        [FaultContract(typeof(FriendFault))]
        List<PendingFriendRequest> GetFriendRequests(string sessionId);

        [OperationContract]
        [FaultContract(typeof(FriendFault))]
        void AcceptFriendRequest(string sessionId, int friendRequestId);

        [OperationContract]
        [FaultContract(typeof(FriendFault))]
        void RejectFriendRequest(string sessionId, int friendRequestId);

        [OperationContract]
        [FaultContract(typeof(FriendFault))]
        void SendFriendRequest(string sessionId, string identifier, bool byEmail);

        [OperationContract]
        [FaultContract(typeof(FriendFault))]
        void RemoveFriend(string sessionId, int friendAccountId);
    }
}
