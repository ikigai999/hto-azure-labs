namespace PhoneBookApp;

static class Program
{
    // Точка входу Windows Forms.
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }    
}
