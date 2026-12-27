using CompensationReconciler.Domain.Enums;

namespace CompensationReconciler.Domain.Entities;

public sealed class ContributionEntry
{
    public Guid EntryId { get; set; } = Guid.NewGuid();
    public Guid BatchId { get; set; }
    public string MemberRef { get; set; } = string.Empty;
    public decimal EmployeeAmount { get; set; }
    public decimal EmployerAmount { get; set; }
    public Guid? CorrectionOfEntryId { get; set; }
    public DateTimeOffset PostedAt { get; set; } = DateTimeOffset.UtcNow;

    public EmployerBatch? Batch { get; set; }
}