using AbhiPay.Models;

namespace AbhiPay.Services
{
    public interface IKYCService
    {
        Task<bool> VerifyAadharAsync(string aadharNumber, string fullName, DateTime dateOfBirth);
        Task<bool> VerifyPANAsync(string panNumber, string fullName);
        Task<bool> VerifyBankAccountAsync(string accountNumber, string ifsc, string accountHolderName);
        Task<KYCStatus> ProcessKYCAsync(UserProfile userProfile);
    }
}
