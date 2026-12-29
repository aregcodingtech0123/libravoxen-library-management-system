using Libravoxen.Application.Catalog.Authors.Dtos;
using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Domain.Catalog;
using Libravoxen.Domain.Entities;

namespace Libravoxen.Application.Catalog.Authors;

public class AuthorService(IAuthorRepository authorRepository) : IAuthorService
{
    public async Task<PagedResult<AuthorDto>> ListAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var skip = PaginationValidator.CalculateSkip(page, pageSize);
        var pageResult = await authorRepository.ListAsync(skip, pageSize, cancellationToken);
        var items = pageResult.Items.Select(MapToDto).ToList();
        return PaginationValidator.Create(items, page, pageSize, pageResult.TotalCount);
    }

    public async Task<AuthorDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var author = await authorRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Author '{id}' was not found.");

        return MapToDto(author);
    }

    public async Task<AuthorDto> CreateAsync(CreateAuthorRequest request, CancellationToken cancellationToken = default)
    {
        var displayName = ValidateDisplayName(request.DisplayName);
        var normalized = CatalogNameNormalizer.Normalize(displayName);
        await EnsureNormalizedNameIsUniqueAsync(normalized, excludingAuthorId: null, cancellationToken);

        var author = new Author
        {
            Id = Guid.NewGuid(),
            DisplayName = displayName,
            NormalizedName = normalized
        };

        await authorRepository.AddAsync(author, cancellationToken);
        await authorRepository.SaveChangesAsync(cancellationToken);

        return MapToDto(author);
    }

    public async Task<AuthorDto> UpdateAsync(
        Guid id,
        UpdateAuthorRequest request,
        CancellationToken cancellationToken = default)
    {
        var author = await authorRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Author '{id}' was not found.");

        var displayName = ValidateDisplayName(request.DisplayName);
        var normalized = CatalogNameNormalizer.Normalize(displayName);
        await EnsureNormalizedNameIsUniqueAsync(normalized, excludingAuthorId: id, cancellationToken);

        author.DisplayName = displayName;
        author.NormalizedName = normalized;
        authorRepository.Update(author);
        await authorRepository.SaveChangesAsync(cancellationToken);

        return MapToDto(author);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var author = await authorRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Author '{id}' was not found.");

        if (await authorRepository.IsReferencedByBookAuthorAsync(id, cancellationToken))
        {
            throw new ConflictException("Cannot delete an author that is assigned to one or more books.");
        }

        authorRepository.Remove(author);
        await authorRepository.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureNormalizedNameIsUniqueAsync(
        string normalized,
        Guid? excludingAuthorId,
        CancellationToken cancellationToken)
    {
        var existing = await authorRepository.GetByNormalizedNameAsync(normalized, cancellationToken);
        if (existing is not null && existing.Id != excludingAuthorId)
        {
            throw new ConflictException("An author with an equivalent normalized name already exists.");
        }
    }

    private static string ValidateDisplayName(string displayName)
    {
        var trimmed = displayName.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            throw new ValidationException("DisplayName is required.");
        }

        return trimmed;
    }

    private static AuthorDto MapToDto(Author author) => new(author.Id, author.DisplayName);
}