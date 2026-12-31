using PayFollowAI.Data;
using PayFollowAI.Models;
using Microsoft.EntityFrameworkCore;

namespace PayFollowAI.Services.Data;

public class FollowUpDataService(PayFollowAIDbContext dbContext)
{
    public async Task<IReadOnlyList<FollowUp>> GetByInvoiceIdAsync(int invoiceId)
    {
        return await dbContext.FollowUps
            .Where(followUp => followUp.InvoiceId == invoiceId)
            .OrderByDescending(followUp => followUp.CreatedAt)
            .ToListAsync();
    }

    public async Task<FollowUp> InsertAsync(FollowUp followUp)
    {
        dbContext.FollowUps.Add(followUp);
        await dbContext.SaveChangesAsync();
        return followUp;
    }

    public async Task<FollowUp> UpdateAsync(FollowUp followUp)
    {
        dbContext.FollowUps.Update(followUp);
        await dbContext.SaveChangesAsync();
        return followUp;
    }

    public async Task<FollowUp> UpsertEventAsync(
        int invoiceId,
        string type,
        string tone,
        string message,
        string status)
    {
        var followUp = await dbContext.FollowUps
            .FirstOrDefaultAsync(item =>
                item.InvoiceId == invoiceId &&
                item.Type == type);

        if (followUp is null)
        {
            followUp = new FollowUp
            {
                InvoiceId = invoiceId,
                Type = type,
                Tone = tone,
                Message = message,
                Status = status,
                CreatedAt = DateTime.Now
            };
            dbContext.FollowUps.Add(followUp);
        }
        else
        {
            followUp.Tone = tone;
            followUp.Message = message;
            followUp.Status = status;
            followUp.CreatedAt = DateTime.Now;
            dbContext.FollowUps.Update(followUp);
        }

        await dbContext.SaveChangesAsync();
        return followUp;
    }
}
