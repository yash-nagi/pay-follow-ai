using PayFollowAI.Data;
using PayFollowAI.Models;

namespace PayFollowAI.Services.Data;

public class PromiseDataService(PayFollowAIDbContext dbContext)
{
    public async Task<Promise> InsertAsync(Promise promise)
    {
        dbContext.Promises.Add(promise);
        await dbContext.SaveChangesAsync();
        return promise;
    }

    public async Task<Promise> UpdateAsync(Promise promise)
    {
        dbContext.Promises.Update(promise);
        await dbContext.SaveChangesAsync();
        return promise;
    }
}
