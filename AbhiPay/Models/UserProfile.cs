using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AbhiPay.Models
{
    public class UserProfile
    {
        [Key]
        public int Id { get; set; }
        
        [Required]
        public string UserId { get; set; } = string.Empty;
        
        [Required]
        [StringLength(10)]
        public string MobileNumber { get; set; } = string.Empty;
        
        [Required]
        [StringLength(100)]
        public string FullName { get; set; } = string.Empty;
        
        [StringLength(12)]
        public string? AadharNumber { get; set; }
        
        [StringLength(10)]
        public string? PANNumber { get; set; }
        
        public DateTime DateOfBirth { get; set; }
        
        [StringLength(200)]
        public string? Address { get; set; }
        
        public KYCStatus KYCStatus { get; set; } = KYCStatus.Pending;
        
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        
        // Navigation properties
        public virtual ICollection<BankAccount> BankAccounts { get; set; } = new List<BankAccount>();
        public virtual ICollection<Transaction> Transactions { get; set; } = new List<Transaction>();
        public virtual Wallet? Wallet { get; set; }
    }
    
    public enum KYCStatus
    {
        Pending,
        InProgress,
        Verified,
        Rejected
    }
}
