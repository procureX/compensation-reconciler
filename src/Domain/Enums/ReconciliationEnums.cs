namespace CompensationReconciler.Domain.Enums;

public enum BatchStatus
{
    Pending = 0,
    Reconciled = 1,
    Exception = 2
}

public enum ReconciliationStatus
{
    Balanced = 0,
    Exception = 1
}
