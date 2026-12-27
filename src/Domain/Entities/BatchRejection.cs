using CompensationReconciler.Domain.Enums;

namespace CompensationReconciler.Domain.Entities;

public sealed class BatchRejection
{
    public Guid RejectionId { get; set; } = Guid.NewGuid();
    public Guid BatchId { get; set; }
    public int RowNumber { get; set; }
    public string ErrorCode { get; set; } = string.Empty;
    public string RawPayloadJson { get; set; } = string.Empty;
    public DateTimeOffset? ResolvedAt { get; set; }

    public EmployerBatch? Batch { get; set; }
}