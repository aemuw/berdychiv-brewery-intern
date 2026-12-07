using System.Text.Json;

namespace PaymentJournal;

internal sealed record Recipient(string Code, string Name, string Iban);
internal sealed record Payment(DateOnly Date, string Number, string Bank, Recipient Recipient,
    string Purpose, string Reference, decimal Amount);
internal sealed record JournalData(List<Recipient> Recipients, List<Payment> Payments);

internal sealed class JournalStore(string path)
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    private readonly string directory = Path.GetDirectoryName(Path.GetFullPath(path))!;

    public JournalData Read()
    {
        using var gate = Lock();
        return ReadCore();
    }

    public void AddRecipient(Recipient recipient)
    {
        using var gate = Lock();
        var data = ReadCore();
        if (!IsRecipientCode(recipient.Code) || string.IsNullOrWhiteSpace(recipient.Name) ||
            recipient.Iban.Length != 29 || !recipient.Iban.StartsWith("UA", StringComparison.Ordinal) ||
            !recipient.Iban[2..].All(char.IsAsciiDigit))
            throw new ArgumentException("Введіть восьмизначний ЄДРПОУ, назву та український IBAN (UA і 27 цифр).");

        if (data.Recipients.Any(item => item.Code == recipient.Code))
            throw new ArgumentException("Одержувач із таким ЄДРПОУ вже є в довіднику.");

        data.Recipients.Add(recipient);
        Save(data);
    }

    public void AddPayment(DateOnly date, string number, string bank, string code, string purpose,
        string reference, decimal amount)
    {
        using var gate = Lock();
        var data = ReadCore();
        var recipient = data.Recipients.Find(item => item.Code == code)
            ?? throw new ArgumentException("Одержувача з таким ЄДРПОУ немає. Спочатку додайте його до довідника.");
        if (string.IsNullOrWhiteSpace(number) || string.IsNullOrWhiteSpace(bank) ||
            string.IsNullOrWhiteSpace(purpose) || amount <= 0 || amount != decimal.Round(amount, 2))
            throw new ArgumentException("Вкажіть номер, банк, призначення та додатну суму з точністю до копійки.");

        data.Payments.Add(new Payment(date, number, bank, recipient, purpose, reference, amount));
        Save(data);
    }

    public static bool IsRecipientCode(string code) => code.Length == 8 && code.All(char.IsAsciiDigit);

    private FileStream Lock()
    {
        Directory.CreateDirectory(directory);
        return File.Open(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    private JournalData ReadCore()
    {
        if (!File.Exists(path))
            return new JournalData([], []);
        using var file = File.OpenRead(path);
        return JsonSerializer.Deserialize<JournalData>(file, Options)
            ?? throw new JsonException("Файл журналу не містить даних.");
    }

    private void Save(JournalData data)
    {
        string temporaryPath = path + ".tmp";
        using (var file = File.Create(temporaryPath))
        {
            JsonSerializer.Serialize(file, data, Options);
            file.Flush(flushToDisk: true);
        }
        File.Move(temporaryPath, path, overwrite: true);
    }
}
