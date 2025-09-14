using Microsoft.AspNetCore.Mvc;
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
    public class WalletController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly INotificationService _notificationService;
        private readonly ILogger<WalletController> _logger;

        public WalletController(
            ApplicationDbContext context,
            INotificationService notificationService,
            ILogger<WalletController> logger)
        {
            _context = context;
            _notificationService = notificationService;
            _logger = logger;
        }

        [HttpGet("balance")]
        public async Task<IActionResult> GetWalletBalance()
        {
            try
            {
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized("User not authenticated");
                }

                var userProfile = await _context.UserProfiles
                    .Include(up => up.Wallet)
                    .FirstOrDefaultAsync(up => up.UserId == userId);

                if (userProfile == null)
                {
                    return NotFound("User profile not found");
                }

                if (userProfile.Wallet == null)
                {
                    return NotFound("Wallet not found");
                }

                // Reset daily/monthly limits if needed
                await ResetLimitsIfNeeded(userProfile.Wallet);

                return Ok(new
                {
                    Balance = userProfile.Wallet.Balance,
                    DailyLimit = userProfile.Wallet.DailyLimit,
                    MonthlyLimit = userProfile.Wallet.MonthlyLimit,
                    DailyUsed = userProfile.Wallet.DailyUsed,
                    MonthlyUsed = userProfile.Wallet.MonthlyUsed,
                    DailyRemaining = userProfile.Wallet.DailyLimit - userProfile.Wallet.DailyUsed,
                    MonthlyRemaining = userProfile.Wallet.MonthlyLimit - userProfile.Wallet.MonthlyUsed
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving wallet balance");
                return StatusCode(500, "Internal server error");
            }
        }

        [HttpPost("add-money")]
        public async Task<IActionResult> AddMoney([FromBody] AddMoneyRequest request)
        {
            try
            {
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized("User not authenticated");
                }

                if (request.Amount <= 0 || request.Amount > 100000)
                {
                    return BadRequest("Invalid amount. Amount must be between ₹1 and ₹1,00,000");
                }

                var userProfile = await _context.UserProfiles
                    .Include(up => up.Wallet)
                    .FirstOrDefaultAsync(up => up.UserId == userId);

                if (userProfile == null)
                {
                    return NotFound("User profile not found");
                }

                if (userProfile.Wallet == null)
                {
                    return NotFound("Wallet not found");
                }

                // Reset limits if needed
                await ResetLimitsIfNeeded(userProfile.Wallet);

                // Add money to wallet
                userProfile.Wallet.Balance += request.Amount;
                userProfile.Wallet.UpdatedAt = DateTime.UtcNow;

                // Create transaction record
                var transaction = new Transaction
                {
                    UserProfileId = userProfile.Id,
                    TransactionId = $"ADD_{DateTime.UtcNow:yyyyMMddHHmmss}_{Random.Shared.Next(1000, 9999)}",
                    RecipientMobile = userProfile.MobileNumber,
                    RecipientName = userProfile.FullName,
                    Amount = request.Amount,
                    Description = "Add money to wallet",
                    Status = TransactionStatus.Completed,
                    Type = TransactionType.AddMoney,
                    CompletedAt = DateTime.UtcNow
                };

                _context.Transactions.Add(transaction);
                await _context.SaveChangesAsync();

                // Send notification
                await _notificationService.SendPopupNotificationAsync(
                    userId,
                    "Money Added Successfully",
                    $"₹{request.Amount} has been added to your wallet. New balance: ₹{userProfile.Wallet.Balance}");

                return Ok(new
                {
                    Message = "Money added successfully",
                    Amount = request.Amount,
                    NewBalance = userProfile.Wallet.Balance,
                    TransactionId = transaction.TransactionId
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error adding money to wallet");
                return StatusCode(500, "Internal server error");
            }
        }

        [HttpPost("withdraw")]
        public async Task<IActionResult> WithdrawMoney([FromBody] WithdrawMoneyRequest request)
        {
            try
            {
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized("User not authenticated");
                }

                if (request.Amount <= 0 || request.Amount > 100000)
                {
                    return BadRequest("Invalid amount. Amount must be between ₹1 and ₹1,00,000");
                }

                var userProfile = await _context.UserProfiles
                    .Include(up => up.Wallet)
                    .Include(up => up.BankAccounts)
                    .FirstOrDefaultAsync(up => up.UserId == userId);

                if (userProfile == null)
                {
                    return NotFound("User profile not found");
                }

                if (userProfile.Wallet == null)
                {
                    return NotFound("Wallet not found");
                }

                if (userProfile.Wallet.Balance < request.Amount)
                {
                    return BadRequest($"Insufficient balance. Available: ₹{userProfile.Wallet.Balance}, Required: ₹{request.Amount}");
                }

                // Reset limits if needed
                await ResetLimitsIfNeeded(userProfile.Wallet);

                // Check daily and monthly limits
                if (userProfile.Wallet.DailyUsed + request.Amount > userProfile.Wallet.DailyLimit)
                {
                    return BadRequest($"Withdrawal exceeds daily limit. Daily limit: ₹{userProfile.Wallet.DailyLimit}, Used: ₹{userProfile.Wallet.DailyUsed}");
                }

                if (userProfile.Wallet.MonthlyUsed + request.Amount > userProfile.Wallet.MonthlyLimit)
                {
                    return BadRequest($"Withdrawal exceeds monthly limit. Monthly limit: ₹{userProfile.Wallet.MonthlyLimit}, Used: ₹{userProfile.Wallet.MonthlyUsed}");
                }

                // Find the bank account to withdraw to
                var bankAccount = userProfile.BankAccounts.FirstOrDefault(ba => ba.Id == request.BankAccountId && ba.IsVerified);
                if (bankAccount == null)
                {
                    return BadRequest("Invalid or unverified bank account");
                }

                // Deduct money from wallet
                userProfile.Wallet.Balance -= request.Amount;
                userProfile.Wallet.DailyUsed += request.Amount;
                userProfile.Wallet.MonthlyUsed += request.Amount;
                userProfile.Wallet.UpdatedAt = DateTime.UtcNow;

                // Create transaction record
                var transaction = new Transaction
                {
                    UserProfileId = userProfile.Id,
                    TransactionId = $"WDR_{DateTime.UtcNow:yyyyMMddHHmmss}_{Random.Shared.Next(1000, 9999)}",
                    RecipientMobile = userProfile.MobileNumber,
                    RecipientName = userProfile.FullName,
                    Amount = request.Amount,
                    Description = $"Withdraw to {bankAccount.BankName} - {bankAccount.AccountNumber}",
                    Status = TransactionStatus.Completed,
                    Type = TransactionType.Withdraw,
                    CompletedAt = DateTime.UtcNow
                };

                _context.Transactions.Add(transaction);
                await _context.SaveChangesAsync();

                // Send notification
                await _notificationService.SendPopupNotificationAsync(
                    userId,
                    "Withdrawal Successful",
                    $"₹{request.Amount} has been withdrawn to your {bankAccount.BankName} account. New balance: ₹{userProfile.Wallet.Balance}");

                return Ok(new
                {
                    Message = "Withdrawal successful",
                    Amount = request.Amount,
                    NewBalance = userProfile.Wallet.Balance,
                    TransactionId = transaction.TransactionId,
                    BankAccount = new
                    {
                        bankAccount.BankName,
                        bankAccount.AccountNumber
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error withdrawing money from wallet");
                return StatusCode(500, "Internal server error");
            }
        }

        [HttpGet("limits")]
        public async Task<IActionResult> GetLimits()
        {
            try
            {
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized("User not authenticated");
                }

                var userProfile = await _context.UserProfiles
                    .Include(up => up.Wallet)
                    .FirstOrDefaultAsync(up => up.UserId == userId);

                if (userProfile?.Wallet == null)
                {
                    return NotFound("Wallet not found");
                }

                // Reset limits if needed
                await ResetLimitsIfNeeded(userProfile.Wallet);

                return Ok(new
                {
                    DailyLimit = userProfile.Wallet.DailyLimit,
                    MonthlyLimit = userProfile.Wallet.MonthlyLimit,
                    DailyUsed = userProfile.Wallet.DailyUsed,
                    MonthlyUsed = userProfile.Wallet.MonthlyUsed,
                    DailyRemaining = userProfile.Wallet.DailyLimit - userProfile.Wallet.DailyUsed,
                    MonthlyRemaining = userProfile.Wallet.MonthlyLimit - userProfile.Wallet.MonthlyUsed
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving wallet limits");
                return StatusCode(500, "Internal server error");
            }
        }

        private async Task ResetLimitsIfNeeded(Wallet wallet)
        {
            var today = DateTime.UtcNow.Date;
            var monthStart = new DateTime(today.Year, today.Month, 1);
            var needsUpdate = false;

            if (wallet.LastResetDate.Date < today)
            {
                wallet.DailyUsed = 0;
                wallet.LastResetDate = today;
                needsUpdate = true;
            }

            if (wallet.LastResetDate < monthStart)
            {
                wallet.MonthlyUsed = 0;
                needsUpdate = true;
            }

            if (needsUpdate)
            {
                wallet.UpdatedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
            }
        }
    }

    public class AddMoneyRequest
    {
        [Required]
        [Range(1, 100000, ErrorMessage = "Amount must be between ₹1 and ₹1,00,000")]
        public decimal Amount { get; set; }
    }

    public class WithdrawMoneyRequest
    {
        [Required]
        [Range(1, 100000, ErrorMessage = "Amount must be between ₹1 and ₹1,00,000")]
        public decimal Amount { get; set; }

        [Required]
        public int BankAccountId { get; set; }
    }
}
