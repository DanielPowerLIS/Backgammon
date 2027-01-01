using System;
using System.ServiceModel;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Controllers;
using Backgammon.Client.Controllers.Authentication;
using Backgammon.Client.Controllers.Data;

using VerificationData = Backgammon.Client.AuthenticationReference.Verification;

namespace Backgammon.Client.Tests.Controllers.Authentication
{
    [TestClass]
    public sealed class AuthenticationControllerTests
    {
        [TestMethod]
        [DataRow("Rosa")]
        [DataRow("rosa@example.test")]
        public async Task SignInAsync_ValidIdentifier_NormalizesOnlyIdentifierAndStoresRequest(string identifier)
        {
            const string password = " SamplePassword! ";
            Credentials sent = null;
            Task<VerificationData> SignIn(Credentials credentials)
            {
                sent = credentials;
                return Task.FromResult(new VerificationData { VerificationId = "request-1" });
            }
            var controller = new AuthenticationController(SignIn);

            InputValidationResult result = await controller.SignInAsync("  " + identifier + "  ", password);

            Assert.AreEqual((true, identifier, password, "request-1"),
                (result.IsValid, sent.Identifier, sent.Password, controller.VerificationId));
        }

        [TestMethod]
        public async Task SignInAsync_BothFieldsMissing_ReportsIdentifierFirstWithoutSendingRequest()
        {
            var controller = new AuthenticationController(credentials => throw new InvalidOperationException());

            InputValidationResult result = await controller.SignInAsync(null, null);

            Assert.AreEqual((nameof(Credentials.Identifier), (string)null), (result.FieldName, controller.VerificationId));
        }

        [TestMethod]
        [DataRow(0)]
        [DataRow(1)]
        [DataRow(2)]
        public async Task SignInAsync_WhenServiceFails_PropagatesFailureWithoutSavingRequest(int failure)
        {
            Exception expected = SignInError(failure);
            var controller = new AuthenticationController(credentials => Task.FromException<VerificationData>(expected));

            Exception actual = null;
            try
            {
                await controller.SignInAsync("Rosa", "SamplePassword!");
            }
            catch (Exception error) when (error is CommunicationException || error is TimeoutException)
            {
                actual = error;
            }

            Assert.AreEqual((expected, (string)null), (actual, controller.VerificationId));
        }

        [TestMethod]
        public async Task SignInAsync_AfterAnotherSuccessfulRequest_ReplacesPreviousVerificationId()
        {
            var controller = new AuthenticationController(credentials =>
                Task.FromResult(new VerificationData { VerificationId = credentials.Identifier }));
            await controller.SignInAsync("Rosa", "SamplePassword!");

            await controller.SignInAsync("Alex", "SamplePassword!");

            Assert.AreEqual("Alex", controller.VerificationId);
        }

        [TestMethod]
        public async Task SignInAsync_InvalidSecondAttempt_KeepsPreviouslyIssuedRequest()
        {
            var controller = new AuthenticationController(credentials =>
                Task.FromResult(new VerificationData { VerificationId = "request-1" }));
            await controller.SignInAsync("Rosa", "SamplePassword!");

            InputValidationResult result = await controller.SignInAsync("Rosa", " ");

            Assert.AreEqual((false, "request-1"), (result.IsValid, controller.VerificationId));
        }

        private static Exception SignInError(int failure)
        {
            switch (failure)
            {
                case 0:
                    return new FaultException<AuthenticationFault>(
                        new AuthenticationFault { ErrorCode = ErrorCodes.InvalidCredentials });
                case 1:
                    return new CommunicationException("Connection lost.");
                default:
                    return new TimeoutException("Request timed out.");
            }
        }

        [TestMethod]
        public async Task SignInAsync_BlankIdentifier_IdentifiesMissingIdentifier()
        {
            var controller = new AuthenticationController();

            InputValidationResult result = await controller.SignInAsync(" ", "SamplePassword!");

            Assert.AreEqual((false, ErrorCodes.RequiredFields, nameof(Credentials.Identifier)),
                (result.IsValid, result.ErrorCode, result.FieldName));
        }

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
