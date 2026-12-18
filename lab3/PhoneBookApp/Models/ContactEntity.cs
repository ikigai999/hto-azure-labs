using Azure;
using Azure.Data.Tables;

namespace PhoneBookApp.Models;

public class ContactEntity : ITableEntity
{
    public string PartitionKey { get; set; } = "";
    public string RowKey { get; set; } = "";
    public DateTimeOffset? Timestamp { get; set; }
    public ETag ETag { get; set; }
    public string FirstName { get; set; } = "";
    public string MiddleName { get; set; } = "";
    public string Address { get; set; } = "";
    public string PhonesJson { get; set; } = "[]";
    public string PhotoUrl { get; set; } = "";
    public string PhotoBlobName { get; set; } = "";
    // Службові поля дозволяють продовжити дію після розриву зв'язку.
    public string OperationId { get; set; } = "";
    public string MoveGeneration { get; set; } = "";
    public string PendingChangeJson { get; set; } = "";
    public string PreviousPartitionKey { get; set; } = "";
    public string OldBlobName { get; set; } = "";
    public bool IsDeleting { get; set; }
    public bool HasPendingOperation() => IsDeleting || PendingChangeJson.Length > 0
        || PreviousPartitionKey.Length > 0 || OldBlobName.Length > 0;
    public override string ToString() => $"{PartitionKey} {FirstName} {MiddleName}".Trim()
        + (HasPendingOperation() ? " [незавершена дія]" : "");
}
