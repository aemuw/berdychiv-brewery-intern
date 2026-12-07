using System.Globalization;
using System.Windows.Forms;

namespace PaymentJournal;

internal sealed class JournalForm : Form
{
    private static readonly CultureInfo Ukrainian = CultureInfo.GetCultureInfo("uk-UA");
    private static readonly StringComparer NameComparer = StringComparer.Create(Ukrainian, true);
    private static readonly Color Ink = Color.FromArgb(35, 45, 56);
    private static readonly Color MutedInk = Color.FromArgb(74, 87, 102);
    private static readonly Color Surface = Color.FromArgb(246, 248, 250);
    private static readonly Color GridLine = Color.FromArgb(221, 227, 234);
    private readonly JournalStore store;

    private readonly TextBox recipientCode = Input(8);
    private readonly TextBox recipientName = Input(140);
    private readonly TextBox recipientIban = Input(40);
    private readonly TextBox paymentCode = Input(8);
    private readonly TextBox paymentNumber = Input(40);
    private readonly TextBox bank = Input(80);
    private readonly TextBox purpose = Input(250);
    private readonly TextBox reference = Input(160);
    private readonly NumericUpDown amount = new()
    {
        Maximum = 999_999_999_999.99m, DecimalPlaces = 2, ThousandsSeparator = true, Dock = DockStyle.Fill
    };
    private readonly DateTimePicker paymentDate = DatePicker();
    private readonly DateTimePicker reportDate = DatePicker();
    private readonly DateTimePicker fromDate = DatePicker();
    private readonly DateTimePicker toDate = DatePicker();
    private readonly CheckBox limitDates = new() { Text = "Період", AutoSize = true, Margin = new Padding(14, 8, 4, 0) };
    private readonly ComboBox bankFilter = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 155 };
    private readonly TextBox paymentSearch = SearchInput("Номер, одержувач, призначення");
    private readonly TextBox recipientSearch = SearchInput("Назва, ЄДРПОУ або IBAN");
    private readonly TextBox match = new() { ReadOnly = true, Dock = DockStyle.Fill };
    private readonly Label status = SummaryLabel();
    private readonly Label paymentSummary = SummaryLabel();
    private readonly Label recipientSummary = SummaryLabel();
    private readonly Label reportSummary = SummaryLabel();
    private readonly DataGridView recipients = Grid();
    private readonly DataGridView payments = Grid();
    private readonly DataGridView report = Grid();
    private readonly TabControl tabs = new() { Dock = DockStyle.Fill };
    private readonly TableLayoutPanel paymentEditor;
    private readonly Button paymentEditorToggle;
    private JournalData data = new([], []);

    public JournalForm(JournalStore store)
    {
        this.store = store;
        Text = "Журнал банківських платежів";
        Font = new Font("Segoe UI", 10);
        ForeColor = Ink;
        BackColor = Surface;
        ClientSize = new Size(1190, 760);
        MinimumSize = new Size(850, 665);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(18) };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(new Label
        {
            Text = Text, AutoSize = true, Font = new Font("Segoe UI", 19, FontStyle.Bold),
            Margin = new Padding(0, 0, 0, 12)
        }, 0, 0);
        layout.Controls.Add(tabs, 0, 1);
        layout.Controls.Add(status, 0, 2);
        Controls.Add(layout);

        AddColumns(recipients, ("ЄДРПОУ", 18), ("Одержувач", 42), ("IBAN", 40));
        ConfigurePayments(payments);
        ConfigurePayments(report);

        var journalForm = FormGrid();
        AddRow(journalForm, "Дата платежу", paymentDate, "Номер платежу", paymentNumber);
        AddRow(journalForm, "Банк", bank, "ЄДРПОУ одержувача", paymentCode);
        AddWideRow(journalForm, "Одержувач та IBAN", match);
        AddWideRow(journalForm, "Призначення платежу", purpose);
        AddRow(journalForm, "Документ-підстава", reference, "Сума, грн", amount);
        var journalTools = Toolbar(ActionButton("Зареєструвати платіж", AddPayment, primary: true));
        paymentEditor = Stack(journalForm, journalTools);
        paymentEditor.Visible = false;
        paymentEditorToggle = ActionButton("Новий платіж", () => TogglePaymentEditor(!paymentEditor.Visible),
            primary: true);
        var periodTools = Toolbar(limitDates, ToolLabel("з"), fromDate, ToolLabel("по"), toDate);
        periodTools.WrapContents = false;
        periodTools.Margin = Padding.Empty;
        var journalFilter = Toolbar(ToolLabel("Пошук"), paymentSearch, ToolLabel("Банк"), bankFilter,
            periodTools, ActionButton("Скинути", ResetFilters));
        AddTab("Журнал платежів", Stack(Toolbar(paymentEditorToggle), paymentEditor,
            journalFilter, paymentSummary), payments);

        var recipientForm = FormGrid();
        AddRow(recipientForm, "ЄДРПОУ", recipientCode, "Назва одержувача", recipientName);
        AddWideRow(recipientForm, "IBAN", recipientIban);
        var recipientTools = Toolbar(ActionButton("Додати одержувача", AddRecipient, primary: true),
            ActionButton("Унести платіж для вибраного", SelectRecipient));
        AddTab("Одержувачі", Stack(SectionLabel("Новий одержувач"), recipientForm, recipientTools,
            Toolbar(ToolLabel("Пошук"), recipientSearch, ActionButton("Скинути", recipientSearch.Clear)),
            recipientSummary), recipients);

        var dateTools = Toolbar(ToolLabel("Дата реєстру"), reportDate,
            ActionButton("Попередній перегляд", () => PrintRegister(preview: true)),
            ActionButton("Друк…", () => PrintRegister(preview: false), primary: true));
        AddTab("Реєстр за датою", Stack(dateTools, reportSummary), report);

        fromDate.Value = DateTime.Today.AddDays(1 - DateTime.Today.Day);
        fromDate.Enabled = toDate.Enabled = false;
        bankFilter.Items.Add("Усі банки");
        bankFilter.SelectedIndex = 0;
        paymentSearch.TextChanged += (_, _) => RefreshPayments();
        recipientSearch.TextChanged += (_, _) => RefreshRecipients();
        bankFilter.SelectionChangeCommitted += (_, _) => RefreshPayments();
        fromDate.ValueChanged += (_, _) => RefreshPayments();
        toDate.ValueChanged += (_, _) => RefreshPayments();
        limitDates.CheckedChanged += (_, _) =>
        {
            fromDate.Enabled = toDate.Enabled = limitDates.Checked;
            RefreshPayments();
        };
        recipients.CellDoubleClick += (_, args) =>
        {
            if (args.RowIndex >= 0)
                SelectRecipient();
        };
        reportDate.ValueChanged += (_, _) => RefreshReport();
        paymentCode.TextChanged += (_, _) => RefreshMatch();
        tabs.SelectedIndexChanged += (_, _) => Run(LoadJournal, "");

        Shown += (_, _) => Run(LoadJournal, "");
    }

    private void AddRecipient() => Run(() =>
    {
        string iban = string.Concat(recipientIban.Text.Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();
        store.AddRecipient(new Recipient(recipientCode.Text.Trim(), recipientName.Text.Trim(), iban));
        recipientCode.Clear();
        recipientName.Clear();
        recipientIban.Clear();
        LoadJournal();
    }, "Одержувача додано.");

    private void AddPayment() => Run(() =>
    {
        store.AddPayment(DateOnly.FromDateTime(paymentDate.Value), paymentNumber.Text.Trim(),
            bank.Text.Trim(), paymentCode.Text.Trim(), purpose.Text.Trim(), reference.Text.Trim(), amount.Value);
        paymentNumber.Clear();
        purpose.Clear();
        reference.Clear();
        amount.Value = 0;
        LoadJournal();
    }, "Платіж зареєстровано.");

    private void SelectRecipient()
    {
        if (recipients.CurrentRow?.Cells[0].Value is not string code)
        {
            status.Text = "Виберіть одержувача в довіднику.";
            return;
        }

        tabs.SelectedIndex = 0;
        TogglePaymentEditor(true);
        paymentCode.Text = code;
        paymentNumber.Focus();
    }

    private void TogglePaymentEditor(bool open)
    {
        paymentEditor.Visible = open;
        paymentEditorToggle.Text = open ? "Згорнути форму платежу" : "Новий платіж";
        if (open)
            paymentNumber.Focus();
    }

    private void PrintRegister(bool preview) => Run(() =>
    {
        LoadJournal();
        var selected = SelectedPayments();
        if (selected.Count == 0)
            throw new ArgumentException("За вибрану дату немає платежів для друку.");
        using var document = RegisterPrinting.Create(DateOnly.FromDateTime(reportDate.Value), selected);
        if (preview)
        {
            using var dialog = new PrintPreviewDialog { Document = document, Width = 1080, Height = 780 };
            dialog.ShowDialog(this);
        }
        else
        {
            using var dialog = new PrintDialog { Document = document, UseEXDialog = true };
            if (dialog.ShowDialog(this) == DialogResult.OK)
                document.Print();
        }
    }, "");

    private void Run(Action action, string message)
    {
        try
        {
            action();
            status.Text = message;
        }
        catch (ArgumentException error)
        {
            status.Text = error.Message;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Text.Json.JsonException
                                    or System.Drawing.Printing.InvalidPrinterException)
        {
            status.Text = $"Операцію не виконано. {error.Message}";
        }
    }

    private void LoadJournal()
    {
        data = store.Read();
        var previousBank = SelectedBank();
        bankFilter.BeginUpdate();
        bankFilter.Items.Clear();
        bankFilter.Items.Add("Усі банки");
        foreach (string item in data.Payments.Select(payment => payment.Bank).Distinct(NameComparer).Order(NameComparer))
            bankFilter.Items.Add(item);
        bankFilter.SelectedIndex = 0;
        for (int index = 1; index < bankFilter.Items.Count; index++)
        {
            if (NameComparer.Equals(bankFilter.Items[index] as string, previousBank))
                bankFilter.SelectedIndex = index;
        }
        bankFilter.EndUpdate();

        RefreshRecipients();
        RefreshPayments();
        RefreshMatch();
        RefreshReport();
    }

    private void RefreshRecipients()
    {
        string[] terms = SearchTerms(recipientSearch.Text);
        recipients.Rows.Clear();
        foreach (var item in data.Recipients
                     .Where(item => Matches(terms, item.Code, item.Name, item.Iban)).OrderBy(item => item.Name, NameComparer))
            recipients.Rows.Add(item.Code, item.Name, item.Iban);
        recipientSummary.Text = $"Одержувачів: {recipients.Rows.Count} із {data.Recipients.Count}";
    }

    private void RefreshPayments()
    {
        DateOnly? from = limitDates.Checked ? DateOnly.FromDateTime(fromDate.Value) : null;
        DateOnly? to = limitDates.Checked ? DateOnly.FromDateTime(toDate.Value) : null;
        var selectedBank = SelectedBank();
        string[] terms = SearchTerms(paymentSearch.Text);
        payments.Rows.Clear();
        if (from > to)
        {
            paymentSummary.Text = "Початок періоду має бути не пізніше дати завершення.";
            return;
        }

        var selected = data.Payments.Where(item =>
                (!from.HasValue || item.Date >= from.Value) && (!to.HasValue || item.Date <= to.Value) &&
                (selectedBank is null || NameComparer.Equals(item.Bank, selectedBank)) &&
                Matches(terms, item.Number, item.Bank, item.Recipient.Code, item.Recipient.Name,
                    item.Recipient.Iban, item.Purpose, item.Reference))
            .OrderByDescending(item => item.Date).ToList();
        foreach (var item in selected)
            AddPaymentRow(payments, item);
        paymentSummary.Text = $"Платежів: {selected.Count} із {data.Payments.Count}    Сума: {FormatAmount(selected.Sum(item => item.Amount))} грн";
    }

    private string? SelectedBank() => bankFilter.SelectedIndex > 0 ? bankFilter.SelectedItem as string : null;

    private void ResetFilters()
    {
        paymentSearch.Clear();
        bankFilter.SelectedIndex = 0;
        limitDates.Checked = false;
        fromDate.Value = DateTime.Today.AddDays(1 - DateTime.Today.Day);
        toDate.Value = DateTime.Today;
        RefreshPayments();
    }

    private static string[] SearchTerms(string query) => query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    private static bool Matches(string[] terms, params string[] values) =>
        terms.All(term => values.Any(value => Ukrainian.CompareInfo.IndexOf(value, term, CompareOptions.IgnoreCase) >= 0));

    private void RefreshMatch()
    {
        string code = paymentCode.Text.Trim();
        var recipient = data.Recipients.Find(item => item.Code == code);
        match.Text = recipient is not null ? $"{recipient.Name}  ·  {recipient.Iban}"
            : JournalStore.IsRecipientCode(code) ? "Одержувача не знайдено в довіднику." : "";
    }

    private List<Payment> SelectedPayments() =>
        data.Payments.FindAll(item => item.Date == DateOnly.FromDateTime(reportDate.Value));

    private void RefreshReport()
    {
        var selected = SelectedPayments();
        report.Rows.Clear();
        foreach (var item in selected)
            AddPaymentRow(report, item);
        reportSummary.Text = $"Записів: {selected.Count}    Усього: {FormatAmount(selected.Sum(item => item.Amount))} грн";
    }

    private static string FormatAmount(decimal value) => value.ToString("N2", Ukrainian);

    private static void AddPaymentRow(DataGridView grid, Payment item) =>
        grid.Rows.Add(item.Date.ToString("dd.MM.yyyy", Ukrainian), item.Number, item.Bank,
            item.Recipient.Code, item.Recipient.Name, item.Recipient.Iban,
            item.Purpose, item.Reference, FormatAmount(item.Amount));

    private static void ConfigurePayments(DataGridView grid) =>
        AddColumns(grid, ("Дата", 13), ("№", 8), ("Банк", 12), ("ЄДРПОУ", 12),
            ("Одержувач", 22), ("IBAN", 29), ("Призначення", 24), ("Документ", 17), ("Сума, грн", 14));

    private static void AddColumns(DataGridView grid, params (string Title, float Weight)[] columns)
    {
        foreach (var (title, weight) in columns)
        {
            int width = title switch
            {
                "Дата" => 91,
                "ЄДРПОУ" => 78,
                "Одержувач" => 110,
                "Банк" => 70,
                "IBAN" => 255,
                "Сума, грн" => 88,
                "Призначення" or "Документ" => 95,
                _ => 48
            };
            var column = new DataGridViewTextBoxColumn
            {
                HeaderText = title, FillWeight = weight, MinimumWidth = width,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            if (title == "Сума, грн")
                column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            grid.Columns.Add(column);
        }
    }

    private void AddTab(string title, Control inputs, DataGridView grid)
    {
        var tab = new TabPage(title) { BackColor = Color.White, Padding = new Padding(12) };
        var layout = new TableLayoutPanel { ColumnCount = 1, RowCount = 2, Dock = DockStyle.Fill };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(inputs, 0, 0);
        layout.Controls.Add(grid, 0, 1);
        tab.Controls.Add(layout);
        tabs.TabPages.Add(tab);
    }

    private static TextBox Input(int length) => new() { Dock = DockStyle.Fill, MaxLength = length };
    private static TextBox SearchInput(string hint) => new() { Width = 240, MaxLength = 200, PlaceholderText = hint };
    private static Label ToolLabel(string text) => new() { Text = text, AutoSize = true, Margin = new Padding(4, 8, 3, 0) };
    private static Label SummaryLabel() => new()
    {
        AutoSize = true, Dock = DockStyle.Fill, ForeColor = MutedInk, Margin = new Padding(2, 4, 0, 8)
    };
    private Label SectionLabel(string text) => new()
    {
        Text = text, AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(3, 0, 0, 5)
    };
    private static DateTimePicker DatePicker() => new()
    {
        Width = 125, Format = DateTimePickerFormat.Custom, CustomFormat = "dd.MM.yyyy"
    };

    private static DataGridView Grid() => new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, MultiSelect = false, RowHeadersVisible = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        AllowUserToAddRows = false, AllowUserToDeleteRows = false,
        AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCellsExceptHeaders,
        EnableHeadersVisualStyles = false, BorderStyle = BorderStyle.FixedSingle,
        CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
        ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single,
        ColumnHeadersHeight = 34, GridColor = GridLine,
        ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = Surface, ForeColor = Ink },
        DefaultCellStyle = new DataGridViewCellStyle
        {
            WrapMode = DataGridViewTriState.True, ForeColor = Ink, Padding = new Padding(4, 3, 4, 3),
            SelectionBackColor = Color.FromArgb(221, 233, 247), SelectionForeColor = Ink
        },
        AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle { BackColor = Surface },
        BackgroundColor = Color.White
    };

    private static Button ActionButton(string label, Action action, bool primary = false)
    {
        var button = new Button
        {
            Text = label, AutoSize = true, Padding = new Padding(7, 2, 7, 2), FlatStyle = FlatStyle.Flat,
            BackColor = primary ? Color.FromArgb(38, 65, 93) : Color.White,
            ForeColor = primary ? Color.White : Ink
        };
        button.FlatAppearance.BorderColor = primary ? button.BackColor : GridLine;
        button.Click += (_, _) => action();
        return button;
    }

    private static TableLayoutPanel Stack(params Control[] items)
    {
        var panel = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, Dock = DockStyle.Fill };
        foreach (var control in items)
            panel.Controls.Add(control);
        return panel;
    }

    private static FlowLayoutPanel Toolbar(params Control[] items)
    {
        var panel = new FlowLayoutPanel
        {
            WrapContents = true, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 6, 0, 6)
        };
        panel.Controls.AddRange(items);
        return panel;
    }

    private static TableLayoutPanel FormGrid()
    {
        var panel = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 4 };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        return panel;
    }

    private static void AddRow(TableLayoutPanel panel, string first, Control a, string second, Control b)
    {
        int row = panel.RowCount++;
        AddField(panel, row, 0, first, a);
        AddField(panel, row, 2, second, b);
    }

    private static void AddWideRow(TableLayoutPanel panel, string label, Control input)
    {
        int row = panel.RowCount++;
        AddField(panel, row, 0, label, input);
        panel.SetColumnSpan(input, 3);
    }

    private static void AddField(TableLayoutPanel panel, int row, int column, string label, Control input)
    {
        panel.Controls.Add(new Label { Text = label, Anchor = AnchorStyles.Left, AutoSize = true }, column, row);
        panel.Controls.Add(input, column + 1, row);
    }
}
