namespace PersonalFinance.API.Models.Enums;

/// <summary>
/// The type decides the direction; amounts are always positive.
/// Income and TransferIn add to an account, Expense and TransferOut subtract.
/// </summary>
public enum TransactionType
{
    Income,
    Expense,
    TransferOut,
    TransferIn
}
