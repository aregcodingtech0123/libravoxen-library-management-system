using Libravoxen.Domain.Entities;
using Libravoxen.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Libravoxen.Infrastructure.Persistence;

public partial class LibravoxenDbContext(DbContextOptions<LibravoxenDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Book> Books => Set<Book>();

    public DbSet<BookCopy> BookCopies => Set<BookCopy>();

    public DbSet<Member> Members => Set<Member>();

    public DbSet<Loan> Loans => Set<Loan>();

    public DbSet<Reservation> Reservations => Set<Reservation>();

    public DbSet<BookReservationCounters> BookReservationCounters => Set<BookReservationCounters>();

    public DbSet<Language> Languages => Set<Language>();

    public DbSet<Publisher> Publishers => Set<Publisher>();

    public DbSet<Author> Authors => Set<Author>();

    public DbSet<BookAuthor> BookAuthors => Set<BookAuthor>();

    public DbSet<Category> Categories => Set<Category>();

    public DbSet<BookCategory> BookCategories => Set<BookCategory>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LibravoxenDbContext).Assembly);
        base.OnModelCreating(modelBuilder);

        if (Database.IsSqlite())
        {
            modelBuilder.Entity<Reservation>()
                .Property(r => r.RowVersion)
                .ValueGeneratedNever();
        }
    }
}