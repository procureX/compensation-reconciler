using CompensationReconciler.Domain.Enums;

namespace CompensationReconciler.Domain.Entities;

public sealed class ReconciliationRun
{
    public Guid RunId { get; set; } = Guid.NewGuid();
    public Guid BatchId { get; set; }
    public decimal VarianceAmount { get; set; }
    public ReconciliationStatus Status { get; set; }
    public DateTimeOffset ExecutedAt { get; set; } = DateTimeOffset.UtcNow;

    public EmployerBatch? Batch { get; set; }
}