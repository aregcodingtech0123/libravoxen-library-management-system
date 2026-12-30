using System.ComponentModel.DataAnnotations;
using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Common.Transactions;
using Libravoxen.Application.Members.Dtos;
using Libravoxen.Application.Reservations;
using Libravoxen.Domain.Entities;

namespace Libravoxen.Application.Members;

public class MemberService(
    IMemberRepository memberRepository,
    IReservationRepository reservationRepository,
    IReservationAllocationService allocationService,
    ILibravoxenTransactionCoordinator transactionCoordinator,
    IReservationCreateGate createGate,
    TimeProvider timeProvider) : IMemberService
{
    public async Task<PagedResult<MemberDto>> ListAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var skip = PaginationValidator.CalculateSkip(page, pageSize);
        var pageResult = await memberRepository.ListAsync(skip, pageSize, cancellationToken);
        var items = pageResult.Items.Select(MapToDto).ToList();
        return PaginationValidator.Create(items, page, pageSize, pageResult.TotalCount);
    }

    public async Task<MemberDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var member = await memberRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Member '{id}' was not found.");

        return MapToDto(member);
    }

    public async Task<MemberDto> CreateAsync(CreateMemberRequest request, CancellationToken cancellationToken = default)
    {
        var memberNumber = request.MemberNumber.Trim();
        var email = NormalizeAndValidateEmail(request.Email);

        await EnsureMemberNumberIsUniqueAsync(memberNumber, excludingMemberId: null, cancellationToken);
        await EnsureEmailIsUniqueAsync(email, excludingMemberId: null, cancellationToken);

        var member = new Member
        {
            Id = Guid.NewGuid(),
            MemberNumber = memberNumber,
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Email = email,
            IsActive = true,
            JoinedAtUtc = DateTime.UtcNow
        };

        await memberRepository.AddAsync(member, cancellationToken);
        await memberRepository.SaveChangesAsync(cancellationToken);

        return MapToDto(member);
    }

    public async Task<MemberDto> UpdateAsync(
        Guid id,
        UpdateMemberRequest request,
        CancellationToken cancellationToken = default)
    {
        var member = await memberRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Member '{id}' was not found.");

        var memberNumber = request.MemberNumber.Trim();
        var email = NormalizeAndValidateEmail(request.Email);

        await EnsureMemberNumberIsUniqueAsync(memberNumber, excludingMemberId: id, cancellationToken);
        await EnsureEmailIsUniqueAsync(email, excludingMemberId: id, cancellationToken);

        member.MemberNumber = memberNumber;
        member.FirstName = request.FirstName.Trim();
        member.LastName = request.LastName.Trim();
        member.Email = email;

        memberRepository.Update(member);
        await memberRepository.SaveChangesAsync(cancellationToken);

        return MapToDto(member);
    }

    public Task DeactivateAsync(Guid id, CancellationToken cancellationToken = default) =>
        transactionCoordinator.ExecuteWithTransientRetryAsync(
            ct => DeactivateInHostTransactionAsync(id, ct),
            beforeAttempt: createGate.WaitBeforeMemberLockAsync,
            useWriteLockIsolation: true,
            cancellationToken: cancellationToken);

    private async Task DeactivateInHostTransactionAsync(Guid id, CancellationToken cancellationToken)
    {
        await memberRepository.AcquireMemberLockAsync(id, cancellationToken);

        var member = await memberRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Member '{id}' was not found.");

        if (!member.IsActive)
        {
            return;
        }

        member.IsActive = false;
        memberRepository.Update(member);
        await memberRepository.SaveChangesAsync(cancellationToken);

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var released = await reservationRepository.CancelAllActiveInCurrentTransactionAsync(
            id,
            utcNow,
            cancellationToken);

        foreach (var bookGroup in released.GroupBy(item => item.BookId))
        {
            var preferred = bookGroup.Select(item => item.BookCopyId).Distinct().ToArray();
            await allocationService.TryPromoteAvailableCopiesAsync(
                bookGroup.Key,
                utcNow,
                preferredCopyIds: preferred,
                cancellationToken: cancellationToken);
        }
    }

    private async Task EnsureMemberNumberIsUniqueAsync(
        string memberNumber,
        Guid? excludingMemberId,
        CancellationToken cancellationToken)
    {
        var existing = await memberRepository.GetByMemberNumberAsync(memberNumber, cancellationToken);
        if (existing is not null && existing.Id != excludingMemberId)
        {
            throw new ConflictException($"A member with member number '{memberNumber}' already exists.");
        }
    }

    private async Task EnsureEmailIsUniqueAsync(
        string email,
        Guid? excludingMemberId,
        CancellationToken cancellationToken)
    {
        var existing = await memberRepository.GetByEmailAsync(email, cancellationToken);
        if (existing is not null && existing.Id != excludingMemberId)
        {
            throw new ConflictException($"A member with email '{email}' already exists.");
        }
    }

    private static string NormalizeAndValidateEmail(string email)
    {
        var normalized = email.Trim().ToLowerInvariant();
        if (!new EmailAddressAttribute().IsValid(normalized))
        {
            throw new Common.Exceptions.ValidationException("Email address format is invalid.");
        }

        return normalized;
    }

    private static MemberDto MapToDto(Member member) =>
        new(
            member.Id,
            member.MemberNumber,
            member.FirstName,
            member.LastName,
            member.Email,
            member.IsActive,
            member.JoinedAtUtc);
}