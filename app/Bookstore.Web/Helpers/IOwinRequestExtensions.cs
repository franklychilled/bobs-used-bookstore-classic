using Microsoft.AspNetCore.Http;

namespace Bookstore.Web.Helpers
{
    /// <summary>
    /// Extension methods on ASP.NET Core <see cref="HttpRequest"/> that provide
    /// helpers previously available via the OWIN IOwinRequest type.
    /// The OWIN pipeline (Microsoft.Owin.*) is not used in .NET 8; this class
    /// retains the same public surface area so existing call-sites continue to
    /// compile without modification.
    /// </summary>
    public static class OwinRequestExtensions
    {
        /// <summary>
        /// Builds the OIDC redirect URI from the current request.
        /// </summary>
        public static string GetReturnUrl(this HttpRequest request)
        {
            return $"{request.Scheme}://{request.Host}/signin-oidc";
        }
    }
}
