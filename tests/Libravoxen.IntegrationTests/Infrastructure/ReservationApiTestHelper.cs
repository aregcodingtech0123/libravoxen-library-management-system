using System.Net;
using System.Net.Http.Json;
using Libravoxen.Application.Auth.Dtos;
using Libravoxen.Application.Books.Dtos;
using Libravoxen.Application.Loans.Dtos;
using Libravoxen.Application.Members.Dtos;
using Libravoxen.Application.Reservations.Dtos;

namespace Libravoxen.IntegrationTests.Infrastructure;

internal static class ReservationApiTestHelper
{
    public static async Task<MemberDto> CreateMemberAsync(HttpClient client, string? suffix = null)
    {
        suffix ??= Guid.NewGuid().ToString("N")[..8];
        var response = await client.PostAsJsonWithCsrfAsync("/api/members", new CreateMemberRequest
        {
            MemberNumber = $"RSV-{suffix}",
            FirstName = "Reserve",
            LastName = $"Member{suffix}",
            Email = $"rsv-{suffix}@example.com"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<MemberDto>())!;
    }

    public static async Task<(BookDto Book, BookCopyDto Copy)> CreateBookWithCopyAsync(HttpClient client)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var book = await BookApiTestHelper.CreateBookWithAuthorNameAsync(
            client,
            $"Reserve Title {suffix}",
            $"978-{suffix}",
            $"Author {suffix}");
        var copyResponse = await client.PostAsJsonWithCsrfAsync(
            $"/api/books/{book.Id}/copies",
            new CreateBookCopyRequest { Barcode = $"RSV-{suffix}" });
        Assert.Equal(HttpStatusCode.Created, copyResponse.StatusCode);
        var copy = (await copyResponse.Content.ReadFromJsonAsync<BookCopyDto>())!;
        return (book, copy);
    }

    public static async Task<BookDto> CreateBookWithoutCopiesAsync(HttpClient client)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        return await BookApiTestHelper.CreateBookWithAuthorNameAsync(
            client,
            $"Zero Copy {suffix}",
            $"978z-{suffix}",
            $"Author {suffix}");
    }

    public static async Task<ReservationDto> CreateReservationAsync(
        HttpClient client,
        Guid memberId,
        Guid bookId)
    {
        var response = await client.PostAsJsonWithCsrfAsync(
            "/api/reservations",
            new CreateStaffReservationRequest(memberId, bookId));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        var dto = (await response.Content.ReadFromJsonAsync<ReservationDto>())!;
        Assert.Contains(dto.Id.ToString(), response.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);
        return dto;
    }

    public static Task<HttpResponseMessage> PostCreateAsync(
        HttpClient client,
        Guid memberId,
        Guid bookId) =>
        client.PostAsJsonWithCsrfAsync(
            "/api/reservations",
            new CreateStaffReservationRequest(memberId, bookId));

    public static async Task CheckoutAsync(HttpClient client, Guid memberId, Guid bookCopyId)
    {
        var response = await client.PostAsJsonWithCsrfAsync("/api/loans/checkout", new CheckoutRequest
        {
            MemberId = memberId,
            BookCopyId = bookCopyId
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    public static async Task<Guid> GetCurrentUserIdAsync(HttpClient client)
    {
        var me = await client.GetFromJsonAsync<CurrentUserDto>("/api/auth/me");
        Assert.NotNull(me);
        return me.Id;
    }
}
