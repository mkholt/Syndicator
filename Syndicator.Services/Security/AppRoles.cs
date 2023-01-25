namespace Syndicator.Services.Security
{
    /// <summary>
    /// Contains a list of all the Azure AD app roles this app depends on and works with.
    /// </summary>
    public static class AppRole
    {
        /// <summary>
        /// Administrators can edit all feeds / items
        /// </summary>
        public const string Administrators = "Administrators";

        /// <summary>
        /// Users can edit their own data
        /// </summary>
        public const string User = "User";
    }

    /// <summary>
    /// Wrapper class the contain all the authorization policies available in this application.
    /// </summary>
    public static class AuthorizationPolicies
    {
        public const string AdministratorRequired = "AdministratorRequired";
        public const string UserRequired = "UserRequired";
    }
}
