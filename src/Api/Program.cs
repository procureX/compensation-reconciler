using System.Text.Json;
using CompensationReconciler.Api.Contracts;
using CompensationReconciler.Domain.Entities;
using CompensationReconciler.Domain.Enums;
using CompensationReconciler.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Server=localhost,1433;Database=ContributionReconciler;User Id=sa;Password=ChangeMe!StrongPass123;TrustServerCertificate=True;";

builder.Services.AddDbContext<ReconcilerDbContext>(options =>
    options.UseSqlServer(connectionString));

var app = builder.Build();

app.UseHttpsRedirection();

app.MapPost("/api/batches", async (
    CreateBatchRequest request,
    HttpContext httpContext,
    ReconcilerDbContext db,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.IdempotencyKey))
        return Results.BadRequest(new { error = "IdempotencyKey is required." });

    if (string.IsNullOrWhiteSpace(request.EmployerCode))
        return Results.BadRequest(new { error = "EmployerCode is required." });

    if (request.PayPeriodEnd < request.PayPeriodStart)
        return Results.BadRequest(new { error = "PayPeriodEnd cannot be earlier than PayPeriodStart." });

    var correlationId = httpContext.Request.Headers["X-Correlation-Id"].FirstOrDefault()
        ?? httpContext.TraceIdentifier;
    var actor = httpContext.Request.Headers["X-Actor"].FirstOrDefault() ?? "api-client";

    // 1. Idempotency check: return existing batch if already ingested
    var existing = await db.EmployerBatches
        .Include(b => b.Entries)
        .Include(b => b.Rejections)
        .Include(b => b.ReconciliationRuns)
        .FirstOrDefaultAsync(b => b.IdempotencyKey == request.IdempotencyKey, ct);

    if (existing is not null)
    {
        var existingPostedTotal = existing.Entries.Sum(e => e.EmployeeAmount + e.EmployerAmount);
        var latestRun = existing.ReconciliationRuns
            .OrderByDescending(r => r.ExecutedAt)
            .FirstOrDefault();

        var variance = latestRun?.VarianceAmount ?? (existingPostedTotal - existing.ExpectedTotal);
        var reconStatus = latestRun?.Status
            ?? (variance == 0m ? ReconciliationStatus.Balanced : ReconciliationStatus.Exception);

        return Results.Ok(new BatchIngestionResponse(
            BatchId: existing.BatchId,
            IdempotencyKey: existing.IdempotencyKey,
            Status: existing.Status,
            AcceptedEntries: existing.Entries.Count,
            RejectedRows: existing.Rejections.Count,
            PostedTotal: existingPostedTotal,
            ExpectedTotal: existing.ExpectedTotal,
            VarianceAmount: variance,
            ReconciliationStatus: reconStatus,
            WasIdempotentReplay: true));
    }

    // 2. Create batch, validate rows into Entries vs Rejections
    var batch = new EmployerBatch
    {
        EmployerCode = request.EmployerCode.Trim(),
        PayPeriodStart = request.PayPeriodStart,
        PayPeriodEnd = request.PayPeriodEnd,
        IdempotencyKey = request.IdempotencyKey.Trim(),
        ExpectedTotal = request.ExpectedTotal,
        Status = BatchStatus.Pending
    };

    var entriesToAdd = new List<ContributionEntry>();
    var rejectionsToAdd = new List<BatchRejection>();

    foreach (var row in request.Entries)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(row.MemberRef))
            errors.Add("MISSING_MEMBER_REF");
        if (row.EmployeeAmount < 0m || row.EmployerAmount < 0m)
            errors.Add("NEGATIVE_AMOUNT");

        if (errors.Count > 0)
        {
            rejectionsToAdd.Add(new BatchRejection
            {
                BatchId = batch.BatchId,
                RowNumber = row.RowNumber,
                ErrorCode = string.Join(",", errors),
                RawPayloadJson = JsonSerializer.Serialize(row)
            });
            continue;
        }

        entriesToAdd.Add(new ContributionEntry
        {
            BatchId = batch.BatchId,
            MemberRef = row.MemberRef.Trim(),
            EmployeeAmount = decimal.Round(row.EmployeeAmount, 2, MidpointRounding.AwayFromZero),
            EmployerAmount = decimal.Round(row.EmployerAmount, 2, MidpointRounding.AwayFromZero)
        });
    }

    // 3. Reconcile expected vs posted total
    var postedTotal = entriesToAdd.Sum(e => e.EmployeeAmount + e.EmployerAmount);
    var varianceAmount = decimal.Round(postedTotal - request.ExpectedTotal, 2, MidpointRounding.AwayFromZero);
    var hasExceptions = varianceAmount != 0m || rejectionsToAdd.Count > 0;

    var reconStatusNew = hasExceptions
        ? ReconciliationStatus.Exception
        : ReconciliationStatus.Balanced;

    batch.Status = hasExceptions ? BatchStatus.Exception : BatchStatus.Reconciled;

    var run = new ReconciliationRun
    {
        BatchId = batch.BatchId,
        VarianceAmount = varianceAmount,
        Status = reconStatusNew
    };

    var audit = new AuditLog
    {
        Actor = actor,
        Action = "BATCH_INGESTED",
        EntityType = nameof(EmployerBatch),
        EntityId = batch.BatchId.ToString(),
        CorrelationId = correlationId
    };

    await using var tx = await db.Database.BeginTransactionAsync(ct);

    db.EmployerBatches.Add(batch);
    if (entriesToAdd.Count > 0)
        db.ContributionEntries.AddRange(entriesToAdd);
    if (rejectionsToAdd.Count > 0)
        db.BatchRejections.AddRange(rejectionsToAdd);
    db.ReconciliationRuns.Add(run);
    db.AuditLogs.Add(audit);

    try
    {
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
    catch (DbUpdateException)
    {
        await tx.RollbackAsync(ct);

        var isDuplicate = await db.EmployerBatches
            .AsNoTracking()
            .AnyAsync(b => b.IdempotencyKey == batch.IdempotencyKey, ct);

        if (isDuplicate)
            return Results.Conflict(new { error = "Concurrent duplicate IdempotencyKey detected. Retry the request." });

        throw;
    }

    return Results.Created($"/api/batches/{batch.BatchId}/reconciliation", new BatchIngestionResponse(
        BatchId: batch.BatchId,
        IdempotencyKey: batch.IdempotencyKey,
        Status: batch.Status,
        AcceptedEntries: entriesToAdd.Count,
        RejectedRows: rejectionsToAdd.Count,
        PostedTotal: postedTotal,
        ExpectedTotal: batch.ExpectedTotal,
        VarianceAmount: varianceAmount,
        ReconciliationStatus: reconStatusNew,
        WasIdempotentReplay: false));
});

app.MapGet("/api/batches/{id:guid}/reconciliation", async (
    Guid id,
    ReconcilerDbContext db,
    CancellationToken ct) =>
{
    var batch = await db.EmployerBatches
        .AsNoTracking()
        .Include(b => b.Entries)
        .Include(b => b.Rejections)
        .Include(b => b.ReconciliationRuns)
        .FirstOrDefaultAsync(b => b.BatchId == id, ct);

    if (batch is null)
        return Results.NotFound();

    var postedTotal = batch.Entries.Sum(e => e.EmployeeAmount + e.EmployerAmount);
    var latestRun = batch.ReconciliationRuns
        .OrderByDescending(r => r.ExecutedAt)
        .FirstOrDefault();

    var variance = latestRun?.VarianceAmount ?? (postedTotal - batch.ExpectedTotal);
    var status = latestRun?.Status
        ?? (variance == 0m && batch.Rejections.Count == 0
            ? ReconciliationStatus.Balanced
            : ReconciliationStatus.Exception);

    var rejections = batch.Rejections
        .OrderBy(r => r.RowNumber)
        .Select(r => new RejectionDto(
            r.RejectionId,
            r.RowNumber,
            r.ErrorCode,
            r.RawPayloadJson,
            r.ResolvedAt))
        .ToList();

    return Results.Ok(new ReconciliationReportResponse(
        BatchId: batch.BatchId,
        EmployerCode: batch.EmployerCode,
        PayPeriodStart: batch.PayPeriodStart,
        PayPeriodEnd: batch.PayPeriodEnd,
        BatchStatus: batch.Status,
        ExpectedTotal: batch.ExpectedTotal,
        PostedTotal: postedTotal,
        VarianceAmount: variance,
        ReconciliationStatus: status,
        LastEvaluatedAt: latestRun?.ExecutedAt,
        AcceptedEntries: batch.Entries.Count,
        Rejections: rejections));
});

app.Run();