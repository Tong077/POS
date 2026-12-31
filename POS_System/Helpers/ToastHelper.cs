using Microsoft.AspNetCore.Mvc;

namespace POS_System.Helpers
{
    // Usage in a controller: this.ToastSuccess("Saved!");  Shown by Views/Shared/_Toast.cshtml
    public static class ToastHelper
    {
        public const string SuccessKey = "toast-success"; // read by ActivityFilter
        public static void ToastSuccess(this Controller c, string message) => Set(c, "success", message);
        public static void ToastError(this Controller c, string message) => Set(c, "error", message);
        public static void ToastWarning(this Controller c, string message) => Set(c, "warning", message);

        private static void Set(Controller c, string type, string message)
        {
            c.HttpContext.Items[SuccessKey] = type == "success" ? message : null;
            c.TempData["toastr-type"] = type;
            c.TempData["toastr-message"] = message;
        }
    }
}
