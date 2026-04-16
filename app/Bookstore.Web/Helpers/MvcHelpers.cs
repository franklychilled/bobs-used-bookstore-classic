using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Bookstore.Web.Helpers
{
    /// <summary>
    /// MVC helper utilities — ported from the System.Web / MVC 5 version.
    /// <see cref="HtmlHelper"/> (System.Web.Mvc) has been replaced by
    /// <see cref="IHtmlHelper"/> (Microsoft.AspNetCore.Mvc.Rendering) which is
    /// the correct type in ASP.NET Core.
    /// </summary>
    public static class MvcHelpers
    {
        /// <summary>
        /// Builds a <see cref="SelectListItem"/> sequence for all values in the
        /// specified enum type, optionally preceded by a blank placeholder item.
        /// </summary>
        public static IEnumerable<SelectListItem> GetSelectListForEnum<T>(
            this IHtmlHelper html,
            string? emptyItem = null)
            where T : Enum
        {
            if (!string.IsNullOrEmpty(emptyItem))
            {
                yield return new SelectListItem { Text = emptyItem };
            }

            foreach (var val in Enum.GetValues(typeof(T)))
            {
                yield return new SelectListItem
                {
                    Text = Enum.GetName(typeof(T), val)
                };
            }
        }
    }
}
