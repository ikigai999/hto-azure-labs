using Azure;
using Azure.Data.Tables;
using PhoneBookApp.Models;
namespace PhoneBookApp.Services;

public class ContactTableService
{
    private readonly TableClient client;
    public ContactTableService(TableClient client) => this.client = client;
    public Task InitializeAsync() => client.CreateIfNotExistsAsync();
    public virtual async Task<List<ContactEntity>> GetAllContactsAsync()
    {
        var contacts = new List<ContactEntity>();
        await foreach (var entity in client.QueryAsync<ContactEntity>()) contacts.Add(entity);
        return contacts.OrderBy(c => c.PartitionKey).ThenBy(c => c.FirstName).ToList();
    }
    public virtual async Task<ContactEntity?> GetAsync(string partition, string row)
    {
        var response = await client.GetEntityIfExistsAsync<ContactEntity>(partition, row);
        return response.HasValue ? response.Value : null;
    }
    public virtual async Task AddContactAsync(ContactEntity contact)
    {
        var response = await client.AddEntityAsync(contact);
        contact.ETag = response.Headers.ETag ?? default;
    }
    public virtual async Task UpdateContactAsync(ContactEntity contact, ETag expected)
    {
        if (expected == default || expected == ETag.All) throw new InvalidOperationException("Потрібно перечитати контакт.");
        var response = await client.UpdateEntityAsync(contact, expected, TableUpdateMode.Replace);
        contact.ETag = response.Headers.ETag ?? default;
    }
    public virtual async Task DeleteContactAsync(ContactEntity contact)
    {
        if (contact.ETag == default || contact.ETag == ETag.All) throw new InvalidOperationException("Потрібно перечитати контакт.");
        try { await client.DeleteEntityAsync(contact.PartitionKey, contact.RowKey, contact.ETag); }
        catch (RequestFailedException ex) when (ex.Status == 404) { /* Повторне видалення безпечне. */ }
    }
}
