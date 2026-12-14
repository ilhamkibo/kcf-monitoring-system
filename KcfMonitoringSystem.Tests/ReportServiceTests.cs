using System.Net.Http.Json;
using KcfMonitoringSystem.Application.Common;
using KcfMonitoringSystem.Application.Dtos;
using KcfMonitoringSystem.Application.Filters;
using KcfMonitoringSystem.Application.Interfaces.Repositories;
using KcfMonitoringSystem.Application.Interfaces.Services;
using KcfMonitoringSystem.Application.Services;
using KcfMonitoringSystem.Domain.Entities;
using KcfMonitoringSystem.Infrastructure.Persistence;
using KcfMonitoringSystem.Infrastructure.Persistence.Repositories;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace KcfMonitoringSystem.Tests;

public class ReportServiceTests
{
    [Fact]
    public async Task GetProductionRecordsAsync_UsesFirstRunningStatusAsClassificationBoundary()
    {
        var production = CreateProductionWithStatuses();
        var repository = CreateRepository(production);
        var service = new ReportService(repository.Object);

        var response = await service.GetProductionRecordsAsync(new ProductionRecordFilter
        {
            Year = 2026,
            Paginate = false
        });

        var record = Assert.Single(response.Data);
        Assert.Equal(55, record.Times.Dandori);
        Assert.Equal(40, record.Times.Running);
    }

    [Fact]
    public async Task ProductionRecordsEndpoint_ReportsCrossingStatusInItsStartMonth()
    {
        var midnight = new DateTime(2026, 12, 1);
        var production = CreateProduction();
        production.CreatedAt = midnight.AddHours(-2);
        production.UpdatedAt = midnight.AddHours(6);
        production.Quantity = 19_387;
        production.ActualQty = -37_778;
        production.Rpm = 100;
        production.Product!.Rpm = 120;
        var crossing = CreateStatus(1, 1, midnight.AddSeconds(-12), 9, production);
        crossing.Qty = 61_192;
        production.Statuses =
        [
            crossing,
            CreateStatus(2, 4, midnight.AddMinutes(9), 2, production),
            CreateStatus(3, 1, midnight.AddMinutes(11), 27, production)
        ];

        var nextProduction = CreateProduction();
        nextProduction.Id = 2;
        nextProduction.CreatedAt = midnight.AddHours(6);
        nextProduction.UpdatedAt = midnight.AddHours(14);
        nextProduction.Quantity = 62_432;
        nextProduction.Rpm = 100;
        var repository = CreateRepository(production);
        repository.Setup(x => x.GetProductionRecordsDataAsync(2026, null))
            .ReturnsAsync([production, nextProduction]);
        var service = new ReportService(repository.Object);

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<IReportService>(service);
        await using var app = builder.Build();
        app.MapReportEndpoints();
        await app.StartAsync();
        using var client = app.GetTestClient();

        var records = await client.GetFromJsonAsync<ApiPagedResponse<List<ProductionRecordDto>>>(
            "/api/reports/production-records?year=2026&paginate=false");

        Assert.NotNull(records);
        Assert.Collection(records.Data, november =>
        {
            Assert.Equal("2026-11-30", november.Date);
            Assert.Equal(9, november.Times.Running);
            Assert.Equal(61_192, november.ProductQuantity);
            Assert.Equal(100, november.Speed.Minute);
            Assert.Equal(6_000, november.Speed.Hour);
            Assert.Equal(67.9911, november.OperatingRate);
        }, december =>
        {
            Assert.Equal("2026-12-01", december.Date);
            Assert.Equal(2, december.Times.Dandori);
            Assert.Equal(27, december.Times.Running);
            Assert.Equal(62_432, december.ProductQuantity);
            Assert.Equal(100, december.Speed.Minute);
            Assert.Equal(23.1230, december.OperatingRate);
        });

        var summary = await service.GetDandoriSummaryAsync(2026);
        var operatorSummary = Assert.Single(summary.Data.Operators);
        Assert.Null(operatorSummary.Months.Nov);
        Assert.Equal(2, operatorSummary.Months.Dec);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetProductionRecordsAsync_KeepsDifferentProductsSeparateAtMonthBoundary(bool hasContinuation)
    {
        var midnight = new DateTime(2026, 12, 1);
        var previous = CreateProduction();
        previous.CreatedAt = midnight.AddHours(-2);
        previous.UpdatedAt = midnight.AddSeconds(30);
        previous.Quantity = 30_000;
        var crossing = CreateStatus(1, 1, midnight.AddMinutes(-2), 2, previous);
        crossing.UpdatedAt = hasContinuation ? midnight.AddSeconds(5) : previous.UpdatedAt;
        crossing.Duration = (int)(crossing.UpdatedAt.Value - crossing.CreatedAt).TotalSeconds;
        crossing.Qty = 30_000;
        previous.Statuses = [crossing];
        if (hasContinuation)
        {
            previous.Statuses.Add(new Status
            {
                Id = 2,
                Code = 4,
                CreatedAt = midnight.AddSeconds(6),
                UpdatedAt = previous.UpdatedAt,
                Duration = 24,
                Qty = 30_000
            });
        }

        var next = CreateProduction();
        next.Id = 2;
        next.Product!.Id = 2;
        next.ProductId = 2;
        next.CreatedAt = midnight.AddSeconds(31);
        next.UpdatedAt = midnight.AddHours(8);
        next.Statuses = [CreateStatus(3, 1, next.CreatedAt, 8, next)];
        var repository = CreateRepository(previous);
        repository.Setup(x => x.GetProductionRecordsDataAsync(2026, null))
            .ReturnsAsync([previous, next]);
        var service = new ReportService(repository.Object);

        var response = await service.GetProductionRecordsAsync(new ProductionRecordFilter { Year = 2026 });

        var expected = hasContinuation
            ? new[] { ("2026-11-30", 1), ("2026-12-01", 1), ("2026-12-01", 2) }
            : new[] { ("2026-11-30", 1), ("2026-12-01", 2) };
        Assert.Equal(expected, response.Data.Select(record => (record.Date, record.Item.Id)));
        Assert.Equal(30_000, response.Data[0].ProductQuantity);
    }

    [Fact]
    public async Task GetProductionRecordsAsync_UsesStatusStartYearForCarryover()
    {
        var midnight = new DateTime(2027, 1, 1);
        var production = CreateProduction();
        production.CreatedAt = midnight.AddHours(-2);
        production.UpdatedAt = midnight.AddHours(6);
        production.Statuses =
        [
            CreateStatus(1, 1, midnight.AddMinutes(-1), 9, production),
            CreateStatus(2, 1, midnight.AddMinutes(9), 5, production)
        ];
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new AppDbContext(options);
        db.Productions.Add(production);
        await db.SaveChangesAsync();
        var service = new ReportService(new ReportRepository(db));

        var response = await service.GetProductionRecordsAsync(new ProductionRecordFilter { Year = 2027 });

        var record = Assert.Single(response.Data);
        Assert.Equal("2027-01-01", record.Date);
        Assert.Equal(5, record.Times.Running);

        var previousYear = await service.GetProductionRecordsAsync(new ProductionRecordFilter { Year = 2026 });
        var previousRecord = Assert.Single(previousYear.Data);
        Assert.Equal("2026-12-31", previousRecord.Date);
        Assert.Equal(9, previousRecord.Times.Running);
    }

    [Fact]
    public async Task GetDandoriSummaryAsync_IncludesAllStatusesBeforeFirstRunningStatus()
    {
        var production = CreateProduction(
            (2, 5),
            (4, 10),
            (1, 15),
            (3, 10));
        var repository = CreateRepository(production);
        var service = new ReportService(repository.Object);

        var response = await service.GetDandoriSummaryAsync(2026);

        var operatorSummary = Assert.Single(response.Data.Operators);
        Assert.Equal(25, operatorSummary.Months.Jan);
        Assert.Equal(25, operatorSummary.Total!.Jan);
        Assert.Equal(1, operatorSummary.Count!.Jan);
    }

    [Fact]
    public async Task GetProductionRecordsAsync_CountsNonDandoriStatusesBeforeFirstRunningAsDandori()
    {
        var production = CreateProduction(
            (2, 5),
            (4, 10),
            (1, 15),
            (2, 5),
            (3, 10));
        var repository = CreateRepository(production);
        var service = new ReportService(repository.Object);

        var response = await service.GetProductionRecordsAsync(new ProductionRecordFilter
        {
            Year = 2026,
            Paginate = false
        });

        var record = Assert.Single(response.Data);
        Assert.Equal(25, record.Times.Dandori);
        Assert.Equal(20, record.Times.Running);
    }

    private static Mock<IReportRepository> CreateRepository(Production production)
    {
        var repository = new Mock<IReportRepository>();
        repository
            .Setup(x => x.GetProductionRecordsDataAsync(2026, null))
            .ReturnsAsync([production]);
        repository
            .Setup(x => x.GetOperatorsAsync())
            .ReturnsAsync([production.User]);

        return repository;
    }

    private static Production CreateProductionWithStatuses()
    {
        return CreateProduction(
            (3, 10),
            (2, 5),
            (3, 20),
            (2, 5),
            (3, 15),
            (1, 5),
            (4, 10),
            (2, 10),
            (1, 15));
    }

    private static Production CreateProduction(params (int Code, int DurationMinutes)[] statuses)
    {
        var machine = new Machine { Id = 1, Name = "Machine 1" };
        var user = new User { Id = 1, Name = "Operator 1", Role = "Operator" };
        var product = new Product
        {
            Id = 1,
            ProductNo = "P001",
            PartName = "Product 1",
            PartNo = "PART-001",
            Rpm = 10
        };
        var production = new Production
        {
            Id = 1,
            MachineId = machine.Id,
            Machine = machine,
            UserId = user.Id,
            User = user,
            ProductId = product.Id,
            Product = product,
            Rpm = product.Rpm ?? 0,
            Quantity = 400,
            CreatedAt = new DateTime(2026, 1, 1, 10, 5, 0),
            UpdatedAt = new DateTime(2026, 1, 1, 23, 59, 0)
        };

        var nextCreatedAt = production.CreatedAt;
        production.Statuses = statuses
            .Select((status, index) =>
            {
                var entity = CreateStatus(
                    index + 1,
                    status.Code,
                    nextCreatedAt,
                    status.DurationMinutes,
                    production);
                nextCreatedAt = nextCreatedAt.AddMinutes(status.DurationMinutes);
                return entity;
            })
            .ToList();

        return production;
    }

    private static Status CreateStatus(
        int id,
        int code,
        DateTime createdAt,
        int durationMinutes,
        Production production)
    {
        return new Status
        {
            Id = id,
            MachineId = production.MachineId,
            Machine = production.Machine,
            ProductionId = production.Id,
            Production = production,
            Code = code,
            CreatedAt = createdAt,
            UpdatedAt = createdAt.AddMinutes(durationMinutes),
            Duration = durationMinutes * 60
        };
    }
}
