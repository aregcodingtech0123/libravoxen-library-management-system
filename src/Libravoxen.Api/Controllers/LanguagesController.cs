using Libravoxen.Application.Catalog.Languages;
using Libravoxen.Application.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Libravoxen.Api.Controllers;

[ApiController]
[Route("api/languages")]
[Authorize(Policy = AuthorizationPolicies.LibraryStaff)]
[Produces("application/json")]
public class LanguagesController(ILanguageService languageService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<LanguageDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<LanguageDto>>> List(CancellationToken cancellationToken) =>
        Ok(await languageService.ListAsync(cancellationToken));
}