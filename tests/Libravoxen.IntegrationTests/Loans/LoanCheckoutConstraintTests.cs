using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Loans;
using Libravoxen.Domain.Entities;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Loans;

public class LoanCheckoutConstraintTests : IClassFixture<LibravoxenWebApplicationFactory>
{
    private readonly IServiceProvider _services;

    public LoanCheckoutConstraintTests(LibravoxenWebApplicationFactory factory)
    {
        _services = factory.Services;
    }

    [Fact]
    public async Task SaveChanges_WhenSecondActiveLoanForSameCopy_ThrowsConflictException()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<ILoanRepository>();

        var book = new Book { Id = Guid.NewGuid(), Title = "T", Isbn = "978-x", Author = "A" };
        var copy = new BookCopy { Id = Guid.NewGuid(), BookId = book.Id, Barcode = "BC-C" };
        var member = new Member
        {
            Id = Guid.NewGuid(),
            MemberNumber = "M-C",
            FirstName = "A",
            LastName = "B",
            Email = "c@example.com",
            JoinedAtUtc = DateTime.UtcNow
        };
        db.Books.Add(book);
        db.BookCopies.Add(copy);
        db.Members.Add(member);
        var now = DateTime.UtcNow;
        db.Loans.Add(new Loan
        {
            Id = Guid.NewGuid(),
            MemberId = member.Id,
            BookCopyId = copy.Id,
            CheckedOutAtUtc = now,
            DueAtUtc = now.AddDays(14)
        });
        await db.SaveChangesAsync();

        db.Loans.Add(new Loan
        {
            Id = Guid.NewGuid(),
            MemberId = member.Id,
            BookCopyId = copy.Id,
            CheckedOutAtUtc = now,
            DueAtUtc = now.AddDays(14)
        });

        await Assert.ThrowsAsync<ConflictException>(() => repository.SaveChangesAsync());
    }
}