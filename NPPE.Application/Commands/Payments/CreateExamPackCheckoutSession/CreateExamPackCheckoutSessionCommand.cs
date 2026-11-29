using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using NPPE.Application.Queries.Payments.GetAvailableNewExamCount;
using NPPE.Application.Repositories;
using NPPE.Domain.Constants;
using NPPE.Domain.Entities;
using NPPE.Domain.Enums;
using Stripe;
using Stripe.Checkout;

namespace NPPE.Application.Commands.Payments.CreateExamPackCheckoutSession;

public record CreateExamPackCheckoutSessionCommand : IRequest<string>
{
    public string UserId { get; init; } = string.Empty;
    public string PackId { get; init; } = string.Empty;
    public string SuccessUrl { get; init; } = string.Empty;
    public string CancelUrl { get; init; } = string.Empty;

    /// <summary>Optional localized product name/description shown on Stripe Checkout and the
    /// receipt (the web layer passes the visitor's language); falls back to English.</summary>
    public string? ProductName { get; init; }
    public string? ProductDescription { get; init; }

    /// <summary>Stripe Checkout UI language (e.g. "en", "fr-CA"); null lets Stripe auto-detect.</summary>
    public string? Locale { get; init; }
}

public class CreateExamPackCheckoutSessionCommandHandler
    : IRequestHandler<CreateExamPackCheckoutSessionCommand, string>
{
    private readonly IPaymentRepository _paymentRepository;
    private readonly UserManager<AppUser> _userManager;
    private readonly IConfiguration _configuration;
    private readonly IExamRepository _exams;
    private readonly IExamUnlockRepository _unlocks;

    public CreateExamPackCheckoutSessionCommandHandler(
        IPaymentRepository paymentRepository,
        UserManager<AppUser> userManager,
        IConfiguration configuration,
        IExamRepository exams,
        IExamUnlockRepository unlocks)
    {
        _paymentRepository = paymentRepository;
        _userManager = userManager;
        _configuration = configuration;
        _exams = exams;
        _unlocks = unlocks;
    }

    public async Task<string> Handle(CreateExamPackCheckoutSessionCommand request, CancellationToken ct)
    {
        var pack = PricingPlans.GetPack(request.PackId)
            ?? throw new InvalidOperationException($"Unknown exam pack '{request.PackId}'.");

        // Never charge for exams we can't deliver: the granter only unlocks active exams the
        // buyer doesn't already have, so the pack must fit within what's still available.
        var available = await GetAvailableNewExamCountQueryHandler.CountAsync(request.UserId, _exams, _unlocks);
        if (available < pack.ExamCount)
            throw new PackUnavailableException(pack.Id, pack.ExamCount, available);

        StripeConfiguration.ApiKey = _configuration["Stripe:SecretKey"];

        var user = await _userManager.FindByIdAsync(request.UserId)
            ?? throw new InvalidOperationException("User not found.");

        // Pending payment — ExamsPurchased is the source of truth the granter reads.
        var payment = new Payment
        {
            UserId = request.UserId,
            Amount = pack.PriceCents / 100m,
            Currency = Currencies.Canadian,
            Status = PaymentStatus.Pending,
            PaymentType = PaymentType.ExamPack,
            ExamsPurchased = pack.ExamCount
        };
        await _paymentRepository.AddAsync(payment);

        var options = new SessionCreateOptions
        {
            Mode = "payment",
            PaymentMethodTypes = ["card"],
            CustomerEmail = user.Email,
            Locale = string.IsNullOrWhiteSpace(request.Locale) ? "auto" : request.Locale,
            LineItems =
            [
                new SessionLineItemOptions
                {
                    PriceData = new SessionLineItemPriceDataOptions
                    {
                        Currency = Currencies.Canadian,
                        UnitAmount = pack.PriceCents,
                        ProductData = new SessionLineItemPriceDataProductDataOptions
                        {
                            Name = string.IsNullOrWhiteSpace(request.ProductName)
                                ? PricingPlans.PackProductName(pack) : request.ProductName,
                            Description = string.IsNullOrWhiteSpace(request.ProductDescription)
                                ? PricingPlans.PackProductDescription(pack) : request.ProductDescription
                        }
                    },
                    Quantity = 1
                }
            ],
            SuccessUrl = request.SuccessUrl + "?session_id={CHECKOUT_SESSION_ID}",
            CancelUrl = request.CancelUrl,
            ClientReferenceId = payment.Id.ToString(),
            Metadata = new Dictionary<string, string>
            {
                { "user_id", request.UserId },
                { "payment_type", "exam_pack" },
                { "pack_id", pack.Id },
                { "exam_count", pack.ExamCount.ToString() }
            }
        };

        var service = new SessionService();
        var session = await service.CreateAsync(
            options, new RequestOptions { IdempotencyKey = $"checkout_{payment.Id}" }, ct);

        payment.StripeSessionId = session.Id;
        await _paymentRepository.UpdateAsync(payment);

        return session.Url;
    }
}

/// <summary>Thrown when a pack asks for more exams than the buyer can still unlock.</summary>
public class PackUnavailableException : InvalidOperationException
{
    public int Available { get; }

    public PackUnavailableException(string packId, int requested, int available)
        : base($"Pack '{packId}' needs {requested} new exam(s) but only {available} are available for this user.")
        => Available = available;
}
