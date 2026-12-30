using Libravoxen.Application.Reservations;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Reservations;

public class SqliteLockContentionIntegrationTests : IClassFixture<SqliteReservationWebApplicationFactory>
{
    private readonly SqliteReservationWebApplicationFactory _factory;

    public SqliteLockContentionIntegrationTests(SqliteReservationWebApplicationFactory factory)
    {
        _factory = factory;
        _factory.CreateClient();
    }

    [Fact]
    public async Task WriterLock_CausesBusyThenSuccessfulRetry()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);

        await using var locker = new SqliteConnection(_factory.ConnectionString);
        await locker.OpenAsync();
        await using var begin = locker.CreateCommand();
        begin.CommandText = "BEGIN IMMEDIATE";
        await begin.ExecuteNonQueryAsync();

        var createTask = Task.Run(async () =>
        {
            using var createScope = _factory.Services.CreateScope();
            var createRepository = createScope.ServiceProvider.GetRequiredService<IReservationRepository>();
            return await createRepository.CreatePendingReservationAsync(
                seed.Member.Id,
                seed.Books[0].Id,
                seed.CreatedByUserId);
        });

        await Task.Delay(400);
        await using var commit = locker.CreateCommand();
        commit.CommandText = "COMMIT";
        await commit.ExecuteNonQueryAsync();

        var created = await createTask.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(1, created.QueueTicket);
    }
}
