using AbhiPay.Models;
using AbhiPay.Hubs;
using AbhiPay.Data;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace AbhiPay.Services
{
    public class NotificationService : INotificationService
    {
        private readonly IHubContext<NotificationHub> _hubContext;
        private readonly ApplicationDbContext _context;
        private readonly ILogger<NotificationService> _logger;

        public NotificationService(IHubContext<NotificationHub> hubContext, ApplicationDbContext context, ILogger<NotificationService> logger)
        {
            _hubContext = hubContext;
            _context = context;
            _logger = logger;
        }

        public async Task SendTransactionNotificationAsync(string userId, Transaction transaction)
        {
            try
            {
                var notification = new
                {
                    Type = "transaction",
                    Title = $"Transaction {transaction.Status}",
                    Message = $"Your transaction of ₹{transaction.Amount} to {transaction.RecipientMobile} has been {transaction.Status.ToString().ToLower()}",
                    TransactionId = transaction.TransactionId,
                    Amount = transaction.Amount,
                    Status = transaction.Status.ToString(),
                    Timestamp = DateTime.UtcNow
                };

                // Save notification to database
                var dbNotification = new Notification
                {
                    UserId = userId,
                    Title = notification.Title,
                    Message = notification.Message,
                    Type = "transaction",
                    TransactionId = transaction.TransactionId,
                    AdditionalData = System.Text.Json.JsonSerializer.Serialize(new { transaction.Amount, transaction.RecipientMobile })
                };

                _context.Notifications.Add(dbNotification);
                await _context.SaveChangesAsync();

                // Send real-time notification
                await _hubContext.Clients.User(userId).SendAsync("ReceiveNotification", notification);
                
                // Send voice alert
                await SendVoiceAlertAsync(transaction.RecipientMobile, 
                    $"Transaction of {transaction.Amount} rupees has been {transaction.Status.ToString().ToLower()}");

                _logger.LogInformation("Transaction notification sent to user {UserId}", userId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error sending transaction notification to user {UserId}", userId);
            }
        }

        public async Task SendKYCStatusNotificationAsync(string userId, KYCStatus status)
        {
            try
            {
                var message = status switch
                {
                    KYCStatus.Verified => "Your KYC verification has been completed successfully!",
                    KYCStatus.Rejected => "Your KYC verification was rejected. Please check your documents and try again.",
                    KYCStatus.InProgress => "Your KYC verification is in progress. We'll notify you once it's complete.",
                    _ => "Your KYC verification is pending. Please complete the required documents."
                };

                var notification = new
                {
                    Type = "kyc",
                    Title = "KYC Status Update",
                    Message = message,
                    Status = status.ToString(),
                    Timestamp = DateTime.UtcNow
                };

                // Save notification to database
                var dbNotification = new Notification
                {
                    UserId = userId,
                    Title = notification.Title,
                    Message = notification.Message,
                    Type = "kyc",
                    AdditionalData = System.Text.Json.JsonSerializer.Serialize(new { Status = status.ToString() })
                };

                _context.Notifications.Add(dbNotification);
                await _context.SaveChangesAsync();

                // Send real-time notification
                await _hubContext.Clients.User(userId).SendAsync("ReceiveNotification", notification);
                _logger.LogInformation("KYC status notification sent to user {UserId}", userId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error sending KYC status notification to user {UserId}", userId);
            }
        }

        public async Task SendVoiceAlertAsync(string mobileNumber, string message)
        {
            try
            {
                _logger.LogInformation("Voice alert sent to {MobileNumber}: {Message}", mobileNumber, message);
                
                // In real implementation, this would integrate with voice services like:
                // - Twilio Voice API
                // - AWS Polly + Amazon Connect
                // - Google Cloud Text-to-Speech
                // - Azure Cognitive Services Speech
                
                // Simulate voice alert processing with different scenarios
                await SimulateVoiceAlert(mobileNumber, message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error sending voice alert to {MobileNumber}", mobileNumber);
            }
        }

        private async Task SimulateVoiceAlert(string mobileNumber, string message)
        {
            try
            {
                // Simulate different voice alert scenarios
                var alertType = message.ToLower().Contains("received") ? "receive" : "send";
                
                var voiceMessage = alertType switch
                {
                    "receive" => $"Namaste! You have received {ExtractAmount(message)} rupees. Thank you for using AbhiPay.",
                    "send" => $"Namaste! Your payment of {ExtractAmount(message)} rupees has been processed successfully. Thank you for using AbhiPay.",
                    _ => $"Namaste! {message}. Thank you for using AbhiPay."
                };

                // Simulate voice call processing time
                await Task.Delay(1000);
                
                _logger.LogInformation("Voice alert processed for {MobileNumber}: {VoiceMessage}", 
                    mobileNumber, voiceMessage);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error simulating voice alert");
            }
        }

        private string ExtractAmount(string message)
        {
            // Simple regex to extract amount from message
            var match = System.Text.RegularExpressions.Regex.Match(message, @"₹?(\d+(?:\.\d{2})?)");
            return match.Success ? $"₹{match.Groups[1].Value}" : "money";
        }

        public async Task SendPopupNotificationAsync(string userId, string title, string message)
        {
            try
            {
                var notification = new
                {
                    Type = "popup",
                    Title = title,
                    Message = message,
                    Timestamp = DateTime.UtcNow
                };

                await _hubContext.Clients.User(userId).SendAsync("ReceivePopup", notification);
                _logger.LogInformation("Popup notification sent to user {UserId}", userId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error sending popup notification to user {UserId}", userId);
            }
        }
    }
}
