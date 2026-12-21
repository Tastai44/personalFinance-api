using System.Text.Json;
using System.Text.Json.Serialization;

namespace PersonalFinance.IntegrationTests.Infrastructure;

public static class TestJson
{
    /// <summary>Same enum-as-text setting as the API.</summary>
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
}
