using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
namespace PhoneBookApp.Services;

public class ContactPhotoService
{
    private readonly BlobContainerClient container;
    public ContactPhotoService(BlobContainerClient container) => this.container = container;
    public async Task InitializeAsync()
    {
        await container.CreateIfNotExistsAsync(PublicAccessType.None);
        var access = await container.GetAccessPolicyAsync();
        if (access.Value.BlobPublicAccess != PublicAccessType.None)
            throw new InvalidOperationException("Контейнер фото має бути приватним. Вимкніть анонімний доступ у Azure.");
    }
    public string GetPhotoUrl(string name) => container.GetBlobClient(name).Uri.GetLeftPart(UriPartial.Path);
    public virtual async Task UploadPhotoAsync(string name, byte[] data)
    {
        using var stream = new MemoryStream(data, writable: false);
        await container.GetBlobClient(name).UploadAsync(stream, new BlobUploadOptions
        {
            HttpHeaders = new BlobHttpHeaders { ContentType = "image/png" },
            Conditions = new BlobRequestConditions { IfNoneMatch = ETag.All }
        });
    }
    public virtual async Task DeletePhotoAsync(string name)
    {
        if (name.Length > 0) await container.GetBlobClient(name).DeleteIfExistsAsync(DeleteSnapshotsOption.IncludeSnapshots);
    }
    public virtual async Task<bool> ConfirmMoveAsync(string operationId, string generation)
    {
        // Постійна квитанція не дозволяє запізнілому запиту відновити видалений контакт.
        var receipt = container.GetBlobClient($"operations/{operationId}.txt");
        try
        {
            await receipt.UploadAsync(BinaryData.FromString(generation), new BlobUploadOptions
            {
                Conditions = new BlobRequestConditions { IfNoneMatch = ETag.All },
                HttpHeaders = new BlobHttpHeaders { ContentType = "text/plain" }
            });
            return true;
        }
        catch (RequestFailedException ex) when (ex.Status is 409 or 412)
        {
            var saved = await receipt.DownloadContentAsync();
            return saved.Value.Content.ToString() == generation;
        }
    }
    public async Task<Image> DownloadPhotoAsync(string name)
    {
        var blob = container.GetBlobClient(name);
        var properties = await blob.GetPropertiesAsync();
        if (properties.Value.ContentLength > PhotoImages.MaxBytes) throw new ArgumentException("Фото в Azure перевищує 10 МіБ.");
        using var stream = new MemoryStream();
        await blob.DownloadToAsync(stream, new BlobDownloadToOptions
        {
            Conditions = new BlobRequestConditions { IfMatch = properties.Value.ETag }
        });
        byte[] data = stream.ToArray();
        return await Task.Run(() => PhotoImages.Decode(data));
    }
}
