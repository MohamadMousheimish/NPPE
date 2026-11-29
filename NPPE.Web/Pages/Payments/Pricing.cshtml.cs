using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using NPPE.Application.Commands.Payments.CreateExamPackCheckoutSession;
using NPPE.Application.Queries.Payments.GetAvailableNewExamCount;
using Microsoft.Extensions.Localization;
using NPPE.Domain.Constants;
using NPPE.Web.Resources;

namespace NPPE.Web.Pages.Payments;

// Public so ad traffic can see prices; buying still requires an account (guarded below).
[AllowAnonymous]
public class PricingModel : PageModel
{
    private readonly IMediator _mediator;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public PricingModel(IMediator mediator, IStringLocalizer<SharedResource> localizer)
    {
        _mediator = mediator;
        _localizer = localizer;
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

        // Checkout page + receipt in the visitor's language (unknown pack ids fall through to
        // the command, which rejects them).
        var pack = PricingPlans.GetPack(packId);

        try
        {
            var checkoutUrl = await _mediator.Send(new CreateExamPackCheckoutSessionCommand
            {
                UserId = userId,
                PackId = packId,
                SuccessUrl = successUrl,
                CancelUrl = cancelUrl,
                ProductName = pack is null ? null
                    : _localizer["NPPE Prep — {0}", _localizer[pack.Name].Value].Value,
                ProductDescription = pack is null ? null
                    : _localizer["Unlocks {0} practice exams ({1} attempts each) and full study materials.",
                        pack.ExamCount, PricingPlans.AttemptsPerExam].Value,
                Locale = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "fr" ? "fr-CA" : "en"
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
