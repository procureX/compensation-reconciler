using CompensationReconciler.Domain.Enums;

namespace CompensationReconciler.Api.Contracts;

public sealed record ContributionRowDto(
    int RowNumber,
    string MemberRef,
    decimal EmployeeAmount,
    decimal EmployerAmount);

public sealed record CreateBatchRequest(
    string EmployerCode,
    DateOnly PayPeriodStart,
    DateOnly PayPeriodEnd,
    string IdempotencyKey,
    decimal ExpectedTotal,
    IReadOnlyList<ContributionRowDto> Entries);

public sealed record RejectionDto(
    Guid RejectionId,
    int RowNumber,
    string ErrorCode,
    string RawPayloadJson,
    DateTimeOffset? ResolvedAt);

public sealed record BatchIngestionResponse(
    Guid BatchId,
    string IdempotencyKey,
    BatchStatus Status,
    int AcceptedEntries,
    int RejectedRows,
    decimal PostedTotal,
    decimal ExpectedTotal,
    decimal VarianceAmount,
    ReconciliationStatus ReconciliationStatus,
    bool WasIdempotentReplay);

public sealed record ReconciliationReportResponse(
    Guid BatchId,
    string EmployerCode,
    DateOnly PayPeriodStart,
    DateOnly PayPeriodEnd,
    BatchStatus BatchStatus,
    decimal ExpectedTotal,
    decimal PostedTotal,
    decimal VarianceAmount,
    ReconciliationStatus ReconciliationStatus,
    DateTimeOffset? LastEvaluatedAt,
    int AcceptedEntries,
    IReadOnlyList<RejectionDto> Rejections);