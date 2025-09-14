using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using AbhiPay.Data;
using AbhiPay.Models;
using AbhiPay.Services;
using System.Security.Claims;
using System.ComponentModel.DataAnnotations;

namespace AbhiPay.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class PaymentController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly IPaymentService _paymentService;
        private readonly IKYCService _kycService;
        private readonly INotificationService _notificationService;
        private readonly ILogger<PaymentController> _logger;

        public PaymentController(
            ApplicationDbContext context,
            UserManager<IdentityUser> userManager,
            IPaymentService paymentService,
            IKYCService kycService,
            INotificationService notificationService,
            ILogger<PaymentController> logger)
        {
            _context = context;
            _userManager = userManager;
            _paymentService = paymentService;
            _kycService = kycService;
            _notificationService = notificationService;
            _logger = logger;
        }

        [HttpPost("send-money")]
        public async Task<IActionResult> SendMoney([FromBody] SendMoneyRequest request)
        {
            try
            {
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized("User not authenticated");
                }

                // Validate request
                if (!ModelState.IsValid)
                {
                    return BadRequest(ModelState);
                }

                // Validate amount
                if (request.Amount <= 0 || request.Amount > 100000)
                {
                    return BadRequest("Invalid transaction amount. Amount must be between ₹1 and ₹1,00,000");
                }

                // Validate mobile number format
                if (!IsValidMobileNumber(request.RecipientMobile))
                {
                    return BadRequest("Invalid recipient mobile number format");
                }

                var userProfile = await _context.UserProfiles
                    .Include(up => up.BankAccounts)
                    .Include(up => up.Wallet)
                    .FirstOrDefaultAsync(up => up.UserId == userId);

                if (userProfile == null)
                {
                    return NotFound("User profile not found");
                }

                if (userProfile.KYCStatus != KYCStatus.Verified)
                {
                    return BadRequest("KYC verification required to send money");
                }

                if (!userProfile.BankAccounts.Any(ba => ba.IsVerified))
                {
                    return BadRequest("No verified bank account found");
                }

                // Check wallet balance
                if (userProfile.Wallet == null)
                {
                    return BadRequest("Wallet not found. Please contact support.");
                }

                if (userProfile.Wallet.Balance < request.Amount)
                {
                    return BadRequest($"Insufficient balance. Available: ₹{userProfile.Wallet.Balance}, Required: ₹{request.Amount}");
                }

                // Check daily and monthly limits
                var today = DateTime.UtcNow.Date;
                var monthStart = new DateTime(today.Year, today.Month, 1);
                
                if (userProfile.Wallet.LastResetDate.Date < today)
                {
                    userProfile.Wallet.DailyUsed = 0;
                    userProfile.Wallet.LastResetDate = today;
                }

                if (userProfile.Wallet.LastResetDate < monthStart)
                {
                    userProfile.Wallet.MonthlyUsed = 0;
                }

                if (userProfile.Wallet.DailyUsed + request.Amount > userProfile.Wallet.DailyLimit)
                {
                    return BadRequest($"Transaction exceeds daily limit. Daily limit: ₹{userProfile.Wallet.DailyLimit}, Used: ₹{userProfile.Wallet.DailyUsed}");
                }

                if (userProfile.Wallet.MonthlyUsed + request.Amount > userProfile.Wallet.MonthlyLimit)
                {
                    return BadRequest($"Transaction exceeds monthly limit. Monthly limit: ₹{userProfile.Wallet.MonthlyLimit}, Used: ₹{userProfile.Wallet.MonthlyUsed}");
                }

                // Check if recipient is the same as sender
                if (request.RecipientMobile == userProfile.MobileNumber)
                {
                    return BadRequest("Cannot send money to yourself");
                }

                // Create transaction
                var transaction = new Transaction
                {
                    UserProfileId = userProfile.Id,
                    TransactionId = await _paymentService.GenerateTransactionIdAsync(),
                    RecipientMobile = request.RecipientMobile,
                    RecipientName = request.RecipientName,
                    Amount = request.Amount,
                    Description = request.Description,
                    Status = TransactionStatus.Pending,
                    Type = TransactionType.Send
                };

                _context.Transactions.Add(transaction);
                await _context.SaveChangesAsync();

                _logger.LogInformation("Transaction created: {TransactionId} for user {UserId}", 
                    transaction.TransactionId, userId);

                // Process payment
                var paymentResponse = await _paymentService.ProcessPaymentAsync(transaction);

                // Update transaction with payment response
                transaction.PaymentGatewayId = paymentResponse.PaymentId;
                transaction.PaymentGatewayResponse = paymentResponse.Status;
                transaction.Status = paymentResponse.Status == "success" ? TransactionStatus.Completed : TransactionStatus.Failed;
                transaction.CompletedAt = paymentResponse.Status == "success" ? DateTime.UtcNow : (DateTime?)null;
                transaction.UpdatedAt = DateTime.UtcNow;

                // Update wallet balance if transaction is successful
                if (paymentResponse.Status == "success")
                {
                    userProfile.Wallet.Balance -= request.Amount;
                    userProfile.Wallet.DailyUsed += request.Amount;
                    userProfile.Wallet.MonthlyUsed += request.Amount;
                    userProfile.Wallet.UpdatedAt = DateTime.UtcNow;
                }

                await _context.SaveChangesAsync();

                // Send notification
                await _notificationService.SendTransactionNotificationAsync(userId, transaction);

                // Send popup notification
                await _notificationService.SendPopupNotificationAsync(
                    userId,
                    "Transaction " + (paymentResponse.Status == "success" ? "Successful" : "Failed"),
                    paymentResponse.Message);

                return Ok(new
                {
                    TransactionId = transaction.TransactionId,
                    Status = transaction.Status.ToString(),
                    Amount = transaction.Amount,
                    RecipientMobile = transaction.RecipientMobile,
                    Message = paymentResponse.Message,
                    Timestamp = transaction.CreatedAt,
                    CompletedAt = transaction.CompletedAt
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing send money request");
                return StatusCode(500, "Internal server error");
            }
        }

        [HttpPost("webhook")]
        public async Task<IActionResult> Webhook([FromBody] WebhookPayload webhook)
        {
            try
            {
                var signature = Request.Headers["X-Signature"].FirstOrDefault();
                if (string.IsNullOrEmpty(signature))
                {
                    return BadRequest("Missing signature");
                }

                var payload = await new StreamReader(Request.Body).ReadToEndAsync();
                var isValid = await _paymentService.VerifyWebhookAsync(signature, payload);

                if (!isValid)
                {
                    return Unauthorized("Invalid signature");
                }

                var response = await _paymentService.HandleWebhookAsync(webhook);

                // Update transaction status
                var transaction = await _context.Transactions
                    .Include(t => t.UserProfile)
                    .ThenInclude(up => up.Wallet)
                    .FirstOrDefaultAsync(t => t.TransactionId == webhook.TransactionId);

                if (transaction != null)
                {
                    var previousStatus = transaction.Status;
                    transaction.Status = webhook.Status == "success" ? TransactionStatus.Completed : TransactionStatus.Failed;
                    transaction.CompletedAt = webhook.Status == "success" ? DateTime.UtcNow : (DateTime?)null;
                    transaction.UpdatedAt = DateTime.UtcNow;

                    // Update wallet balance if status changed from pending/processing to completed
                    if (webhook.Status == "success" && 
                        (previousStatus == TransactionStatus.Pending || previousStatus == TransactionStatus.Processing))
                    {
                        if (transaction.UserProfile.Wallet != null)
                        {
                            transaction.UserProfile.Wallet.Balance -= transaction.Amount;
                            transaction.UserProfile.Wallet.DailyUsed += transaction.Amount;
                            transaction.UserProfile.Wallet.MonthlyUsed += transaction.Amount;
                            transaction.UserProfile.Wallet.UpdatedAt = DateTime.UtcNow;
                        }
                    }

                    await _context.SaveChangesAsync();

                    // Send notification
                    if (transaction.UserProfile != null)
                    {
                        await _notificationService.SendTransactionNotificationAsync(transaction.UserProfile.UserId, transaction);
                    }
                }

                return Ok(new { Status = "success" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing webhook");
                return StatusCode(500, "Internal server error");
            }
        }

        [HttpGet("transactions")]
        public async Task<IActionResult> GetTransactions()
        {
            try
            {
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized("User not authenticated");
                }

                var userProfile = await _context.UserProfiles
                    .FirstOrDefaultAsync(up => up.UserId == userId);

                if (userProfile == null)
                {
                    return NotFound("User profile not found");
                }

                var transactions = await _context.Transactions
                    .Where(t => t.UserProfileId == userProfile.Id)
                    .OrderByDescending(t => t.CreatedAt)
                    .Select(t => new
                    {
                        t.TransactionId,
                        t.RecipientMobile,
                        t.RecipientName,
                        t.Amount,
                        t.Description,
                        t.Status,
                        t.Type,
                        t.CreatedAt,
                        t.CompletedAt
                    })
                    .ToListAsync();

                return Ok(transactions);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving transactions");
                return StatusCode(500, "Internal server error");
            }
        }

        private bool IsValidMobileNumber(string mobileNumber)
        {
            return !string.IsNullOrEmpty(mobileNumber) && 
                   mobileNumber.Length == 10 && 
                   mobileNumber.All(char.IsDigit);
        }
    }

    public class SendMoneyRequest
    {
        [Required]
        [StringLength(10, MinimumLength = 10)]
        public string RecipientMobile { get; set; } = string.Empty;
        
        [StringLength(100)]
        public string? RecipientName { get; set; }
        
        [Required]
        [Range(1.0, 100000.0, ErrorMessage = "Amount must be between ₹1 and ₹1,00,000")]
        public decimal Amount { get; set; }
        
        [StringLength(200)]
        public string? Description { get; set; }
    }
}
