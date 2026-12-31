using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using PayFollowAI.Models;
using PayFollowAI.Services;
using PayFollowAI.Services.Data;

namespace PayFollowAI.Controllers;

[Authorize(Roles = "Admin,User")]
public class HomeController(
    CustomerDataService customerDataService,
    InvoiceDataService invoiceDataService,
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration) : Controller
{
    public IActionResult Index()
    {
        return View();
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<IActionResult> ImportInvoices(IFormFile? file)
    {
        if (file is null)
            return BadRequest(new { message = "Select a CSV file." });

        if (file.Length == 0)
            return BadRequest(new { message = "Select a non-empty CSV file." });

        if (!file.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { message = "Only CSV files are supported." });

        using var reader = new StreamReader(file.OpenReadStream());
        try
        {
            var csvText = await reader.ReadToEndAsync();
            var rows = CsvParser.Parse(csvText);

            if (rows.Count == 0)
                return BadRequest(new { message = "The CSV file does not contain any rows." });

            var headers = CreateHeaderIndex(rows[0]);
            var missingHeaders = RequiredHeaders.Where(header => !headers.ContainsKey(header)).ToArray();
            if (missingHeaders.Length > 0)
                return BadRequest(new
                {
                    message = $"Missing required columns: {string.Join(", ", missingHeaders)}."
                });

            var (imported, duplicates, invalid, importedInvoices) =
                await ImportRows(rows.Skip(1), headers);
            return Ok(new
            {
                message = $"Imported {imported} invoice(s); skipped {duplicates} duplicate(s) and {invalid} invalid row(s).",
                imported,
                duplicates,
                invalid,
                invoices = importedInvoices
            });
        }
        catch (Exception)
        {
            return StatusCode(500, new { message = "The CSV file could not be imported." });
        }
    }

    [HttpGet]
    public async Task<IActionResult> Invoices(int page = 1)
    {
        const int pageSize = 10;
        page = Math.Max(page, 1);
        var (items, totalCount) = await invoiceDataService.GetPageAsync(page, pageSize);
        var totalPages = Math.Max((int)Math.Ceiling(totalCount / (double)pageSize), 1);

        return Ok(new
        {
            items,
            page,
            pageSize,
            totalCount,
            totalPages
        });
    }

    [HttpGet]
    public async Task<IActionResult> PriorityInvoices()
    {
        var items = await invoiceDataService.GetPriorityAsync(10);
        return Ok(items);
    }

    [HttpGet]
    public async Task<IActionResult> DashboardSummary()
    {
        var summary = await invoiceDataService.GetDashboardSummaryAsync(DateTime.Today);
        return Ok(summary);
    }

    [HttpGet]
    public async Task<IActionResult> AiInsights()
    {
        const string unavailableMessage = "AI insights are temporarily unavailable. Please try again later.";
        var endpoint = configuration["AiInsights:Endpoint"];
        if (string.IsNullOrWhiteSpace(endpoint))
            return StatusCode(503, new { message = unavailableMessage, source = "unavailable" });

        var priorities = await invoiceDataService.GetPriorityAsync(3);
        var request = new
        {
            invoiceCount = priorities.Count,
            invoices = priorities.Select(invoice => new
            {
                invoice.Number,
                invoice.CustomerName,
                invoice.Score,
                Outstanding = invoice.Amount - invoice.AmountPaid,
                DaysOverdue = Math.Max(0, (DateTime.Today - invoice.DueDate.Date).Days)
            })
        };

        try
        {
            using var client = httpClientFactory.CreateClient("AiInsights");
            using var response = await client.PostAsJsonAsync(endpoint, request);
            if (!response.IsSuccessStatusCode)
                return StatusCode(502, new { message = unavailableMessage, source = "unavailable" });

            var payload = await response.Content.ReadAsStringAsync();
            if (!TryExtractInsight(payload, out var insight))
                return Ok(new { message = unavailableMessage, source = "unavailable" });

            return Ok(new { message = insight, source = "ai" });
        }
        catch (HttpRequestException)
        {
            return StatusCode(502, new { message = unavailableMessage, source = "unavailable" });
        }
        catch (TaskCanceledException)
        {
            return StatusCode(502, new { message = unavailableMessage, source = "unavailable" });
        }
    }

    private static bool TryExtractInsight(string payload, out string insight)
    {
        insight = string.Empty;
        if (string.IsNullOrWhiteSpace(payload))
            return false;

        try
        {
            using var document = JsonDocument.Parse(payload);
            return TryExtractInsight(document.RootElement, out insight);
        }
        catch (JsonException)
        {
            insight = payload.Trim();
            return !string.IsNullOrWhiteSpace(insight);
        }
    }

    private static bool TryExtractInsight(JsonElement element, out string insight)
    {
        insight = string.Empty;

        if (element.ValueKind == JsonValueKind.String)
        {
            insight = element.GetString()?.Trim() ?? string.Empty;
            return !string.IsNullOrWhiteSpace(insight);
        }

        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                if (TryExtractInsight(item, out insight))
                    return true;
            }
            return false;
        }

        if (element.ValueKind != JsonValueKind.Object)
            return false;

        string[] summaryProperties = ["summary", "message", "insight", "recommendation", "output", "text", "result"];
        foreach (var propertyName in summaryProperties)
        {
            if (element.TryGetProperty(propertyName, out var property) &&
                TryExtractInsight(property, out insight))
                return true;
        }

        foreach (var property in element.EnumerateObject())
        {
            if (property.NameEquals("data") &&
                TryExtractInsight(property.Value, out insight))
                return true;
        }

        return false;
    }

    private static readonly string[] RequiredHeaders =
    [
        "CustomerName", "ContactName", "Email", "InvoiceNumber",
        "Amount", "AmountPaid", "DueDate"
    ];

    private async Task<(int Imported, int Duplicates, int Invalid, List<ImportedInvoiceRow> Invoices)> ImportRows(
        IEnumerable<IReadOnlyList<string>> rows,
        IReadOnlyDictionary<string, int> headers)
    {
        var imported = 0;
        var duplicates = 0;
        var invalid = 0;
        var importedInvoices = new List<ImportedInvoiceRow>();
        var seenInvoiceNumbers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in rows)
        {
            if (row.All(string.IsNullOrWhiteSpace))
                continue;

            if (!TryCreateInvoice(row, headers, out var invoice))
            {
                invalid++;
                continue;
            }

            var normalizedInvoiceNumber = invoice.Number.Trim();
            if (seenInvoiceNumbers.Contains(normalizedInvoiceNumber) ||
                await invoiceDataService.NumberExistsAsync(normalizedInvoiceNumber))
            {
                duplicates++;
                continue;
            }

            seenInvoiceNumbers.Add(normalizedInvoiceNumber);
            var customer = await FindOrCreateCustomer(row, headers);
            invoice.CustomerId = customer.Id;
            await invoiceDataService.InsertAsync(invoice);
            imported++;
            importedInvoices.Add(new ImportedInvoiceRow(
                customer.Name,
                customer.ContactName,
                customer.Email,
                invoice.Number,
                invoice.Amount,
                invoice.AmountPaid,
                invoice.DueDate));
        }

        return (imported, duplicates, invalid, importedInvoices);
    }

    private async Task<Customer> FindOrCreateCustomer(IReadOnlyList<string> row, IReadOnlyDictionary<string, int> headers)
    {
        var email = Get(row, headers, "Email");
        var customer = await customerDataService.FindByEmailAsync(email);

        if (customer is not null)
            return customer;

        customer = new Customer
        {
            Name = Get(row, headers, "CustomerName"),
            ContactName = Get(row, headers, "ContactName"),
            Email = email
        };
        return await customerDataService.InsertAsync(customer);
    }

    private static bool TryCreateInvoice(IReadOnlyList<string> row, IReadOnlyDictionary<string, int> headers, out Invoice invoice)
    {
        invoice = new Invoice();

        var requiredValues = RequiredHeaders.All(header => TryGet(row, headers, header, out _));
        if (!requiredValues ||
            !decimal.TryParse(Get(row, headers, "Amount"),
                NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture, out var amount) ||
            !decimal.TryParse(Get(row, headers, "AmountPaid"),
                NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture, out var amountPaid) ||
            !DateTime.TryParseExact(Get(row, headers, "DueDate"), "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var dueDate) ||
            amount < 0 ||
            amountPaid < 0 ||
            amountPaid > amount)
            return false;

        invoice.Number = Get(row, headers, "InvoiceNumber");
        invoice.Amount = amount;
        invoice.AmountPaid = amountPaid;
        invoice.DueDate = dueDate;
        invoice.IsDisputed = false;
        invoice.BrokenPromises = 0;
        invoice.Status = InvoiceStatusCalculator.Calculate(
            invoice,
            DateOnly.FromDateTime(DateTime.Today),
            false);
        return true;
    }

    private static Dictionary<string, int> CreateHeaderIndex(IReadOnlyList<string> headers) =>
        headers
            .Select((header, index) => (Header: header.Trim().Trim('"'), Index: index))
            .ToDictionary(item => item.Header, item => item.Index, StringComparer.OrdinalIgnoreCase);

    private static string Get(
        IReadOnlyList<string> row,
        IReadOnlyDictionary<string, int> headers,
        string header) =>
        TryGet(row, headers, header, out var value) ? value : string.Empty;

    private static bool TryGet(IReadOnlyList<string> row, IReadOnlyDictionary<string, int> headers, string header, out string value)
    {
        value = string.Empty;
        if (!headers.TryGetValue(header, out var index) ||
            index >= row.Count)
            return false;

        value = row[index].Trim();
        return !string.IsNullOrWhiteSpace(value);
    }

    private sealed record ImportedInvoiceRow(
        string CustomerName,
        string ContactName,
        string Email,
        string InvoiceNumber,
        decimal Amount,
        decimal AmountPaid,
        DateTime DueDate);

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
