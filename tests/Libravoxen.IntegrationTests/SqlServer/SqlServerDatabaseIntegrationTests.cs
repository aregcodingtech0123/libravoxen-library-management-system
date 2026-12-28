using System.Net;
using System.Net.Http.Json;
using Libravoxen.Application.Auth.Dtos;
using Libravoxen.Application.Books;
using Libravoxen.Application.Books.Dtos;
using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Loans;
using Libravoxen.Application.Loans.Dtos;
using Libravoxen.Application.Members.Dtos;
using Libravoxen.Application.Users.Dtos;
using Libravoxen.Domain.Entities;
using Libravoxen.Infrastructure.Identity;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.SqlServer;

public class SqlServerDatabaseIntegrationTests : IClassFixture<SqlServerWebApplicationFactory>
{
    private readonly SqlServerWebApplicationFactory _factory;
    private readonly IServiceProvider _services;

    public SqlServerDatabaseIntegrationTests(SqlServerWebApplicationFactory factory)
    {
        SqlServerTestDatabase.EnsureSqlServerAvailableOrThrow();
        _factory = factory;
        _services = factory.Services;
    }

    [Fact]
    public async Task HostStartup_AppliesSqlServerMigrations()
    {
        await using var connection = new SqlConnection(_factory.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT COUNT(1)
            FROM [__EFMigrationsHistory]
            WHERE [MigrationId] LIKE '%InitialSqlServer%';
            """;
        var count = (int)(await command.ExecuteScalarAsync())!;
        Assert.Equal(1, count);

        command.CommandText = """
            SELECT COUNT(1)
            FROM sys.triggers
            WHERE [name] = 'trg_Loans_EnforceMaxActivePerMember';
            """;
        var triggerCount = (int)(await command.ExecuteScalarAsync())!;
        Assert.Equal(1, triggerCount);
    }

    [Fact]
    public async Task IdentityTables_AreQueryable()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var roleCount = await db.Roles.CountAsync();
        var userCount = await db.Users.CountAsync();
        Assert.True(roleCount >= 2);
        Assert.True(userCount >= 1);
    }

    [Fact]
    public async Task SaveChanges_WhenDuplicateIsbn_ThrowsConflictException()
    {
        using var scope = _services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IBookRepository>();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();

        var isbn = $"978-sql-{Guid.NewGuid():N}"[..18];
        await repository.AddAsync(new Book
        {
            Id = Guid.NewGuid(),
            Title = "First",
            Isbn = isbn,
            Author = "Author"
        }, CancellationToken.None);
        await repository.SaveChangesAsync(CancellationToken.None);

        db.Books.Add(new Book
        {
            Id = Guid.NewGuid(),
            Title = "Second",
            Isbn = isbn,
            Author = "Author"
        });

        await Assert.ThrowsAsync<ConflictException>(() => repository.SaveChangesAsync(CancellationToken.None));
    }

    [Fact]
    public async Task SaveChanges_WhenDuplicateMemberNumber_ThrowsConflictException()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<ILoanRepository>();

        var number = $"MN{Guid.NewGuid():N}"[..10];
        db.Members.Add(new Member
        {
            Id = Guid.NewGuid(),
            MemberNumber = number,
            FirstName = "A",
            LastName = "B",
            Email = $"m-{Guid.NewGuid():N}@example.com",
            JoinedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        db.Members.Add(new Member
        {
            Id = Guid.NewGuid(),
            MemberNumber = number,
            FirstName = "C",
            LastName = "D",
            Email = $"m-{Guid.NewGuid():N}@example.com",
            JoinedAtUtc = DateTime.UtcNow
        });

        await Assert.ThrowsAsync<ConflictException>(() => repository.SaveChangesAsync());
    }

    [Fact]
    public async Task SaveChanges_WhenDuplicateMemberEmail_ThrowsConflictException()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<ILoanRepository>();

        var email = $"member-{Guid.NewGuid():N}@example.com";
        db.Members.Add(new Member
        {
            Id = Guid.NewGuid(),
            MemberNumber = $"E{Guid.NewGuid():N}"[..10],
            FirstName = "A",
            LastName = "B",
            Email = email,
            JoinedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        db.Members.Add(new Member
        {
            Id = Guid.NewGuid(),
            MemberNumber = $"E{Guid.NewGuid():N}"[..10],
            FirstName = "C",
            LastName = "D",
            Email = email,
            JoinedAtUtc = DateTime.UtcNow
        });

        await Assert.ThrowsAsync<ConflictException>(() => repository.SaveChangesAsync());
    }

    [Fact]
    public async Task SaveChanges_WhenSecondActiveLoanForSameCopy_ThrowsConflictException()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<ILoanRepository>();

        var book = new Book { Id = Guid.NewGuid(), Title = "T", Isbn = $"978-{Guid.NewGuid():N}"[..14], Author = "A" };
        var copy = new BookCopy { Id = Guid.NewGuid(), BookId = book.Id, Barcode = $"BC-{Guid.NewGuid():N}"[..12] };
        var member = new Member
        {
            Id = Guid.NewGuid(),
            MemberNumber = $"M{Guid.NewGuid():N}"[..10],
            FirstName = "A",
            LastName = "B",
            Email = $"c-{Guid.NewGuid():N}@example.com",
            JoinedAtUtc = DateTime.UtcNow
        };
        db.Books.Add(book);
        db.BookCopies.Add(copy);
        db.Members.Add(member);
        var now = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Utc);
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

    [Fact]
    public async Task SaveChanges_WhenSixthActiveLoanInSingleBatch_ThrowsConflictException()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<ILoanRepository>();

        var member = new Member
        {
            Id = Guid.NewGuid(),
            MemberNumber = $"TRG{Guid.NewGuid():N}"[..10],
            FirstName = "Trigger",
            LastName = "Batch",
            Email = $"trg-{Guid.NewGuid():N}@example.com",
            JoinedAtUtc = DateTime.UtcNow
        };
        var book = new Book { Id = Guid.NewGuid(), Title = "T", Isbn = $"978-{Guid.NewGuid():N}"[..14], Author = "A" };
        db.Members.Add(member);
        db.Books.Add(book);

        var copies = Enumerable.Range(0, 6).Select(i => new BookCopy
        {
            Id = Guid.NewGuid(),
            BookId = book.Id,
            Barcode = $"TRG-{i}-{Guid.NewGuid():N}"[..16]
        }).ToList();
        db.BookCopies.AddRange(copies);

        var now = DateTime.UtcNow;
        foreach (var copy in copies)
        {
            db.Loans.Add(new Loan
            {
                Id = Guid.NewGuid(),
                MemberId = member.Id,
                BookCopyId = copy.Id,
                CheckedOutAtUtc = now,
                DueAtUtc = now.AddDays(14)
            });
        }

        await Assert.ThrowsAsync<ConflictException>(() => repository.SaveChangesAsync());
    }

    [Fact]
    public async Task LoanTimestamps_RemainUtcAfterRoundTrip()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();

        var member = new Member
        {
            Id = Guid.NewGuid(),
            MemberNumber = $"U{Guid.NewGuid():N}"[..10],
            FirstName = "Utc",
            LastName = "Test",
            Email = $"utc-{Guid.NewGuid():N}@example.com",
            JoinedAtUtc = DateTime.UtcNow
        };
        var book = new Book { Id = Guid.NewGuid(), Title = "T", Isbn = $"978-{Guid.NewGuid():N}"[..14], Author = "A" };
        var copy = new BookCopy { Id = Guid.NewGuid(), BookId = book.Id, Barcode = $"UTC-{Guid.NewGuid():N}"[..12] };
        db.Members.Add(member);
        db.Books.Add(book);
        db.BookCopies.Add(copy);

        var checkedOut = DateTime.SpecifyKind(new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc), DateTimeKind.Utc);
        var loanId = Guid.NewGuid();
        db.Loans.Add(new Loan
        {
            Id = loanId,
            MemberId = member.Id,
            BookCopyId = copy.Id,
            CheckedOutAtUtc = checkedOut,
            DueAtUtc = checkedOut.AddDays(7)
        });
        await db.SaveChangesAsync();

        var reloaded = await db.Loans.AsNoTracking().SingleAsync(l => l.Id == loanId);
        Assert.Equal(checkedOut, DateTime.SpecifyKind(reloaded.CheckedOutAtUtc, DateTimeKind.Utc));
    }

    [Fact]
    public async Task ApplicationUser_LockoutEndDateTimeOffsetRoundTrips()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();

        var userId = Guid.NewGuid();
        var lockoutEnd = new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.FromHours(3));
        var email = $"lockout-{Guid.NewGuid():N}@test.libravoxen.local";
        db.Users.Add(new ApplicationUser
        {
            Id = userId,
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            SecurityStamp = Guid.NewGuid().ToString(),
            ConcurrencyStamp = Guid.NewGuid().ToString(),
            DisplayName = "Lockout",
            IsActive = true,
            LockoutEnabled = true,
            LockoutEnd = lockoutEnd
        });
        await db.SaveChangesAsync();

        var reloaded = await db.Users.AsNoTracking().SingleAsync(u => u.Id == userId);
        Assert.Equal(lockoutEnd, reloaded.LockoutEnd);
    }

    [Fact]
    public async Task Authentication_LoginAndRoleAuthorization_WorksOnSqlServer()
    {
        var admin = await _factory.CreateAuthenticatedAdminClientAsync();
        var me = await admin.GetFromJsonAsync<CurrentUserDto>("/api/auth/me");
        Assert.NotNull(me);
        Assert.Equal(TestAuthCredentials.BootstrapAdminEmail, me.Email);

        var librarian = await _factory.CreateAuthenticatedLibrarianClientAsync(admin);
        Assert.Equal(HttpStatusCode.Forbidden, (await librarian.GetAsync("/api/users")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await librarian.GetAsync("/api/books")).StatusCode);
    }

    [Fact]
    public async Task HealthEndpoints_ReportLiveAndReady()
    {
        var client = _factory.CreateAnonymousClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready")).StatusCode);
    }

    [Fact]
    public async Task AuthMe_WhenUnauthenticated_Returns401()
    {
        var client = _factory.CreateAnonymousClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task ReturnAsync_WhenActiveLoan_UpdatesReturnedAtUtc()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<ILoanRepository>();

        var member = new Member
        {
            Id = Guid.NewGuid(),
            MemberNumber = $"RT{Guid.NewGuid():N}"[..10],
            FirstName = "R",
            LastName = "T",
            Email = $"rt-{Guid.NewGuid():N}@example.com",
            JoinedAtUtc = DateTime.UtcNow
        };
        var book = new Book { Id = Guid.NewGuid(), Title = "T", Isbn = $"978-{Guid.NewGuid():N}"[..14], Author = "A" };
        var copy = new BookCopy { Id = Guid.NewGuid(), BookId = book.Id, Barcode = $"RT-{Guid.NewGuid():N}"[..12] };
        db.Members.Add(member);
        db.Books.Add(book);
        db.BookCopies.Add(copy);
        var loanId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        db.Loans.Add(new Loan
        {
            Id = loanId,
            MemberId = member.Id,
            BookCopyId = copy.Id,
            CheckedOutAtUtc = now,
            DueAtUtc = now.AddDays(14)
        });
        await db.SaveChangesAsync();

        var loan = await repository.GetByIdAsync(loanId);
        Assert.NotNull(loan);
        loan.ReturnedAtUtc = DateTime.UtcNow;
        repository.Update(loan);
        await repository.SaveChangesAsync();

        var reloaded = await repository.GetByIdAsync(loanId);
        Assert.NotNull(reloaded?.ReturnedAtUtc);
    }

    [Fact]
    public async Task CheckoutAndReturn_ActiveLoanCompletes()
    {
        var client = await _factory.CreateAuthenticatedAdminClientAsync();
        var memberResponse = await client.PostAsJsonWithCsrfAsync("/api/members", new CreateMemberRequest
        {
            MemberNumber = $"CR{Guid.NewGuid():N}"[..12],
            FirstName = "Check",
            LastName = "Return",
            Email = $"cr-{Guid.NewGuid():N}@example.com"
        });
        memberResponse.EnsureSuccessStatusCode();
        var member = await memberResponse.Content.ReadFromJsonAsync<MemberDto>();
        Assert.NotNull(member);

        var bookResponse = await client.PostAsJsonWithCsrfAsync("/api/books", new CreateBookRequest
        {
            Title = "Return Test",
            Isbn = $"978-{Guid.NewGuid():N}"[..17],
            Author = "Author"
        });
        bookResponse.EnsureSuccessStatusCode();
        var book = await bookResponse.Content.ReadFromJsonAsync<BookDto>();
        Assert.NotNull(book);

        var copyResponse = await client.PostAsJsonWithCsrfAsync($"/api/books/{book.Id}/copies", new CreateBookCopyRequest
        {
            Barcode = $"CR-{Guid.NewGuid():N}"[..12]
        });
        copyResponse.EnsureSuccessStatusCode();
        var copy = await copyResponse.Content.ReadFromJsonAsync<BookCopyDto>();
        Assert.NotNull(copy);

        var checkout = await client.PostAsJsonWithCsrfAsync("/api/loans/checkout", new CheckoutRequest
        {
            MemberId = member.Id,
            BookCopyId = copy.Id
        });
        checkout.EnsureSuccessStatusCode();
        var loan = await checkout.Content.ReadFromJsonAsync<LoanDto>();
        Assert.NotNull(loan);
        Assert.True(loan.IsActive);

        var returned = await client.PostEmptyWithCsrfAsync($"/api/loans/{loan.Id}/return");
        returned.EnsureSuccessStatusCode();
        var returnedDto = await returned.Content.ReadFromJsonAsync<LoanDto>();
        Assert.NotNull(returnedDto);
        Assert.False(returnedDto.IsActive);
        Assert.NotNull(returnedDto.ReturnedAtUtc);
    }

    [Fact]
    public async Task SessionRevocation_DeactivatedLibrarianLosesAccess()
    {
        var admin = await _factory.CreateAuthenticatedAdminClientAsync();
        var librarian = await _factory.CreateAuthenticatedLibrarianClientAsync(admin);

        var profile = await librarian.GetFromJsonAsync<CurrentUserDto>("/api/auth/me");
        Assert.NotNull(profile);

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await admin.DeleteWithCsrfAsync($"/api/users/{profile.Id}")).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await librarian.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/users")).StatusCode);
    }
}

[Collection("SQL Server Concurrent Checkout")]
public class SqlServerConcurrentCheckoutIntegrationTests : IClassFixture<SqlServerConcurrentCheckoutWebApplicationFactory>
{
    private readonly SqlServerConcurrentCheckoutWebApplicationFactory _factory;

    public SqlServerConcurrentCheckoutIntegrationTests(SqlServerConcurrentCheckoutWebApplicationFactory factory)
    {
        SqlServerTestDatabase.EnsureSqlServerAvailableOrThrow();
        _factory = factory;
    }

    [Fact]
    public async Task ConcurrentCheckout_TwoMembersSameCopy_OneCreatedOneConflict()
    {
        var client = await _factory.CreateAuthenticatedAdminClientAsync();
        var (memberAId, memberBId, copyId, returnedLoanId) = await SeedAsync(client);

        _factory.Gate.EnableForTest();
        try
        {
            var taskA = client.PostAsJsonWithCsrfAsync("/api/loans/checkout", new CheckoutRequest
            {
                MemberId = memberAId,
                BookCopyId = copyId
            });
            var taskB = client.PostAsJsonWithCsrfAsync("/api/loans/checkout", new CheckoutRequest
            {
                MemberId = memberBId,
                BookCopyId = copyId
            });

            var responses = await Task.WhenAll(taskA, taskB);
            var statusCodes = responses.Select(r => r.StatusCode).OrderBy(s => s).ToArray();

            Assert.Equal(2, _factory.Gate.PreCheckPassesObserved);
            Assert.DoesNotContain(HttpStatusCode.InternalServerError, statusCodes);
            Assert.Equal(HttpStatusCode.Created, statusCodes[0]);
            Assert.Equal(HttpStatusCode.Conflict, statusCodes[1]);

            var activeForCopy = await client.GetFromJsonAsync<PagedResult<LoanDto>>(
                $"/api/loans?bookCopyId={copyId}&activeOnly=true");
            Assert.NotNull(activeForCopy);
            Assert.Single(activeForCopy.Items);
        }
        finally
        {
            _factory.Gate.Disable();
        }

        _ = returnedLoanId;
    }

    private static async Task<(Guid MemberAId, Guid MemberBId, Guid CopyId, Guid ReturnedLoanId)> SeedAsync(HttpClient client)
    {
        var memberA = await CreateMemberAsync(client, "A");
        var memberB = await CreateMemberAsync(client, "B");
        var copyId = await CreateCopyAsync(client);

        var historyCheckout = await client.PostAsJsonWithCsrfAsync("/api/loans/checkout", new CheckoutRequest
        {
            MemberId = memberA.Id,
            BookCopyId = copyId
        });
        historyCheckout.EnsureSuccessStatusCode();
        var historyLoan = await historyCheckout.Content.ReadFromJsonAsync<LoanDto>();
        Assert.NotNull(historyLoan);

        var returnResponse = await client.PostEmptyWithCsrfAsync($"/api/loans/{historyLoan.Id}/return");
        returnResponse.EnsureSuccessStatusCode();

        return (memberA.Id, memberB.Id, copyId, historyLoan.Id);
    }

    private static async Task<MemberDto> CreateMemberAsync(HttpClient client, string suffix)
    {
        var response = await client.PostAsJsonWithCsrfAsync("/api/members", new CreateMemberRequest
        {
            MemberNumber = $"SS-{suffix}-{Guid.NewGuid():N}"[..14],
            FirstName = $"First{suffix}",
            LastName = "Sql",
            Email = $"ss-{suffix}-{Guid.NewGuid():N}@example.com"
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<MemberDto>())!;
    }

    private static async Task<Guid> CreateCopyAsync(HttpClient client)
    {
        var bookResponse = await client.PostAsJsonWithCsrfAsync("/api/books", new CreateBookRequest
        {
            Title = "Sql Server Concurrent",
            Isbn = $"978-{Guid.NewGuid():N}"[..17],
            Author = "Author"
        });
        bookResponse.EnsureSuccessStatusCode();
        var book = await bookResponse.Content.ReadFromJsonAsync<BookDto>();
        Assert.NotNull(book);

        var copyResponse = await client.PostAsJsonWithCsrfAsync($"/api/books/{book.Id}/copies", new CreateBookCopyRequest
        {
            Barcode = $"SS-BC-{Guid.NewGuid():N}"[..14]
        });
        copyResponse.EnsureSuccessStatusCode();
        var copy = await copyResponse.Content.ReadFromJsonAsync<BookCopyDto>();
        Assert.NotNull(copy);
        return copy.Id;
    }
}