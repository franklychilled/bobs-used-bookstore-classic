using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace Bookstore.Web.Helpers
{
    /// <summary>
    /// Validates that an uploaded file does not exceed a maximum byte size.
    /// Ported from the MVC 5 version; <c>HttpPostedFileBase</c> (System.Web) has
    /// been replaced by <see cref="IFormFile"/> (Microsoft.AspNetCore.Http).
    /// </summary>
    public class MaxFileSizeAttribute : ValidationAttribute
    {
        private readonly int maxFileSize;

        public MaxFileSizeAttribute(int maxFileSize)
        {
            this.maxFileSize = maxFileSize;
        }

        public override bool IsValid(object? value)
        {
            if (value == null) return true;

            if (value is not IFormFile file) return base.IsValid(value);

            return file.Length <= maxFileSize;
        }

        public override string FormatErrorMessage(string name)
        {
            return $"{name} cannot exceed {maxFileSize.ToStorageSize()}";
        }
    }
}
