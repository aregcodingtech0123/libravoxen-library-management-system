namespace Libravoxen.Application.Catalog.Relationships.Dtos;

public record BookAuthorAssignmentDto(Guid AuthorId, string DisplayName, int AuthorOrder);