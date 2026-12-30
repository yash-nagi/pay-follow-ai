using PayFollowAI.Data;
using PayFollowAI.Models;

namespace PayFollowAI.Services.Data;

public class FollowUpDataService(PayFollowAIDbContext dbContext)
{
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
}
