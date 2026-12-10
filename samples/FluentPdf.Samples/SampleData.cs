namespace FluentPdf.Samples;

public sealed record InvoiceLine(int Position, string Description, int Quantity, decimal UnitPrice)
{
    public decimal Amount => Quantity * UnitPrice;
}

public sealed record Invoice(
    string Number,
    DateOnly Date,
    DateOnly DueDate,
    string Customer,
    string CustomerAddress,
    IReadOnlyList<InvoiceLine> Lines)
{
    public decimal Subtotal => Lines.Sum(line => line.Amount);

    public decimal Vat => Math.Round(Subtotal * 0.25m, 2);

    public decimal Total => Subtotal + Vat;
}

public sealed record Transaction(DateOnly Date, string Reference, string Description, string Category, decimal Amount, decimal Balance);

/// <summary>Deterministic fake data for the samples.</summary>
public static class SampleData
{
    private static readonly string[] Products =
    {
        "Consulting hours – backend development",
        "Workshop: domain-driven design (full day, including lunch and printed course material for all participants)",
        "Licence: Airflow Monitor Pro, 12 months",
        "Support agreement – Gold",
        "Meeting catering: coffee and pastries",
        "Hosting, Europe region (Gothenburg)",
        "Code review",
    };

    private static readonly string[] Categories = { "Office supplies", "Customer payment", "Facilities", "Travel", "Software", "Utilities" };

    public static Invoice CreateInvoice()
    {
        var random = new Random(42);
        var lines = Enumerable.Range(1, 38)
            .Select(i => new InvoiceLine(
                i,
                Products[random.Next(Products.Length)],
                random.Next(1, 12),
                random.Next(50, 2500) + 0.5m))
            .ToList();

        return new Invoice(
            "2026-0142",
            new DateOnly(2026, 12, 9),
            new DateOnly(2027, 1, 8),
            "Northbridge Logistics Ltd",
            "5 Harbour Street\n411 10 Gothenburg\nSweden",
            lines);
    }

    public static IReadOnlyList<Transaction> CreateTransactions(int count)
    {
        var random = new Random(7);
        var balance = 10_000m;
        var date = new DateOnly(2026, 1, 1);
        var result = new List<Transaction>();

        for (var i = 0; i < count; i++)
        {
            date = date.AddDays(random.Next(0, 2));
            var category = Categories[random.Next(Categories.Length)];
            var amount = category == "Customer payment" ? 32_500m : -Math.Round((decimal)(random.NextDouble() * 900) + 10, 2);
            balance += amount;
            result.Add(new Transaction(date, $"TX{100_000 + i}", Describe(category, i), category, amount, balance));
        }

        return result;
    }

    private static string Describe(string category, int index) => category switch
    {
        "Customer payment" => $"Payment received, invoice 2026-{index + 100:D4}",
        "Office supplies" => "Office supplies order",
        "Facilities" => "Facility services",
        "Travel" => "Business travel",
        "Software" => "Software subscription",
        _ => "Electricity and water",
    };
}
