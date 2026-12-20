namespace Backgammon.Server.Services.Data.Accounts
{
    internal sealed class RegistrationContext
    {
        internal string Email { get; set; }

        internal string Username { get; set; }

        internal string Name { get; set; }

        internal string PaternalSurname { get; set; }

        internal string MaternalSurname { get; set; }

        internal string PasswordHash { get; set; }

        public RegistrationContext()
        {
            Email = string.Empty;
            Username = string.Empty;
            Name = string.Empty;
            PaternalSurname = string.Empty;
            MaternalSurname = string.Empty;
            PasswordHash = string.Empty;
        }
    }
}