using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using NPPE.Application.Commands.Payments.CreateExamPackCheckoutSession;
using NPPE.Application.Queries.Payments.GetAvailableNewExamCount;

namespace NPPE.Web.Pages.Payments;

// Public so ad traffic can see prices; buying still requires an account (guarded below).
[AllowAnonymous]
public class PricingModel : PageModel
{
    private readonly IMediator _mediator;

    public PricingModel(IMediator mediator)
    {
        _mediator = mediator;
    }

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    /// <summary>For a signed-in user: how many active exams they haven't unlocked yet
    /// (a pack larger than this can't be bought). Null for signed-out visitors.</summary>
    public int? AvailableNewExams { get; private set; }

    /// <summary>True when a checkout was refused because the pack no longer fits.</summary>
    public bool PackUnavailable { get; private set; }

    private string? UserId => User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

    public async Task OnGetAsync() => await LoadAvailabilityAsync();

    public async Task<IActionResult> OnPostAsync(string packId)
    {
        // Signed-out visitors must create an account before checkout.
        var userId = UserId;
        if (string.IsNullOrEmpty(userId))
            return RedirectToPage("/Account/Register", new { returnUrl = "/Payments/Pricing" });

        var successUrl = Url.Page("/Payments/Success", null, null, Request.Scheme)!;
        var cancelUrl = Url.Page("/Payments/Cancel", null, null, Request.Scheme)!;

        try
        {
            var checkoutUrl = await _mediator.Send(new CreateExamPackCheckoutSessionCommand
            {
                UserId = userId,
                PackId = packId,
                SuccessUrl = successUrl,
                CancelUrl = cancelUrl
            });
            return Redirect(checkoutUrl);
        }
        catch (PackUnavailableException)
        {
            PackUnavailable = true;
            await LoadAvailabilityAsync();
            return Page();
        }
    }

    private async Task LoadAvailabilityAsync()
    {
        var userId = UserId;
        if (!string.IsNullOrEmpty(userId))
            AvailableNewExams = await _mediator.Send(new GetAvailableNewExamCountQuery(userId));
    }
}
