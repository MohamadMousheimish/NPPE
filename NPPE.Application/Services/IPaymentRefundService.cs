namespace NPPE.Application.Services;

/// <summary>Issues refunds against a completed Stripe Checkout payment.
/// Abstracted so the reward flow is testable without calling Stripe.</summary>
public interface IPaymentRefundService
{
    /// <summary>Partially (or fully) refund the payment behind a Checkout Session.
    /// Returns the Stripe refund id. <paramref name="idempotencyKey"/> makes a retried call
    /// return the original refund instead of refunding the payment a second time.</summary>
    Task<string> RefundBySessionAsync(string stripeSessionId, long amountCents, string idempotencyKey, CancellationToken ct = default);
}
