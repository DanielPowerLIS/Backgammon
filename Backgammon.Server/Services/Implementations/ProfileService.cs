using System;
using System.Collections.Generic;
using System.Data.Entity.Core;
using System.Data.Entity.Infrastructure;
using System.Data.Entity.Validation;
using System.Data.SqlClient;
using System.Linq;
using System.ServiceModel;

using Backgammon.Server.Persistence.Repositories;
using Backgammon.Server.Persistence.Repositories.InterfacesRepositories;
using Backgammon.Server.Services.Contracts;
using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.Services.Data.Friends;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;
using Backgammon.Server.SupportServices.Logging;

using AccountEntity = Backgammon.Server.Persistence.Data.Account;
using AvatarEntity = Backgammon.Server.Persistence.Data.Avatar;
using ProfileEntity = Backgammon.Server.Persistence.Data.Profile;

namespace Backgammon.Server.Services.Implementations
{
    public class ProfileService : IProfileService
    {
        private readonly IProfileRepository _profileRepository;
        private readonly IFriendRepository _friendRepository;
        private readonly PlayerSessionManager _playerSessionManager;


        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(ProfileService));

        public ProfileService()
            : this(new ProfileRepository(), new FriendRepository())
        {
        }

        internal ProfileService(IProfileRepository profileRepository, IFriendRepository friendRepository)
        {
            _profileRepository = profileRepository;
            _friendRepository = friendRepository;
            _playerSessionManager = new PlayerSessionManager();
        }

        public PlayerProfile GetPlayerProfile(string sessionId)
        {
            int profileId = _playerSessionManager.GetProfileId(sessionId);
            ProfileEntity storedProfile = FetchProfileDatabaseRecord(profileId);

            if (storedProfile == null)
            {
                ApplicationLogger.LogError(
                    null, "The profile associated with the active session was not found. Profile ID: {0}",
                    profileId);
                throw CreatePlayerProfileFault(ErrorCodes.ProfileNotFound);
            } 

            PlayerProfile playerProfile = MapToPlayerProfile(storedProfile);

            return playerProfile;
        }

        public PlayerProfile GetFriendProfile(string sessionId, int friendAccountId)
        {
            int ownProfileId = _playerSessionManager.GetProfileId(sessionId);
            int friendProfileId = GetFriendProfileId(ownProfileId, friendAccountId);

            ProfileEntity storedProfile = FetchProfileDatabaseRecord(friendProfileId);

            if (storedProfile == null)
            {
                ApplicationLogger.LogWarning(
                    "The requested friend profile was not found. Profile ID: {0}. Code: {1}", friendProfileId,
                    ErrorCodes.ProfileNotFound);
                throw CreatePlayerProfileFault(ErrorCodes.ProfileNotFound);
            }

            PlayerProfile profile = MapToPlayerProfile(storedProfile);

            return profile;
        }

        public List<Avatar> GetAvailableAvatars(string sessionId)
        {
            List<AvatarEntity> storedAvatars = FetchAvatarsFromDatabase();

            List<Avatar> mappedAvatars = storedAvatars.Select(MapToAvatarData).ToList();

            return mappedAvatars;
        }

        public void ChangeAvatar(string sessionId, int idAvatar)
        {
            int profileId = _playerSessionManager.GetProfileId(sessionId);

            ExecuteAvatarUpdate(profileId, idAvatar);
        }

        public void UpdateDescription(string sessionId, string description)
        {
            int profileId = _playerSessionManager.GetProfileId(sessionId);

            ExecuteDescriptionUpdate(profileId, description);
        }

        private int GetFriendProfileId(int ownProfileId, int friendAccountId)
        {
            int profileId;

            try
            {
                profileId = _friendRepository
                    .GetFriendProfileIdAsync(ownProfileId, friendAccountId)
                    .GetAwaiter()
                    .GetResult();
            }
            catch (ArgumentException)
            {
                ApplicationLogger.LogWarning(
                    "Friend profile request has an invalid ID. Code: {0}.", ErrorCodes.InvalidRequest);

                throw CreatePlayerProfileFault(ErrorCodes.InvalidRequest);
            }
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogWarning(
                    "Friend profile access was rejected. Code: {0}.", ErrorCodes.AccessDenied);

                throw CreatePlayerProfileFault(ErrorCodes.AccessDenied);
            }
            catch (EntityException entityException)
            {
                ApplicationLogger.LogError(entityException, "The friendship could not be checked.");

                throw CreatePlayerProfileFault(ErrorCodes.ServiceUnavailable);
            }
            catch (SqlException databaseException)
            {
                ApplicationLogger.LogError(databaseException, "A SQL failure prevented the friendship check.");

                throw CreatePlayerProfileFault(ErrorCodes.ServiceUnavailable);
            }

            return profileId;
        }

        private ProfileEntity FetchProfileDatabaseRecord(int profileId)
        {
            try
            {
                ProfileEntity foundProfile = _profileRepository
                    .GetFullProfileAsync(profileId)
                    .GetAwaiter()
                    .GetResult();

                return foundProfile;
            }
            catch (EntityException entityException)
            {
                ApplicationLogger.LogError(entityException,
                    "An Entity Framework failure prevented the player profile from loading.");

                throw CreatePlayerProfileFault();
            }
            catch (SqlException databaseException)
            {
                ApplicationLogger.LogError(databaseException,
                    "A SQL Server failure prevented the player profile from loading.");

                throw CreatePlayerProfileFault();
            }
        }

        private List<AvatarEntity> FetchAvatarsFromDatabase()
        {
            try
            {
                List<AvatarEntity> avatars = _profileRepository
                    .GetAvatarsAsync()
                    .GetAwaiter()
                    .GetResult();

                return avatars;
            }
            catch (EntityException entityException)
            {
                ApplicationLogger.LogError(entityException,
                    "An Entity Framework failure prevented the available avatars from loading.");

                throw CreatePlayerProfileFault();
            }
            catch (SqlException databaseException)
            {
                ApplicationLogger.LogError(databaseException,
                    "A SQL Server failure prevented the available avatars from loading.");

                throw CreatePlayerProfileFault();
            }
        }

        private void ExecuteAvatarUpdate(int profileId, int idAvatar)
        {
            try
            {
                _profileRepository
                    .ChangeAvatarAsync(profileId, idAvatar)
                    .GetAwaiter()
                    .GetResult();
            }
            catch (EntityException entityException)
            {
                ApplicationLogger.LogError(entityException,
                    "An Entity Framework failure prevented the avatar from being changed.");

                throw CreatePlayerProfileFault();
            }
            catch (SqlException databaseException)
            {
                ApplicationLogger.LogError(databaseException,
                    "A SQL Server failure prevented the avatar from being changed.");

                throw CreatePlayerProfileFault();
            }
            catch (DbUpdateException updateException)
            {
                ApplicationLogger.LogError(updateException,
                    "The avatar change could not be saved to the database.");

                throw CreatePlayerProfileFault();
            }
            catch (DbEntityValidationException validationException)
            {
                ApplicationLogger.LogError(validationException,
                    "Entity validation failed while saving the avatar change.");

                throw CreatePlayerProfileFault();
            }
        }

        private void ExecuteDescriptionUpdate(int profileId, string description)
        {
            try
            {
                _profileRepository.UpdateDescriptionAsync(profileId, description).GetAwaiter().GetResult();
            }
            catch (EntityException entityException)
            {
                ApplicationLogger.LogError(
                    entityException,
                    "An Entity Framework failure prevented the profile description from being updated.");

                throw CreatePlayerProfileFault();
            }
            catch (SqlException databaseException)
            {
                ApplicationLogger.LogError(
                    databaseException,
                    "A SQL Server failure prevented the profile description from being updated.");

                throw CreatePlayerProfileFault();
            }
            catch (DbUpdateException updateException)
            {
                ApplicationLogger.LogError(
                    updateException,
                    "The profile description could not be saved to the database.");

                throw CreatePlayerProfileFault();
            }
            catch (DbEntityValidationException validationException)
            {
                ApplicationLogger.LogError(
                    validationException,
                    "Entity validation failed while saving the profile description.");

                throw CreatePlayerProfileFault();
            }
        }

        private PlayerProfile MapToPlayerProfile(ProfileEntity storedProfile)
        {
            var playerProfile = new PlayerProfile
            {
                Points = storedProfile.Points,
                Wins = storedProfile.Wins,
                Description = storedProfile.Description,
                AccountCode = string.Empty
            };

            AccountEntity primaryAccount = storedProfile.Accounts.FirstOrDefault();

            if (primaryAccount != null)
            {
                playerProfile.RegistrationDate = primaryAccount.RegistrationDate;

                if (!string.IsNullOrWhiteSpace(primaryAccount.AccountCode))
                {
                    playerProfile.AccountCode = primaryAccount.AccountCode.TrimEnd();
                }
            }


            if (storedProfile.Avatar != null)
            {
                playerProfile.Avatar = MapToAvatarData(storedProfile.Avatar);
            }

            return playerProfile;
        }

        private Avatar MapToAvatarData(AvatarEntity storedAvatar)
        {
            if (storedAvatar == null)
            {
                var emptyAvatar = new Avatar();
                return emptyAvatar;
            }

            var avatar = new Avatar
            {
                AvatarId = storedAvatar.IdAvatarPK,
                ImageBytes = storedAvatar.AvailableAvatar
            };

            return avatar;
        }

        private FaultException<PlayerProfileFault> CreatePlayerProfileFault()
        {
            var profileFault = new PlayerProfileFault
            {
                ErrorCode = ErrorCodes.ServiceUnavailable
            };

            var faultException = new FaultException<PlayerProfileFault>(profileFault);

            return faultException;
        }

        private FaultException<PlayerProfileFault> CreatePlayerProfileFault(string errorCode)
        {
            var detail = new PlayerProfileFault
            {
                ErrorCode = errorCode
            };

            var fault = new FaultException<PlayerProfileFault>(detail);

            return fault;
        }
    }
}
