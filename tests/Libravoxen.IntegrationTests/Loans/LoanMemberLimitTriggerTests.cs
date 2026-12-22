using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Loans;
using Libravoxen.Domain.Entities;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Loans;

public class LoanMemberLimitTriggerTests : IClassFixture<LibravoxenWebApplicationFactory>
{
    private readonly IServiceProvider _services;

    public LoanMemberLimitTriggerTests(LibravoxenWebApplicationFactory factory)
    {
        _services = factory.Services;
    }

    [Fact]
    public async Task SaveChanges_WhenSixthActiveLoanInsertedDirectly_ThrowsConflictException()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<ILoanRepository>();

        var member = new Member
        {
            Id = Guid.NewGuid(),
            MemberNumber = "TRG-M",
            FirstName = "Trigger",
            LastName = "Test",
            Email = "trigger@example.com",
            JoinedAtUtc = DateTime.UtcNow
        };
        var book = new Book { Id = Guid.NewGuid(), Title = "T", Isbn = "978-trg", Author = "A" };
        db.Members.Add(member);
        db.Books.Add(book);

        var copies = Enumerable.Range(0, 6).Select(i => new BookCopy
        {
            Id = Guid.NewGuid(),
            BookId = book.Id,
            Barcode = $"TRG-{i}"
        }).ToList();
        db.BookCopies.AddRange(copies);

        var now = DateTime.UtcNow;
        for (var i = 0; i < 5; i++)
        {
            db.Loans.Add(new Loan
            {
                Id = Guid.NewGuid(),
                MemberId = member.Id,
                BookCopyId = copies[i].Id,
                CheckedOutAtUtc = now,
                DueAtUtc = now.AddDays(14)
            });
        }

        await db.SaveChangesAsync();

        db.Loans.Add(new Loan
        {
            Id = Guid.NewGuid(),
            MemberId = member.Id,
            BookCopyId = copies[5].Id,
            CheckedOutAtUtc = now,
            DueAtUtc = now.AddDays(14)
        });

        await Assert.ThrowsAsync<ConflictException>(() => repository.SaveChangesAsync());
    }
}