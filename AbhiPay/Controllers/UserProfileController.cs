using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using AbhiPay.Data;
using AbhiPay.Models;
using AbhiPay.Services;
using System.Security.Claims;

namespace AbhiPay.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class UserProfileController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly IKYCService _kycService;
        private readonly INotificationService _notificationService;
        private readonly ILogger<UserProfileController> _logger;

        public UserProfileController(
            ApplicationDbContext context,
            UserManager<IdentityUser> userManager,
            IKYCService kycService,
            INotificationService notificationService,
            ILogger<UserProfileController> logger)
        {
            _context = context;
            _userManager = userManager;
            _kycService = kycService;
            _notificationService = notificationService;
            _logger = logger;
        }

        [HttpPost("create-profile")]
        public async Task<IActionResult> CreateProfile([FromBody] CreateProfileRequest request)
        {
            try
            {
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized("User not authenticated");
                }

                // Check if profile already exists
                var existingProfile = await _context.UserProfiles
                    .FirstOrDefaultAsync(up => up.UserId == userId);

                if (existingProfile != null)
                {
                    return BadRequest("User profile already exists");
                }

                // Check if mobile number is already taken
                var existingMobile = await _context.UserProfiles
                    .FirstOrDefaultAsync(up => up.MobileNumber == request.MobileNumber);

                if (existingMobile != null)
                {
                    return BadRequest("Mobile number already registered");
                }

                var userProfile = new UserProfile
                {
                    UserId = userId,
                    MobileNumber = request.MobileNumber,
                    FullName = request.FullName,
                    DateOfBirth = request.DateOfBirth,
                    Address = request.Address
                };

                _context.UserProfiles.Add(userProfile);
                await _context.SaveChangesAsync();

                // Create wallet for the user
                var wallet = new Wallet
                {
                    UserProfileId = userProfile.Id,
                    Balance = 0,
                    DailyLimit = 100000,
                    MonthlyLimit = 1000000
                };

                _context.Wallets.Add(wallet);
                await _context.SaveChangesAsync();

                // Send welcome notification
                await _notificationService.SendPopupNotificationAsync(
                    userId,
                    "Welcome to AbhiPay!",
                    "Your profile has been created successfully. Please complete your KYC verification to start sending money.");

                return Ok(new
                {
                    Message = "Profile created successfully",
                    ProfileId = userProfile.Id,
                    KYCStatus = userProfile.KYCStatus.ToString(),
                    WalletBalance = wallet.Balance,
                    NextSteps = new[] { "Add bank account", "Complete KYC verification" }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating user profile");
                return StatusCode(500, "Internal server error");
            }
        }

        [HttpPost("add-bank-account")]
        public async Task<IActionResult> AddBankAccount([FromBody] AddBankAccountRequest request)
        {
            try
            {
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized("User not authenticated");
                }

                var userProfile = await _context.UserProfiles
                    .Include(up => up.BankAccounts)
                    .FirstOrDefaultAsync(up => up.UserId == userId);

                if (userProfile == null)
                {
                    return NotFound("User profile not found");
                }

                // Check if account already exists
                var existingAccount = userProfile.BankAccounts
                    .FirstOrDefault(ba => ba.AccountNumber == request.AccountNumber);

                if (existingAccount != null)
                {
                    return BadRequest("Bank account already exists");
                }

                var bankAccount = new BankAccount
                {
                    UserProfileId = userProfile.Id,
                    BankName = request.BankName,
                    AccountNumber = request.AccountNumber,
                    IFSC = request.IFSC,
                    AccountHolderName = request.AccountHolderName,
                    IsPrimary = !userProfile.BankAccounts.Any() // First account is primary
                };

                _context.BankAccounts.Add(bankAccount);
                await _context.SaveChangesAsync();

                // Start bank account verification process
                _ = Task.Run(async () =>
                {
                    try
                    {
                        var isVerified = await _kycService.VerifyBankAccountAsync(
                            bankAccount.AccountNumber,
                            bankAccount.IFSC,
                            bankAccount.AccountHolderName);

                        bankAccount.IsVerified = isVerified;
                        bankAccount.UpdatedAt = DateTime.UtcNow;
                        
                        await _context.SaveChangesAsync();

                        // Send notification about verification status
                        await _notificationService.SendPopupNotificationAsync(
                            userId,
                            "Bank Account Verification",
                            isVerified ? "Your bank account has been verified successfully!" : "Bank account verification failed. Please check your details.");
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error verifying bank account for user {UserId}", userId);
                    }
                });

                return Ok(new
                {
                    Message = "Bank account added successfully. Verification in progress.",
                    AccountId = bankAccount.Id,
                    IsPrimary = bankAccount.IsPrimary,
                    IsVerified = bankAccount.IsVerified
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error adding bank account");
                return StatusCode(500, "Internal server error");
            }
        }

        [HttpPost("submit-kyc")]
        public async Task<IActionResult> SubmitKYC([FromBody] SubmitKYCRequest request)
        {
            try
            {
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized("User not authenticated");
                }

                var userProfile = await _context.UserProfiles
                    .Include(up => up.BankAccounts)
                    .FirstOrDefaultAsync(up => up.UserId == userId);

                if (userProfile == null)
                {
                    return NotFound("User profile not found");
                }

                if (userProfile.BankAccounts.Count == 0)
                {
                    return BadRequest("Please add a bank account first");
                }

                // Update KYC information
                userProfile.AadharNumber = request.AadharNumber;
                userProfile.PANNumber = request.PANNumber;
                userProfile.KYCStatus = KYCStatus.InProgress;
                userProfile.UpdatedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync();

                // Process KYC verification asynchronously
                _ = Task.Run(async () =>
                {
                    try
                    {
                        var kycStatus = await _kycService.ProcessKYCAsync(userProfile);
                        
                        userProfile.KYCStatus = kycStatus;
                        userProfile.UpdatedAt = DateTime.UtcNow;
                        
                        await _context.SaveChangesAsync();
                        await _notificationService.SendKYCStatusNotificationAsync(userId, kycStatus);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error processing KYC for user {UserId}", userId);
                    }
                });

                return Ok(new
                {
                    Message = "KYC submitted successfully. Verification in progress.",
                    KYCStatus = userProfile.KYCStatus.ToString()
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error submitting KYC");
                return StatusCode(500, "Internal server error");
            }
        }

        [HttpGet("profile")]
        public async Task<IActionResult> GetProfile()
        {
            try
            {
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized("User not authenticated");
                }

                var userProfile = await _context.UserProfiles
                    .Include(up => up.BankAccounts)
                    .Include(up => up.Wallet)
                    .FirstOrDefaultAsync(up => up.UserId == userId);

                if (userProfile == null)
                {
                    return NotFound("User profile not found");
                }

                var profile = new
                {
                    userProfile.Id,
                    userProfile.MobileNumber,
                    userProfile.FullName,
                    userProfile.DateOfBirth,
                    userProfile.Address,
                    userProfile.KYCStatus,
                    userProfile.CreatedAt,
                    Wallet = userProfile.Wallet != null ? new
                    {
                        userProfile.Wallet.Balance,
                        userProfile.Wallet.DailyLimit,
                        userProfile.Wallet.MonthlyLimit,
                        userProfile.Wallet.DailyUsed,
                        userProfile.Wallet.MonthlyUsed
                    } : null,
                    BankAccounts = userProfile.BankAccounts.Select(ba => new
                    {
                        ba.Id,
                        ba.BankName,
                        ba.AccountNumber,
                        ba.IFSC,
                        ba.AccountHolderName,
                        ba.IsPrimary,
                        ba.IsVerified
                    })
                };

                return Ok(profile);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving user profile");
                return StatusCode(500, "Internal server error");
            }
        }
    }

    public class CreateProfileRequest
    {
        public string MobileNumber { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public DateTime DateOfBirth { get; set; }
        public string? Address { get; set; }
    }

    public class AddBankAccountRequest
    {
        public string BankName { get; set; } = string.Empty;
        public string AccountNumber { get; set; } = string.Empty;
        public string IFSC { get; set; } = string.Empty;
        public string AccountHolderName { get; set; } = string.Empty;
    }

    public class SubmitKYCRequest
    {
        public string AadharNumber { get; set; } = string.Empty;
        public string PANNumber { get; set; } = string.Empty;
    }
}
