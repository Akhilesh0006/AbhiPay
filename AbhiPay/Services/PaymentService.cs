using AbhiPay.Models;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AbhiPay.Services
{
    public class PaymentService : IPaymentService
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<PaymentService> _logger;

        public PaymentService(IConfiguration configuration, ILogger<PaymentService> logger)
        {
            _configuration = configuration;
            _logger = logger;
        }

        public async Task<PaymentGatewayResponse> ProcessPaymentAsync(Transaction transaction)
        {
            try
            {
                _logger.LogInformation("Processing payment for transaction {TransactionId} with amount {Amount}", 
                    transaction.TransactionId, transaction.Amount);

                // Validate transaction amount
                if (transaction.Amount <= 0)
                {
                    return new PaymentGatewayResponse
                    {
                        TransactionId = transaction.TransactionId,
                        Status = "failed",
                        Message = "Invalid transaction amount",
                        Amount = transaction.Amount,
                        Currency = "INR",
                        Timestamp = DateTime.UtcNow
                    };
                }

                // Check for transaction limits (daily/monthly limits)
                if (!await ValidateTransactionLimits(transaction))
                {
                    return new PaymentGatewayResponse
                    {
                        TransactionId = transaction.TransactionId,
                        Status = "failed",
                        Message = "Transaction amount exceeds daily/monthly limits",
                        Amount = transaction.Amount,
                        Currency = "INR",
                        Timestamp = DateTime.UtcNow
                    };
                }

                // Simulate payment gateway API call
                // In real implementation, this would call actual payment gateway APIs like Razorpay, PayU, etc.
                await Task.Delay(2000); // Simulate API delay

                // Simulate different payment scenarios
                var isSuccess = SimulatePaymentGatewayResponse(transaction.Amount);
                
                var response = new PaymentGatewayResponse
                {
                    TransactionId = transaction.TransactionId,
                    PaymentId = $"PG_{Guid.NewGuid():N}",
                    Status = isSuccess ? "success" : "failed",
                    Message = isSuccess ? "Payment processed successfully" : "Payment processing failed",
                    Amount = transaction.Amount,
                    Currency = "INR",
                    Timestamp = DateTime.UtcNow,
                    AdditionalData = new Dictionary<string, object>
                    {
                        { "gateway_reference", $"REF_{DateTime.UtcNow:yyyyMMddHHmmss}" },
                        { "processing_time_ms", 2000 },
                        { "gateway_fee", Math.Round(transaction.Amount * 0.02m, 2) }
                    }
                };

                _logger.LogInformation("Payment {Status} for transaction {TransactionId}", 
                    response.Status, transaction.TransactionId);
                
                return response;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing payment for transaction {TransactionId}", transaction.TransactionId);
                return new PaymentGatewayResponse
                {
                    TransactionId = transaction.TransactionId,
                    Status = "failed",
                    Message = "Payment processing failed due to system error",
                    Amount = transaction.Amount,
                    Currency = "INR",
                    Timestamp = DateTime.UtcNow
                };
            }
        }

        public async Task<bool> VerifyWebhookAsync(string signature, string payload)
        {
            try
            {
                // In real implementation, verify webhook signature using payment gateway's secret
                var secret = _configuration["PaymentGateway:WebhookSecret"] ?? "default_secret";
                var expectedSignature = ComputeSignature(payload, secret);
                
                return signature.Equals(expectedSignature, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error verifying webhook signature");
                return false;
            }
        }

        public async Task<PaymentGatewayResponse> HandleWebhookAsync(WebhookPayload webhook)
        {
            try
            {
                _logger.LogInformation("Processing webhook for transaction {TransactionId}", webhook.TransactionId);

                var response = new PaymentGatewayResponse
                {
                    TransactionId = webhook.TransactionId,
                    PaymentId = webhook.PaymentId,
                    Status = webhook.Status,
                    Amount = webhook.Amount,
                    Currency = webhook.Currency,
                    Timestamp = webhook.Timestamp
                };

                return response;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error handling webhook for transaction {TransactionId}", webhook.TransactionId);
                throw;
            }
        }

        public async Task<string> GenerateTransactionIdAsync()
        {
            // Generate unique transaction ID
            var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var random = Random.Shared.Next(1000, 9999);
            return $"TXN_{timestamp}_{random}";
        }

        private string ComputeSignature(string payload, string secret)
        {
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
            var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
            return Convert.ToHexString(hash).ToLower();
        }

        private async Task<bool> ValidateTransactionLimits(Transaction transaction)
        {
            try
            {
                // Get daily and monthly limits from configuration
                var dailyLimit = _configuration.GetValue<decimal>("PaymentLimits:Daily", 100000);
                var monthlyLimit = _configuration.GetValue<decimal>("PaymentLimits:Monthly", 1000000);

                // In real implementation, you would check against actual transaction history
                // For demo purposes, we'll simulate the validation
                await Task.Delay(100);

                // Simulate limit checks
                var dailyTotal = transaction.Amount * 0.1m; // Simulate daily total
                var monthlyTotal = transaction.Amount * 0.5m; // Simulate monthly total

                return dailyTotal <= dailyLimit && monthlyTotal <= monthlyLimit;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating transaction limits");
                return false;
            }
        }

        private bool SimulatePaymentGatewayResponse(decimal amount)
        {
            // Simulate different success rates based on amount
            double successRate = amount switch
            {
                <= 1000 => 0.95, // 95% success for small amounts
                <= 10000 => 0.90, // 90% success for medium amounts
                <= 50000 => 0.85, // 85% success for large amounts
                _ => 0.80 // 80% success for very large amounts
            };

            return Random.Shared.NextDouble() < successRate;
        }
    }
}
