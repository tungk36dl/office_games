using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using ProjectCore.Application.UseCases.Permissions.Scan;

namespace ProjectCore.Presentation.API.Permissions;

public sealed class ApiPermissionScanner : IPermissionScanner
{
    public IEnumerable<PermissionScanResult> Scan()
    {
        var controllerTypes = Assembly.GetExecutingAssembly()
            .GetTypes()
            .Where(t =>
                typeof(ControllerBase).IsAssignableFrom(t) &&
                !t.IsAbstract);

        foreach (var controller in controllerTypes)
        {
            var module = controller.Name.Replace("Controller", "");

            var actions = controller
                .GetMethods(BindingFlags.Instance | BindingFlags.DeclaredOnly | BindingFlags.Public)
                .Where(m => !m.IsDefined(typeof(NonActionAttribute)));

            foreach (var action in actions)
            {
                yield return new PermissionScanResult
                {
                    Module = module,
                    Action = action.Name
                };
            }
        }
    }
}
