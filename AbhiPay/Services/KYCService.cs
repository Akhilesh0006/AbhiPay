using AbhiPay.Models;
using System.Text.RegularExpressions;

namespace AbhiPay.Services
{
    public class KYCService : IKYCService
    {
        private readonly ILogger<KYCService> _logger;

        public KYCService(ILogger<KYCService> logger)
        {
            _logger = logger;
        }

        public async Task<bool> VerifyAadharAsync(string aadharNumber, string fullName, DateTime dateOfBirth)
        {
            try
            {
                // Validate Aadhar format (12 digits)
                if (!Regex.IsMatch(aadharNumber, @"^\d{12}$"))
                {
                    _logger.LogWarning("Invalid Aadhar format: {AadharNumber}", aadharNumber);
                    return false;
                }

                // Simulate Aadhar verification API call
                // In real implementation, this would call UIDAI APIs or third-party verification services
                await Task.Delay(2000);

                // For demo purposes, accept all valid format Aadhar numbers
                _logger.LogInformation("Aadhar verification successful for {AadharNumber}", aadharNumber);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error verifying Aadhar {AadharNumber}", aadharNumber);
                return false;
            }
        }

        public async Task<bool> VerifyPANAsync(string panNumber, string fullName)
        {
            try
            {
                // Validate PAN format (5 letters, 4 digits, 1 letter)
                if (!Regex.IsMatch(panNumber, @"^[A-Z]{5}[0-9]{4}[A-Z]{1}$"))
                {
                    _logger.LogWarning("Invalid PAN format: {PANNumber}", panNumber);
                    return false;
                }

                // Simulate PAN verification API call
                await Task.Delay(1500);

                // For demo purposes, accept all valid format PAN numbers
                _logger.LogInformation("PAN verification successful for {PANNumber}", panNumber);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error verifying PAN {PANNumber}", panNumber);
                return false;
            }
        }

        public async Task<bool> VerifyBankAccountAsync(string accountNumber, string ifsc, string accountHolderName)
        {
            try
            {
                // Validate IFSC format (4 letters, 7 alphanumeric)
                if (!Regex.IsMatch(ifsc, @"^[A-Z]{4}[0-9A-Z]{7}$"))
                {
                    _logger.LogWarning("Invalid IFSC format: {IFSC}", ifsc);
                    return false;
                }

                // Simulate bank account verification API call
                await Task.Delay(3000);

                // For demo purposes, accept all valid format bank accounts
                _logger.LogInformation("Bank account verification successful for {AccountNumber}", accountNumber);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error verifying bank account {AccountNumber}", accountNumber);
                return false;
            }
        }

        public async Task<KYCStatus> ProcessKYCAsync(UserProfile userProfile)
        {
            try
            {
                _logger.LogInformation("Processing KYC for user {UserId}", userProfile.UserId);

                // Check if all required documents are provided
                if (string.IsNullOrEmpty(userProfile.AadharNumber) || 
                    string.IsNullOrEmpty(userProfile.PANNumber) ||
                    userProfile.BankAccounts.Count == 0)
                {
                    _logger.LogWarning("Incomplete KYC documents for user {UserId}", userProfile.UserId);
                    return KYCStatus.Pending;
                }

                // Verify Aadhar
                var aadharVerified = await VerifyAadharAsync(
                    userProfile.AadharNumber, 
                    userProfile.FullName, 
                    userProfile.DateOfBirth);

                if (!aadharVerified)
                {
                    _logger.LogWarning("Aadhar verification failed for user {UserId}", userProfile.UserId);
                    return KYCStatus.Rejected;
                }

                // Verify PAN
                var panVerified = await VerifyPANAsync(userProfile.PANNumber, userProfile.FullName);
                if (!panVerified)
                {
                    _logger.LogWarning("PAN verification failed for user {UserId}", userProfile.UserId);
                    return KYCStatus.Rejected;
                }

                // Verify primary bank account
                var primaryAccount = userProfile.BankAccounts.FirstOrDefault(ba => ba.IsPrimary);
                if (primaryAccount != null)
                {
                    var bankVerified = await VerifyBankAccountAsync(
                        primaryAccount.AccountNumber, 
                        primaryAccount.IFSC, 
                        primaryAccount.AccountHolderName);

                    if (!bankVerified)
                    {
                        _logger.LogWarning("Bank account verification failed for user {UserId}", userProfile.UserId);
                        return KYCStatus.Rejected;
                    }
                }

                _logger.LogInformation("KYC verification successful for user {UserId}", userProfile.UserId);
                return KYCStatus.Verified;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing KYC for user {UserId}", userProfile.UserId);
                return KYCStatus.Rejected;
            }
        }
    }
}
