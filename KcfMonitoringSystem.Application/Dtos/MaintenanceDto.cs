using KcfMonitoringSystem.Domain.Entities;

namespace KcfMonitoringSystem.Application.Dtos;

public record MaintenanceDto(
    int Id,
    int MachineId,
    string MachineName,
    int Code,
    int UserId,
    string UserName,
    int? ProductId,
    string? ProductPartName,
    string? ProductPartNo,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    int Duration,
    long Qty,
    List<MaintenanceDetailDto> MaintenanceDetails
);

public record MaintenanceDetailDto(
    int Id,
    int? MaintenanceOperatorId,
    string? MaintenanceOperatorName,
    string? Reason,
    DateTime CreatedAt,
    DateTime UpdatedAt
)
{
    internal static List<MaintenanceDetailDto> FromMaintenances(IEnumerable<Maintenance> maintenances) =>
        maintenances
            .OrderBy(m => m.CreatedAt)
            .ThenBy(m => m.Id)
            .Select(m => new MaintenanceDetailDto(
                m.Id,
                m.MaintenanceOperatorId,
                m.MaintenanceOperator?.Name,
                m.Reason,
                m.CreatedAt,
                m.UpdatedAt
            ))
            .ToList();
}
