using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc;

namespace InventoryManager.Services;

public class RoleAccessFilter : IAuthorizationFilter
{
    public const string AdminRole = "Admin";
    public const string WarehouseRole = "warehouse";

    private static readonly HashSet<string> StaffControllers = new(StringComparer.OrdinalIgnoreCase)
    {
        "Inventory", "Distribution", "ImportExport", "Account"
    };

    public static bool IsStaffController(string? controller) =>
        controller != null && StaffControllers.Contains(controller);

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var user = context.HttpContext.User;
        if (user.Identity?.IsAuthenticated != true) return;   // authorize users
        if (user.IsInRole(AdminRole)) return;

        var controller = (context.ActionDescriptor as ControllerActionDescriptor)?.ControllerName;
        if (IsStaffController(controller)) return;

        context.Result = new RedirectToActionResult("Denied", "Account", null);
    }
}
