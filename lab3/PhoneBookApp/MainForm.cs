using Azure;
using Azure.Data.Tables;
using Azure.Storage.Blobs;
using PhoneBookApp.Models;
using PhoneBookApp.Services;
namespace PhoneBookApp;

public partial class MainForm : Form
{
    private ContactBookService? book;
    private ContactPhotoService? photoService;
    private ContactEntity? selected;
    private byte[]? pendingPhoto;
    private bool busy;
    private bool binding;
    private bool refreshRequired;

    public MainForm()
    {
        InitializeLayout();
        Shown += async (_, _) => await RunAsync(RefreshContactListAsync);
        refresh.Click += async (_, _) => await RunAsync(RefreshContactListAsync);
        add.Click += async (_, _) => await RunAsync(() => SaveAsync(false));
        update.Click += async (_, _) => await RunAsync(() => SaveAsync(true));
        delete.Click += async (_, _) => await RunAsync(DeleteAsync);
        upload.Click += async (_, _) => await RunAsync(ChoosePhotoAsync);
        clear.Click += (_, _) => ClearEditor();
        addPhone.Click += async (_, _) => await RunAsync(() =>
        {
            string number = phone.Text.Trim();
            if (number.Length == 0) throw new ArgumentException("Введіть номер телефону.");
            if (phones.Items.Count >= 20) throw new ArgumentException("Дозволено до 20 номерів.");
            if (!phones.Items.Contains(number)) phones.Items.Add(number);
            phone.Clear(); return Task.CompletedTask;
        });
        removePhone.Click += (_, _) => { if (phones.SelectedIndex >= 0) phones.Items.RemoveAt(phones.SelectedIndex); };
        contacts.SelectedIndexChanged += async (_, _) =>
        {
            if (!binding) await RunAsync(SelectContactAsync);
        };
        FormClosing += (_, e) => { if (busy) { e.Cancel = true; status.Text = "Зачекайте завершення операції перед закриттям."; } };
        FormClosed += (_, _) => SetPhoto(null);
        SetButtons();
    }

    private async Task EnsureConnectionAsync()
    {
        if (book is not null) return;
        var settings = StorageSettings.Load();
        ContactTableService table;
        ContactPhotoService blobs;
        try
        {
            var tableOptions = new TableClientOptions();
            tableOptions.Retry.MaxRetries = 0;
            tableOptions.Retry.NetworkTimeout = TimeSpan.FromSeconds(20);
            var blobOptions = new BlobClientOptions();
            blobOptions.Retry.MaxRetries = 1;
            blobOptions.Retry.NetworkTimeout = TimeSpan.FromSeconds(20);
            table = new(new TableClient(settings.ConnectionString, settings.TableName, tableOptions));
            blobs = new(new BlobContainerClient(settings.ConnectionString, settings.ContainerName, blobOptions));
        }
        catch { throw new ArgumentException("Некоректний connection string. Перевірте конфігурацію Azure."); }
        await table.InitializeAsync();
        await blobs.InitializeAsync();
        photoService = blobs;
        book = new ContactBookService(table, blobs);
    }

    private async Task RefreshContactListAsync()
    {
        await EnsureConnectionAsync();
        var result = await book!.RefreshContactsAsync();
        binding = true;
        try { contacts.DataSource = result.Contacts; contacts.SelectedIndex = -1; }
        finally { binding = false; }
        ClearEditor();
        refreshRequired = false;
        status.Text = result.Pending == 0 ? $"Контактів: {result.Contacts.Count}." : $"Незавершених дій: {result.Pending}. Перевірте доступ до Azure та натисніть «Оновити список» повторно.";
    }

    private async Task SelectContactAsync()
    {
        selected = contacts.SelectedItem as ContactEntity;
        pendingPhoto = null;
        SetPhoto(null);
        if (selected is null) return;
        var model = ContactModel.FromEntity(selected);
        lastName.Text = model.LastName; firstName.Text = model.FirstName;
        middleName.Text = model.MiddleName; address.Text = model.Address;
        phones.Items.Clear(); phones.Items.AddRange(model.Phones.Cast<object>().ToArray()); phone.Clear();
        status.Text = selected.HasPendingOperation() ? "Контакт має незавершену дію. Натисніть «Оновити список»." : "Контакт вибрано.";
        if (selected.PhotoBlobName.Length > 0)
        {
            try { SetPhoto(await photoService!.DownloadPhotoAsync(selected.PhotoBlobName)); }
            catch (RequestFailedException ex) when (ex.Status == 404) { status.Text = "Дані завантажено, але фото відсутнє. Можна вибрати нове або повторити незавершене видалення."; }
        }
    }

    private async Task ChoosePhotoAsync()
    {
        using var dialog = new OpenFileDialog { Title = "Оберіть фотографію", Filter = "Зображення|*.jpg;*.jpeg;*.png;*.bmp", CheckFileExists = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        if (new FileInfo(dialog.FileName).Length > PhotoImages.MaxBytes) throw new ArgumentException("Оберіть файл до 10 МіБ.");
        byte[] bytes = await File.ReadAllBytesAsync(dialog.FileName);
        var prepared = await Task.Run(() =>
        {
            using var image = PhotoImages.Decode(bytes);
            var normalized = PhotoImages.ToPng(image);
            return (Preview: new Bitmap(image), Data: normalized);
        });
        SetPhoto(prepared.Preview); pendingPhoto = prepared.Data;
        status.Text = "Попередній перегляд. Фото збережеться після «Додати» або «Оновити».";
    }

    private async Task SaveAsync(bool edit)
    {
        if (edit && selected is null) throw new ArgumentException("Оберіть контакт зі списку.");
        if (!edit && selected is not null) throw new ArgumentException("Для нового контакту натисніть «Очистити». Для вибраного — «Оновити».");
        var model = new ContactModel { LastName = lastName.Text.Trim(), FirstName = firstName.Text.Trim(),
            MiddleName = middleName.Text.Trim(), Address = address.Text.Trim(), Phones = phones.Items.Cast<string>().ToList() };
        model.Validate();
        await EnsureConnectionAsync();
        refreshRequired = true;
        await book!.SaveContactAsync(model, edit ? selected : null, pendingPhoto);
        await RefreshContactListAsync();
        status.Text = "Контакт збережено.";
    }

    private async Task DeleteAsync()
    {
        if (selected is null) throw new ArgumentException("Оберіть контакт зі списку.");
        if (MessageBox.Show(this, "Видалити вибраний контакт і його фото?", "Підтвердження", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        refreshRequired = true;
        await book!.DeleteContactAsync(selected);
        await RefreshContactListAsync();
        status.Text = "Контакт і фото видалено.";
    }

    private void ClearEditor()
    {
        binding = true; contacts.SelectedIndex = -1; binding = false;
        selected = null; pendingPhoto = null;
        lastName.Clear(); firstName.Clear(); middleName.Clear(); address.Clear(); phone.Clear(); phones.Items.Clear();
        SetPhoto(null); SetButtons();
    }

    private void SetPhoto(Image? image)
    {
        var old = photo.Image; photo.Image = image; old?.Dispose();
    }

    private void SetButtons()
    {
        content.Enabled = !busy;
        add.Enabled = !refreshRequired && selected is null;
        update.Enabled = !refreshRequired && selected is not null && !selected.HasPendingOperation();
        delete.Enabled = !refreshRequired && selected is not null && (!selected.HasPendingOperation() || selected.IsDeleting);
    }

    private async Task RunAsync(Func<Task> action)
    {
        if (busy) return;
        busy = true; SetButtons(); UseWaitCursor = true;
        try { await action(); }
        catch (Exception ex)
        {
            // Сирі повідомлення SDK можуть містити адресу запиту, тому їх не показуємо.
            string message = ex switch
            {
                RequestFailedException { Status: 412 } => "Контакт змінено іншим користувачем. Натисніть «Оновити список» та повторіть редагування.",
                RequestFailedException azure => $"Помилка Azure (HTTP {azure.Status}). Перевірте підключення, права та мережу. Натисніть «Оновити список» для повтору незавершеної дії.",
                ArgumentException or InvalidOperationException => ex.Message,
                IOException or UnauthorizedAccessException => "Не вдалося прочитати файл. Перевірте шлях і доступ.",
                _ => "Операцію не завершено. Перевірте мережу та натисніть «Оновити список»."
            };
            status.Text = message;
            MessageBox.Show(this, message, "Телефонна книга", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally { busy = false; UseWaitCursor = false; SetButtons(); }
    }
}
