using System.Drawing.Printing;
using System.Globalization;

namespace PaymentJournal;

internal static class RegisterPrinting
{
    private static readonly CultureInfo Ukrainian = CultureInfo.GetCultureInfo("uk-UA");

    public static PrintDocument Create(DateOnly date, IReadOnlyList<Payment> payments)
    {
        var document = new PrintDocument { DocumentName = $"Реєстр платежів {date:dd.MM.yyyy}" };
        document.DefaultPageSettings.Margins = new Margins(55, 55, 50, 50);
        int index = 0;
        int page = 0;
        document.BeginPrint += (_, _) => (index, page) = (0, 0);
        document.PrintPage += (_, args) =>
        {
            var canvas = args.Graphics!;
            var area = args.MarginBounds;
            using var title = new Font("Segoe UI", 16, FontStyle.Bold);
            using var label = new Font("Segoe UI", 10, FontStyle.Bold);
            using var text = new Font("Segoe UI", 10);
            using var rule = new Pen(Color.LightGray);
            float y = area.Top;
            canvas.DrawString($"Реєстр платежів за {date:dd.MM.yyyy}", title, Brushes.Black, area.Left, y);
            y += 38;
            page++;
            float bottom = area.Bottom - 52;

            while (index < payments.Count)
            {
                var item = payments[index];
                string header = $"№ {item.Number}   |   {item.Bank}   |   {item.Amount.ToString("N2", Ukrainian)} грн";
                string details = $"{item.Recipient.Name}  ·  ЄДРПОУ {item.Recipient.Code}\n" +
                    $"{item.Recipient.Iban}\nПризначення: {item.Purpose}";
                if (!string.IsNullOrWhiteSpace(item.Reference))
                    details += $"\nДокумент: {item.Reference}";

                float headerHeight = canvas.MeasureString(header, label, area.Width).Height;
                float detailsHeight = canvas.MeasureString(details, text, area.Width).Height;
                float height = headerHeight + detailsHeight + 14;
                if (y + height > bottom && y > area.Top + 38)
                    break;

                canvas.DrawString(header, label, Brushes.Black, new RectangleF(area.Left, y, area.Width, headerHeight + 2));
                canvas.DrawString(details, text, Brushes.Black,
                    new RectangleF(area.Left, y + headerHeight + 2, area.Width, detailsHeight + 2));
                y += height;
                canvas.DrawLine(rule, area.Left, y - 6, area.Right, y - 6);
                index++;
            }

            if (index == payments.Count)
                canvas.DrawString($"Усього: {payments.Sum(item => item.Amount).ToString("N2", Ukrainian)} грн",
                    label, Brushes.Black, area.Left, y + 4);
            canvas.DrawString($"Сторінка {page}", text, Brushes.Black, area.Left, area.Bottom - 19);
            args.HasMorePages = index < payments.Count;
        };
        return document;
    }
}
