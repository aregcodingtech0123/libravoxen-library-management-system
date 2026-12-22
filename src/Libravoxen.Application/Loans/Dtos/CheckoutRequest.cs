using System.ComponentModel.DataAnnotations;
using Libravoxen.Application.Common.Validation;

namespace Libravoxen.Application.Loans.Dtos;

public class CheckoutRequest
{
    [Required(ErrorMessage = "MemberId is required.")]
    [NotEmptyGuid]
    public Guid MemberId { get; set; }

    [Required(ErrorMessage = "BookCopyId is required.")]
    [NotEmptyGuid]
    public Guid BookCopyId { get; set; }
}