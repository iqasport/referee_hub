using System.Collections.Generic;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace ManagementHub.Service.Swagger;

public class ExternalParameterInBodyFilter : IOperationFilter
{
	public void Apply(OpenApiOperation operation, OperationFilterContext context)
	{
		var attr = context.ApiDescription.CustomAttributes().OfType<ExternalParameterInBodyAttribute>().FirstOrDefault();

		if (attr != null)
		{
			var requestBody = new OpenApiRequestBody
			{
				Content = new Dictionary<string, IOpenApiMediaType>()
			};
			requestBody.Content.Add(attr.MediaType, new OpenApiMediaType()
			{
				Schema = new OpenApiSchema()
				{
					Type = JsonSchemaType.Object,
					Title = attr.Name,
				},
			});
			operation.RequestBody = requestBody;
		}
	}
}
