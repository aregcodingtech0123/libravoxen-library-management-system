using Libravoxen.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Libravoxen.Infrastructure.Persistence;

public partial class LibravoxenDbContext(DbContextOptions<LibravoxenDbContext> options) : DbContext(options)
{
    public DbSet<Book> Books => Set<Book>();

    public DbSet<BookCopy> BookCopies => Set<BookCopy>();

    public DbSet<Member> Members => Set<Member>();

    public DbSet<Loan> Loans => Set<Loan>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LibravoxenDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}