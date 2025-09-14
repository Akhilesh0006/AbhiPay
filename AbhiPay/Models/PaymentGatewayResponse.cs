using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AbhiPay.Models
{
    public class PaymentGatewayResponse
    {
        public string TransactionId { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string PaymentId { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string Currency { get; set; } = "INR";
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
        public Dictionary<string, object> AdditionalData { get; set; } = new();
    }
    
    public class WebhookPayload
    {
        public string EventType { get; set; } = string.Empty;
        public string TransactionId { get; set; } = string.Empty;
        public string PaymentId { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string Currency { get; set; } = "INR";
        public DateTime Timestamp { get; set; }
        public string Signature { get; set; } = string.Empty;
        public Dictionary<string, object> Data { get; set; } = new();
    }

    public class Wallet
    {
        [Key]
        public int Id { get; set; }
        
        [Required]
        public int UserProfileId { get; set; }
        
        [Required]
        [Column(TypeName = "decimal(18,2)")]
        public decimal Balance { get; set; } = 0;
        
        [Required]
        [Column(TypeName = "decimal(18,2)")]
        public decimal DailyLimit { get; set; } = 100000;
        
        [Required]
        [Column(TypeName = "decimal(18,2)")]
        public decimal MonthlyLimit { get; set; } = 1000000;
        
        [Column(TypeName = "decimal(18,2)")]
        public decimal DailyUsed { get; set; } = 0;
        
        [Column(TypeName = "decimal(18,2)")]
        public decimal MonthlyUsed { get; set; } = 0;
        
        public DateTime LastResetDate { get; set; } = DateTime.UtcNow;
        
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        
        // Navigation properties
        [ForeignKey("UserProfileId")]
        public virtual UserProfile UserProfile { get; set; } = null!;
    }

    public class Notification
    {
        [Key]
        public int Id { get; set; }
        
        [Required]
        public string UserId { get; set; } = string.Empty;
        
        [Required]
        [StringLength(100)]
        public string Title { get; set; } = string.Empty;
        
        [Required]
        [StringLength(500)]
        public string Message { get; set; } = string.Empty;
        
        [Required]
        [StringLength(50)]
        public string Type { get; set; } = string.Empty; // transaction, kyc, system
        
        public bool IsRead { get; set; } = false;
        
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        
        public DateTime? ReadAt { get; set; }
        
        // Additional data for notifications
        public string? TransactionId { get; set; }
        public string? AdditionalData { get; set; } // JSON string for extra data
    }
}
