using System.Text.Json.Serialization;

namespace ManagementHub.Models.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PracticeResponse
{
	Yes = 1,
	No = 2,
	Maybe = 3,
}
