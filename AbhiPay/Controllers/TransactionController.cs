using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using AbhiPay.Data;
using AbhiPay.Models;
using AbhiPay.Services;
using System.Security.Claims;

namespace AbhiPay.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class TransactionController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly INotificationService _notificationService;
        private readonly ILogger<TransactionController> _logger;

        public TransactionController(
            ApplicationDbContext context,
            INotificationService notificationService,
            ILogger<TransactionController> logger)
        {
            _context = context;
            _notificationService = notificationService;
            _logger = logger;
        }

        [HttpGet("history")]
        public async Task<IActionResult> GetTransactionHistory([FromQuery] TransactionHistoryRequest request)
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

                var query = _context.Transactions
                    .Where(t => t.UserProfileId == userProfile.Id)
                    .AsQueryable();

                // Apply filters
                if (request.Status.HasValue)
                {
                    query = query.Where(t => t.Status == request.Status.Value);
                }

                if (request.Type.HasValue)
                {
                    query = query.Where(t => t.Type == request.Type.Value);
                }

                if (request.StartDate.HasValue)
                {
                    query = query.Where(t => t.CreatedAt >= request.StartDate.Value);
                }

                if (request.EndDate.HasValue)
                {
                    query = query.Where(t => t.CreatedAt <= request.EndDate.Value);
                }

                if (request.MinAmount.HasValue)
                {
                    query = query.Where(t => t.Amount >= request.MinAmount.Value);
                }

                if (request.MaxAmount.HasValue)
                {
                    query = query.Where(t => t.Amount <= request.MaxAmount.Value);
                }

                if (!string.IsNullOrEmpty(request.SearchTerm))
                {
                    query = query.Where(t => 
                        t.RecipientMobile.Contains(request.SearchTerm) ||
                        (t.RecipientName != null && t.RecipientName.Contains(request.SearchTerm)) ||
                        (t.Description != null && t.Description.Contains(request.SearchTerm)) ||
                        t.TransactionId.Contains(request.SearchTerm));
                }

                // Get total count for pagination
                var totalCount = await query.CountAsync();

                // Apply pagination
                var pageSize = Math.Min(request.PageSize ?? 20, 100); // Max 100 items per page
                var pageNumber = request.PageNumber ?? 1;
                var skip = (pageNumber - 1) * pageSize;

                var transactions = await query
                    .OrderByDescending(t => t.CreatedAt)
                    .Skip(skip)
                    .Take(pageSize)
                    .Select(t => new
                    {
                        t.Id,
                        t.TransactionId,
                        t.RecipientMobile,
                        t.RecipientName,
                        t.Amount,
                        t.Description,
                        t.Status,
                        t.Type,
                        t.CreatedAt,
                        t.CompletedAt,
                        t.UpdatedAt,
                        t.PaymentGatewayId,
                        IsRecent = t.CreatedAt > DateTime.UtcNow.AddHours(-1)
                    })
                    .ToListAsync();

                // Calculate summary statistics
                var summary = await CalculateTransactionSummary(userProfile.Id, request);

                return Ok(new
                {
                    Transactions = transactions,
                    Pagination = new
                    {
                        PageNumber = pageNumber,
                        PageSize = pageSize,
                        TotalCount = totalCount,
                        TotalPages = (int)Math.Ceiling((double)totalCount / pageSize),
                        HasNextPage = pageNumber * pageSize < totalCount,
                        HasPreviousPage = pageNumber > 1
                    },
                    Summary = summary
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving transaction history");
                return StatusCode(500, "Internal server error");
            }
        }

        [HttpGet("recent")]
        public async Task<IActionResult> GetRecentTransactions()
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

                var recentTransactions = await _context.Transactions
                    .Where(t => t.UserProfileId == userProfile.Id)
                    .OrderByDescending(t => t.CreatedAt)
                    .Take(10)
                    .Select(t => new
                    {
                        t.TransactionId,
                        t.RecipientMobile,
                        t.RecipientName,
                        t.Amount,
                        t.Status,
                        t.Type,
                        t.CreatedAt,
                        t.CompletedAt,
                        TimeAgo = GetTimeAgo(t.CreatedAt)
                    })
                    .ToListAsync();

                return Ok(recentTransactions);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving recent transactions");
                return StatusCode(500, "Internal server error");
            }
        }

        [HttpGet("{transactionId}")]
        public async Task<IActionResult> GetTransactionDetails(string transactionId)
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

                var transaction = await _context.Transactions
                    .Where(t => t.TransactionId == transactionId && t.UserProfileId == userProfile.Id)
                    .Select(t => new
                    {
                        t.Id,
                        t.TransactionId,
                        t.RecipientMobile,
                        t.RecipientName,
                        t.Amount,
                        t.Description,
                        t.Status,
                        t.Type,
                        t.CreatedAt,
                        t.CompletedAt,
                        t.UpdatedAt,
                        t.PaymentGatewayId,
                        t.PaymentGatewayResponse,
                        //ProcessingTime = t.CompletedAt.HasValue ? 
                        //    (t.CompletedAt.Value - t.CreatedAt).TotalSeconds : null,
                        //StatusHistory = new[]
                        //{
                        //    new { Status = "Pending", Timestamp = t.CreatedAt },
                        //    t.CompletedAt.HasValue ? new { Status = t.Status.ToString(), Timestamp = t.CompletedAt.Value } : null
                        //}.Where(s => s != null)
                    })
                    .FirstOrDefaultAsync();

                if (transaction == null)
                {
                    return NotFound("Transaction not found");
                }

                return Ok(transaction);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving transaction details for {TransactionId}", transactionId);
                return StatusCode(500, "Internal server error");
            }
        }

        [HttpGet("statistics")]
        public async Task<IActionResult> GetTransactionStatistics([FromQuery] StatisticsRequest request)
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

                var startDate = request.StartDate ?? DateTime.UtcNow.AddDays(-30);
                var endDate = request.EndDate ?? DateTime.UtcNow;

                var query = _context.Transactions
                    .Where(t => t.UserProfileId == userProfile.Id && 
                               t.CreatedAt >= startDate && 
                               t.CreatedAt <= endDate);

                var statistics = new
                {
                    TotalTransactions = await query.CountAsync(),
                    TotalAmount = await query.SumAsync(t => t.Amount),
                    SuccessfulTransactions = await query.CountAsync(t => t.Status == TransactionStatus.Completed),
                    FailedTransactions = await query.CountAsync(t => t.Status == TransactionStatus.Failed),
                    PendingTransactions = await query.CountAsync(t => t.Status == TransactionStatus.Pending),
                    AverageTransactionAmount = await query.AverageAsync(t => t.Amount),
                    DailyBreakdown = await GetDailyBreakdown(userProfile.Id, startDate, endDate),
                    StatusBreakdown = await GetStatusBreakdown(userProfile.Id, startDate, endDate),
                    TypeBreakdown = await GetTypeBreakdown(userProfile.Id, startDate, endDate)
                };

                return Ok(statistics);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving transaction statistics");
                return StatusCode(500, "Internal server error");
            }
        }

        private async Task<object> CalculateTransactionSummary(int userProfileId, TransactionHistoryRequest request)
        {
            var query = _context.Transactions
                .Where(t => t.UserProfileId == userProfileId)
                .AsQueryable();

            // Apply same filters as main query
            if (request.StartDate.HasValue)
                query = query.Where(t => t.CreatedAt >= request.StartDate.Value);
            if (request.EndDate.HasValue)
                query = query.Where(t => t.CreatedAt <= request.EndDate.Value);

            return new
            {
                TotalAmount = await query.SumAsync(t => t.Amount),
                TotalTransactions = await query.CountAsync(),
                SuccessfulTransactions = await query.CountAsync(t => t.Status == TransactionStatus.Completed),
                FailedTransactions = await query.CountAsync(t => t.Status == TransactionStatus.Failed),
                AverageAmount = await query.AverageAsync(t => t.Amount)
            };
        }

        private async Task<List<object>> GetDailyBreakdown(int userProfileId, DateTime startDate, DateTime endDate)
        {
            return await _context.Transactions
                .Where(t => t.UserProfileId == userProfileId && 
                           t.CreatedAt >= startDate && 
                           t.CreatedAt <= endDate)
                .GroupBy(t => t.CreatedAt.Date)
                .Select(g => new
                {
                    Date = g.Key,
                    Count = g.Count(),
                    TotalAmount = g.Sum(t => t.Amount),
                    SuccessfulCount = g.Count(t => t.Status == TransactionStatus.Completed)
                })
                .OrderBy(x => x.Date)
                .Cast<object>()
                .ToListAsync();
        }

        private async Task<List<object>> GetStatusBreakdown(int userProfileId, DateTime startDate, DateTime endDate)
        {
            return await _context.Transactions
                .Where(t => t.UserProfileId == userProfileId && 
                           t.CreatedAt >= startDate && 
                           t.CreatedAt <= endDate)
                .GroupBy(t => t.Status)
                .Select(g => new
                {
                    Status = g.Key.ToString(),
                    Count = g.Count(),
                    TotalAmount = g.Sum(t => t.Amount)
                })
                .Cast<object>()
                .ToListAsync();
        }

        private async Task<List<object>> GetTypeBreakdown(int userProfileId, DateTime startDate, DateTime endDate)
        {
            return await _context.Transactions
                .Where(t => t.UserProfileId == userProfileId && 
                           t.CreatedAt >= startDate && 
                           t.CreatedAt <= endDate)
                .GroupBy(t => t.Type)
                .Select(g => new
                {
                    Type = g.Key.ToString(),
                    Count = g.Count(),
                    TotalAmount = g.Sum(t => t.Amount)
                })
                .Cast<object>()
                .ToListAsync();
        }

        private string GetTimeAgo(DateTime dateTime)
        {
            var timeSpan = DateTime.UtcNow - dateTime;

            return timeSpan switch
            {
                { TotalMinutes: < 1 } => "Just now",
                { TotalMinutes: < 60 } => $"{(int)timeSpan.TotalMinutes} minutes ago",
                { TotalHours: < 24 } => $"{(int)timeSpan.TotalHours} hours ago",
                { TotalDays: < 7 } => $"{(int)timeSpan.TotalDays} days ago",
                _ => dateTime.ToString("MMM dd, yyyy")
            };
        }
    }

    public class TransactionHistoryRequest
    {
        public TransactionStatus? Status { get; set; }
        public TransactionType? Type { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public decimal? MinAmount { get; set; }
        public decimal? MaxAmount { get; set; }
        public string? SearchTerm { get; set; }
        public int? PageNumber { get; set; }
        public int? PageSize { get; set; }
    }

    public class StatisticsRequest
    {
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
    }
}
