using KcfMonitoringSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace KcfMonitoringSystem.Tests;

public class ProductionRpmMigrationTests
{
    [Fact]
    public void AddRpmToProduction_GeneratesMySqlBackfillScript()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseMySQL("Server=localhost;Database=MigrationTest")
            .Options;
        using var db = new AppDbContext(options);

        var script = db.GetService<IMigrator>().GenerateScript(
            "20261118050457_AllowMultipleMaintenancesPerStatus",
            "20261210000000_AddRpmToProduction");

        Assert.Contains("ALTER TABLE `Productions` ADD `Rpm`", script);
        Assert.Contains("SET production.`Rpm` = COALESCE(product.`Rpm`, 0)", script);
        Assert.False(db.Database.HasPendingModelChanges());
    }
}
