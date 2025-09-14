using AbhiPay.Models;

namespace AbhiPay.Services
{
    public interface IPaymentService
    {
        Task<PaymentGatewayResponse> ProcessPaymentAsync(Transaction transaction);
        Task<bool> VerifyWebhookAsync(string signature, string payload);
        Task<PaymentGatewayResponse> HandleWebhookAsync(WebhookPayload webhook);
        Task<string> GenerateTransactionIdAsync();
    }
}
