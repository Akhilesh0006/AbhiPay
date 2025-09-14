using AbhiPay.Models;

namespace AbhiPay.Services
{
    public interface INotificationService
    {
        Task SendTransactionNotificationAsync(string userId, Transaction transaction);
        Task SendKYCStatusNotificationAsync(string userId, KYCStatus status);
        Task SendVoiceAlertAsync(string mobileNumber, string message);
        Task SendPopupNotificationAsync(string userId, string title, string message);
    }
}
