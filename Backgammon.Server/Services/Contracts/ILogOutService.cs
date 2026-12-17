using System.ServiceModel;
using System.Threading.Tasks;


namespace Backgammon.Server.Services.Contracts
{
    [ServiceContract]
    public interface ILogOutService
    {
        [OperationContract]
        void LogOut(string sessionId);
    }
}
