using KcfMonitoringSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KcfMonitoringSystem.Infrastructure.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261210000000_AddRpmToProduction")]
public partial class AddRpmToProduction : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "Rpm",
            table: "Productions",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.Sql("""
            UPDATE `Productions` AS production
            INNER JOIN `Products` AS product ON product.`Id` = production.`ProductId`
            SET production.`Rpm` = COALESCE(product.`Rpm`, 0);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "Rpm", table: "Productions");
    }
}
