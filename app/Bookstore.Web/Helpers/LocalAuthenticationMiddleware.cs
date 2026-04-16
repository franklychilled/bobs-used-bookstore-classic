using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Bookstore.Domain.Customers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;

namespace Bookstore.Web.Helpers
{
    /// <summary>
    /// ASP.NET Core middleware that provides local (non-Cognito) authentication for
    /// development / local-mode use.  This replaces the former OWIN-based
    /// LocalAuthenticationMiddleware that depended on Microsoft.Owin and
    /// HttpContext.Current, neither of which exist in .NET 8.
    /// </summary>
    public class LocalAuthenticationMiddleware : IMiddleware
    {
        private const string UserId = "FB6135C7-1464-4A72-B74E-4B63D343DD09";
        private const string LocalAuthCookie = "LocalAuthentication";

        private readonly ICustomerService _customerService;

        public LocalAuthenticationMiddleware(ICustomerService customerService)
        {
            _customerService = customerService;
        }

        public async Task InvokeAsync(HttpContext context, RequestDelegate next)
        {
            if (context.Request.Path.StartsWithSegments("/Authentication/Login"))
            {
                var principal = BuildClaimsPrincipal();

                // Sign the user in via the cookie handler so the identity is
                // persisted across requests (replaces the legacy HttpCookie approach).
                await context.SignInAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    principal,
                    new AuthenticationProperties
                    {
                        IsPersistent = true,
                        ExpiresUtc = DateTimeOffset.UtcNow.AddDays(1)
                    });

                // Attach to the current request so downstream code sees the identity.
                context.User = principal;

                await SaveCustomerDetailsAsync(principal);

                context.Response.Redirect("/");
                return;
            }

            // For every other request: if the user already holds a valid auth cookie
            // the cookie middleware will have populated context.User automatically.
            // We only need to persist the customer record when the user is authenticated.
            if (context.User.Identity?.IsAuthenticated == true)
            {
                await SaveCustomerDetailsAsync(context.User);
            }

            await next(context);
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        private static ClaimsPrincipal BuildClaimsPrincipal()
        {
            var identity = new ClaimsIdentity(
                CookieAuthenticationDefaults.AuthenticationScheme,
                ClaimTypes.Name,
                ClaimTypes.Role);

            identity.AddClaim(new Claim(ClaimTypes.Name, "bookstoreuser"));
            identity.AddClaim(new Claim("nameidentifier", UserId));
            identity.AddClaim(new Claim("given_name", "Bookstore"));
            identity.AddClaim(new Claim("family_name", "User"));
            identity.AddClaim(new Claim(ClaimTypes.Role, "Administrators"));

            return new ClaimsPrincipal(identity);
        }

        private async Task SaveCustomerDetailsAsync(System.Security.Principal.IPrincipal principal)
        {
            var identity = principal.Identity as ClaimsIdentity;
            if (identity == null) return;

            var sub = identity.FindFirst("nameidentifier")?.Value;
            if (string.IsNullOrWhiteSpace(sub)) return;

            var givenName = identity.FindFirst("given_name")?.Value ?? string.Empty;
            var familyName = identity.FindFirst("family_name")?.Value ?? string.Empty;

            var dto = new CreateOrUpdateCustomerDto(
                sub,
                identity.Name ?? string.Empty,
                givenName,
                familyName);

            await _customerService.CreateOrUpdateCustomerAsync(dto);
        }
    }
}
