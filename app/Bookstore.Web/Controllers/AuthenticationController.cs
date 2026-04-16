using System;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

namespace Bookstore.Web.Controllers
{
    /// <summary>
    /// Handles login and logout for both local mode and Cognito (OIDC) mode.
    /// Ported from the MVC 5 / OWIN version: System.Web and HttpCookie types have
    /// been replaced by the ASP.NET Core Authentication API.
    /// </summary>
    public class AuthenticationController : Controller
    {
        private readonly IConfiguration _configuration;

        public AuthenticationController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public IActionResult Login(string? redirectUri = null)
        {
            if (string.IsNullOrWhiteSpace(redirectUri))
                return RedirectToAction("Index", "Home");

            return Redirect(redirectUri);
        }

        public IActionResult LogOut()
        {
            return _configuration["Services/Authentication"] == "aws"
                ? CognitoSignOut()
                : LocalSignOut();
        }

        // ------------------------------------------------------------------
        // Local sign-out: clear the authentication cookie via the cookie
        // middleware (replaces the legacy HttpCookie expiry approach).
        // ------------------------------------------------------------------
        private IActionResult LocalSignOut()
        {
            // SignOutAsync is fire-and-forget here; we redirect afterwards.
            HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

            return RedirectToAction("Index", "Home");
        }

        // ------------------------------------------------------------------
        // Cognito sign-out: redirect to the Cognito /logout endpoint, then
        // also clear the local ASP.NET Core auth cookie.
        // ------------------------------------------------------------------
        private IActionResult CognitoSignOut()
        {
            var domain = _configuration["Authentication/Cognito/CognitoDomain"];
            var clientId = _configuration["Authentication/Cognito/LocalClientId"];

            // Build the post-logout redirect URI from the current request.
            var logoutUri = $"{Request.Scheme}://{Request.Host}/";

            // Sign out of the OpenIdConnect scheme (clears the OIDC session) and
            // the cookie scheme (clears the local session cookie).
            return SignOut(
                new AuthenticationProperties
                {
                    RedirectUri = $"{domain}/logout?client_id={clientId}&logout_uri={Uri.EscapeDataString(logoutUri)}"
                },
                CookieAuthenticationDefaults.AuthenticationScheme,
                OpenIdConnectDefaults.AuthenticationScheme);
        }
    }
}
