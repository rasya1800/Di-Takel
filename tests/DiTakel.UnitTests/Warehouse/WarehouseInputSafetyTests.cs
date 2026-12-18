using System.Text.Json;
using System.Text.Json.Serialization;
using DiTakel.Contracts.V1.Common;
using DiTakel.Infrastructure.Modules.Fulfillment;
using DiTakel.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DiTakel.UnitTests.Warehouse;

/// <summary>Input safety without a database. IDs: group SR-11/SR-25, TM-06/TM-19; repo SEC-10/SEC-12, ST-18/ST-20; spec SR-IV-02.</summary>
public sealed class WarehouseInputSafetyTests
{
    // Same settings the API host applies in Program.cs (UnmappedMemberHandling.Disallow, web defaults).
    private static readonly JsonSerializerOptions ApiJson = new(JsonSerializerDefaults.Web) { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };

    [Theory]
    [InlineData("""{"rowVersion":"AAAAAAAAAAE=","status":"DELIVERED"}""")]
    [InlineData("""{"rowVersion":"AAAAAAAAAAE=","actorUserId":1}""")]
    [InlineData("""{"rowVersion":"AAAAAAAAAAE=","dealerId":2}""")]
    public void CommandBodyWithExtraFieldsIsRejected(string json) =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Command>(json, ApiJson));

    [Fact]
    public void ShipBodyWithStatusFieldIsRejected() =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Ship>("""{"rowVersion":"AAAAAAAAAAE=","trackingNo":"SIM-DEMO001","status":"DELIVERED"}""", ApiJson));

    [Fact]
    public void ShipBodyWithOnlyContractFieldsIsAccepted() =>
        Assert.Equal("SIM-DEMO001", JsonSerializer.Deserialize<Ship>("""{"rowVersion":"AAAAAAAAAAE=","trackingNo":"SIM-DEMO001"}""", ApiJson)!.TrackingNo);

    [Theory]
    [InlineData("' OR 1=1 --")]
    [InlineData("%'; DROP TABLE sales.Orders; --")]
    [InlineData("DT-%_[x]")]
    public void SearchTermIsSentAsAParameterNotAsSqlText(string payload)
    {
        // SQL Server provider with no server: ToQueryString only translates, it never connects.
        using var db = new DiTakelDbContext(new DbContextOptionsBuilder<DiTakelDbContext>()
            .UseSqlServer("Server=127.0.0.1,1;Database=NotUsed;Encrypt=True").Options);
        var sql = WarehouseOrderService.ApplySearch(db.Orders, payload).ToQueryString();
        var whereClause = sql[sql.IndexOf("SELECT", StringComparison.Ordinal)..];

        Assert.Contains("@", whereClause, StringComparison.Ordinal);                     // parameter used in the query text
        Assert.DoesNotContain("DROP TABLE", whereClause, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("OR 1=1", whereClause, StringComparison.OrdinalIgnoreCase);
    }
}
