using PayFollowAI.Models;

namespace PayFollowAI.Services;

public static class InvoiceStatusCalculator
{
    public static string Calculate(Invoice invoice, DateOnly today, bool hasOpenPromise)
    {
        if (invoice.Amount - invoice.AmountPaid <= 0)
            return "Paid";

        if (invoice.IsDisputed)
            return "Disputed";

        if (hasOpenPromise)
            return "Promised";

        var dueDate = DateOnly.FromDateTime(invoice.DueDate);
        if (dueDate >= today)
            return "Not due";

        var daysOverdue = today.DayNumber - dueDate.DayNumber;
        var level = daysOverdue <= 15 ? 0 : daysOverdue <= 45 ? 1 : 2;

        if (invoice.BrokenPromises > 0)
            level = Math.Min(2, level + 1);

        return new[] { "Friendly", "Firm", "Final notice" }[level];
    }
}
