using System;
using Microsoft.AspNetCore.Http;

namespace Bookstore.Web.Helpers
{
    /// <summary>
    /// Extension methods for <see cref="HttpContext"/> that provide helpers
    /// previously available via OWIN or System.Web types.
    /// </summary>
    public static class HttpContextExtensions
    {
        private const string CookieKey = "ShoppingCartId";

        /// <summary>
        /// Returns a stable shopping-cart correlation ID for the current request.
        /// The ID is persisted in a browser cookie so anonymous users keep the
        /// same cart across requests.  For authenticated users the sub-claim is
        /// used as the stable identifier.
        /// </summary>
        public static string GetShoppingCartCorrelationId(this HttpContext context)
        {
            // Try to read an existing cookie value.
            string? shoppingCartClientId = context.Request.Cookies[CookieKey];

            if (string.IsNullOrWhiteSpace(shoppingCartClientId))
            {
                // Fall back to the authenticated user's sub-claim, or a new GUID.
                shoppingCartClientId = context.User.Identity?.IsAuthenticated == true
                    ? context.User.GetSub()
                    : Guid.NewGuid().ToString();
            }

            // Refresh / set the cookie using the native ASP.NET Core API.
            context.Response.Cookies.Append(
                CookieKey,
                shoppingCartClientId,
                new CookieOptions
                {
                    Expires = DateTimeOffset.UtcNow.AddYears(1),
                    Path = "/",
                    HttpOnly = true,
                    SameSite = SameSiteMode.Lax
                });

            return shoppingCartClientId;
        }
    }
}
