namespace PaymentJournal;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BerdychivPaymentJournal", "journal.json");
        Application.Run(new JournalForm(new JournalStore(path)));
    }
}
