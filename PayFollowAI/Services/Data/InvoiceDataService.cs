using Microsoft.EntityFrameworkCore;
using PayFollowAI.Data;
using PayFollowAI.Models;
using PayFollowAI.Services;

namespace PayFollowAI.Services.Data;

public class InvoiceDataService(PayFollowAIDbContext dbContext)
{
    public async Task RefreshStatusesAsync(DateOnly today)
    {
        var invoices = await dbContext.Invoices.ToListAsync();
        var openPromiseInvoiceIds = await dbContext.Promises
            .Where(promise => promise.ConfirmedAt != null &&
                promise.PromisedDate.Date >= today.ToDateTime(TimeOnly.MinValue))
            .Select(promise => promise.InvoiceId)
            .Distinct()
            .ToHashSetAsync();

        foreach (var invoice in invoices)
        {
            var status = InvoiceStatusCalculator.Calculate(
                invoice,
                today,
                openPromiseInvoiceIds.Contains(invoice.Id));

            if (invoice.Status != status)
                invoice.Status = status;
        }

        await dbContext.SaveChangesAsync();
    }

    public async Task<DashboardSummary> GetDashboardSummaryAsync(DateTime today)
    {
        await RefreshStatusesAsync(DateOnly.FromDateTime(today));
        var invoices = await dbContext.Invoices
            .Where(invoice => invoice.AmountPaid < invoice.Amount)
            .Select(invoice => new
            {
                invoice.Amount,
                invoice.AmountPaid,
                invoice.DueDate,
                invoice.Status
            })
            .ToListAsync();

        var outstanding = invoices.Sum(invoice => invoice.Amount - invoice.AmountPaid);
        var overdueInvoices = invoices
            .Where(invoice => invoice.DueDate.Date < today.Date)
            .ToList();
        var overdue = overdueInvoices.Sum(invoice => invoice.Amount - invoice.AmountPaid);
        var readyToChaseInvoices = overdueInvoices
            .Where(invoice => invoice.Status is "Friendly" or "Firm" or "Final notice")
            .ToList();
        var readyToChase = readyToChaseInvoices
            .Sum(invoice => invoice.Amount - invoice.AmountPaid);

        return new DashboardSummary(
            outstanding,
            invoices.Count,
            overdue,
            overdueInvoices.Count,
            readyToChase,
            readyToChaseInvoices.Count,
            overdueInvoices
                .Where(invoice => (today.Date - invoice.DueDate.Date).Days is >= 1 and <= 15)
                .Sum(invoice => invoice.Amount - invoice.AmountPaid),
            overdueInvoices
                .Where(invoice => (today.Date - invoice.DueDate.Date).Days is >= 16 and <= 45)
                .Sum(invoice => invoice.Amount - invoice.AmountPaid),
            overdueInvoices
                .Where(invoice => (today.Date - invoice.DueDate.Date).Days >= 46)
                .Sum(invoice => invoice.Amount - invoice.AmountPaid));
    }

    public async Task<(IReadOnlyList<InvoiceListItem> Items, int TotalCount)> GetPageAsync(int page, int pageSize)
    {
        await RefreshStatusesAsync(DateOnly.FromDateTime(DateTime.Today));
        var joinedQuery = dbContext.Invoices
            .Join(
                dbContext.Customers,
                invoice => invoice.CustomerId,
                customer => customer.Id,
                (invoice, customer) => new { Invoice = invoice, Customer = customer });

        var totalCount = await joinedQuery.CountAsync();
        var items = await joinedQuery
            .OrderByDescending(item => item.Invoice.DueDate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(item => new InvoiceListItem(
                item.Invoice.Number,
                item.Customer.Name,
                item.Customer.ContactName,
                item.Customer.Email,
                item.Invoice.Amount,
                item.Invoice.AmountPaid,
                item.Invoice.DueDate,
                item.Invoice.Status,
                0))
            .ToListAsync();

        return (items, totalCount);
    }

    public async Task<IReadOnlyList<InvoiceListItem>> GetPriorityAsync(int count)
    {
        await RefreshStatusesAsync(DateOnly.FromDateTime(DateTime.Today));
        var query = dbContext.Invoices
            .Join(
                dbContext.Customers,
                invoice => invoice.CustomerId,
                customer => customer.Id,
                (invoice, customer) => new { Invoice = invoice, Customer = customer })
            .Where(item => item.Invoice.AmountPaid < item.Invoice.Amount)
            .Select(item => new
            {
                item.Invoice,
                item.Customer
            });

        var invoices = await query.ToListAsync();
        var largestOverdue = invoices
            .Select(item => item.Invoice.Amount - item.Invoice.AmountPaid)
            .DefaultIfEmpty(0)
            .Max();
        var today = DateOnly.FromDateTime(DateTime.Today);

        return invoices
            .Select(item => new
            {
                Item = item,
                Score = CalculateScore(item.Invoice, largestOverdue, today)
            })
            .OrderByDescending(item => item.Score)
            .Take(count)
            .Select(item => new InvoiceListItem(
                item.Item.Invoice.Number,
                item.Item.Customer.Name,
                item.Item.Customer.ContactName,
                item.Item.Customer.Email,
                item.Item.Invoice.Amount,
                item.Item.Invoice.AmountPaid,
                item.Item.Invoice.DueDate,
                item.Item.Invoice.Status,
                item.Score))
            .ToList();
    }

    private static int CalculateScore(Invoice invoice, decimal largestOverdue, DateOnly today)
    {
        var balance = invoice.Amount - invoice.AmountPaid;
        var dueDate = DateOnly.FromDateTime(invoice.DueDate);
        var days = Math.Max(0, today.DayNumber - dueDate.DayNumber);
        var contactDays = invoice.DaysSinceContact;
        var contactFactor = contactDays is int value
            ? Math.Min(value, 14) / 14.0 * 10
            : 10;

        var largestOverdueValue = largestOverdue > 0 ? largestOverdue : 1;
        var score =
            Math.Min(days, 60) / 60.0 * 40
            + (double)(balance / largestOverdueValue) * 30
            + Math.Min(invoice.BrokenPromises, 2) * 10
            + contactFactor;

        return (int)Math.Round(score);
    }

    public Task<bool> NumberExistsAsync(string number)
    {
        var normalizedNumber = number.Trim();
        return dbContext.Invoices.AnyAsync(invoice => invoice.Number == normalizedNumber);
    }

    public async Task<Invoice> InsertAsync(Invoice invoice)
    {
        dbContext.Invoices.Add(invoice);
        await dbContext.SaveChangesAsync();
        return invoice;
    }

    public async Task<Invoice> UpdateAsync(Invoice invoice)
    {
        dbContext.Invoices.Update(invoice);
        await dbContext.SaveChangesAsync();
        return invoice;
    }
}

public sealed record InvoiceListItem(
    string Number,
    string CustomerName,
    string ContactName,
    string Email,
    decimal Amount,
    decimal AmountPaid,
    DateTime DueDate,
    string Status,
    int Score);

public sealed record DashboardSummary(
    decimal TotalOutstanding,
    int OpenInvoiceCount,
    decimal Overdue,
    int OverdueInvoiceCount,
    decimal ReadyToChase,
    int ReadyToChaseCount,
    decimal Overdue1To15Days,
    decimal Overdue16To45Days,
    decimal Overdue46PlusDays);
