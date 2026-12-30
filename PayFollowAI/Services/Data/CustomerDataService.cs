using Microsoft.EntityFrameworkCore;
using PayFollowAI.Data;
using PayFollowAI.Models;

namespace PayFollowAI.Services.Data;

public class CustomerDataService(PayFollowAIDbContext dbContext)
{
    public Task<Customer?> FindByEmailAsync(string email)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        return dbContext.Customers.FirstOrDefaultAsync(customer =>
            customer.Email.ToLower() == normalizedEmail);
    }

    public async Task<Customer> InsertAsync(Customer customer)
    {
        dbContext.Customers.Add(customer);
        await dbContext.SaveChangesAsync();
        return customer;
    }

    public async Task<Customer> UpdateAsync(Customer customer)
    {
        dbContext.Customers.Update(customer);
        await dbContext.SaveChangesAsync();
        return customer;
    }
}
