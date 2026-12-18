using System.Text.Json;
using Azure;
using PhoneBookApp.Models;
namespace PhoneBookApp.Services;

// Узгоджує таблицю та фото; спільної транзакції між ними немає.
public class ContactBookService(ContactTableService table, ContactPhotoService photos)
{
    public async Task SaveContactAsync(ContactModel model, ContactEntity? original, byte[]? newPhoto)
    {
        model.Validate();
        if (original?.HasPendingOperation() == true)
            throw new InvalidOperationException("Спочатку натисніть «Оновити список», щоб завершити попередню дію.");
        string row = original?.RowKey ?? Guid.NewGuid().ToString();
        string uploadedBlob = "";
        if (newPhoto is not null)
        {
            uploadedBlob = $"{row}/{Guid.NewGuid():N}.png";
            try { await photos.UploadPhotoAsync(uploadedBlob, newPhoto); }
            catch
            {
                try { await photos.DeletePhotoAsync(uploadedBlob); }
                catch { throw new InvalidOperationException($"Завантаження фото не підтверджено. Таблицю не змінено. Перевірте та видаліть невикористаний blob: {uploadedBlob}"); }
                throw new InvalidOperationException("Не вдалося завантажити фото. Таблицю не змінено; спробуйте ще раз.");
            }
            model.PhotoBlobName = uploadedBlob;
            model.PhotoUrl = photos.GetPhotoUrl(uploadedBlob);
        }
        else
        {
            model.PhotoBlobName = original?.PhotoBlobName ?? "";
            model.PhotoUrl = original?.PhotoUrl ?? "";
        }

        try
        {
            if (original is null)
            {
                var added = model.ToEntity(row);
                added.OperationId = Guid.NewGuid().ToString();
                await table.AddContactAsync(added);
            }
            else
            {
                // Не змінюємо об'єкт, який ще показує форма.
                var locked = ContactModel.FromEntity(original).ToEntity(row);
                locked.OperationId = Guid.NewGuid().ToString();
                locked.PendingChangeJson = JsonSerializer.Serialize(model);
                await table.UpdateContactAsync(locked, original.ETag);
                await ResumeOperationAsync(locked.PartitionKey, row);
            }
        }
        catch (Exception ex)
        {
            // Після втрати відповіді не можна вважати запис невдалим і видаляти нове фото.
            string hint = uploadedBlob.Length == 0 ? "" : $" Нове фото: {uploadedBlob}. Якщо воно не пов'язане із записом або PendingChangeJson, його можна видалити через Storage Explorer.";
            throw new InvalidOperationException("Збереження не завершено або відповідь втрачено. Натисніть «Оновити список» перед наступними змінами. "
                + (ex is RequestFailedException { Status: 412 } ? "Контакт змінено іншим користувачем. " : "") + hint);
        }
    }

    public async Task DeleteContactAsync(ContactEntity original)
    {
        var current = await table.GetAsync(original.PartitionKey, original.RowKey);
        if (current is null) return;
        if (current.IsDeleting)
        {
            await ResumeOperationAsync(current.PartitionKey, current.RowKey);
            return;
        }
        if (current.HasPendingOperation()) throw new InvalidOperationException("Спочатку завершіть попередню дію кнопкою «Оновити список».");
        if (current.ETag != original.ETag) throw new RequestFailedException(412, "Conflict");
        current.IsDeleting = true;
        await table.UpdateContactAsync(current, original.ETag);
        await ResumeOperationAsync(current.PartitionKey, current.RowKey);
    }

    public async Task ResumeOperationAsync(string partition, string row)
    {
        var current = await table.GetAsync(partition, row);
        if (current is null) return;
        if (current.IsDeleting)
        {
            // За методичкою: спочатку blob, потім запис. Відсутній blob не є помилкою.
            await photos.DeletePhotoAsync(current.PhotoBlobName);
            await table.DeleteContactAsync(current);
            return;
        }
        if (current.PendingChangeJson.Length > 0)
        {
            var model = JsonSerializer.Deserialize<ContactModel>(current.PendingChangeJson)
                ?? throw new InvalidOperationException("Не вдалося прочитати незавершену зміну.");
            model.Validate();
            var target = model.ToEntity(row);
            target.OperationId = current.OperationId;
            target.OldBlobName = current.PhotoBlobName != target.PhotoBlobName ? current.PhotoBlobName : "";
            if (target.PartitionKey == current.PartitionKey)
                await table.UpdateContactAsync(target, current.ETag);
            else
            {
                target.PreviousPartitionKey = current.PartitionKey;
                target.MoveGeneration = Guid.NewGuid().ToString();
                var existing = await table.GetAsync(target.PartitionKey, row);
                if (existing is null)
                {
                    try { await table.AddContactAsync(target); }
                    catch (RequestFailedException ex) when (ex.Status == 409)
                    {
                        existing = await table.GetAsync(target.PartitionKey, row);
                        if (existing?.OperationId != current.OperationId) throw;
                    }
                }
                else if (existing.OperationId != current.OperationId)
                    throw new InvalidOperationException("У цільовій партиції вже є інший запис із цим RowKey. Дані збережено; потрібна перевірка в Storage Explorer.");
            }
            await FinishTargetAsync(target.PartitionKey, row);
            return;
        }
        await FinishTargetAsync(partition, row);
    }

    private async Task FinishTargetAsync(string partition, string row)
    {
        var target = await table.GetAsync(partition, row);
        if (target is null) return;
        if (target.PreviousPartitionKey.Length > 0)
        {
            if (!await photos.ConfirmMoveAsync(target.OperationId, target.MoveGeneration))
            {
                // Цю операцію вже завершувала інша версія запису.
                await table.DeleteContactAsync(target);
                throw new InvalidOperationException("Застарілу спробу перенесення відхилено. Оновіть список.");
            }
            var source = await table.GetAsync(target.PreviousPartitionKey, row);
            if (source is not null)
            {
                if (source.OperationId != target.OperationId || source.PendingChangeJson.Length == 0)
                    throw new InvalidOperationException("Перенесення потребує перевірки: вихідний запис змінився.");
                await table.DeleteContactAsync(source);
            }
            target.PreviousPartitionKey = "";
            await table.UpdateContactAsync(target, target.ETag);
        }
        if (target.OldBlobName.Length > 0)
        {
            await photos.DeletePhotoAsync(target.OldBlobName);
            target.OldBlobName = "";
            await table.UpdateContactAsync(target, target.ETag);
        }
    }

    public async Task<(List<ContactEntity> Contacts, int Pending)> RefreshContactsAsync()
    {
        var contacts = await table.GetAllContactsAsync();
        foreach (var contact in contacts.Where(c => c.HasPendingOperation()))
        {
            try { await ResumeOperationAsync(contact.PartitionKey, contact.RowKey); }
            catch { /* Залишаємо позначку для наступної спроби. */ }
        }
        contacts = await table.GetAllContactsAsync();
        return (contacts, contacts.Count(c => c.HasPendingOperation()));
    }
}
