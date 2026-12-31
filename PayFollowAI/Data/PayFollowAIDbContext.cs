using Microsoft.EntityFrameworkCore;
using PayFollowAI.Models;

namespace PayFollowAI.Data;

public class PayFollowAIDbContext(DbContextOptions<PayFollowAIDbContext> options)
    : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<Invoice> Invoices => Set<Invoice>();

    public DbSet<FollowUp> FollowUps => Set<FollowUp>();

    public DbSet<Promise> Promises => Set<Promise>();

    public DbSet<Login> Logins => Set<Login>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Login>()
            .HasIndex(login => login.Email)
            .IsUnique();
    }
}
