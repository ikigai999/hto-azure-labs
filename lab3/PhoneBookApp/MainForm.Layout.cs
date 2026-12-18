namespace PhoneBookApp;

public partial class MainForm
{
    private readonly TextBox lastName = new() { MaxLength = 512 };
    private readonly TextBox firstName = new() { MaxLength = 200 };
    private readonly TextBox middleName = new() { MaxLength = 200 };
    private readonly TextBox address = new() { MaxLength = 1000 };
    private readonly TextBox phone = new() { MaxLength = 50 };
    private readonly ListBox phones = new() { Dock = DockStyle.Fill };
    private readonly ListBox contacts = new() { Dock = DockStyle.Fill, HorizontalScrollbar = true };
    private readonly PictureBox photo = new() { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.WhiteSmoke, BorderStyle = BorderStyle.FixedSingle };
    private readonly Label status = new() { Dock = DockStyle.Bottom, Height = 64, Padding = new Padding(10), Text = "Підключення…" };
    private readonly Panel content = new() { Dock = DockStyle.Fill, Padding = new Padding(12), AutoScroll = true };
    private readonly Button add = new() { Text = "Додати", AutoSize = true };
    private readonly Button update = new() { Text = "Оновити", AutoSize = true };
    private readonly Button delete = new() { Text = "Видалити", AutoSize = true };
    private readonly Button upload = new() { Text = "Завантажити фото", AutoSize = true };
    private readonly Button refresh = new() { Text = "Оновити список", AutoSize = true };
    private readonly Button clear = new() { Text = "Очистити", AutoSize = true };
    private readonly Button addPhone = new() { Text = "Додати номер", AutoSize = true };
    private readonly Button removePhone = new() { Text = "Видалити номер", AutoSize = true };

    private void InitializeLayout()
    {
        Text = "Телефонна книга — лабораторна №3";
        ClientSize = new Size(1080, 700);
        MinimumSize = new Size(960, 680);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 10);
        Controls.Add(content);
        Controls.Add(status);
        var columns = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1 };
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        content.Controls.Add(columns);
        var contactsGroup = new GroupBox { Text = "Усі контакти", Dock = DockStyle.Fill, Padding = new Padding(8) };
        contactsGroup.Controls.Add(contacts);
        columns.Controls.Add(contactsGroup, 0, 0);
        var editor = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 14, Padding = new Padding(8) };
        columns.Controls.Add(editor, 1, 0);
        int row = 0;
        foreach (var pair in new[] { ("Прізвище *", lastName), ("Ім'я *", firstName), ("По батькові", middleName), ("Адреса", address) })
        {
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            editor.Controls.Add(new Label { Text = pair.Item1, AutoSize = true }, 0, row++);
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            pair.Item2.Dock = DockStyle.Fill;
            editor.Controls.Add(pair.Item2, 0, row++);
        }
        editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        editor.Controls.Add(new Label { Text = "Телефонні номери (до 20)", AutoSize = true }, 0, row++);
        editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        phone.Dock = DockStyle.Fill; editor.Controls.Add(phone, 0, row++);
        editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        var phoneActions = new FlowLayoutPanel { Dock = DockStyle.Fill };
        phoneActions.Controls.AddRange([addPhone, removePhone]); editor.Controls.Add(phoneActions, 0, row++);
        editor.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); editor.Controls.Add(phones, 0, row++);
        editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(0, 8, 0, 0) };
        actions.Controls.AddRange([add, update, delete, refresh, clear]); editor.Controls.Add(actions, 0, row++);
        editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        editor.Controls.Add(new Label { Text = "* Обов'язкові поля", AutoSize = true }, 0, row);
        var photoPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(8) };
        photoPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        photoPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        photoPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        photoPanel.Controls.Add(new Label { Text = "Фотографія", AutoSize = true }, 0, 0);
        photoPanel.Controls.Add(photo, 0, 1);
        photoPanel.Controls.Add(upload, 0, 2);
        columns.Controls.Add(photoPanel, 2, 0);
    }
}
