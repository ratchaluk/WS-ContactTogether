using ContactTogetherApi.Auth;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace ContactTogetherApi.Helper;

/// <summary>
/// Adds the page right an endpoint needs to its description in Swagger, read from its
/// <see cref="RequirePageAttribute"/>, so the text always matches what is checked.
/// </summary>
public sealed class RequirePageOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var required = context.ApiDescription.ActionDescriptor.EndpointMetadata.OfType<RequirePageAttribute>().ToList();
        if (required.Count == 0)
        {
            return;
        }

        var lines = required.Select(r =>
            $"**สิทธิ์** ต้องใช้ token และ role ที่มีสิทธิ์หน้า {string.Join(" หรือ ", r.Pages.Select(p => $"`{p}`"))}"
            + (r.Right == PageRight.Open ? string.Empty : $" (`is{r.Right}`)")
            + " ไม่มีสิทธิ์ได้ 403"
            + (r.AlwaysEnforce ? " เสมอ" : " เมื่อเปิด `Permissions:Enforce`")
            + " · `docs/Permission.md`");

        operation.Description = string.Join("\n\n", new[] { operation.Description }.Concat(lines)
            .Where(text => !string.IsNullOrWhiteSpace(text)));
    }
}
