using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using AbhiPay.Data;
using AbhiPay.Models;
using AbhiPay.Services;
using System.Text;

namespace AbhiPay.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class WebhookController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly IPaymentService _paymentService;
        private readonly INotificationService _notificationService;
        private readonly ILogger<WebhookController> _logger;

        public WebhookController(
            ApplicationDbContext context,
            IPaymentService paymentService,
            INotificationService notificationService,
            ILogger<WebhookController> logger)
        {
            _context = context;
            _paymentService = paymentService;
            _notificationService = notificationService;
            _logger = logger;
        }

        [HttpPost("payment-gateway")]
        public async Task<IActionResult> PaymentGatewayWebhook()
        {
            try
            {
                // Read the raw request body
                using var reader = new StreamReader(Request.Body, Encoding.UTF8);
                var payload = await reader.ReadToEndAsync();

                _logger.LogInformation("Received webhook payload: {Payload}", payload);

                // Get signature from headers
                var signature = Request.Headers["X-Signature"].FirstOrDefault() ?? 
                               Request.Headers["X-Razorpay-Signature"].FirstOrDefault() ??
                               Request.Headers["Authorization"].FirstOrDefault();

                if (string.IsNullOrEmpty(signature))
                {
                    _logger.LogWarning("Webhook signature missing");
                    return BadRequest("Missing signature");
                }

                // Verify webhook signature
                var isValid = await _paymentService.VerifyWebhookAsync(signature, payload);
                if (!isValid)
                {
                    _logger.LogWarning("Invalid webhook signature");
                    return Unauthorized("Invalid signature");
                }

                // Parse webhook payload
                var webhookData = System.Text.Json.JsonSerializer.Deserialize<WebhookPayload>(payload);
                if (webhookData == null)
                {
                    _logger.LogWarning("Failed to parse webhook payload");
                    return BadRequest("Invalid payload format");
                }

                _logger.LogInformation("Processing webhook for transaction {TransactionId}", webhookData.TransactionId);

                // Find the transaction
                var transaction = await _context.Transactions
                    .Include(t => t.UserProfile)
                    .FirstOrDefaultAsync(t => t.TransactionId == webhookData.TransactionId);

                if (transaction == null)
                {
                    _logger.LogWarning("Transaction not found: {TransactionId}", webhookData.TransactionId);
                    return NotFound("Transaction not found");
                }

                // Update transaction status based on webhook
                var previousStatus = transaction.Status;
                transaction.Status = webhookData.Status.ToLower() switch
                {
                    "success" or "completed" or "captured" => TransactionStatus.Completed,
                    "failed" or "rejected" or "cancelled" => TransactionStatus.Failed,
                    "pending" or "processing" => TransactionStatus.Processing,
                    _ => TransactionStatus.Pending
                };

                transaction.PaymentGatewayId = webhookData.PaymentId;
                transaction.PaymentGatewayResponse = webhookData.Status;
                transaction.UpdatedAt = DateTime.UtcNow;

                if (transaction.Status == TransactionStatus.Completed)
                {
                    transaction.CompletedAt = DateTime.UtcNow;
                }

                await _context.SaveChangesAsync();

                _logger.LogInformation("Transaction {TransactionId} status updated from {PreviousStatus} to {NewStatus}", 
                    transaction.TransactionId, previousStatus, transaction.Status);

                // Send notifications
                await SendWebhookNotifications(transaction, previousStatus);

                // Log webhook processing
                await LogWebhookEvent(webhookData, transaction);

                return Ok(new { Status = "success", Message = "Webhook processed successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing webhook");
                return StatusCode(500, "Internal server error");
            }
        }

        [HttpPost("test-webhook")]
        public async Task<IActionResult> TestWebhook([FromBody] TestWebhookRequest request)
        {
            try
            {
                var transaction = await _context.Transactions
                    .Include(t => t.UserProfile)
                    .FirstOrDefaultAsync(t => t.TransactionId == request.TransactionId);

                if (transaction == null)
                {
                    return NotFound("Transaction not found");
                }

                // Simulate webhook payload
                var webhookPayload = new WebhookPayload
                {
                    EventType = "payment.completed",
                    TransactionId = transaction.TransactionId,
                    PaymentId = transaction.PaymentGatewayId ?? $"PG_{Guid.NewGuid():N}",
                    Status = request.Status,
                    Amount = transaction.Amount,
                    Currency = "INR",
                    Timestamp = DateTime.UtcNow,
                    Data = new Dictionary<string, object>
                    {
                        { "test_mode", true },
                        { "simulated", true }
                    }
                };

                // Process the test webhook
                var previousStatus = transaction.Status;
                transaction.Status = request.Status.ToLower() switch
                {
                    "success" or "completed" => TransactionStatus.Completed,
                    "failed" => TransactionStatus.Failed,
                    "processing" => TransactionStatus.Processing,
                    _ => TransactionStatus.Pending
                };

                transaction.UpdatedAt = DateTime.UtcNow;
                if (transaction.Status == TransactionStatus.Completed)
                {
                    transaction.CompletedAt = DateTime.UtcNow;
                }

                await _context.SaveChangesAsync();

                // Send notifications
                await SendWebhookNotifications(transaction, previousStatus);

                return Ok(new
                {
                    Message = "Test webhook processed successfully",
                    TransactionId = transaction.TransactionId,
                    PreviousStatus = previousStatus.ToString(),
                    NewStatus = transaction.Status.ToString()
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing test webhook");
                return StatusCode(500, "Internal server error");
            }
        }

        private async Task SendWebhookNotifications(Transaction transaction, TransactionStatus previousStatus)
        {
            try
            {
                // Send transaction notification
                await _notificationService.SendTransactionNotificationAsync(
                    transaction.UserProfile.UserId, transaction);

                // Send popup notification for status changes
                if (previousStatus != transaction.Status)
                {
                    var title = transaction.Status switch
                    {
                        TransactionStatus.Completed => "Payment Successful!",
                        TransactionStatus.Failed => "Payment Failed",
                        TransactionStatus.Processing => "Payment Processing",
                        _ => "Payment Update"
                    };

                    var message = transaction.Status switch
                    {
                        TransactionStatus.Completed => $"Your payment of ₹{transaction.Amount} to {transaction.RecipientMobile} has been completed successfully.",
                        TransactionStatus.Failed => $"Your payment of ₹{transaction.Amount} to {transaction.RecipientMobile} has failed. Please try again.",
                        TransactionStatus.Processing => $"Your payment of ₹{transaction.Amount} to {transaction.RecipientMobile} is being processed.",
                        _ => $"Your payment status has been updated to {transaction.Status.ToString().ToLower()}."
                    };

                    await _notificationService.SendPopupNotificationAsync(
                        transaction.UserProfile.UserId, title, message);
                }

                // Send voice alert for completed transactions
                if (transaction.Status == TransactionStatus.Completed)
                {
                    await _notificationService.SendVoiceAlertAsync(
                        transaction.RecipientMobile,
                        $"You have received {transaction.Amount} rupees from {transaction.UserProfile.FullName}");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error sending webhook notifications for transaction {TransactionId}", 
                    transaction.TransactionId);
            }
        }

        private async Task LogWebhookEvent(WebhookPayload webhookData, Transaction transaction)
        {
            try
            {
                // In a real implementation, you might want to store webhook events in a separate table
                // for audit and debugging purposes
                _logger.LogInformation("Webhook event logged: {EventType} for transaction {TransactionId} with status {Status}", 
                    webhookData.EventType, webhookData.TransactionId, webhookData.Status);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error logging webhook event");
            }
        }
    }

    public class TestWebhookRequest
    {
        public string TransactionId { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
    }
}
