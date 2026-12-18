using PhoneBookApp.Models;

// Перевірки не звертаються до Azure та не потребують ключів.
int count = 0;
void Check(bool condition, string name)
{
    if (!condition) throw new Exception(name);
    Console.WriteLine($"PASS: {name}"); count++;
}
foreach (string bad in new[] { "", "  ", "Іван/енко", "Іван\\енко", "Іван#енко", "Іван?енко", "Іван\u0001енко", "Іван\u007fенко", "Іван\u009fенко", new string('а', 513) })
{
    try { ContactModel.ValidateLastName(bad); throw new Exception("Invalid key accepted"); }
    catch (ArgumentException) { Check(true, "Invalid partition rejected"); }
}
ContactModel.ValidateLastName("О'Браєн-Іваненко");
Check(true, "Ukrainian name accepted");
var contact = new ContactModel { LastName = "Іваненко", FirstName = "Олена", Phones = ["+380 50 123-45-67", "044 1234567"] };
var entity = contact.ToEntity(Guid.NewGuid().ToString());
Check(entity.PartitionKey == contact.LastName, "Surname is partition key");
Check(ContactModel.FromEntity(entity).Phones.SequenceEqual(contact.Phones), "Phone list round trip");
Console.WriteLine($"Passed: {count}");
await WorkflowTests.RunAsync();
