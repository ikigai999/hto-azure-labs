using System.Text;
using System.Text.Json;

namespace PhoneBookApp.Models;

public class ContactModel
{
    public string LastName { get; set; } = "";
    public string FirstName { get; set; } = "";
    public string MiddleName { get; set; } = "";
    public string Address { get; set; } = "";
    public List<string> Phones { get; set; } = [];
    public string PhotoUrl { get; set; } = "";
    public string PhotoBlobName { get; set; } = "";
    public static void ValidateLastName(string name)
    {
        // Обмежуємо також розмір UTF-16 ключа до 1 КіБ.
        if (string.IsNullOrWhiteSpace(name) || Encoding.Unicode.GetByteCount(name) > 1024
            || name.Any(c => c is '/' or '\\' or '#' or '?' || c <= '\u001f' || c is >= '\u007f' and <= '\u009f'))
            throw new ArgumentException("Прізвище обов'язкове; заборонено / \\ # ?, керівні символи та надто довге значення.");
    }
    public void Validate()
    {
        ValidateLastName(LastName);
        if (string.IsNullOrWhiteSpace(FirstName)) throw new ArgumentException("Введіть ім'я.");
        if (FirstName.Length > 200 || MiddleName.Length > 200 || Address.Length > 1000)
            throw new ArgumentException("Ім'я та по батькові: до 200 символів; адреса: до 1000.");
        if (Phones.Count > 20 || Phones.Any(p => string.IsNullOrWhiteSpace(p) || p.Length > 50))
            throw new ArgumentException("Дозволено до 20 номерів, кожен від 1 до 50 символів.");
    }
    public ContactEntity ToEntity(string rowKey) => new()
    {
        PartitionKey = LastName, RowKey = rowKey, FirstName = FirstName,
        MiddleName = MiddleName, Address = Address, PhonesJson = JsonSerializer.Serialize(Phones),
        PhotoUrl = PhotoUrl, PhotoBlobName = PhotoBlobName
    };
    public static ContactModel FromEntity(ContactEntity value) => new()
    {
        LastName = value.PartitionKey, FirstName = value.FirstName, MiddleName = value.MiddleName,
        Address = value.Address, Phones = JsonSerializer.Deserialize<List<string>>(value.PhonesJson) ?? [],
        PhotoUrl = value.PhotoUrl, PhotoBlobName = value.PhotoBlobName
    };
}
