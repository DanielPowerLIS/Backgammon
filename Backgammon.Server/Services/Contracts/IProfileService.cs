using System.Collections.Generic;
using System.ServiceModel;

using Backgammon.Server.Services.Data.Accounts;


namespace Backgammon.Server.Services.Contracts
{
    [ServiceContract]
    public interface IProfileService
    {
        [OperationContract]
        [FaultContract(typeof(PlayerProfileFault))]
        PlayerProfile GetPlayerProfile(string sessionId);

        [OperationContract]
        [FaultContract(typeof(PlayerProfileFault))]
        PlayerProfile GetFriendProfile(string sessionId, int friendAccountId);

        [OperationContract]
        [FaultContract(typeof(PlayerProfileFault))]
        List<Avatar> GetAvailableAvatars(string sessionId);

        [OperationContract]
        [FaultContract(typeof(PlayerProfileFault))]
        void ChangeAvatar(string sessionId, int idAvatar);

        [OperationContract]
        [FaultContract(typeof(PlayerProfileFault))]
        void UpdateDescription(string sessionId, string description);

    }
}
