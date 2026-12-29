using System;
using System.ServiceModel;
using System.Threading.Tasks;

using Backgammon.Client.Communication;
using Backgammon.Client.Controllers.Callbacks;
using Backgammon.Client.Controllers.Data;
using Backgammon.Client.Controllers.Lobby;
using Backgammon.Client.Controllers.Session;

using PreinitiationLobby = Backgammon.Client.PreinitiationReference.Lobby;

namespace Backgammon.Client.Controllers.Preinitiation
{
    internal class PreinitiationController
    {
        private readonly PreinitiationCallback _preinitiationCallback;
        private readonly Func<string, PreinitiationLobby> _createLobby;
        private readonly Func<string, string, Task<PreinitiationLobby>> _joinLobby;
        private readonly Action _closeConnection;

        private static readonly int RoomCodeLength = 6;

        private static readonly string AllowedRoomCodeCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

        public PreinitiationController()
            : this(new PreinitiationCallback())
        {
        }

        private PreinitiationController(PreinitiationCallback callback)
            : this(callback, new PreinitiationClient(new InstanceContext(callback)))
        {
        }

        private PreinitiationController(PreinitiationCallback callback, PreinitiationClient client)
            : this(callback, client.CreateLobby, client.JoinLobbyAsync, client.Close)
        {
        }

        internal PreinitiationController(PreinitiationCallback callback, Func<string, PreinitiationLobby> createLobby,
            Func<string, string, Task<PreinitiationLobby>> joinLobby, Action closeConnection)
        {
            _preinitiationCallback = callback;
            _createLobby = createLobby;
            _joinLobby = joinLobby;
            _closeConnection = closeConnection;
        }

        public PreinitiationCallback Callback
        {
            get 
            {
                return _preinitiationCallback;
            }
        }

        public bool CreateLobby() 
        {
            bool lobbyCreated = false;

            string sessionId = PlayerSessionContext.GetSession().SessionId;

            PreinitiationLobby newLobby = _createLobby(sessionId);

            LobbyContext.SaveLobby(newLobby);

            lobbyCreated = true;

            return lobbyCreated;
        }

        public async Task<InputValidationResult> JoinLobbyAsync(string roomId)
        {
            InputValidationResult validationResult = ValidateRoomCode(roomId);

            if (!validationResult.IsValid)
            {
                return validationResult;
            }

            string sessionId = PlayerSessionContext.GetSession().SessionId;

            PreinitiationLobby joinedLobby = await _joinLobby(sessionId, roomId);

            LobbyContext.SaveLobby(joinedLobby);

            return validationResult;
        }

        public void CloseConnection()
        {
            _closeConnection();
        }

        private InputValidationResult ValidateRoomCode(string roomId)
        {
            bool hasValidLength = roomId != null && roomId.Length == RoomCodeLength;
            bool isValid = false;

            if (hasValidLength)
            {
                isValid = HasOnlyAllowedCharacters(roomId);
            }

            var validationResult = new InputValidationResult
            {
                IsValid = isValid
            };

            if (!isValid)
            {
                validationResult.ErrorCode = ErrorCodes.InvalidRoomCode;
                validationResult.FieldName = nameof(PreinitiationLobby.RoomId);
            }

            return validationResult;
        }

        private bool HasOnlyAllowedCharacters(string roomId)
        {
            foreach (char character in roomId)
            {
                string characterText = character.ToString();
                bool isAllowed = AllowedRoomCodeCharacters.Contains(characterText);

                if (!isAllowed)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
