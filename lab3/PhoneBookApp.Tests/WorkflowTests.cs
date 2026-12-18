using Azure;
using Azure.Data.Tables;
using Azure.Storage.Blobs;
using PhoneBookApp.Models;
using PhoneBookApp.Services;
using System.Text.Json;

internal static class WorkflowTests
{
    private static void Check(bool value, string label)
    {
        if (!value) throw new Exception(label);
        Console.WriteLine($"PASS: {label}");
    }

    private static async Task FailAsync(Func<Task> action)
    {
        try { await action(); }
        catch (Exception ex) when (ex is InvalidOperationException or RequestFailedException or IOException) { return; }
        throw new Exception("Expected operation failure");
    }

    public static async Task RunAsync()
    {
        var table = new MemoryTable(); var photos = new MemoryPhotos();
        var book = new ContactBookService(table, photos);
        var model = new ContactModel { LastName = "Іваненко", FirstName = "Олена", Phones = ["+380501234567"] };
        await book.SaveContactAsync(model, null, [1, 2]);
        var original = (await table.GetAllContactsAsync()).Single();
        string row = original.RowKey; string oldPhoto = original.PhotoBlobName;
        Check(Guid.TryParse(row, out _) && photos.Names.Contains(oldPhoto), "Add creates Guid contact and linked photo");

        var editWithLostResponse = ContactModel.FromEntity(original); editWithLostResponse.Address = "Київ";
        table.LoseNextUpdateResponse = true;
        await FailAsync(() => book.SaveContactAsync(editWithLostResponse, original, null));
        original = (await book.RefreshContactsAsync()).Contacts.Single();
        Check(original.Address == "Київ" && !original.HasPendingOperation(), "Lost journal response recovers intended change");

        var changed = ContactModel.FromEntity(original); changed.LastName = "Петренко";
        table.FailNextDelete = true;
        await FailAsync(() => book.SaveContactAsync(changed, original, null));
        Check((await table.GetAllContactsAsync()).Count == 2 && photos.Names.Contains(oldPhoto), "Interrupted move retains data and photo");
        // Новий екземпляр імітує перезапуск програми.
        book = new ContactBookService(table, photos);
        var recovered = await book.RefreshContactsAsync();
        original = recovered.Contacts.Single();
        Check(original.PartitionKey == "Петренко" && original.RowKey == row && recovered.Pending == 0, "Move resumes after restart with original RowKey");

        var stale = MemoryTable.Copy(original);
        changed = ContactModel.FromEntity(original); changed.Address = "Львів";
        await book.SaveContactAsync(changed, original, null);
        await FailAsync(() => book.SaveContactAsync(ContactModel.FromEntity(stale), stale, null));
        original = (await table.GetAllContactsAsync()).Single();
        Check(original.Address == "Львів", "Stale ETag cannot overwrite newer data");

        photos.FailNextDelete = true;
        await FailAsync(() => book.SaveContactAsync(ContactModel.FromEntity(original), original, [3, 4]));
        original = (await table.GetAllContactsAsync()).Single();
        Check(original.PhotoBlobName != oldPhoto && photos.Names.Contains(original.PhotoBlobName)
            && photos.Names.Contains(oldPhoto) && original.OldBlobName == oldPhoto, "Replacement commits new photo before deleting old");
        recovered = await book.RefreshContactsAsync(); original = recovered.Contacts.Single();
        Check(!photos.Names.Contains(oldPhoto) && recovered.Pending == 0, "Failed old-photo cleanup resumes");

        table.FailNextDelete = true;
        await FailAsync(() => book.DeleteContactAsync(original));
        original = (await table.GetAllContactsAsync()).Single();
        Check(original.IsDeleting && photos.Names.Count == 0, "Deletion removes photo before table row");
        await book.DeleteContactAsync(original);
        Check((await table.GetAllContactsAsync()).Count == 0, "Deletion retries when photo already absent");

        await book.SaveContactAsync(model, null, [5]);
        original = (await table.GetAllContactsAsync()).Single();
        photos.FailNextDelete = true;
        await FailAsync(() => book.DeleteContactAsync(original));
        Check((await table.GetAllContactsAsync()).Count == 1 && photos.Names.Count == 1, "Photo deletion failure preserves table row");
        await book.RefreshContactsAsync();
        Check((await table.GetAllContactsAsync()).Count == 0, "Refresh completes pending deletion");

        table.LoseNextAddResponse = true;
        await FailAsync(() => book.SaveContactAsync(model, null, [6]));
        original = (await table.GetAllContactsAsync()).Single();
        Check(photos.Names.Contains(original.PhotoBlobName), "Lost add response never deletes referenced photo");

        changed = ContactModel.FromEntity(original); changed.LastName = "Коваленко";
        table.LoseNextAddResponse = true;
        await FailAsync(() => book.SaveContactAsync(changed, original, null));
        recovered = await book.RefreshContactsAsync();
        Check(recovered.Contacts.Count == 1 && recovered.Contacts[0].PartitionKey == "Коваленко", "Lost move response recovers without duplicates");

        photos.FailNextUpload = true;
        int before = photos.Names.Count;
        await FailAsync(() => book.SaveContactAsync(model, null, [7]));
        Check(photos.Names.Count == before && (await table.GetAllContactsAsync()).Count == 1, "Failed upload cleans unreferenced blob without modifying table");

        original = (await table.GetAllContactsAsync()).Single();
        changed = ContactModel.FromEntity(original); changed.LastName = "Мельник";
        table.BeforeNextAdd = async () =>
        {
            var otherClient = new ContactBookService(table, photos);
            var snapshot = await otherClient.RefreshContactsAsync();
            await otherClient.DeleteContactAsync(snapshot.Contacts.Single());
        };
        await FailAsync(() => book.SaveContactAsync(changed, original, null));
        Check((await table.GetAllContactsAsync()).Count == 0, "Stale concurrent move cannot resurrect deleted contact");

        try { using var invalid = PhotoImages.Decode([1, 2, 3]); throw new Exception("Invalid image accepted"); }
        catch (ArgumentException) { Check(true, "Invalid image rejected"); }
        using var bitmap = new System.Drawing.Bitmap(2, 2);
        byte[] png = PhotoImages.ToPng(bitmap);
        using var decoded = PhotoImages.Decode(png);
        Check(decoded.Width == 2 && decoded.Height == 2, "Image survives disposal of input stream");
    }
}

// Лише тестові двійники: застосунок завжди використовує справжні клієнти Azure.
internal sealed class MemoryTable() : ContactTableService(new TableClient("UseDevelopmentStorage=true", "Contacts"))
{
    private readonly Dictionary<(string, string), ContactEntity> rows = [];
    private int version;
    public bool FailNextDelete { get; set; }
    public bool LoseNextAddResponse { get; set; }
    public bool LoseNextUpdateResponse { get; set; }
    public Func<Task>? BeforeNextAdd { get; set; }
    public static ContactEntity Copy(ContactEntity value)
    {
        var copy = JsonSerializer.Deserialize<ContactEntity>(JsonSerializer.Serialize(value))!;
        copy.ETag = value.ETag; return copy;
    }
    public override Task<List<ContactEntity>> GetAllContactsAsync() => Task.FromResult(rows.Values.Select(Copy).ToList());
    public override Task<ContactEntity?> GetAsync(string partition, string row) => Task.FromResult(rows.TryGetValue((partition, row), out var value) ? Copy(value) : null);
    public override async Task AddContactAsync(ContactEntity value)
    {
        if (BeforeNextAdd is { } callback) { BeforeNextAdd = null; await callback(); }
        if (rows.ContainsKey((value.PartitionKey, value.RowKey))) throw new RequestFailedException(409, "Conflict");
        value.ETag = new ETag((++version).ToString()); rows.Add((value.PartitionKey, value.RowKey), Copy(value));
        if (LoseNextAddResponse) { LoseNextAddResponse = false; throw new IOException("Lost response"); }
    }
    public override Task UpdateContactAsync(ContactEntity value, ETag expected)
    {
        if (!rows.TryGetValue((value.PartitionKey, value.RowKey), out var prior)) throw new RequestFailedException(404, "Missing");
        if (expected != prior.ETag) throw new RequestFailedException(412, "Conflict");
        value.ETag = new ETag((++version).ToString()); rows[(value.PartitionKey, value.RowKey)] = Copy(value);
        if (LoseNextUpdateResponse) { LoseNextUpdateResponse = false; throw new IOException("Lost response"); }
        return Task.CompletedTask;
    }
    public override Task DeleteContactAsync(ContactEntity value)
    {
        if (FailNextDelete) { FailNextDelete = false; throw new IOException("Disconnected"); }
        if (rows.TryGetValue((value.PartitionKey, value.RowKey), out var prior))
        {
            if (value.ETag != prior.ETag) throw new RequestFailedException(412, "Conflict");
            rows.Remove((value.PartitionKey, value.RowKey));
        }
        return Task.CompletedTask;
    }
}

internal sealed class MemoryPhotos() : ContactPhotoService(new BlobContainerClient("UseDevelopmentStorage=true", "photos"))
{
    private readonly Dictionary<string, string> receipts = [];
    public override Task<bool> ConfirmMoveAsync(string operationId, string generation)
    {
        receipts.TryAdd(operationId, generation);
        return Task.FromResult(receipts[operationId] == generation);
    }
    public HashSet<string> Names { get; } = [];
    public bool FailNextDelete { get; set; }
    public bool FailNextUpload { get; set; }
    public override Task UploadPhotoAsync(string name, byte[] data)
    {
        Names.Add(name);
        if (FailNextUpload) { FailNextUpload = false; throw new IOException("Disconnected"); }
        return Task.CompletedTask;
    }
    public override Task DeletePhotoAsync(string name)
    {
        if (FailNextDelete) { FailNextDelete = false; throw new IOException("Disconnected"); }
        Names.Remove(name); return Task.CompletedTask;
    }
}
