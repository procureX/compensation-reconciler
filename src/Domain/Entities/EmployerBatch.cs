using CompensationReconciler.Domain.Enums;

namespace CompensationReconciler.Domain.Entities;

public sealed class EmployerBatch
{
    public Guid BatchId { get; set; } = Guid.NewGuid();
    public string EmployerCode { get; set; } = string.Empty;
    public DateOnly PayPeriodStart { get; set; }
    public DateOnly PayPeriodEnd { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public decimal ExpectedTotal { get; set; }
    public BatchStatus Status { get; set; } = BatchStatus.Pending;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public List<ContributionEntry> Entries { get; set; } = [];
    public List<BatchRejection> Rejections { get; set; } = [];
    public List<ReconciliationRun> ReconciliationRuns { get; set; } = [];
}