using System.Linq.Expressions;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using POS_System.Data;
using POS_System.Models;
using POS_System.Service;

namespace POS_System.Helpers
{
    // Every saved form writes one line to the Activity log by itself: the text of its green message.
    // For a better text, write in the controller: this.Log("Category \"Drinks\" was deleted.");
    public static class ActivityHelper
    {
        public const string Key = "activity-log";

        public static void Log(this Controller c, string text, bool important = false, string? area = null, string? userId = null) =>
            c.HttpContext.Items[Key] = new ActivityLog { Text = text, Important = important, Area = area ?? "", UserId = userId };

        // The saved values before they are changed. Uses its own connection, so the page can still save its own copy
        public static async Task<T?> BeforeAsync<T>(this Controller c, Expression<Func<T, bool>> which) where T : class
        {
            using var scope = c.HttpContext.RequestServices.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<EntityConntext>().Set<T>().AsNoTracking().FirstOrDefaultAsync(which);
        }

        // " Price: $1.00 → $1.25. Name: ..." Only what is different. Empty = nothing changed
        public static string Changes(params (string Name, object? Old, object? New)[] values)
        {
            var changed = values.Select(v => (v.Name, Old: Show(v.Old), New: Show(v.New))).Where(v => v.Old != v.New).ToList();
            return string.Concat(changed.Select(v => $" {v.Name}: {v.Old} → {v.New}."));
        }

        private static string Show(object? value) => value switch
        {
            null => "empty",
            bool yes => yes ? "yes" : "no",
            decimal number => number.ToString("#,0.####"),
            string text => string.IsNullOrWhiteSpace(text) ? "empty" : text.Trim(),
            _ => value.ToString() ?? "empty"
        };
    }

    public class ActivityFilter : IAsyncActionFilter
    {
        private readonly IActivityRepository _activity;
        public ActivityFilter(IActivityRepository activity)
        {
            _activity = activity;
        }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var http = context.HttpContext;
            if (!HttpMethods.IsPost(http.Request.Method)) { await next(); return; }

            var userId = http.User.FindFirstValue(ClaimTypes.NameIdentifier); // before: after Logout there is no user
            var result = await next();
            if (result.Exception != null && !result.ExceptionHandled) return;

            var log = http.Items[ActivityHelper.Key] as ActivityLog;
            if (log == null && http.Items[ToastHelper.SuccessKey] is string message) log = new ActivityLog { Text = message };
            if (log == null) return; // nothing was saved

            var controller = context.RouteData.Values["controller"]?.ToString() ?? "";
            var action = context.RouteData.Values["action"]?.ToString() ?? "";
            if (log.Area == "") log.Area = Area(controller);
            log.Important |= action.StartsWith("Dest", StringComparison.OrdinalIgnoreCase) || action.StartsWith("Delete", StringComparison.OrdinalIgnoreCase);
            log.UserId ??= userId;
            log.IpAddress = http.Connection.RemoteIpAddress?.ToString();
            await _activity.AddAsync(log);
        }

        private static string Area(string controller) => controller.ToLowerInvariant() switch
        {
            "pos" => "Sales",
            "product" or "category" or "supllier" or "image" => "Products",
            "inventory" => "Stock",
            "customer" => "Customers",
            "shift" or "expense" => "Cash drawer",
            "account" or "roles" or "permission" or "applypermission" => "Users",
            _ => "Settings"
        };
    }
}
