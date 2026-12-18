using System.Text.Json;

namespace DiTakel.ContractTests;

public sealed class OpenApiContractTests
{
    [Fact]
    public void ContractContainsExpectedVersionAndOperations()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "contracts", "openapi.v1.json")));
        var root = document.RootElement;
        Assert.Equal("3.0.3", root.GetProperty("openapi").GetString());
        var operationIds = root.GetProperty("paths").EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject().Select(method => method.Value.GetProperty("operationId").GetString()))
            .ToHashSet(StringComparer.Ordinal);
        Assert.Equal(27, operationIds.Count);
        Assert.Contains("AuthRequest", operationIds);
        Assert.Contains("AuthVerify", operationIds);
        Assert.Contains("DealerCreateOrder", operationIds);
        Assert.Contains("SalesReject", operationIds);
        Assert.Contains("WarehouseShip", operationIds);
        Assert.Contains("AdminUsers", operationIds);
        Assert.Contains("AdminUpdateRolePermissions", operationIds);
    }

    [Fact]
    public void ContractKeepsOtpAndBusinessSchemasExplicit()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "contracts", "openapi.v1.json")));
        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");
        Assert.Contains("simulationOtp", schemas.GetProperty("OtpResponse").GetProperty("properties").EnumerateObject().Select(x => x.Name));
        Assert.Contains("dealerId", schemas.GetProperty("Actor").GetProperty("properties").EnumerateObject().Select(x => x.Name));
        Assert.False(schemas.GetProperty("OrderDetail").GetProperty("additionalProperties").GetBoolean());
    }
}
