using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Controllers;
using Backgammon.Client.Controllers.Authentication;
using Backgammon.Client.Controllers.Data;

namespace Backgammon.Client.Tests.Controllers.Authentication
{
    [TestClass]
    public sealed class AuthenticationControllerTests
    {
        // CP-141.
        [TestMethod]
        public async Task SignInAsync_BlankIdentifier_IdentifiesMissingIdentifier()
        {
            var controller = new AuthenticationController();

            InputValidationResult result = await controller.SignInAsync(" ", "SamplePassword!");

            Assert.AreEqual((false, ErrorCodes.RequiredFields, nameof(Credentials.Identifier)),
                (result.IsValid, result.ErrorCode, result.FieldName));
        }

        // CP-142.
        [TestMethod]
        public async Task SignInAsync_MissingPassword_IdentifiesMissingPassword()
        {
            var controller = new AuthenticationController();

            InputValidationResult result = await controller.SignInAsync("player@example.test", null);

            Assert.AreEqual((false, ErrorCodes.RequiredFields, nameof(Credentials.Password)),
                (result.IsValid, result.ErrorCode, result.FieldName));
        }
    }
}
