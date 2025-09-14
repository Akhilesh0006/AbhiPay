using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AbhiPay.Models
{
    public class Transaction
    {
        [Key]
        public int Id { get; set; }
        
        [Required]
        public int UserProfileId { get; set; }
        
        [Required]
        [StringLength(50)]
        public string TransactionId { get; set; } = string.Empty;
        
        [Required]
        [StringLength(20)]
        public string RecipientMobile { get; set; } = string.Empty;
        
        [StringLength(100)]
        public string? RecipientName { get; set; }
        
        [Required]
        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; }
        
        [StringLength(200)]
        public string? Description { get; set; }
        
        public TransactionStatus Status { get; set; } = TransactionStatus.Pending;
        
        public TransactionType Type { get; set; } = TransactionType.Send;
        
        [StringLength(100)]
        public string? PaymentGatewayId { get; set; }
        
        [StringLength(100)]
        public string? PaymentGatewayResponse { get; set; }
        
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        
        public DateTime? CompletedAt { get; set; }
        
        // Navigation properties
        [ForeignKey("UserProfileId")]
        public virtual UserProfile UserProfile { get; set; } = null!;
    }
    
    public enum TransactionStatus
    {
        Pending,
        Processing,
        Completed,
        Failed,
        Cancelled
    }
    
    public enum TransactionType
    {
        Send,
        Receive,
        AddMoney,
        Withdraw
    }
}
