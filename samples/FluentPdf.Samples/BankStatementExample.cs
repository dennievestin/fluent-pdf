using System.Globalization;

namespace FluentPdf.Samples;

/// <summary>A bank statement with eight columns, spanning three pages.</summary>
public static class BankStatementExample
{
    private static readonly CultureInfo Swedish = CultureInfo.GetCultureInfo("sv-SE");
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-GB");

    /// <summary>The number of transactions that fills three landscape A4 pages.</summary>
    public const int TransactionCount = 62;

    public static PdfDocument Create(string logoPath)
    {
        var openingBalance = 412_350.00m;
        var transactions = CreateTransactions(TransactionCount, openingBalance);
        var label = TextStyle.Default.FontSize(8).FontColor(Color.Gray);

        return PdfDocument.Create()
            .Size(PageSize.A4.Landscape())
            .Margins(Unit.Mm(12))
            .DefaultTextStyle(s => s.FontSize(9))
            .Metadata(m => m.Title("Account statement").Subject("Transactions October – December 2026"))
            .Header(header => header
                .Logo(logoPath, maxWidth: 120, maxHeight: 40)
                .Content(c => c
                    .Text("Account statement", s => s.FontSize(16).Bold().AlignRight())
                    .Text("Business account 8327-9 123 456 789-0 · 1 October – 31 December 2026",
                        s => s.FontColor(Color.Gray).AlignRight())))
            .Footer(footer => footer.PageNumber("Page {page} of {pages}", s => s.FontSize(8).FontColor(Color.Gray)))
            .Content(content => content
                // Invisible columns spread the account details evenly across the first page.
                .Columns(columns => columns
                    .Column(c => c
                        .Text("BANK", label)
                        .Text("Redwood Bank", s => s.Bold())
                        .Text("1 Main Street\n111 22 Stockholm\nSweden"))
                    .Column(c => c
                        .Text("ACCOUNT HOLDER", label)
                        .Text("Northbridge Logistics Ltd", s => s.Bold())
                        .Text("5 Harbour Street\n411 10 Gothenburg\nSweden"))
                    .Column(c => c
                        .Text("ACCOUNT NUMBER", label.AlignRight())
                        .Text("8327-9 123 456 789-0", s => s.AlignRight())
                        .Spacing(4)
                        .Text("PERIOD", label.AlignRight())
                        .Text("2026-10-01 – 2026-12-31", s => s.AlignRight()))
                    .Column(c => c
                        .Text("OPENING BALANCE", label.AlignRight())
                        .Text($"{Money(openingBalance)} kr", s => s.AlignRight())
                        .Spacing(4)
                        .Text("CLOSING BALANCE", label.AlignRight())
                        .Text($"{Money(transactions[^1].Balance)} kr", s => s.Bold().AlignRight())))
                .Spacing(16)
                .Table(transactions, table => table
                    .Column("Date", t => Date(t.Date), c => c.Width(62))
                    .Column("Value date", t => Date(t.ValueDate), c => c.Width(68))
                    .Column("Booking date", t => Date(t.BookingDate), c => c.Width(72))
                    .Column("Type", t => t.Type, c => c.Width(92))
                    .Column("Recipient", t => t.Recipient, c => c.RelativeWidth(1))
                    .Column("Reference", t => t.Reference, c => c.Width(110))
                    .Column("Amount", t => Money(t.Amount), c => c.Width(78).AlignRight())
                    .Column("Balance", t => Money(t.Balance), c => c.Width(84).AlignRight())
                    .HeaderBackground(Color.FromHex("#184D32"))
                    .HeaderStyle(s => s.Bold().FontColor(Color.White))
                    .StripedRows()
                    .SummaryRow(null, null, null, null, "Closing balance", null, null, Money(transactions[^1].Balance))));
    }

    private static string Date(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Money(decimal amount) => amount.ToString("N2", Swedish);

    private sealed record BankTransaction(
        DateOnly Date,
        DateOnly ValueDate,
        DateOnly BookingDate,
        string Type,
        string Recipient,
        string Reference,
        decimal Amount,
        decimal Balance);

    // Payments that happen once a month, on the same day: (day, type, recipient, amount).
    private static readonly (int Day, string Type, string Recipient, decimal Amount)[] MonthlyPayments =
    [
        (5, "Tax payment", "Tax authority", -18_600.00m),
        (15, "Direct debit", "Safeguard Insurance", -2_450.00m),
        (20, "Direct debit", "Northwind Telecom", -1_890.00m),
        (25, "Payroll", "Salary payments", -86_400.00m),
        (26, "Transfer", "Reserve account", -15_000.00m),
        (27, "Direct debit", "City Energy", -3_874.50m),
        (28, "Bank transfer", "Parkside Properties", -24_850.00m),
    ];

    // Everyday transactions with a random amount up to the given maximum: positive amounts are
    // customer payments coming in, negative amounts are payments going out.
    private static readonly (string Type, string Recipient, decimal MaxAmount)[] EverydayPayments =
    [
        ("Incoming payment", "Alder Retail Group", 60_000m),
        ("Incoming payment", "Birchwood Consulting", 45_000m),
        ("Incoming payment", "Summit Freight Ltd", 38_000m),
        ("Supplier payment", "Granite Print & Design", -6_500m),
        ("Supplier payment", "Lakeside Cleaning Services", -2_800m),
        ("Card purchase", "Metro Office Supplies", -2_400m),
        ("Card purchase", "Coastline Rail", -1_450m),
        ("Card purchase", "Harbour Hotel", -3_200m),
        ("Card purchase", "Cloudline Software", -1_990m),
    ];

    private static List<BankTransaction> CreateTransactions(int count, decimal openingBalance)
    {
        var random = new Random(2026);
        var firstDay = new DateOnly(2026, 10, 1);
        var entries = new List<(DateOnly Date, string Type, string Recipient, decimal Amount)>(count);

        for (var month = 0; month < 3; month++)
        {
            foreach (var payment in MonthlyPayments)
            {
                entries.Add((firstDay.AddMonths(month).AddDays(payment.Day - 1), payment.Type, payment.Recipient, payment.Amount));
            }
        }

        // Fill the rest with everyday payments spread over the quarter (up to 29 December, so card
        // purchases are still booked within the period).
        while (entries.Count < count)
        {
            var payee = EverydayPayments[random.Next(EverydayPayments.Length)];
            var size = Math.Round((decimal)random.NextDouble() * Math.Abs(payee.MaxAmount) + 25m, 2);
            var amount = Math.Sign(payee.MaxAmount) * size;
            entries.Add((firstDay.AddDays(random.Next(0, 90)), payee.Type, payee.Recipient, amount));
        }

        var balance = openingBalance;
        var result = new List<BankTransaction>(count);

        foreach (var (date, type, recipient, amount) in entries.OrderBy(entry => entry.Date))
        {
            var reference = type switch
            {
                "Card purchase" => $"Card ****4821 {date:MMdd}",
                "Incoming payment" => $"Invoice 2026-{random.Next(100, 999)}",
                "Payroll" => $"Salaries {date.ToString("MMMM", English)}",
                "Tax payment" => "Tax account",
                "Transfer" => "Monthly reserve",
                _ => $"Ref {random.Next(10_000_000, 99_999_999)}",
            };

            // Card purchases are booked a day or two later; everything else is booked on the same day.
            var bookingDate = type == "Card purchase" ? date.AddDays(random.Next(1, 3)) : date;
            balance += amount;
            result.Add(new BankTransaction(date, bookingDate, bookingDate, type, recipient, reference, amount, balance));
        }

        return result;
    }
}
