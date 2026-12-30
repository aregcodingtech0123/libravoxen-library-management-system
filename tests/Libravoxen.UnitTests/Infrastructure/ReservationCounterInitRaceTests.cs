using Libravoxen.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Libravoxen.UnitTests.Infrastructure;

public class ReservationCounterInitRaceTests
{
    [Fact]
    public void IsMatch_WhenBookReservationCountersPrimaryKey_ReturnsTrue()
    {
        var sql = SqlExceptionTestFactory.Create(
            2627,
            "Violation of PRIMARY KEY constraint 'PK_BookReservationCounters'. Cannot insert duplicate key in object 'dbo.BookReservationCounters'.");

        Assert.True(ReservationCounterInitRace.IsMatch(sql));
    }

    [Fact]
    public void IsMatch_WhenActiveReservationUniqueIndex_ReturnsFalse()
    {
        var sql = SqlExceptionTestFactory.Create(
            2601,
            "Cannot insert duplicate key row in object 'dbo.Reservations' with unique index 'IX_Reservations_Member_Book_Active'.");

        Assert.False(ReservationCounterInitRace.IsMatch(sql));
    }

    [Fact]
    public void IsMatch_WhenSqliteCounterPrimaryKey_ReturnsTrue()
    {
        var sqlite = new SqliteException(
            "SQLite Error 19: 'UNIQUE constraint failed: BookReservationCounters.BookId'.",
            19);

        Assert.True(ReservationCounterInitRace.IsMatch(sqlite));
        Assert.True(ReservationCounterInitRace.IsMatch(new DbUpdateException("fail", sqlite)));
    }

    [Fact]
    public void IsMatch_WhenSqliteReservationUnique_ReturnsFalse()
    {
        var sqlite = new SqliteException(
            "SQLite Error 19: 'UNIQUE constraint failed: Reservations.MemberId, Reservations.BookId'.",
            19);

        Assert.False(ReservationCounterInitRace.IsMatch(sqlite));
    }
}
