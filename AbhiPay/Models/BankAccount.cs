using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AbhiPay.Models
{
    public class BankAccount
    {
        [Key]
        public int Id { get; set; }
        
        [Required]
        public int UserProfileId { get; set; }
        
        [Required]
        [StringLength(50)]
        public string BankName { get; set; } = string.Empty;
        
        [Required]
        [StringLength(20)]
        public string AccountNumber { get; set; } = string.Empty;
        
        [Required]
        [StringLength(11)]
        public string IFSC { get; set; } = string.Empty;
        
        [Required]
        [StringLength(100)]
        public string AccountHolderName { get; set; } = string.Empty;
        
        public bool IsPrimary { get; set; } = false;
        
        public bool IsVerified { get; set; } = false;
        
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        
        // Navigation properties
        [ForeignKey("UserProfileId")]
        public virtual UserProfile UserProfile { get; set; } = null!;
    }
}
