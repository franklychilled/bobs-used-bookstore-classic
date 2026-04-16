// AdminAreaRegistration.cs
// In ASP.NET Core the AreaRegistration / AreaRegistrationContext pattern from
// MVC 5 (System.Web.Mvc) does not exist.  Area routing for the Admin area is
// configured centrally in Program.cs via:
//
//   app.MapControllerRoute(
//       name: "Admin_default",
//       pattern: "Admin/{controller=Home}/{action=Index}/{id?}",
//       defaults: new { area = "Admin" },
//       dataTokens: new { area = "Admin" });
//
// Individual controllers in the Admin area are decorated with [Area("Admin")] via
// the AdminAreaControllerBase base class [RouteArea("Admin")] attribute, which
// is the ASP.NET Core equivalent of the old AreaRegistration.
//
// This file is intentionally left without executable code.
