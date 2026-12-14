namespace KcfMonitoringSystem.Domain.Entities;

public class Production
{
    public int Id { get; set; }
    public int MachineId { get; set; }
    public int UserId { get; set; }
    public int? ProductId { get; set; }
    public int Rpm { get; set; }
    public long Quantity { get; set; }
    public long ActualQty { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    // Navigation
    public Machine Machine { get; set; } = null!;
    public User User { get; set; } = null!;
    public Product? Product { get; set; }
    public ICollection<Status> Statuses { get; set; } = new List<Status>();
}
