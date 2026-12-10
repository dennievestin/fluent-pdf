using FluentPdf.Samples;

// Generates the sample documents into an "output" folder next to the project (or the given folder).
var outputFolder = args.Length > 0 ? args[0] : Path.Combine(Directory.GetCurrentDirectory(), "output");
Directory.CreateDirectory(outputFolder);

var assets = Path.Combine(AppContext.BaseDirectory, "assets");

// The invoice uses a transparent PNG logo, the report a JPEG one: both formats are supported.
InvoiceExample.Create(Path.Combine(assets, "logo.png")).Save(Path.Combine(outputFolder, "invoice.pdf"));
TransactionReportExample.Create(Path.Combine(assets, "logo.jpg")).Save(Path.Combine(outputFolder, "transactions.pdf"));
BankStatementExample.Create(Path.Combine(assets, "logo.png")).Save(Path.Combine(outputFolder, "bank-statement.pdf"));

// The price list uses an embedded TrueType font (Noto Sans) for currency symbols the built-in fonts lack.
PriceListExample.Create(Path.Combine(assets, "logo.png"), Path.Combine(assets, "fonts"))
    .Save(Path.Combine(outputFolder, "price-list.pdf"));

Console.WriteLine($"Samples written to {outputFolder}");
