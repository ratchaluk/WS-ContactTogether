using System.Reflection;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace ContactTogetherApi.Helper;

/// <summary>
/// ให้ Swagger แสดงตัวอย่างของ property นี้เป็น <c>null</c> ใช้กับช่องที่ไม่ส่งแล้วระบบกำหนดให้
/// และมี <c>[RegularExpression]</c> ซึ่งไม่อย่างนั้น Swagger UI จะสุ่มค่าตามรูปแบบมาใส่ เช่น <c>Code</c>
/// ของ <c>AddNewService</c> ที่สุ่มช่องว่างยาว ๆ จาก <c>\s*</c> มีผลกับเอกสารเท่านั้น ไม่เปลี่ยนการตรวจค่า
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class SwaggerNullExampleAttribute : Attribute;

/// <summary>
/// ใส่ <c>example: null</c> ให้ property ที่มี <see cref="SwaggerNullExampleAttribute"/>
/// เอกสารต้องเป็น OpenAPI 3.1 (ตั้งไว้ใน <c>Program.cs</c>) เพราะ 3.0 ไม่เขียนค่า null นี้ออกมา
/// </summary>
public sealed class SwaggerNullExampleSchemaFilter : ISchemaFilter
{
    public void Apply(IOpenApiSchema schema, SchemaFilterContext context)
    {
        if (schema.Properties is not { Count: > 0 } properties)
        {
            return;
        }

        foreach (var property in context.Type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.GetCustomAttribute<SwaggerNullExampleAttribute>() is null)
            {
                continue;
            }

            // Schema keys are camelCase ("code"), so match the C# name without case.
            var match = properties.FirstOrDefault(p => string.Equals(p.Key, property.Name, StringComparison.OrdinalIgnoreCase));
            if (match.Value is OpenApiSchema propertySchema)
            {
                propertySchema.Example = JsonNullSentinel.JsonNull;
            }
        }
    }
}
